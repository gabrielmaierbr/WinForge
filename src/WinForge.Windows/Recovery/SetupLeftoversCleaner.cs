using WinForge.Application.Maintenance;
using WinForge.Windows.Processes;

namespace WinForge.Windows.Recovery;

/// <summary>
/// Apaga as sobras da instalação (<see cref="SetupLeftovers"/>). O <c>Windows.old</c> pertence ao TrustedInstaller:
/// antes de apagar, os administradores assumem a posse (takeown) e recebem controle total (icacls), como na
/// limpeza manual. Só caminhos da lista conhecida; argumentos via ArgumentList.
/// </summary>
public static class SetupLeftoversCleaner
{
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(20);

    public static async Task<(long Freed, IReadOnlyList<string> Failed)> DeleteAsync(IReadOnlyList<SetupLeftover> items, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(items);
        long freed = 0;
        var failed = new List<string>();
        foreach (var item in items)
        {
            try
            {
                if (item.IsFolder)
                {
                    if (string.Equals(Path.GetFileName(item.Path), "Windows.old", StringComparison.OrdinalIgnoreCase))
                    {
                        await TakeOwnershipAsync(item.Path, cancellationToken).ConfigureAwait(false);
                    }

                    ClearReadOnly(item.Path);
                    Directory.Delete(item.Path, recursive: true);
                }
                else
                {
                    File.SetAttributes(item.Path, FileAttributes.Normal);
                    File.Delete(item.Path);
                }

                freed += item.Bytes;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                failed.Add($"{item.Path}: {ex.Message}");
            }
        }

        return (freed, failed);
    }

    private static async Task TakeOwnershipAsync(string folder, CancellationToken cancellationToken)
    {
        var system = Environment.SystemDirectory;
        await ProcessRunner.RunAsync(Path.Combine(system, "takeown.exe"), ["/F", folder, "/R", "/A", "/D", "Y"], null, Timeout, cancellationToken).ConfigureAwait(false);
        // *S-1-5-32-544 = Administradores, independente do idioma.
        await ProcessRunner.RunAsync(Path.Combine(system, "icacls.exe"), [folder, "/grant", "*S-1-5-32-544:F", "/T", "/C", "/Q"], null, Timeout, cancellationToken).ConfigureAwait(false);
    }

    private static void ClearReadOnly(string folder)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = 0 };
        foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*", options))
        {
            if ((file.Attributes & (FileAttributes.ReadOnly | FileAttributes.System | FileAttributes.Hidden)) != 0)
            {
                try
                {
                    file.Attributes = FileAttributes.Normal;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Directory.Delete informa a falha depois.
                }
            }
        }
    }
}
