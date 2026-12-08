using WinForge.Core.Deployment;
using WinForge.Core.Text;

namespace WinForge.Core.Drivers;

/// <summary>Pacote de driver de terceiros instalado neste computador (Driver Store, <c>oemNN.inf</c>).</summary>
public sealed record DriverInfo(
    string PublishedName,
    string Provider,
    string ClassName,
    string Version,
    string? Date,
    IReadOnlyList<string> Devices);

/// <summary>Inventário lido sem administrador: computador + drivers de terceiros em uso.</summary>
public sealed record DriverInventory(
    string Manufacturer,
    string Model,
    string WindowsBuild,
    string Architecture,
    IReadOnlyList<DriverInfo> Drivers);

/// <summary>Pacote dentro do backup: pasta própria e SHA-256 de cada arquivo exportado.</summary>
public sealed record DriverBackupPackage(
    string PublishedName,
    string Provider,
    string ClassName,
    string Version,
    string? Date,
    IReadOnlyList<string> Devices,
    string Folder,
    IReadOnlyList<ManifestFile> Files);

/// <summary><c>driver-backup.json</c> na raiz do backup (ADR-0009). Sem chaves, licenças ou credenciais.</summary>
public sealed record DriverBackupManifest(
    int SchemaVersion,
    DateTime CreatedUtc,
    string Manufacturer,
    string Model,
    string WindowsBuild,
    string Architecture,
    IReadOnlyList<DriverBackupPackage> Packages)
{
    public const int CurrentSchemaVersion = 1;

    public const string FileName = "driver-backup.json";
}

/// <summary>
/// Backups levados na ISO (um por computador). Nenhum por padrão. <see cref="BackupFolder"/> é o campo
/// dos projetos da 1.0.2 e anteriores (um só backup); os novos usam <see cref="BackupFolders"/>.
/// </summary>
public sealed record DriversSettings(string? BackupFolder, IReadOnlyList<string>? BackupFolders = null)
{
    public static DriversSettings None { get; } = new((string?)null);

    public static DriversSettings Of(IEnumerable<string> folders)
    {
        var list = folders.Where(static f => !string.IsNullOrWhiteSpace(f)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return list.Count == 0 ? None : new DriversSettings(null, list);
    }

    /// <summary>Todos os backups, sem repetição.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<string> Folders =>
        [.. (BackupFolders ?? []).Append(BackupFolder).OfType<string>().Where(static f => f.Trim().Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)];

    public bool IncludesBackup => Folders.Count > 0;
}

/// <summary>Backup encontrado numa pasta: a própria pasta ou uma subpasta (vários computadores na mesma ISO).</summary>
public sealed record DriverBackupEntry(string Folder, DriverBackupManifest Manifest)
{
    public string Label =>
        $"{DriverModelMatch.DisplayName(Manifest.Manufacturer, Manifest.Model)} · {Plural.Count(Manifest.Packages.Count, "driver", "drivers")} · feito em {Manifest.CreatedUtc.ToLocalTime():dd/MM/yyyy}";
}

public enum DriverRestoreStatus
{
    Installed,
    RebootRequired,
    NotNeeded,
    Failed,
    Tampered,

    /// <summary>Não instalado agora (PnP ocupada ou tempo esgotado antes): tentar de novo depois de reiniciar.</summary>
    Deferred,
}

/// <param name="Name">Nome para a tela e o relatório (dispositivo, ou fabricante e tipo); nulo nos resultados antigos.</param>
public sealed record DriverRestoreResult(string PublishedName, string Folder, DriverRestoreStatus Status, int? ExitCode, string? Message, string? Name = null);

/// <summary>Comparação simples do computador do backup com o atual (texto exato, sem maiúsculas/espaços extras).</summary>
public static class DriverModelMatch
{
    public static bool SameComputer(DriverBackupManifest manifest, string? manufacturer, string? model)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        return Normalize(manifest.Manufacturer) == Normalize(manufacturer) && Normalize(manifest.Model) == Normalize(model);
    }

    /// <summary>
    /// Backup a pré-selecionar: o mais recente deste computador; se nenhum for dele, o primeiro da lista
    /// (que então exige confirmação). -1 quando a lista está vazia.
    /// </summary>
    public static int Pick(IReadOnlyList<DriverBackupEntry> entries, string? manufacturer, string? model)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var best = -1;
        for (var i = 0; i < entries.Count; i++)
        {
            if (SameComputer(entries[i].Manifest, manufacturer, model)
                && (best < 0 || entries[i].Manifest.CreatedUtc > entries[best].Manifest.CreatedUtc))
            {
                best = i;
            }
        }

        return best >= 0 ? best : entries.Count > 0 ? 0 : -1;
    }

    /// <summary>Texto para exibir: omite fabricantes genéricos de placas-mãe ("To Be Filled By O.E.M." e afins).</summary>
    public static string DisplayName(string? manufacturer, string? model)
    {
        var m = (manufacturer ?? string.Empty).Trim();
        var placeholder = m.Length == 0 || Placeholders.Any(p => m.Equals(p, StringComparison.OrdinalIgnoreCase));
        return placeholder ? (model ?? string.Empty).Trim() : $"{m} {model}".Trim();
    }

    private static readonly string[] Placeholders = ["To Be Filled By O.E.M.", "System manufacturer", "Default string", "OEM", "Not Applicable"];

    private static string Normalize(string? text) =>
        string.Join(' ', (text ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
}

/// <summary>Nome em português da classe de dispositivo (Win32_PnPSignedDriver.DeviceClass).</summary>
public static class DriverClassNames
{
    public static string Display(string? className) => (className ?? string.Empty).ToUpperInvariant() switch
    {
        "DISPLAY" => "Vídeo",
        "NET" => "Rede",
        "MEDIA" => "Som e vídeo",
        "AUDIOENDPOINT" => "Saída de áudio",
        "AUDIOPROCESSINGOBJECT" => "Processamento de áudio",
        "SYSTEM" => "Sistema",
        "USB" => "USB",
        "HDC" or "SCSIADAPTER" => "Armazenamento",
        "BLUETOOTH" => "Bluetooth",
        "SOFTWARECOMPONENT" => "Componente de software",
        "EXTENSION" => "Extensão",
        "HIDCLASS" => "Dispositivo de entrada",
        "KEYBOARD" => "Teclado",
        "MOUSE" => "Mouse",
        "MONITOR" => "Monitor",
        "PRINTER" or "PRINTQUEUE" => "Impressora",
        "CAMERA" or "IMAGE" => "Câmera",
        "BIOMETRIC" => "Biometria",
        "SECURITYDEVICES" => "Segurança",
        "FIRMWARE" => "Firmware",
        "BATTERY" => "Bateria",
        "SENSOR" => "Sensor",
        "" => "Outros",
        _ => className!,
    };
}
