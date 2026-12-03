namespace WinForge.Core.Personalization;

/// <summary>Efeitos visuais (Sistema &gt; Configurações avançadas &gt; Desempenho). Preserve não altera.</summary>
public enum VisualEffectsMode
{
    /// <summary>Deixar o Windows escolher.</summary>
    Preserve,
    BestAppearance,
    BestPerformance,
    Custom,
}

/// <summary>
/// Cada efeito é uma subchave de <c>HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects</c>
/// com o mesmo nome do membro (como no unattend-generator de C. Schneegans).
/// </summary>
[Flags]
public enum VisualEffect
{
    None = 0,
    ControlAnimations = 1 << 0,
    AnimateMinMax = 1 << 1,
    TaskbarAnimations = 1 << 2,
    DWMAeroPeekEnabled = 1 << 3,
    MenuAnimation = 1 << 4,
    TooltipAnimation = 1 << 5,
    SelectionFade = 1 << 6,
    DWMSaveThumbnailEnabled = 1 << 7,
    CursorShadow = 1 << 8,
    ListviewShadow = 1 << 9,
    ThumbnailsOrIcon = 1 << 10,
    ListviewAlphaSelect = 1 << 11,
    DragFullWindows = 1 << 12,
    ComboBoxAnimation = 1 << 13,
    FontSmoothing = 1 << 14,
    ListBoxSmoothScrolling = 1 << 15,
    DropShadow = 1 << 16,
}

/// <summary>Pastas ao lado do botão Ligar/Desligar no Iniciar (Windows 11).</summary>
[Flags]
public enum StartFolder
{
    None = 0,
    Documents = 1 << 0,
    Downloads = 1 << 1,
    Music = 1 << 2,
    Pictures = 1 << 3,
    Videos = 1 << 4,
    Network = 1 << 5,
    PersonalFolder = 1 << 6,
    FileExplorer = 1 << 7,
    Settings = 1 << 8,
}

/// <summary>Rótulos como aparecem no Windows em português e dados gravados no registro.</summary>
public static class VisualEffectCatalog
{
    /// <summary>Na ordem da janela "Opções de desempenho" do Windows.</summary>
    public static IReadOnlyList<(VisualEffect Effect, string Label)> Effects { get; } =
    [
        (VisualEffect.ControlAnimations, "Animar controles e elementos dentro das janelas"),
        (VisualEffect.AnimateMinMax, "Animar janelas ao minimizar e maximizar"),
        (VisualEffect.TaskbarAnimations, "Animações na barra de tarefas"),
        (VisualEffect.DWMAeroPeekEnabled, "Habilitar Espiar"),
        (VisualEffect.MenuAnimation, "Esmaecer ou deslizar menus para a exibição"),
        (VisualEffect.TooltipAnimation, "Esmaecer ou deslizar Dicas de Ferramenta para a exibição"),
        (VisualEffect.SelectionFade, "Esmaecer itens de menu depois de clicar"),
        (VisualEffect.DWMSaveThumbnailEnabled, "Salvar visualizações de miniaturas da barra de tarefas"),
        (VisualEffect.CursorShadow, "Mostrar sombras sob o ponteiro do mouse"),
        (VisualEffect.ListviewShadow, "Usar sombras subjacentes para rótulos de ícones na área de trabalho"),
        (VisualEffect.ThumbnailsOrIcon, "Mostrar miniaturas em vez de ícones"),
        (VisualEffect.ListviewAlphaSelect, "Mostrar retângulo de seleção translúcido"),
        (VisualEffect.DragFullWindows, "Mostrar conteúdo da janela ao arrastar"),
        (VisualEffect.ComboBoxAnimation, "Deslizar caixas de combinação abertas"),
        (VisualEffect.FontSmoothing, "Suavizar bordas das fontes de tela"),
        (VisualEffect.ListBoxSmoothScrolling, "Rolagem suave de caixas de listagem"),
        (VisualEffect.DropShadow, "Mostrar sombras sob janelas"),
    ];

    public static VisualEffect All { get; } = Effects.Aggregate(VisualEffect.None, static (a, e) => a | e.Effect);

    /// <summary>Na ordem em que aparecem no Iniciar. Bytes do GUID de cada pasta em <c>VisiblePlaces</c>.</summary>
    public static IReadOnlyList<(StartFolder Folder, string Label, string Base64)> Folders { get; } =
    [
        (StartFolder.Documents, "Documentos", "ztU0LVr6Q0WC8iLm6vd3PA=="),
        (StartFolder.Downloads, "Downloads", "L7Nn496JVUO/zmHzexipNw=="),
        (StartFolder.Music, "Música", "IAYLsFF/MkyqHjTMVH9zFQ=="),
        (StartFolder.Pictures, "Imagens", "oAc/OArogEywWobbhF28TQ=="),
        (StartFolder.Videos, "Vídeos", "xaWzQoZ99EKApJP6ynqItQ=="),
        (StartFolder.Network, "Rede", "RIF1/g0IrkKL2jTtl7ZjlA=="),
        (StartFolder.PersonalFolder, "Pasta pessoal", "SrC9dEr5aE+L1kOYBx2ovA=="),
        (StartFolder.FileExplorer, "Explorador de Arquivos", "vCSKFAzWiUKggG7Zu6JIgg=="),
        (StartFolder.Settings, "Configurações", "hghzUqpRQ0Kfeyd2WEZZ1A=="),
    ];

    /// <summary>Valor binário de <c>VisiblePlaces</c> (concatenação dos GUIDs escolhidos), em Base64.</summary>
    public static string VisiblePlaces(StartFolder folders) =>
        Convert.ToBase64String([.. Folders.Where(f => folders.HasFlag(f.Folder)).SelectMany(static f => Convert.FromBase64String(f.Base64))]);
}
