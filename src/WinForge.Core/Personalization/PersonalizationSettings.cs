namespace WinForge.Core.Personalization;

/// <summary>
/// Preferências de Explorer, barra de tarefas, pesquisa e teclado (docs/01 §4.4.5, 4.4.6, 4.4.10).
/// <c>false</c>/<c>Preserve</c> = não alterar. Aplicadas ao perfil padrão (novos usuários).
/// </summary>
public sealed record PersonalizationSettings
{
    public static PersonalizationSettings None { get; } = new();

    // Explorador e área de trabalho
    public bool ShowFileExtensions { get; init; }

    public bool OpenExplorerToThisPc { get; init; }

    /// <summary>Experimental: builds recentes podem ignorar.</summary>
    public bool ClassicContextMenu { get; init; }

    public bool DisableMouseAcceleration { get; init; }

    public bool RemoveEdgeDesktopShortcut { get; init; }

    /// <summary>Remove a seta dos atalhos na área de trabalho (ícone de sobreposição 29 em branco).</summary>
    public bool RemoveShortcutArrow { get; init; }

    /// <summary>Ocultar a seção Recomendados do Iniciar (Pro ou superior).</summary>
    public bool HideStartRecommended { get; init; }

    /// <summary>Oculta a Galeria no painel de navegação do Explorador.</summary>
    public bool HideExplorerGallery { get; init; }

    /// <summary>Iniciar sem nenhum aplicativo fixado (política ConfigureStartPins). Experimental.</summary>
    public bool EmptyStartPins { get; init; }

    // Barra de tarefas e pesquisa
    public TaskbarSearchMode TaskbarSearch { get; init; }

    public bool AlignTaskbarLeft { get; init; }

    public bool HideTaskViewButton { get; init; }

    public bool DisableWidgets { get; init; }

    public bool ShowEndTaskInTaskbar { get; init; }

    public bool DisableWebSearch { get; init; }

    // Teclado e acessibilidade
    public LockKeyState CapsLock { get; init; }

    public LockKeyState NumLock { get; init; }

    public LockKeyState ScrollLock { get; init; }

    public bool DisableStickyKeys { get; init; }

    // Cores
    public ColorTheme ColorTheme { get; init; }

    /// <summary>Cor de destaque "#RRGGBB". Nulo = não alterar.</summary>
    public string? AccentColor { get; init; }

    /// <summary>Cor de destaque no Iniciar e na barra de tarefas (o Windows só mostra no modo escuro).</summary>
    public bool AccentOnTaskbar { get; init; }

    /// <summary>Cor de destaque nas barras de título e bordas das janelas.</summary>
    public bool AccentOnTitleBars { get; init; }

    /// <summary>Papel de parede de cor sólida "#RRGGBB" (em vez de imagem). Nulo = não alterar.</summary>
    public string? WallpaperColor { get; init; }

    public bool HasColorChanges => ColorTheme != ColorTheme.Preserve || AccentColor is not null || AccentOnTaskbar || AccentOnTitleBars || WallpaperColor is not null;

    // Papel de parede: arquivo do PC do técnico (vai para a ISO) ou URL http(s) baixada na instalação. Nulo = padrão do Windows.
    public string? DesktopWallpaper { get; init; }

    public WallpaperFit WallpaperFit { get; init; }

    /// <summary>Experimental: pode não ser aplicado no Windows Home.</summary>
    public string? LockScreenWallpaper { get; init; }

    // Desempenho e Iniciar
    public VisualEffectsMode VisualEffects { get; init; }

    /// <summary>Efeitos ligados quando <see cref="VisualEffects"/> é Custom; os demais ficam desligados.</summary>
    public VisualEffect CustomVisualEffects { get; init; }

    /// <summary>Falso = pastas padrão do Windows ao lado do botão Ligar/Desligar.</summary>
    public bool CustomStartFolders { get; init; }

    public StartFolder StartFolders { get; init; }

    public bool HasWallpaper => DesktopWallpaper is not null || LockScreenWallpaper is not null;

    public bool IsEmpty => this == None;
}
