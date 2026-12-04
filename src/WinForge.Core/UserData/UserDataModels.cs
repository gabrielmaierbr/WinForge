namespace WinForge.Core.UserData;

/// <summary>Tipo de dado do usuário salvo antes de formatar.</summary>
public enum UserDataKind
{
    /// <summary>Pasta do usuário (Área de Trabalho, Documentos…), copiada inteira.</summary>
    Folder,

    /// <summary>Favoritos de um navegador (um perfil).</summary>
    Bookmarks,

    /// <summary>Arquivos de dados do Outlook (.pst).</summary>
    OutlookData,

    /// <summary>Impressora (fila, porta e o pacote do driver quando é de terceiros).</summary>
    Printer,
}

/// <summary>Navegadores reconhecidos. Chromium guarda os favoritos num JSON; o Firefox, num banco SQLite.</summary>
public enum BrowserFamily
{
    Chromium,
    Firefox,
}

/// <summary>
/// Algo deste computador que pode entrar no backup. <see cref="SourcePath"/> é a pasta (Folder), o arquivo de
/// favoritos (Chromium), a pasta do perfil (Firefox), a pasta dos .pst (Outlook) ou a pasta do pacote do driver (Printer; vazio sem pacote).
/// </summary>
public sealed record UserDataSource(
    string Id,
    UserDataKind Kind,
    string Label,
    string SourcePath,
    string? BrowserId = null,
    string? ProfileFolder = null,
    PrinterBackup? Printer = null);

/// <summary>Item salvo no backup, com o que de fato foi copiado.</summary>
public sealed record UserDataItem(
    string Id,
    UserDataKind Kind,
    string Label,
    string Folder,
    long Bytes,
    int Files,
    int Skipped,
    string? BrowserId = null,
    string? ProfileFolder = null,
    PrinterBackup? Printer = null);

/// <summary>
/// <c>winforge-dados.json</c> na raiz do backup. Lista o que foi salvo para a restauração mostrar e deixar escolher.
/// Não contém senhas: os navegadores e o Wi-Fi guardam senhas cifradas pela conta do Windows e elas não são copiadas.
/// </summary>
public sealed record UserDataManifest(
    int SchemaVersion,
    DateTime CreatedUtc,
    string ComputerName,
    string UserName,
    IReadOnlyList<UserDataItem> Items)
{
    public const int CurrentSchemaVersion = 1;

    public const string FileName = "winforge-dados.json";

    /// <summary>Lista dos arquivos que não puderam ser copiados (em uso, sem permissão, só na nuvem).</summary>
    public const string SkippedFileName = "nao-copiados.txt";

    public long TotalBytes => Items.Sum(static item => item.Bytes);
}

/// <summary>Navegador reconhecido: onde ficam os perfis e como se chama o processo (para pedir que seja fechado).</summary>
public sealed record BrowserDefinition(string Id, string Name, BrowserFamily Family, string ProcessName, string Root, bool RootIsProfile = false);

public static class UserDataCatalog
{
    /// <summary>Pastas do usuário oferecidas, na ordem da tela.</summary>
    public static IReadOnlyList<(string Id, string Label)> Folders { get; } =
    [
        ("folder.desktop", "Área de Trabalho"),
        ("folder.documents", "Documentos"),
        ("folder.pictures", "Imagens"),
        ("folder.downloads", "Downloads"),
        ("folder.music", "Músicas"),
        ("folder.videos", "Vídeos"),
    ];

    /// <summary>
    /// Navegadores e a raiz dos perfis. <c>%LOCALAPPDATA%</c> e <c>%APPDATA%</c> ficam como marcadores
    /// e são trocados pelas pastas do usuário atual.
    /// </summary>
    public static IReadOnlyList<BrowserDefinition> Browsers { get; } =
    [
        new("chrome", "Google Chrome", BrowserFamily.Chromium, "chrome", @"%LOCALAPPDATA%\Google\Chrome\User Data"),
        new("edge", "Microsoft Edge", BrowserFamily.Chromium, "msedge", @"%LOCALAPPDATA%\Microsoft\Edge\User Data"),
        new("brave", "Brave", BrowserFamily.Chromium, "brave", @"%LOCALAPPDATA%\BraveSoftware\Brave-Browser\User Data"),
        new("vivaldi", "Vivaldi", BrowserFamily.Chromium, "vivaldi", @"%LOCALAPPDATA%\Vivaldi\User Data"),
        new("opera", "Opera", BrowserFamily.Chromium, "opera", @"%APPDATA%\Opera Software\Opera Stable", RootIsProfile: true),
        new("operagx", "Opera GX", BrowserFamily.Chromium, "opera", @"%APPDATA%\Opera Software\Opera GX Stable", RootIsProfile: true),
        new("firefox", "Mozilla Firefox", BrowserFamily.Firefox, "firefox", @"%APPDATA%\Mozilla\Firefox"),
    ];

    public static BrowserDefinition? Browser(string? id) => Browsers.FirstOrDefault(browser => browser.Id == id);

    /// <summary>Nome de pasta seguro para o item dentro do backup (o Id sem caracteres proibidos).</summary>
    public static string FolderName(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        var invalid = Path.GetInvalidFileNameChars();
        return new string([.. id.Select(c => invalid.Contains(c) || c is ' ' ? '_' : c)]);
    }

    /// <summary>Pasta do backup: <c>Dados {usuário} {computador} 2026-12-04 1530</c>.</summary>
    public static string SuggestBackupFolderName(string userName, string computerName, DateTime now) =>
        FolderName($"Dados {userName} {computerName} {now:yyyy-MM-dd HHmm}").Replace('_', ' ');

    public static string FormatSize(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => $"{bytes / 1024.0:0} KB",
        < 1024L * 1024 * 1024 => $"{bytes / (1024.0 * 1024):0.#} MB",
        _ => $"{bytes / (1024.0 * 1024 * 1024):0.##} GB",
    };
}
