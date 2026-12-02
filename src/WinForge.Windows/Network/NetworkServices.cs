using System.ComponentModel;
using System.Runtime.InteropServices;
using WinForge.Application.Network;
using WinForge.Core.Network;
using WinForge.Windows.Processes;

namespace WinForge.Windows.Network;

/// <summary>
/// Rede via PowerShell com scripts fixos: leitura dos adaptadores físicos conectados e troca do DNS IPv4.
/// Dados (índice e servidores, já validados) vão por variáveis de ambiente, nunca concatenados no script.
/// </summary>
public sealed class PowerShellNetworkConfigurator : INetworkConfigurator
{
    private static string PowerShellPath => Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");

    public async Task<IReadOnlyList<NetworkAdapterInfo>> ReadAsync(CancellationToken cancellationToken)
    {
        var result = await ProcessRunner.RunAsync(PowerShellPath,
            ["-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command", ReadScript],
            null, TimeSpan.FromSeconds(40), cancellationToken).ConfigureAwait(false);
        var json = result.StandardOutput.Trim();
        if (result.ExitCode != 0 || json.Length == 0)
        {
            throw new InvalidOperationException("Não foi possível ler a rede: " + result.StandardError.Trim());
        }

        return NetworkJson.ParseAdapters(json.StartsWith('[') ? json : "[" + json + "]");
    }

    public async Task SetIpv4Async(int interfaceIndex, Ipv4Static? config, CancellationToken cancellationToken)
    {
        if (config is not null && (!Ipv4Text.IsValidAddress(config.Address) || config.PrefixLength is < 1 or > 32
            || (config.Gateway is not null && !Ipv4Text.IsValidAddress(config.Gateway))))
        {
            throw new ArgumentException("Configuração de IP inválida.", nameof(config));
        }

        var env = new Dictionary<string, string>
        {
            ["WF_IF"] = interfaceIndex.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["WF_IP"] = config?.Address ?? string.Empty,
            ["WF_PREFIX"] = config?.PrefixLength.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty,
            ["WF_GW"] = config?.Gateway ?? string.Empty,
        };
        var result = await ProcessRunner.RunAsync(PowerShellPath,
            ["-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command", SetIpScript],
            env, TimeSpan.FromSeconds(60), cancellationToken).ConfigureAwait(false);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException("Não foi possível alterar o IP: " + result.StandardError.Trim());
        }
    }

    public async Task SetDnsAsync(int interfaceIndex, IReadOnlyList<string>? servers, CancellationToken cancellationToken)
    {
        if (servers is not null && (servers.Count == 0 || servers.Any(s => !Ipv4Text.IsValidAddress(s))))
        {
            throw new ArgumentException("Servidores DNS inválidos.", nameof(servers));
        }

        var env = new Dictionary<string, string>
        {
            ["WF_IF"] = interfaceIndex.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["WF_DNS"] = servers is null ? string.Empty : string.Join(',', servers),
        };
        var result = await ProcessRunner.RunAsync(PowerShellPath,
            ["-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command", SetDnsScript],
            env, TimeSpan.FromSeconds(40), cancellationToken).ConfigureAwait(false);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException("Não foi possível alterar o DNS: " + result.StandardError.Trim());
        }
    }

    private const string ReadScript = """
        $ErrorActionPreference = 'Stop'
        [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
        $list = @(Get-NetAdapter -Physical | Where-Object { $_.Status -eq 'Up' } | Sort-Object ifIndex | ForEach-Object {
          $i = $_.ifIndex
          $ip = Get-NetIPAddress -InterfaceIndex $i -AddressFamily IPv4 -ErrorAction SilentlyContinue | Where-Object { $_.PrefixOrigin -ne 'WellKnown' } | Select-Object -First 1
          $ipi = Get-NetIPInterface -InterfaceIndex $i -AddressFamily IPv4 -ErrorAction SilentlyContinue
          $gw = Get-NetRoute -InterfaceIndex $i -DestinationPrefix '0.0.0.0/0' -ErrorAction SilentlyContinue | Sort-Object RouteMetric | Select-Object -First 1
          $dns = @((Get-DnsClientServerAddress -InterfaceIndex $i -AddressFamily IPv4 -ErrorAction SilentlyContinue).ServerAddresses)
          $reg = Get-ItemProperty ("HKLM:\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\" + $_.InterfaceGuid) -ErrorAction SilentlyContinue
          [ordered]@{
            index = [int]$i; alias = "$($_.Name)"; description = "$($_.InterfaceDescription)";
            dhcp = ("$($ipi.Dhcp)" -eq 'Enabled'); ipv4 = $(if ($ip) { "$($ip.IPAddress)" } else { $null });
            prefix = $(if ($ip) { [int]$ip.PrefixLength } else { $null }); gateway = $(if ($gw) { "$($gw.NextHop)" } else { $null });
            dns = $dns; dnsStatic = [bool]($reg -and "$($reg.NameServer)".Trim().Length -gt 0)
          }
        })
        ConvertTo-Json -InputObject $list -Depth 4 -Compress
        """;

    /// <summary>Remove só endereços IPv4 manuais e a rota padrão deste adaptador; IPv6 e outras rotas ficam.</summary>
    private const string SetIpScript = """
        $ErrorActionPreference = 'Stop'
        $i = [int]$env:WF_IF
        Get-NetRoute -InterfaceIndex $i -DestinationPrefix '0.0.0.0/0' -ErrorAction SilentlyContinue | Remove-NetRoute -Confirm:$false -ErrorAction SilentlyContinue
        if ($env:WF_IP -eq '') {
          Get-NetIPAddress -InterfaceIndex $i -AddressFamily IPv4 -PrefixOrigin Manual -ErrorAction SilentlyContinue | Remove-NetIPAddress -Confirm:$false
          Set-NetIPInterface -InterfaceIndex $i -AddressFamily IPv4 -Dhcp Enabled
        } else {
          Set-NetIPInterface -InterfaceIndex $i -AddressFamily IPv4 -Dhcp Disabled
          Get-NetIPAddress -InterfaceIndex $i -AddressFamily IPv4 -ErrorAction SilentlyContinue | Remove-NetIPAddress -Confirm:$false
          $p = @{ InterfaceIndex = $i; AddressFamily = 'IPv4'; IPAddress = $env:WF_IP; PrefixLength = [int]$env:WF_PREFIX }
          if ($env:WF_GW -ne '') { $p.DefaultGateway = $env:WF_GW }
          New-NetIPAddress @p | Out-Null
        }
        """;

    private const string SetDnsScript = """
        $ErrorActionPreference = 'Stop'
        $i = [int]$env:WF_IF
        if ($env:WF_DNS -eq '') {
          Set-DnsClientServerAddress -InterfaceIndex $i -ResetServerAddresses
        } else {
          $servers = $env:WF_DNS -split ','
          foreach ($s in $servers) { if (-not ([System.Net.IPAddress]::TryParse($s, [ref]$null))) { throw "DNS invalido: $s" } }
          Set-DnsClientServerAddress -InterfaceIndex $i -ServerAddresses $servers
        }
        Clear-DnsClientCache
        """;
}

/// <summary>
/// Ingresso pelo <c>NetJoinDomain</c> (netapi32): a senha fica só na memória deste processo,
/// sem passar por linha de comando, arquivo ou log. Cria a conta do computador se não existir.
/// </summary>
public sealed partial class NetJoinDomainJoiner : IDomainJoiner
{
    private const uint JoinDomain = 0x1;
    private const uint AccountCreate = 0x2;
    private const uint DomainJoinIfJoined = 0x20;

    private const uint JoinWithNewName = 0x400;

    public Task<DomainJoinResult> JoinAsync(string domain, string account, string password, bool withNewName, CancellationToken cancellationToken) =>
        Task.Run(() =>
        {
            var options = JoinDomain | AccountCreate | DomainJoinIfJoined | (withNewName ? JoinWithNewName : 0);
            var code = NetJoinDomain(null, domain, null, account, password, options);
            return code == 0
                ? new DomainJoinResult(true, 0, "Computador ingressado no domínio. Reinicie para concluir.")
                : new DomainJoinResult(false, code, Describe(code));
        }, cancellationToken);

    public static string Describe(int code) => code switch
    {
        1326 => "Usuário ou senha incorretos.",
        1355 or 1722 => "O domínio não foi encontrado. Confira o nome e se o DNS aponta para o servidor do domínio (em Rede).",
        5 => "A conta não tem permissão para adicionar computadores ao domínio.",
        2224 or 2691 => "Já existe uma conta para este computador no domínio ou ele já está ingressado.",
        1909 => "A conta do usuário está bloqueada.",
        1219 => "Já existe uma conexão com o servidor usando outra credencial. Reinicie e tente de novo.",
        1398 => "O horário deste computador está muito diferente do servidor do domínio.",
        50 => "Esta edição do Windows não pode ingressar em domínio (Home).",
        _ => new Win32Exception(code).Message + $" (código {code})",
    };

    [LibraryImport("netapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int NetJoinDomain(string? server, string domain, string? accountOu, string? account, string? password, uint options);
}
