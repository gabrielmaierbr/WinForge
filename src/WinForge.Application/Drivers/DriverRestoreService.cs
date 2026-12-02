using WinForge.Core.Drivers;

namespace WinForge.Application.Drivers;

/// <summary>Adiciona e instala um pacote de driver a partir de uma pasta (pnputil no Windows; simulado na demonstração).</summary>
public interface IDriverInstaller
{
    Task<(int ExitCode, string Output)> AddAsync(string packageFolder, CancellationToken cancellationToken);
}

/// <summary>
/// Restauração opcional (ADR-0009): só roda quando o usuário pede no Setup Center.
/// Cada pacote é conferido pelo SHA-256 antes; pacote alterado não é instalado.
/// </summary>
public static class DriverRestoreService
{
    /// <summary>pnputil: 3010 = reinício necessário; 259 = nada a atualizar (pacote adicionado, nenhum dispositivo mudou).</summary>
    public static DriverRestoreStatus Classify(int exitCode) => exitCode switch
    {
        0 => DriverRestoreStatus.Installed,
        3010 => DriverRestoreStatus.RebootRequired,
        259 => DriverRestoreStatus.NotNeeded,
        _ => DriverRestoreStatus.Failed,
    };

    public static async Task<IReadOnlyList<DriverRestoreResult>> RestoreAsync(
        string backupRoot,
        DriverBackupManifest manifest,
        IDriverInstaller installer,
        IProgress<DriverRestoreResult>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(installer);
        var results = new List<DriverRestoreResult>();
        foreach (var package in manifest.Packages)
        {
            cancellationToken.ThrowIfCancellationRequested();
            DriverRestoreResult result;
            var problems = await DriverBackupFiles.VerifyPackageAsync(backupRoot, package, cancellationToken).ConfigureAwait(false);
            var folder = DriverBackupFiles.Inside(backupRoot, package.Folder);
            if (problems.Count > 0 || folder is null)
            {
                result = new DriverRestoreResult(package.PublishedName, package.Folder, DriverRestoreStatus.Tampered, null,
                    problems.Count > 0 ? problems[0] : "Pasta fora do backup.");
            }
            else
            {
                try
                {
                    var (code, output) = await installer.AddAsync(folder, cancellationToken).ConfigureAwait(false);
                    var status = Classify(code);
                    result = new DriverRestoreResult(package.PublishedName, package.Folder, status, code,
                        status == DriverRestoreStatus.Failed ? LastLine(output) : null);
                }
                catch (Exception ex) when (ex is IOException or InvalidOperationException or TimeoutException or System.ComponentModel.Win32Exception)
                {
                    result = new DriverRestoreResult(package.PublishedName, package.Folder, DriverRestoreStatus.Failed, null, ex.Message);
                }
            }

            results.Add(result);
            progress?.Report(result);
        }

        return results;
    }

    public static string StatusLabel(DriverRestoreStatus status) => status switch
    {
        DriverRestoreStatus.Installed => "Instalado",
        DriverRestoreStatus.RebootRequired => "Instalado · reinício pendente",
        DriverRestoreStatus.NotNeeded => "Nenhum dispositivo precisou",
        DriverRestoreStatus.Failed => "Falhou",
        DriverRestoreStatus.Tampered => "Recusado: arquivo alterado",
        _ => status.ToString(),
    };

    private static string? LastLine(string output)
    {
        var line = output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault();
        return line is null ? null : line.Length > 200 ? line[..200] : line;
    }
}
