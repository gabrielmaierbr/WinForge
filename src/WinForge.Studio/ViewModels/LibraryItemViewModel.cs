using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using WinForge.Core.Applications;
using Wpf.Ui.Controls;

namespace WinForge.Studio.ViewModels;

/// <summary>Cartão da biblioteca. Nunca vem marcado; itens sem suporte ficam desativados com o motivo.</summary>
public sealed partial class LibraryItemViewModel(LibraryApp app) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    private string _status = string.Empty;

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSelect))]
    private bool _isDownloaded;

    /// <summary>Ícone do site do programa (cache local).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IconImage), nameof(HasIconImage))]
    private ImageSource? _webIcon;

    /// <summary>Ícone extraído do instalador baixado.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IconImage), nameof(HasIconImage))]
    private ImageSource? _installerIcon;

    /// <summary>Site primeiro, depois instalador; nulo mantém o símbolo da categoria.</summary>
    public ImageSource? IconImage => WebIcon ?? InstallerIcon;

    public bool HasIconImage => IconImage is not null;

    public LibraryApp App { get; } = app;

    public string Name => App.Name;

    public IReadOnlyList<string> WingetIds => App.WingetIds;

    public const string FeatureIncludedText = "Incluído: instalado da própria ISO";

    public bool IsWindowsFeature => App.WindowsFeature is not null;

    public string Subtitle => App.Requires is { } requires ? "Requer " + (AppLibraryCatalog.All.FirstOrDefault(a => a.Id == requires)?.Name ?? requires)
        : IsWindowsFeature ? "Recurso do Windows · sem download"
        : App.Direct is not null ? "Download direto · " + App.Direct.Publisher
        : App.WingetIds.Count == 1 ? App.WingetIds[0] : $"{App.WingetIds.Count} pacotes";

    public bool Featured => App.Featured;

    public bool IsSupported => App.IsSupported;

    public string? Unsupported => App.Unsupported;

    public bool CanSelect => IsSupported && !IsDownloaded;

    public bool HasStatus => Status.Length > 0;

    public bool RequiresNetwork => App.RequiresNetwork;

    public bool RunAsUser => App.RunAsUser;

    public SymbolRegular Icon => CategoryIcon(App.Category);

    public string ToolTipText => (IsWindowsFeature ? "Instalado da pasta sources\\sxs da própria ISO durante a instalação, sem internet. Não precisa baixar." + Environment.NewLine
            + "Na ISO gerada, os arquivos vão para o disco junto com o resto: pode tirar o pendrive (ou usar Ventoy). No XML avulso, a mídia precisa continuar conectada."
        : App.Direct is null ? string.Join(Environment.NewLine, App.WingetIds) : App.Direct.Url)
        + (App.RequiresNetwork ? Environment.NewLine + "Precisa de internet durante a instalação." : string.Empty)
        + (App.Requires is null ? string.Empty : Environment.NewLine + "Instalado por último, depois do programa que ele modifica.")
        + (App.Excludes is { } ex ? Environment.NewLine + $"Não pode ir junto com {AppLibraryCatalog.All.FirstOrDefault(a => a.Id == ex)?.Name ?? ex}." : string.Empty)
        + (App.Prepare == PatchPrepare.Discord ? Environment.NewLine + "Antes do patch, o Setup Center espera o Discord atualizar e o fecha pelo PID." : string.Empty)
        + (App.Prepare == PatchPrepare.Spicetify ? Environment.NewLine + "Antes do patch, o Setup Center abre o Spotify uma vez e o fecha pelo PID. O comando spicetify fica no PATH do usuário (ex.: spicetify update)." : string.Empty)
        + (App.RunAsUser ? Environment.NewLine + "O instalador recusa administrador: o Setup Center o executa como o usuário conectado." : string.Empty)
        + (App.Unsupported is null ? string.Empty : Environment.NewLine + App.Unsupported);

    public bool Owns(string? wingetId) =>
        wingetId is not null && (App.WingetIds.Contains(wingetId, StringComparer.OrdinalIgnoreCase)
            || string.Equals(wingetId, DirectInstaller.SourceId(App.Id), StringComparison.OrdinalIgnoreCase));

    public static SymbolRegular CategoryIcon(string category) => category switch
    {
        "Runtimes" => SymbolRegular.Box24,
        "Navegadores" => SymbolRegular.Globe24,
        "Office" => SymbolRegular.DocumentText24,
        "Games" => SymbolRegular.XboxController24,
        "Players" => SymbolRegular.Play24,
        "Utilitários" => SymbolRegular.Toolbox24,
        "IA" => SymbolRegular.Sparkle24,
        "IDE" => SymbolRegular.Code24,
        "Patches" => SymbolRegular.Wrench24,
        _ => SymbolRegular.Apps24,
    };
}
