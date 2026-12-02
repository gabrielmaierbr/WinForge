using WinForge.Core.Applications;
using WinForge.Core.Contracts;

namespace WinForge.Application.Installers;

/// <summary>
/// Lê a pasta de instaladores (docs/05 §6.1): EXE/MSI soltos no nível principal e cada
/// subpasta como um pacote completo. Nada é executado e a pasta original não é alterada.
/// Nenhum pacote vem marcado: o usuário escolhe o que entra na fila.
/// </summary>
public sealed class PackageFolderImportService(ISignatureInspector signatures)
{
    public async Task<FolderImportResult> ImportAsync(string folder, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        var root = new DirectoryInfo(Path.GetFullPath(folder));
        if (!root.Exists)
        {
            throw new DirectoryNotFoundException($"Pasta não encontrada: {root.FullName}");
        }

        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var packages = new List<InstallerPackage>();
        var notes = new List<string>();

        foreach (var file in root.EnumerateFiles().Where(IsInstaller).OrderBy(static f => f.Name, StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();
            packages.Add(await CreateAsync(Path.GetFileNameWithoutExtension(file.Name), file, null, file.Length, taken, cancellationToken).ConfigureAwait(false));
        }

        foreach (var dir in root.EnumerateDirectories().Where(static d => !d.Attributes.HasFlag(FileAttributes.ReparsePoint))
                     .OrderBy(static d => d.Name, StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var main = FindMainFile(dir);
            if (main is null)
            {
                notes.Add($"Pasta \"{dir.Name}\" ignorada: nenhum setup.exe, .msi ou .exe no nível principal.");
                continue;
            }

            packages.Add(await CreateAsync(dir.Name, main, dir.FullName, FolderSize(dir), taken, cancellationToken).ConfigureAwait(false));
        }

        if (packages.Count == 0)
        {
            notes.Add("Nenhum instalador .exe ou .msi encontrado.");
        }

        return new FolderImportResult(packages, notes);
    }

    /// <summary>
    /// Junta uma nova leitura com a lista atual: mantém escolhas (modo, argumentos, marcação,
    /// ordem) de quem continua na pasta, remove os que sumiram e acrescenta os novos desmarcados.
    /// Pacotes da biblioteca são preservados.
    /// </summary>
    public static IReadOnlyList<InstallerPackage> Merge(IReadOnlyList<InstallerPackage> current, IReadOnlyList<InstallerPackage> imported)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(imported);
        var byFile = imported.ToDictionary(static p => p.MainFile, StringComparer.OrdinalIgnoreCase);
        var result = new List<InstallerPackage>();

        foreach (var p in current)
        {
            if (p.Source == PackageSource.Library)
            {
                result.Add(p);
            }
            else if (byFile.Remove(p.MainFile, out var fresh))
            {
                result.Add(p with { SizeBytes = fresh.SizeBytes, Signer = fresh.Signer });
            }
        }

        var taken = new HashSet<string>(result.Select(static p => p.Id), StringComparer.OrdinalIgnoreCase);
        foreach (var p in imported.Where(p => byFile.ContainsKey(p.MainFile)))
        {
            result.Add(taken.Add(p.Id) ? p : p with { Id = PackageId.FromName(p.Name, taken) });
        }

        return result;
    }

    private async Task<InstallerPackage> CreateAsync(string name, FileInfo main, string? packageFolder, long size, HashSet<string> taken, CancellationToken ct)
    {
        var kind = InstallerFiles.KindOf(main.FullName);
        var signer = await signatures.GetValidSignerAsync(main.FullName, ct).ConfigureAwait(false);
        return new InstallerPackage(
            Id: PackageId.FromName(name, taken),
            Name: name,
            Source: PackageSource.LocalFolder,
            Kind: kind,
            MainFile: main.FullName,
            PackageFolder: packageFolder,
            SizeBytes: size,
            Mode: kind == InstallerKind.Exe ? InstallMode.Interactive : InstallMode.Silent,
            Arguments: [],
            Include: false,
            Signer: signer);
    }

    private static bool IsInstaller(FileInfo f) => InstallerFiles.IsInstaller(f.FullName);

    private static FileInfo? FindMainFile(DirectoryInfo dir)
    {
        var candidates = dir.EnumerateFiles().Where(IsInstaller).ToList();
        return candidates.FirstOrDefault(static f => f.Name.Equals("setup.exe", StringComparison.OrdinalIgnoreCase))
            ?? (candidates.Count(static f => f.Extension.Equals(".msi", StringComparison.OrdinalIgnoreCase)) == 1
                ? candidates.First(static f => f.Extension.Equals(".msi", StringComparison.OrdinalIgnoreCase))
                : null)
            ?? (candidates.Count == 1 ? candidates[0] : null);
    }

    private static long FolderSize(DirectoryInfo dir) =>
        dir.EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint })
            .Sum(static f => f.Length);
}
