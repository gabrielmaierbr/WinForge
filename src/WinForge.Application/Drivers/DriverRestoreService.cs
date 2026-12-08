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
/// Controladoras de armazenamento (RST/Optane, RAID, NVMe) vão por último: trocar o driver do disco do sistema
/// pode travar a PnP. Depois de um tempo esgotado, os restantes ficam <see cref="DriverRestoreStatus.Deferred"/>
/// (tentados de novo depois de reiniciar), em vez de falharem um a um com 480–482.
/// Com a lista de dispositivos com problema, controladora de armazenamento só é trocada quando há um dispositivo de
/// armazenamento sem funcionar: o Windows já iniciou pelo disco, e trocar o driver da controladora em uso (ex.: Intel
/// RST/VMD iaStorAVC) pode travar o próximo reinício com tela azul 0x9F (DRIVER_POWER_STATE_FAILURE).
/// </summary>
public static class DriverRestoreService
{
    /// <summary>
    /// pnputil: 3010 = reinício necessário; 259 = nada a atualizar (pacote adicionado, nenhum dispositivo mudou);
    /// 480–482 = tempo esgotado da PnP ao parar dispositivos (fica para depois do reinício).
    /// </summary>
    public static DriverRestoreStatus Classify(int exitCode) => exitCode switch
    {
        0 => DriverRestoreStatus.Installed,
        3010 => DriverRestoreStatus.RebootRequired,
        259 => DriverRestoreStatus.NotNeeded,
        480 or 481 or 482 => DriverRestoreStatus.Deferred,
        _ => DriverRestoreStatus.Failed,
    };

    private static readonly string[] StorageClasses = ["SCSIAdapter", "HDC"];

    private static readonly string[] StorageWords = ["Rapid Storage", "RST", "Optane", "RAID", "VMD", "NVM Express", "NVMe", "Storage Controller", "armazenamento"];

    /// <summary>Controladora de armazenamento (classe SCSIAdapter/HDC ou nome típico de RST/Optane/RAID/NVMe).</summary>
    public static bool IsStorageController(DriverBackupPackage package)
    {
        ArgumentNullException.ThrowIfNull(package);
        return StorageClasses.Any(c => string.Equals(package.ClassName, c, StringComparison.OrdinalIgnoreCase))
            || package.Devices.Append(package.ClassName).Any(static d => StorageWords.Any(w => d.Contains(w, StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>Mensagem do pacote de armazenamento mantido (a controladora já funciona com o driver atual).</summary>
    public const string StorageKeptMessage = "Controladora de armazenamento já funcionando: driver atual mantido";

    /// <summary>
    /// Instalar o pacote de armazenamento? Só se algum dispositivo de armazenamento estiver com problema.
    /// Sem a lista (<paramref name="problemDevices"/> nulo), instala como antes.
    /// </summary>
    public static bool ShouldInstallStorage(IReadOnlyList<ProblemDevice>? problemDevices) =>
        problemDevices is null
        || problemDevices.Any(static d => StorageClasses.Any(c => string.Equals(d.ClassName, c, StringComparison.OrdinalIgnoreCase))
            || StorageWords.Any(w => d.Name.Contains(w, StringComparison.OrdinalIgnoreCase)));

    /// <summary>Nome do pacote para a tela: o primeiro dispositivo; sem dispositivo, fabricante e tipo.</summary>
    public static string DisplayName(DriverBackupPackage package)
    {
        ArgumentNullException.ThrowIfNull(package);
        if (package.Devices.Count > 0 && package.Devices[0].Trim().Length > 0)
        {
            return package.Devices[0].Trim();
        }

        var parts = new[] { package.Provider, package.ClassName }.Where(static p => !string.IsNullOrWhiteSpace(p)).ToList();
        return parts.Count > 0 ? string.Join(" · ", parts) : package.PublishedName;
    }

    /// <summary>Ordem de instalação: armazenamento por último, o resto na ordem do backup.</summary>
    public static IReadOnlyList<DriverBackupPackage> InstallOrder(IEnumerable<DriverBackupPackage> packages) =>
        [.. packages.OrderBy(static p => IsStorageController(p) ? 1 : 0)];

    public static async Task<IReadOnlyList<DriverRestoreResult>> RestoreAsync(
        string backupRoot,
        DriverBackupManifest manifest,
        IDriverInstaller installer,
        IProgress<DriverRestoreResult>? progress,
        CancellationToken cancellationToken,
        Action<DriverBackupPackage>? starting = null,
        IReadOnlyCollection<string>? only = null,
        IReadOnlyList<ProblemDevice>? problemDevices = null)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(installer);
        var results = new List<DriverRestoreResult>();
        var stalled = false;
        var installStorage = ShouldInstallStorage(problemDevices);
        var packages = only is null ? manifest.Packages : manifest.Packages.Where(p => only.Contains(p.PublishedName, StringComparer.OrdinalIgnoreCase));
        foreach (var package in InstallOrder(packages))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var name = DisplayName(package);
            DriverRestoreResult result;
            if (stalled)
            {
                result = new DriverRestoreResult(package.PublishedName, package.Folder, DriverRestoreStatus.Deferred, null,
                    "Não tentado: a instalação anterior travou. Reinicie e tente de novo.", name);
                results.Add(result);
                progress?.Report(result);
                continue;
            }

            if (!installStorage && IsStorageController(package))
            {
                result = new DriverRestoreResult(package.PublishedName, package.Folder, DriverRestoreStatus.NotNeeded, null, StorageKeptMessage, name);
                results.Add(result);
                progress?.Report(result);
                continue;
            }

            starting?.Invoke(package);
            var problems = await DriverBackupFiles.VerifyPackageAsync(backupRoot, package, cancellationToken).ConfigureAwait(false);
            var folder = DriverBackupFiles.Inside(backupRoot, package.Folder);
            if (problems.Count > 0 || folder is null)
            {
                result = new DriverRestoreResult(package.PublishedName, package.Folder, DriverRestoreStatus.Tampered, null,
                    problems.Count > 0 ? problems[0] : "Pasta fora do backup.", name);
            }
            else
            {
                try
                {
                    var (code, output) = await installer.AddAsync(folder, cancellationToken).ConfigureAwait(false);
                    var status = Classify(code);
                    result = new DriverRestoreResult(package.PublishedName, package.Folder, status, code,
                        status is DriverRestoreStatus.Failed or DriverRestoreStatus.Deferred ? LastLine(output) : null, name);
                }
                catch (TimeoutException ex)
                {
                    // A PnP fica ocupada com o dispositivo travado: os próximos falhariam com 480–482.
                    stalled = true;
                    result = new DriverRestoreResult(package.PublishedName, package.Folder, DriverRestoreStatus.Deferred, null, ex.Message, name);
                }
                catch (Exception ex) when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    result = new DriverRestoreResult(package.PublishedName, package.Folder, DriverRestoreStatus.Failed, null, ex.Message, name);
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
        DriverRestoreStatus.Deferred => "Pendente: tenta de novo depois de reiniciar",
        _ => status.ToString(),
    };

    private static string? LastLine(string output)
    {
        var line = output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault();
        return line is null ? null : line.Length > 200 ? line[..200] : line;
    }
}
