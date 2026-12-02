using System.ComponentModel;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Core.Personalization;
using WinForge.Studio.Models;
using WinForge.Studio.Services;

namespace WinForge.Studio.ViewModels;

/// <summary>Personalização: tudo desmarcado/"Não alterar" por padrão (Preserve).</summary>
public sealed partial class PersonalizationViewModel : ObservableObject
{
    private readonly ProjectSession _session;
    private readonly IDialogService _dialogs;
    private bool _loading;

    [ObservableProperty] private bool _showFileExtensions;
    [ObservableProperty] private bool _openExplorerToThisPc;
    [ObservableProperty] private bool _classicContextMenu;
    [ObservableProperty] private bool _disableMouseAcceleration;
    [ObservableProperty] private bool _removeEdgeDesktopShortcut;
    [ObservableProperty] private ChoiceOption<TaskbarSearchMode> _taskbarSearch;
    [ObservableProperty] private bool _alignTaskbarLeft;
    [ObservableProperty] private bool _hideTaskViewButton;
    [ObservableProperty] private bool _disableWidgets;
    [ObservableProperty] private bool _showEndTaskInTaskbar;
    [ObservableProperty] private bool _disableWebSearch;
    [ObservableProperty] private ChoiceOption<LockKeyState> _capsLock;
    [ObservableProperty] private ChoiceOption<LockKeyState> _numLock;
    [ObservableProperty] private ChoiceOption<LockKeyState> _scrollLock;
    [ObservableProperty] private bool _disableStickyKeys;
    [ObservableProperty] private string _summary = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DesktopPreview), nameof(HasDesktopWallpaper), nameof(DesktopWallpaperName))]
    private string? _desktopWallpaper;

    [ObservableProperty] private ChoiceOption<WallpaperFit> _desktopFit;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LockScreenPreview), nameof(HasLockScreenWallpaper), nameof(LockScreenWallpaperName))]
    private string? _lockScreenWallpaper;

    public PersonalizationViewModel(ProjectSession session, IDialogService dialogs)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
        _dialogs = dialogs;
        _desktopFit = Fits[0];
        _taskbarSearch = SearchModes[0];
        _capsLock = LockStates[0];
        _numLock = LockStates[0];
        _scrollLock = LockStates[0];
        session.ProjectReplaced += (_, _) => Load();
        Load();
    }

    public static IReadOnlyList<ChoiceOption<TaskbarSearchMode>> SearchModes { get; } =
    [
        new(TaskbarSearchMode.Preserve, "Não alterar"),
        new(TaskbarSearchMode.Full, "Caixa de pesquisa completa"),
        new(TaskbarSearchMode.Compact, "Compacta (ícone e texto)"),
        new(TaskbarSearchMode.IconOnly, "Somente ícone"),
        new(TaskbarSearchMode.Hidden, "Oculta"),
    ];

    public static IReadOnlyList<ChoiceOption<WallpaperFit>> Fits { get; } =
    [
        new(WallpaperFit.Fill, "Preencher"),
        new(WallpaperFit.Fit, "Ajustar"),
        new(WallpaperFit.Stretch, "Esticar"),
        new(WallpaperFit.Center, "Centralizar"),
        new(WallpaperFit.Span, "Estender (vários monitores)"),
    ];

    private const string ImageFilter = "Imagens (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp";

    public bool HasDesktopWallpaper => DesktopWallpaper is not null;

    public bool HasLockScreenWallpaper => LockScreenWallpaper is not null;

    public string DesktopWallpaperName => DesktopWallpaper is null ? "Padrão do Windows" : Path.GetFileName(DesktopWallpaper);

    public string LockScreenWallpaperName => LockScreenWallpaper is null ? "Padrão do Windows" : Path.GetFileName(LockScreenWallpaper);

    public ImageSource? DesktopPreview => Preview(DesktopWallpaper);

    public ImageSource? LockScreenPreview => Preview(LockScreenWallpaper);

    [RelayCommand]
    private void ChooseDesktopWallpaper()
    {
        if (_dialogs.OpenFile(ImageFilter, "Escolher o papel de parede da área de trabalho") is { } path)
        {
            DesktopWallpaper = path;
        }
    }

    [RelayCommand]
    private void ClearDesktopWallpaper() => DesktopWallpaper = null;

    [RelayCommand]
    private void ChooseLockScreenWallpaper()
    {
        if (_dialogs.OpenFile(ImageFilter, "Escolher a imagem da tela de bloqueio") is { } path)
        {
            LockScreenWallpaper = path;
        }
    }

    [RelayCommand]
    private void ClearLockScreenWallpaper() => LockScreenWallpaper = null;

    /// <summary>Miniatura sem prender o arquivo; nula se a imagem não puder ser lida.</summary>
    private static BitmapImage? Preview(string? path)
    {
        if (path is null || !File.Exists(path))
        {
            return null;
        }

        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 480;
            image.UriSource = new Uri(path);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or UriFormatException or InvalidOperationException)
        {
            return null;
        }
    }

    public static IReadOnlyList<ChoiceOption<LockKeyState>> LockStates { get; } =
    [
        new(LockKeyState.Preserve, "Não alterar"),
        new(LockKeyState.On, "Ligado"),
        new(LockKeyState.Off, "Desligado"),
    ];

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (!_loading && e.PropertyName is not null and not nameof(Summary))
        {
            Push();
        }
    }

    private PersonalizationSettings Build() => new()
    {
        ShowFileExtensions = ShowFileExtensions,
        OpenExplorerToThisPc = OpenExplorerToThisPc,
        ClassicContextMenu = ClassicContextMenu,
        DisableMouseAcceleration = DisableMouseAcceleration,
        RemoveEdgeDesktopShortcut = RemoveEdgeDesktopShortcut,
        TaskbarSearch = TaskbarSearch.Value,
        AlignTaskbarLeft = AlignTaskbarLeft,
        HideTaskViewButton = HideTaskViewButton,
        DisableWidgets = DisableWidgets,
        ShowEndTaskInTaskbar = ShowEndTaskInTaskbar,
        DisableWebSearch = DisableWebSearch,
        CapsLock = CapsLock.Value,
        NumLock = NumLock.Value,
        ScrollLock = ScrollLock.Value,
        DisableStickyKeys = DisableStickyKeys,
        DesktopWallpaper = DesktopWallpaper,
        WallpaperFit = DesktopFit.Value,
        LockScreenWallpaper = LockScreenWallpaper,
    };

    private void Push()
    {
        var settings = Build();
        _session.Update(p => p with { Personalization = settings });
        UpdateSummary(settings);
    }

    private void Load()
    {
        _loading = true;
        var s = _session.Project.Personalization;
        ShowFileExtensions = s.ShowFileExtensions;
        OpenExplorerToThisPc = s.OpenExplorerToThisPc;
        ClassicContextMenu = s.ClassicContextMenu;
        DisableMouseAcceleration = s.DisableMouseAcceleration;
        RemoveEdgeDesktopShortcut = s.RemoveEdgeDesktopShortcut;
        TaskbarSearch = SearchModes.First(o => o.Value == s.TaskbarSearch);
        AlignTaskbarLeft = s.AlignTaskbarLeft;
        HideTaskViewButton = s.HideTaskViewButton;
        DisableWidgets = s.DisableWidgets;
        ShowEndTaskInTaskbar = s.ShowEndTaskInTaskbar;
        DisableWebSearch = s.DisableWebSearch;
        CapsLock = LockStates.First(o => o.Value == s.CapsLock);
        NumLock = LockStates.First(o => o.Value == s.NumLock);
        ScrollLock = LockStates.First(o => o.Value == s.ScrollLock);
        DisableStickyKeys = s.DisableStickyKeys;
        DesktopWallpaper = s.DesktopWallpaper;
        DesktopFit = Fits.First(o => o.Value == s.WallpaperFit);
        LockScreenWallpaper = s.LockScreenWallpaper;
        _loading = false;
        UpdateSummary(s);
    }

    private void UpdateSummary(PersonalizationSettings s) =>
        Summary = s.IsEmpty
            ? "Nada marcado — o Windows mantém o padrão."
            : "As escolhas valem para todos os usuários criados na instalação.";
}
