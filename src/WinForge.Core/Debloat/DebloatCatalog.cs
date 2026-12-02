using static WinForge.Core.Debloat.DebloatTargetKind;

namespace WinForge.Core.Debloat;

/// <summary>
/// Catálogo versionado das 60 opções, na ordem da lista de referência (4 colunas, por linha).
/// Identificadores públicos conhecidos; status "a validar" até o teste no notebook
/// (resultado por item no log do destino).
/// </summary>
public static class DebloatCatalog
{
    public const int Version = 2;

    private static DebloatTarget Appx(string name) => new(AppxPackage, name);

    private static DebloatTarget Cap(string name) => new(Capability, name);

    private static DebloatTarget Custom(string id) => new(DebloatTargetKind.Custom, id);

    private static DebloatTarget Feature(string name) => new(OptionalFeature, name);

    public static IReadOnlyList<DebloatItem> All { get; } =
    [
        new("debloat.viewer3D", "Visualizador 3D", [Appx("Microsoft.Microsoft3DViewer")]),
        new("debloat.bingSearch", "Pesquisa do Bing", [Appx("Microsoft.BingSearch")]),
        new("debloat.calculator", "Calculadora", [Appx("Microsoft.WindowsCalculator")], HighImpact: true),
        new("debloat.camera", "Câmera", [Appx("Microsoft.WindowsCamera")]),

        new("debloat.clipchamp", "Clipchamp", [Appx("Clipchamp.Clipchamp")]),
        new("debloat.clock", "Relógio", [Appx("Microsoft.WindowsAlarms")]),
        new("debloat.copilot", "Copilot", [Appx("Microsoft.Copilot"), Custom("copilot")]),
        new("debloat.cortana", "Cortana", [Appx("Microsoft.549981C3F5F10")]),

        new("debloat.devHome", "Dev Home", [Appx("Microsoft.Windows.DevHome"), Custom("devHome")]),
        new("debloat.facialRecognition", "Reconhecimento facial (Windows Hello)", [Cap("Hello.Face.18967"), Cap("Hello.Face.Migration.18967"), Cap("Hello.Face.20134")], HighImpact: true),
        new("debloat.family", "Microsoft Family", [Appx("MicrosoftCorporationII.MicrosoftFamily")]),
        new("debloat.feedbackHub", "Hub de Comentários", [Appx("Microsoft.WindowsFeedbackHub")]),

        new("debloat.gameAssist", "Game Assist", [Appx("Microsoft.Edge.GameAssist")], Beta: true),
        new("debloat.getHelp", "Obter Ajuda", [Appx("Microsoft.GetHelp")]),
        new("debloat.handwriting", "Manuscrito (todos os idiomas)", [Cap("Language.Handwriting")], HighImpact: true, Beta: true),
        new("debloat.internetExplorer", "Internet Explorer", [Cap("Browser.InternetExplorer"), Custom("internetExplorer")]),

        new("debloat.mailCalendar", "Email e Calendário", [Appx("microsoft.windowscommunicationsapps")]),
        new("debloat.maps", "Mapas", [Appx("Microsoft.WindowsMaps")]),
        new("debloat.mathInputPanel", "Painel de Entrada de Expressões Matemáticas", [Cap("MathRecognizer")]),
        new("debloat.mediaFeatures", "Recursos de Mídia", [Feature("MediaPlayback")], HighImpact: true),

        new("debloat.microsoftStore", "Microsoft Store", [Appx("Microsoft.WindowsStore"), Appx("Microsoft.StorePurchaseApp")], HighImpact: true),
        new("debloat.mixedReality", "Portal de Realidade Misturada", [Appx("Microsoft.MixedReality.Portal")]),
        new("debloat.moviesTv", "Filmes e TV", [Appx("Microsoft.ZuneVideo")]),
        new("debloat.news", "Notícias", [Appx("Microsoft.BingNews")]),

        new("debloat.notepadModern", "Bloco de Notas (moderno)", [Appx("Microsoft.WindowsNotepad"), Custom("notepadModern")], HighImpact: true),
        new("debloat.notepadClassic", "Bloco de Notas (clássico)", [Cap("Microsoft.Windows.Notepad"), Cap("Microsoft.Windows.Notepad.System")], HighImpact: true),
        new("debloat.office365", "Microsoft 365 (Office)", [Appx("Microsoft.MicrosoftOfficeHub")]),
        new("debloat.oneDrive", "OneDrive", [new(OneDriveSetup, "OneDriveSetup")]),
        new("debloat.oneNote", "OneNote", [Appx("Microsoft.Office.OneNote")]),

        new("debloat.oneSync", "OneSync", [Cap("OneCoreUAP.OneSync")], HighImpact: true),
        new("debloat.openSshClient", "Cliente OpenSSH", [Cap("OpenSSH.Client")], HighImpact: true),
        new("debloat.outlook", "Outlook para Windows", [Appx("Microsoft.OutlookForWindows"), Custom("outlook")]),
        new("debloat.paint", "Paint", [Appx("Microsoft.Paint"), Cap("Microsoft.Windows.MSPaint")], HighImpact: true),

        new("debloat.paint3D", "Paint 3D", [Appx("Microsoft.MSPaint")]),
        new("debloat.people", "Pessoas", [Appx("Microsoft.People")]),
        new("debloat.photos", "Fotos", [Appx("Microsoft.Windows.Photos")]),
        new("debloat.powerAutomate", "Power Automate", [Appx("Microsoft.PowerAutomateDesktop")]),

        new("debloat.powerShell2", "PowerShell 2.0", [Feature("MicrosoftWindowsPowerShellV2Root")], HighImpact: true),
        new("debloat.powerShellIse", "PowerShell ISE", [Cap("Microsoft.Windows.PowerShell.ISE")], HighImpact: true),
        new("debloat.quickAssist", "Assistência Rápida", [Appx("MicrosoftCorporationII.QuickAssist"), Cap("App.Support.QuickAssist")], HighImpact: true),
        new("debloat.recall", "Recall", [Feature("Recall")]),

        new("debloat.remoteDesktopClient", "Conexão de Área de Trabalho Remota", [Feature("Microsoft-RemoteDesktopConnection")], HighImpact: true),
        new("debloat.skype", "Skype", [Appx("Microsoft.SkypeApp")]),
        new("debloat.snippingTool", "Ferramenta de Captura", [Appx("Microsoft.ScreenSketch"), Feature("Microsoft-SnippingTool"), Cap("Microsoft.Windows.SnippingTool")]),
        new("debloat.solitaire", "Microsoft Solitaire Collection", [Appx("Microsoft.MicrosoftSolitaireCollection")]),

        new("debloat.speech", "Fala (todos os idiomas)", [Cap("Language.Speech"), Cap("Language.TextToSpeech")], HighImpact: true, Beta: true),
        new("debloat.stepsRecorder", "Gravador de Passos", [Cap("App.StepsRecorder")]),
        new("debloat.stickyNotes", "Notas Autoadesivas", [Appx("Microsoft.MicrosoftStickyNotes")]),
        new("debloat.teams", "Teams", [Appx("MSTeams"), Appx("MicrosoftTeams"), Custom("teams")]),

        new("debloat.tips", "Dicas", [Appx("Microsoft.Getstarted")]),
        new("debloat.toDo", "Microsoft To Do", [Appx("Microsoft.Todos")]),
        new("debloat.voiceRecorder", "Gravador de Som", [Appx("Microsoft.WindowsSoundRecorder")]),
        new("debloat.wallet", "Carteira", [Appx("Microsoft.Wallet")]),

        new("debloat.weather", "Clima", [Appx("Microsoft.BingWeather")]),
        new("debloat.mediaPlayerClassic", "Windows Media Player (clássico)", [Cap("Media.WindowsMediaPlayer")]),
        new("debloat.mediaPlayerModern", "Media Player (moderno)", [Appx("Microsoft.ZuneMusic")]),
        new("debloat.windowsTerminal", "Terminal do Windows", [Appx("Microsoft.WindowsTerminal")], HighImpact: true),

        new("debloat.wordPad", "WordPad", [Cap("Microsoft.Windows.WordPad")]),
        new("debloat.xboxApps", "Aplicativos do Xbox",
        [
            Appx("Microsoft.GamingApp"), Appx("Microsoft.XboxApp"), Appx("Microsoft.Xbox.TCUI"),
            Appx("Microsoft.XboxGameOverlay"), Appx("Microsoft.XboxGamingOverlay"),
            Appx("Microsoft.XboxIdentityProvider"), Appx("Microsoft.XboxSpeechToTextOverlay"),
        ]),
        new("debloat.yourPhone", "Vincular ao Celular", [Appx("Microsoft.YourPhone")]),
    ];

    private static readonly Dictionary<string, DebloatItem> ById =
        All.ToDictionary(static i => i.Id, StringComparer.Ordinal);

    public static bool TryGet(string id, out DebloatItem item) => ById.TryGetValue(id, out item!);

    /// <summary>Itens escolhidos na ordem do catálogo; IDs desconhecidos são ignorados aqui (o validador acusa).</summary>
    public static IReadOnlyList<DebloatItem> Resolve(IEnumerable<string> ids)
    {
        var set = new HashSet<string>(ids, StringComparer.Ordinal);
        return [.. All.Where(i => set.Contains(i.Id))];
    }
}
