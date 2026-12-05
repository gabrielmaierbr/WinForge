using System.Diagnostics;
using WinForge.Core.Applications;
using WinForge.Core.Contracts;
using WinForge.Core.Deployment;
using WinForge.Windows.Processes;

namespace WinForge.Windows.Installers;

/// <summary>
/// Executa MSI/EXE do pacote (docs/05 §6.4). Argumentos via ArgumentList, nunca shell.
/// O caminho precisa ficar dentro da raiz da implantação. Não mata instaladores em andamento.
/// </summary>
public sealed class InstallerExecutor(string logDirectory) : IPackageExecutor
{
    public async Task<PackageExecutionResult> ExecuteAsync(ManifestPackage package, string deploymentRoot, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(package);
        var root = Path.GetFullPath(deploymentRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var file = Path.GetFullPath(Path.Combine(root, package.RelativePath));
        if (!file.StartsWith(root, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Caminho fora da implantação recusado: {package.RelativePath}");
        }

        if (!File.Exists(file))
        {
            throw new FileNotFoundException($"Instalador não encontrado: {package.RelativePath}", file);
        }

        Directory.CreateDirectory(logDirectory);
        string? log = null;
        var workingDirectory = Path.GetDirectoryName(file)!;
        var stopwatch = Stopwatch.StartNew();

        if (package.Type == InstallerKind.Portable)
        {
            // Portátil: só copia para Arquivos de Programas e cria o atalho na Área de Trabalho pública.
            var code = await Task.Run(() => PortableInstaller.Install(file, package.Name,
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)), cancellationToken).ConfigureAwait(false);
            return new PackageExecutionResult(code, stopwatch.Elapsed, null);
        }

        if (package.Type == InstallerKind.Exe && package.RunAsUser)
        {
            if (package.Prepare is { } prepare)
            {
                // Patch: antes, a preparação fixa (fecha o Discord/Spotify pelo PID etc.), também como o usuário.
                var prepared = await RunPreparationAsync(prepare, workingDirectory, cancellationToken).ConfigureAwait(false);
                if (prepared != 0)
                {
                    return new PackageExecutionResult(prepared, stopwatch.Elapsed, null);
                }
            }

            // Instalador que recusa administrador (ex.: Spotify): roda como o usuário conectado, sem elevação.
            var code = await UserProcessLauncher.RunAsync(file, package.Arguments, workingDirectory, cancellationToken).ConfigureAwait(false);
            return new PackageExecutionResult(code, stopwatch.Elapsed, null);
        }

        var info = new ProcessStartInfo { UseShellExecute = false, WorkingDirectory = workingDirectory };

        if (package.Type == InstallerKind.Msix)
        {
            log = Path.Combine(logDirectory, $"{package.Id}-{DateTime.UtcNow:yyyyMMddHHmmss}.msix.log");
            info.FileName = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
            info.ArgumentList.Add("-NoProfile");
            info.ArgumentList.Add("-NonInteractive");
            info.ArgumentList.Add("-ExecutionPolicy");
            info.ArgumentList.Add("Bypass");
            info.ArgumentList.Add("-Command");
            info.ArgumentList.Add(MsixScript);

            // Caminhos vão por variáveis de ambiente: o script é fixo, nada é concatenado.
            info.Environment["WF_PKG"] = file;
            info.Environment["WF_DEPS"] = string.Join('|', Directory.EnumerateFiles(workingDirectory, "*", SearchOption.AllDirectories)
                .Where(f => !string.Equals(f, file, StringComparison.OrdinalIgnoreCase) && InstallerFiles.IsMsix(f)));
            info.Environment["WF_LOG"] = log;
        }
        else if (package.Type == InstallerKind.Msi)
        {
            log = Path.Combine(logDirectory, $"{package.Id}-{DateTime.UtcNow:yyyyMMddHHmmss}.msi.log");
            info.FileName = Path.Combine(Environment.SystemDirectory, "msiexec.exe");
            info.ArgumentList.Add("/i");
            info.ArgumentList.Add(file);
            if (package.InstallMode != InstallMode.Interactive)
            {
                info.ArgumentList.Add("/qn");
            }

            info.ArgumentList.Add("/norestart");
            info.ArgumentList.Add("/L*v");
            info.ArgumentList.Add(log);
        }
        else
        {
            info.FileName = file;
        }

        if (package.Type != InstallerKind.Msix)
        {
            foreach (var argument in package.Arguments)
            {
                info.ArgumentList.Add(argument);
            }
        }

        using var process = Process.Start(info) ?? throw new InvalidOperationException($"Não foi possível iniciar {package.Name}.");
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        return new PackageExecutionResult(process.ExitCode, stopwatch.Elapsed, log);
    }

    /// <summary>Grava o script fixo em <c>%ProgramData%\WinForge\Scripts</c> (legível pelo usuário) e o roda como o usuário.</summary>
    private static async Task<int> RunPreparationAsync(string prepare, string packageFolder, CancellationToken cancellationToken)
    {
        var scripts = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "WinForge", "Scripts");
        Directory.CreateDirectory(scripts);
        var script = Path.Combine(scripts, $"Patch-{prepare}.ps1");
        await File.WriteAllTextAsync(script, PatchPreparation.ScriptFor(prepare), System.Text.Encoding.ASCII, cancellationToken).ConfigureAwait(false);
        var powershell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        return await UserProcessLauncher.RunAsync(powershell,
            ["-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", script, "-Source", packageFolder],
            packageFolder, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Provisiona o MSIX para todos os usuários (novos e existentes no próximo logon) e registra já para o
    /// usuário conectado. Falha no registro do usuário não derruba o pacote (fica para o próximo logon).
    /// </summary>
    public const string MsixScript = """
        $ErrorActionPreference = 'Stop'
        Start-Transcript -LiteralPath $env:WF_LOG -Force | Out-Null
        try {
            $deps = @($env:WF_DEPS -split '\|' | Where-Object { $_ })
            $provision = @{ Online = $true; PackagePath = $env:WF_PKG; SkipLicense = $true }
            if ($deps.Count -gt 0) { $provision.DependencyPackagePath = $deps }
            Add-AppxProvisionedPackage @provision | Out-Null
            try {
                $register = @{ Path = $env:WF_PKG; ForceApplicationShutdown = $true }
                if ($deps.Count -gt 0) { $register.DependencyPath = $deps }
                Add-AppxPackage @register
            } catch { Write-Warning "Registro para o usuario atual adiado para o proximo logon: $_" }
            $code = 0
        } catch { Write-Error $_ -ErrorAction Continue; $code = 1 }
        Stop-Transcript | Out-Null
        exit $code
        """;
}
