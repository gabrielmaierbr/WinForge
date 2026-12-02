using System.Text;
using System.Xml.Linq;
using WinForge.Core.Project;
using WinForge.Core.Validation;
using WinForge.Unattend.Xml;
using static WinForge.Unattend.Xml.UnattendNames;

namespace WinForge.Unattend.Features.Handlers;

/// <summary>
/// Wi-Fi da instalação (mesma abordagem do unattend-generator de C. Schneegans, MIT):
/// <list type="bullet">
/// <item>Padrão: não toca no XML (o Windows oferece a escolha da rede).</item>
/// <item>Pular: <c>oobeSystem/Shell-Setup/OOBE/HideWirelessSetupInOOBE = true</c>.</item>
/// <item>Configurar: perfil WLAN na mídia, adicionado no specialize com <c>netsh wlan add profile user=all</c>
/// (o script espera o serviço WlanSvc e apaga o perfil da pasta depois). A senha vai na ISO em texto puro
/// (formato exigido pelo netsh).</item>
/// </list>
/// </summary>
public sealed class WifiFeatureHandler : IFeatureHandler
{
    public const string CommandDescription = "WinForge: Wi-Fi";
    public const string ProfileFile = @"Scripts\Wifi.xml";
    public const string ScriptFile = @"Scripts\Wifi.ps1";

    private static readonly XNamespace Wlan = "http://www.microsoft.com/networking/WLAN/profile/v1";
    private static readonly XNamespace WlanV4 = "http://www.microsoft.com/networking/WLAN/profile/v4";

    public string Id => "wifi";

    public void Apply(FeatureCompilationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var wifi = context.Project.Wifi;
        switch (wifi.Mode)
        {
            case WifiMode.Skip:
                SpecializeCommands.Remove(context, CommandDescription);
                SetHideWireless(context, "true");
                return;

            case WifiMode.Configure:
                Configure(context, wifi);
                return;

            default:
                SpecializeCommands.Remove(context, CommandDescription);
                return;
        }
    }

    private static void Configure(FeatureCompilationContext context, WifiSettings wifi)
    {
        string? password = null;
        if (wifi.NeedsPassword)
        {
            password = context.Secrets.WifiPassword;
            if (WifiSettings.CheckPassword(password) is { } error)
            {
                context.Report(new ValidationIssue("wifi.password", "wifi", error + " (Windows e idioma)", ValidationSeverity.Error));
                return;
            }
        }

        // Com o perfil, a rede já conecta antes da tela de Wi-Fi; se falhar, o Windows ainda deixa escolher.
        RemoveHideWireless(context);
        context.AddAsset(new GeneratedAsset(ProfileFile, BuildProfile(wifi, password)));
        context.AddAsset(new GeneratedAsset(ScriptFile, BuildScript(wifi.Ssid!.Trim())));
        SpecializeCommands.Upsert(context, CommandDescription, SpecializeCommands.PowerShellFile(ScriptFile));

        if (password is not null)
        {
            context.Report(new ValidationIssue("wifi.passwordInMedia", "wifi",
                "A ISO vai conter a senha do Wi-Fi (o perfil é apagado do disco depois de adicionado). Guarde a ISO e o pendrive em local seguro.",
                ValidationSeverity.Warning));
        }
    }

    /// <summary>Perfil WLAN (WLAN_profile v1) no formato aceito por <c>netsh wlan add profile</c>.</summary>
    public static string BuildProfile(WifiSettings wifi, string? password)
    {
        ArgumentNullException.ThrowIfNull(wifi);
        var ssid = wifi.Ssid!.Trim();
        var ssidConfig = new XElement(Wlan + "SSIDConfig",
            new XElement(Wlan + "SSID",
                new XElement(Wlan + "hex", Convert.ToHexString(Encoding.UTF8.GetBytes(ssid))),
                new XElement(Wlan + "name", ssid)));
        if (wifi.Hidden)
        {
            ssidConfig.Add(new XElement(Wlan + "nonBroadcast", "true"));
        }

        var (auth, encryption) = wifi.Authentication switch
        {
            WifiAuthentication.Open => ("open", "none"),
            WifiAuthentication.Wpa3Personal => ("WPA3SAE", "AES"),
            _ => ("WPA2PSK", "AES"),
        };
        var authEncryption = new XElement(Wlan + "authEncryption",
            new XElement(Wlan + "authentication", auth),
            new XElement(Wlan + "encryption", encryption),
            new XElement(Wlan + "useOneX", "false"));
        if (wifi.Authentication == WifiAuthentication.Wpa3Personal)
        {
            // Aceita também roteadores em modo de transição WPA2/WPA3.
            authEncryption.Add(new XElement(WlanV4 + "transitionMode", "true"));
        }

        var security = new XElement(Wlan + "security", authEncryption);
        if (wifi.Authentication != WifiAuthentication.Open)
        {
            ArgumentException.ThrowIfNullOrEmpty(password);
            security.Add(new XElement(Wlan + "sharedKey",
                new XElement(Wlan + "keyType", password.Length == 64 ? "networkKey" : "passPhrase"),
                new XElement(Wlan + "protected", "false"),
                new XElement(Wlan + "keyMaterial", password)));
        }

        var profile = new XElement(Wlan + "WLANProfile",
            new XElement(Wlan + "name", ssid),
            ssidConfig,
            new XElement(Wlan + "connectionType", "ESS"),
            new XElement(Wlan + "connectionMode", "auto"),
            new XElement(Wlan + "MSM", security));
        return new XDocument(new XDeclaration("1.0", "utf-8", null), profile).ToString();
    }

    /// <summary>Script fixo; o SSID entra só como literal PowerShell com aspas simples escapadas.</summary>
    public static string BuildScript(string ssid)
    {
        ArgumentNullException.ThrowIfNull(ssid);
        var literal = "'" + ssid.Replace("'", "''", StringComparison.Ordinal) + "'";
        return $$"""
            # WinForge: adiciona a rede Wi-Fi para todos os usuários e conecta.
            $ErrorActionPreference = 'Continue'
            $file = Join-Path $PSScriptRoot 'Wifi.xml'
            $ssid = {{literal}}
            $limit = (Get-Date).AddMinutes(1)
            while ((Get-Date) -lt $limit) {
                $service = Get-Service -Name 'WlanSvc' -ErrorAction SilentlyContinue
                if ($service -and $service.Status -eq 'Running') { break }
                Start-Sleep -Seconds 5
            }
            if (Test-Path -LiteralPath $file) {
                & netsh.exe wlan add profile "filename=$file" user=all
                & netsh.exe wlan connect "name=$ssid" "ssid=$ssid"
                Remove-Item -LiteralPath $file -Force -ErrorAction SilentlyContinue
            }
            """;
    }

    private static void SetHideWireless(FeatureCompilationContext context, string value)
    {
        var shell = ComponentLocator.GetOrCreate(context.Document, Passes.OobeSystem, Components.ShellSetup, context.Architecture);
        XmlPath.SetValue(shell, value, "OOBE", "HideWirelessSetupInOOBE");
    }

    private static void RemoveHideWireless(FeatureCompilationContext context) =>
        ComponentLocator.Find(context.Document, Passes.OobeSystem, Components.ShellSetup, context.Architecture)?
            .Element(U("OOBE"))?.Element(U("HideWirelessSetupInOOBE"))?.Remove();
}
