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
    [ObservableProperty] private bool _hideExplorerGallery;
    [ObservableProperty] private bool _emptyStartPins;
    [ObservableProperty] private bool _classicContextMenu;
    [ObservableProperty] private bool _disableMouseAcceleration;
    [ObservableProperty] private bool _removeEdgeDesktopShortcut;
    [ObservableProperty] private bool _removeShortcutArrow;
    [ObservableProperty] private bool _hideStartRecommended;

    /// <summary>Edição Home escolhida na ISO: a seção Recomendados não pode ser ocultada.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanHideStartRecommended))]
    private bool _isHomeEdition;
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
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEffectsDefault), nameof(IsEffectsAppearance), nameof(IsEffectsPerformance), nameof(IsEffectsCustom))]
    private ChoiceOption<VisualEffectsMode> _visualEffects;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DefaultStartFolders))]
    private bool _customStartFolders;

    public bool DefaultStartFolders
    {
        get => !CustomStartFolders;
        set => CustomStartFolders = !value;
    }

    public bool IsEffectsDefault
    {
        get => VisualEffects.Value == VisualEffectsMode.Preserve;
        set => SetEffects(value, VisualEffectsMode.Preserve);
    }

    public bool IsEffectsAppearance
    {
        get => VisualEffects.Value == VisualEffectsMode.BestAppearance;
        set => SetEffects(value, VisualEffectsMode.BestAppearance);
    }

    public bool IsEffectsPerformance
    {
        get => VisualEffects.Value == VisualEffectsMode.BestPerformance;
        set => SetEffects(value, VisualEffectsMode.BestPerformance);
    }

    public bool IsEffectsCustom
    {
        get => VisualEffects.Value == VisualEffectsMode.Custom;
        set => SetEffects(value, VisualEffectsMode.Custom);
    }

    private void SetEffects(bool selected, VisualEffectsMode mode)
    {
        if (selected)
        {
            VisualEffects = EffectModes.First(o => o.Value == mode);
        }
    }
    [ObservableProperty] private string _summary = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DesktopPreview), nameof(HasDesktopWallpaper), nameof(DesktopWallpaperName), nameof(HasDesktopBackground))]
    private string? _desktopWallpaper;

    [ObservableProperty] private ChoiceOption<WallpaperFit> _desktopFit;

    [ObservableProperty] private ChoiceOption<Core.Personalization.ColorTheme> _colorTheme;

    [ObservableProperty] private bool _accentCustom;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AccentBrush))]
    private string _accentColor = DefaultAccent;

    [ObservableProperty] private bool _accentOnTaskbar;

    [ObservableProperty] private bool _accentOnTitleBars;

    /// <summary>Cor sólida da área de trabalho; nula = imagem ou padrão do Windows.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasWallpaperColor), nameof(WallpaperColorBrush), nameof(HasDesktopBackground))]
    private string? _wallpaperColor;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LockScreenPreview), nameof(HasLockScreenWallpaper), nameof(LockScreenWallpaperName))]
    private string? _lockScreenWallpaper;

    public PersonalizationViewModel(ProjectSession session, IDialogService dialogs)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
        _dialogs = dialogs;
        _desktopFit = Fits[0];
        _colorTheme = Themes[0];
        _taskbarSearch = SearchModes[0];
        _capsLock = LockStates[0];
        _numLock = LockStates[0];
        _scrollLock = LockStates[0];
        _visualEffects = EffectModes[0];
        Effects = [.. VisualEffectCatalog.Effects.Select(e => new CheckOption<VisualEffect>(e.Effect, e.Label, OnOptionChanged))];
        StartFolders = [.. VisualEffectCatalog.Folders.Select(f => new CheckOption<StartFolder>(f.Folder, f.Label, OnOptionChanged))];
        session.ProjectReplaced += (_, _) => Load();
        session.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ProjectSession.Project))
            {
                IsHomeEdition = WinForge.Core.Images.WindowsEditionKeys.IsHome(_session.Project.Target.Edition);
            }
        };
        Load();
    }

    public bool CanHideStartRecommended => !IsHomeEdition;

    private SupportInfoViewModel? _support;

    /// <summary>Informações OEM (Sobre › Suporte).</summary>
    public SupportInfoViewModel Support => _support ??= new SupportInfoViewModel(_session);

    /// <summary>Textos da janela "Opções de desempenho" do Windows.</summary>
    public static IReadOnlyList<ChoiceOption<VisualEffectsMode>> EffectModes { get; } =
    [
        new(VisualEffectsMode.Preserve, "Deixar o Windows escolher a melhor configuração"),
        new(VisualEffectsMode.BestAppearance, "Ajustar para obter uma melhor aparência"),
        new(VisualEffectsMode.BestPerformance, "Ajustar para obter um melhor desempenho"),
        new(VisualEffectsMode.Custom, "Personalizar"),
    ];

    public IReadOnlyList<CheckOption<VisualEffect>> Effects { get; }

    public IReadOnlyList<CheckOption<StartFolder>> StartFolders { get; }

    /// <summary>Ao escolher "Personalizar", parte do estado atual do Windows (todos os efeitos ligados).</summary>
    partial void OnVisualEffectsChanged(ChoiceOption<VisualEffectsMode> value)
    {
        if (!_loading && value.Value == VisualEffectsMode.Custom && Effects.All(static e => !e.IsChecked))
        {
            foreach (var effect in Effects)
            {
                effect.Set(true);
            }
        }
    }

    private void OnOptionChanged()
    {
        if (!_loading)
        {
            Push();
        }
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

    private const string DefaultAccent = "#0078D4";

    public static IReadOnlyList<ChoiceOption<Core.Personalization.ColorTheme>> Themes { get; } =
    [
        new(Core.Personalization.ColorTheme.Preserve, "Não alterar"),
        new(Core.Personalization.ColorTheme.Light, "Claro"),
        new(Core.Personalization.ColorTheme.Dark, "Escuro"),
    ];

    /// <summary>Paleta de cores do Windows para destaque e papel de parede.</summary>
    public static IReadOnlyList<ColorSwatch> Swatches { get; } = [.. HexColor.WindowsAccents.Select(static h => new ColorSwatch(h, BrushFor(h)!))];

    public Brush? AccentBrush => BrushFor(AccentColor);

    public bool HasWallpaperColor => WallpaperColor is not null;

    public Brush? WallpaperColorBrush => BrushFor(WallpaperColor);

    /// <summary>Imagem ou cor escolhida (mostra "Remover").</summary>
    public bool HasDesktopBackground => HasDesktopWallpaper || HasWallpaperColor;

    [RelayCommand]
    private void PickAccent(string? hex)
    {
        if (hex is not null)
        {
            AccentColor = hex;
        }
    }

    [RelayCommand]
    private void PickWallpaperColor(string? hex)
    {
        if (hex is not null)
        {
            DesktopWallpaper = null;
            WallpaperColor = hex;
        }
    }

    [RelayCommand]
    private void UseSolidColor()
    {
        DesktopWallpaper = null;
        WallpaperColor ??= "#000000";
    }

    private static SolidColorBrush? BrushFor(string? hex)
    {
        if (HexColor.Normalize(hex) is not { } n)
        {
            return null;
        }

        var (r, g, b) = HexColor.Parse(n);
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    // URL da imagem: o texto digitado fica aqui; só vira papel de parede quando começa com http(s)://.
    private bool _syncingUrl;

    [ObservableProperty] private string _desktopUrlText = string.Empty;
    [ObservableProperty] private string? _desktopUrlError;
    [ObservableProperty] private string _lockScreenUrlText = string.Empty;
    [ObservableProperty] private string? _lockScreenUrlError;

    public bool IsDesktopUrl => WallpaperFiles.IsUrl(DesktopWallpaper);

    public bool IsLockScreenUrl => WallpaperFiles.IsUrl(LockScreenWallpaper);

    partial void OnDesktopWallpaperChanged(string? value) => SyncUrl(value, v => DesktopUrlText = v, nameof(IsDesktopUrl));

    partial void OnLockScreenWallpaperChanged(string? value) => SyncUrl(value, v => LockScreenUrlText = v, nameof(IsLockScreenUrl));

    partial void OnDesktopUrlTextChanged(string value)
    {
        if (!_syncingUrl)
        {
            DesktopUrlError = ApplyUrl(value, DesktopWallpaper, url =>
            {
                if (url is not null)
                {
                    WallpaperColor = null;
                }

                DesktopWallpaper = url;
            });
        }
    }

    partial void OnLockScreenUrlTextChanged(string value)
    {
        if (!_syncingUrl)
        {
            LockScreenUrlError = ApplyUrl(value, LockScreenWallpaper, url => LockScreenWallpaper = url);
        }
    }

    /// <summary>Texto vazio tira a URL; URL vira o papel de parede; outro texto só mostra o erro.</summary>
    private string? ApplyUrl(string text, string? current, Action<string?> set)
    {
        var t = text.Trim();
        _syncingUrl = true;
        try
        {
            if (t.Length == 0)
            {
                if (WallpaperFiles.IsUrl(current))
                {
                    set(null);
                }

                return null;
            }

            if (WallpaperFiles.IsUrl(t))
            {
                set(t);
                return WallpaperFiles.ValidateUrl(t);
            }

            if (WallpaperFiles.IsUrl(current))
            {
                set(null);
            }

            return "Use um link que comece com https://";
        }
        finally
        {
            _syncingUrl = false;
        }
    }

    private void SyncUrl(string? value, Action<string> setText, string flag)
    {
        OnPropertyChanged(flag);
        if (_syncingUrl)
        {
            return;
        }

        _syncingUrl = true;
        try
        {
            setText(WallpaperFiles.IsUrl(value) ? value! : string.Empty);
            DesktopUrlError = WallpaperFiles.IsUrl(DesktopWallpaper) ? WallpaperFiles.ValidateUrl(DesktopWallpaper) : null;
            LockScreenUrlError = WallpaperFiles.IsUrl(LockScreenWallpaper) ? WallpaperFiles.ValidateUrl(LockScreenWallpaper) : null;
        }
        finally
        {
            _syncingUrl = false;
        }
    }

    private const string ImageFilter = "Imagens (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp";

    public bool HasDesktopWallpaper => DesktopWallpaper is not null;

    public bool HasLockScreenWallpaper => LockScreenWallpaper is not null;

    public string DesktopWallpaperName => Name(DesktopWallpaper);

    public string LockScreenWallpaperName => Name(LockScreenWallpaper);

    private static string Name(string? wallpaper) => wallpaper is null ? "Padrão do Windows"
        : WallpaperFiles.IsUrl(wallpaper) ? "Baixada da internet durante a instalação"
        : Path.GetFileName(wallpaper);

    public ImageSource? DesktopPreview => Preview(DesktopWallpaper);

    public ImageSource? LockScreenPreview => Preview(LockScreenWallpaper);

    [RelayCommand]
    private void ChooseDesktopWallpaper()
    {
        if (_dialogs.OpenFile(ImageFilter, "Escolher o papel de parede da área de trabalho") is { } path)
        {
            WallpaperColor = null;
            DesktopWallpaper = path;
        }
    }

    [RelayCommand]
    private void ClearDesktopWallpaper()
    {
        DesktopWallpaper = null;
        WallpaperColor = null;
    }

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
        if (!_loading && e.PropertyName is not null and not nameof(Summary) and not nameof(IsHomeEdition) and not nameof(CanHideStartRecommended))
        {
            Push();
        }
    }

    private PersonalizationSettings Build() => new()
    {
        ShowFileExtensions = ShowFileExtensions,
        OpenExplorerToThisPc = OpenExplorerToThisPc,
        HideExplorerGallery = HideExplorerGallery,
        EmptyStartPins = EmptyStartPins,
        ClassicContextMenu = ClassicContextMenu,
        DisableMouseAcceleration = DisableMouseAcceleration,
        RemoveEdgeDesktopShortcut = RemoveEdgeDesktopShortcut,
        RemoveShortcutArrow = RemoveShortcutArrow,
        HideStartRecommended = HideStartRecommended && !IsHomeEdition,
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
        VisualEffects = VisualEffects.Value,
        CustomVisualEffects = VisualEffects.Value == VisualEffectsMode.Custom
            ? Effects.Where(static e => e.IsChecked).Aggregate(VisualEffect.None, static (a, e) => a | e.Value)
            : VisualEffect.None,
        CustomStartFolders = CustomStartFolders,
        StartFolders = CustomStartFolders
            ? StartFolders.Where(static f => f.IsChecked).Aggregate(StartFolder.None, static (a, f) => a | f.Value)
            : StartFolder.None,
        DesktopWallpaper = DesktopWallpaper,
        WallpaperFit = DesktopFit.Value,
        LockScreenWallpaper = LockScreenWallpaper,
        ColorTheme = ColorTheme.Value,
        AccentColor = AccentCustom ? HexColor.Normalize(AccentColor) ?? AccentColor.Trim() : null,
        AccentOnTaskbar = AccentOnTaskbar,
        AccentOnTitleBars = AccentOnTitleBars,
        WallpaperColor = WallpaperColor is null ? null : HexColor.Normalize(WallpaperColor) ?? WallpaperColor.Trim(),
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
        HideExplorerGallery = s.HideExplorerGallery;
        EmptyStartPins = s.EmptyStartPins;
        ClassicContextMenu = s.ClassicContextMenu;
        DisableMouseAcceleration = s.DisableMouseAcceleration;
        RemoveEdgeDesktopShortcut = s.RemoveEdgeDesktopShortcut;
        RemoveShortcutArrow = s.RemoveShortcutArrow;
        HideStartRecommended = s.HideStartRecommended;
        IsHomeEdition = WinForge.Core.Images.WindowsEditionKeys.IsHome(_session.Project.Target.Edition);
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
        VisualEffects = EffectModes.First(o => o.Value == s.VisualEffects);
        foreach (var effect in Effects)
        {
            effect.Set(s.CustomVisualEffects.HasFlag(effect.Value) && effect.Value != VisualEffect.None);
        }

        CustomStartFolders = s.CustomStartFolders;
        foreach (var folder in StartFolders)
        {
            folder.Set(s.StartFolders.HasFlag(folder.Value) && folder.Value != StartFolder.None);
        }

        DesktopWallpaper = s.DesktopWallpaper;
        DesktopFit = Fits.First(o => o.Value == s.WallpaperFit);
        LockScreenWallpaper = s.LockScreenWallpaper;
        ColorTheme = Themes.First(o => o.Value == s.ColorTheme);
        AccentCustom = s.AccentColor is not null;
        AccentColor = s.AccentColor ?? DefaultAccent;
        AccentOnTaskbar = s.AccentOnTaskbar;
        AccentOnTitleBars = s.AccentOnTitleBars;
        WallpaperColor = s.WallpaperColor;
        _loading = false;
        UpdateSummary(s);
    }

    private void UpdateSummary(PersonalizationSettings s) =>
        Summary = s.IsEmpty
            ? "Nada marcado — o Windows mantém o padrão."
            : "As escolhas valem para todos os usuários criados na instalação.";
}
