namespace WinForge.Core.Deployment;

/// <summary>Onde o valor fica no Windows instalado.</summary>
public enum ExpectedHive
{
    /// <summary>Perfil do usuário (gravado no perfil padrão, conferido no usuário conectado).</summary>
    CurrentUser,

    Machine,

    /// <summary>HKEY_USERS\.DEFAULT (tela de logon).</summary>
    LogonScreen,
}

/// <summary>Valor de registro que a ISO deveria ter gravado. <see cref="Kind"/>: dWord, text ou expandText.</summary>
public sealed record ExpectedValue(string SettingId, ExpectedHive Hive, string Key, string Name, string Kind, string Value);

/// <summary>
/// <c>expected-settings.json</c> na pasta da implantação: o que o Studio mandou gravar, para o Setup Center
/// conferir depois da instalação (somente leitura). Sem senhas nem chaves.
/// </summary>
public sealed record ExpectedSettingsManifest(int SchemaVersion, IReadOnlyList<ExpectedValue> Values)
{
    public const int CurrentSchemaVersion = 1;

    public const string FileName = "expected-settings.json";
}

/// <summary>Nome em português de cada ajuste (ids dos planejadores de personalização e segurança).</summary>
public static class SettingLabels
{
    private static readonly Dictionary<string, string> Labels = new(StringComparer.Ordinal)
    {
        ["accessibility.stickyKeys"] = "Teclas de Aderência desativadas",
        ["ai.edge"] = "IA do Edge desativada",
        ["ai.extras"] = "Página Componentes de IA oculta",
        ["ai.office"] = "IA do Office desativada",
        ["ai.windows"] = "IA do Windows desativada",
        ["colors.accentOnTaskbar"] = "Cor de destaque no Iniciar e na barra de tarefas",
        ["colors.accentOnTitleBars"] = "Cor de destaque nas barras de título",
        ["colors.appsTheme"] = "Modo de cor dos aplicativos",
        ["colors.systemTheme"] = "Modo de cor do Windows",
        ["content.suggestions"] = "Sugestões de aplicativos e conteúdo desativadas",
        ["desktop.edgeShortcut"] = "Sem atalho do Edge na área de trabalho",
        ["desktop.shortcutArrow"] = "Seta dos atalhos removida",
        ["edge.background"] = "Edge sem execução em segundo plano",
        ["edge.defaultPrompt"] = "Edge sem pedir para ser o navegador padrão",
        ["edge.firstRun"] = "Experiência inicial do Edge oculta",
        ["edge.recommendations"] = "Edge sem recomendações, compras e recompensas",
        ["edge.sidebar"] = "Barra lateral do Edge desativada",
        ["edge.startupBoost"] = "Startup Boost do Edge desativado",
        ["edge.telemetry"] = "Edge sem dados de diagnóstico",
        ["gaming.controllerHome"] = "Botão Home do controle sem aplicativos Xbox",
        ["explorer.classicMenu"] = "Menu de contexto clássico",
        ["explorer.extensions"] = "Extensões de arquivos visíveis",
        ["explorer.gallery"] = "Galeria oculta no Explorador",
        ["explorer.thisPc"] = "Explorador abre em Este Computador",
        ["gaming.cpuPriority"] = "Prioridade de CPU para jogos",
        ["gaming.responsiveness"] = "Responsividade do sistema para jogos",
        ["gaming.scheduling"] = "Agendamento alto para jogos",
        ["keyboard.lockKeys"] = "Caps Lock, Num Lock e Scroll Lock",
        ["mouse.acceleration"] = "Aceleração do mouse desativada",
        ["privacy.advertisingId"] = "ID de publicidade desativado",
        ["privacy.appLaunchTracking"] = "Sem rastreio de programas abertos",
        ["privacy.diagnosticData"] = "Sem dados de diagnóstico opcionais",
        ["privacy.feedback"] = "Sem pedidos de comentários",
        ["privacy.findMyDevice"] = "Localizar meu dispositivo desativado",
        ["privacy.gameDvr"] = "Game DVR desativado",
        ["privacy.inking"] = "Sem dados de escrita e digitação",
        ["privacy.languageList"] = "Sites sem acesso à lista de idiomas",
        ["privacy.location"] = "Localização bloqueada",
        ["privacy.oneDriveBackup"] = "Backup automático do OneDrive impedido",
        ["privacy.onlineSpeech"] = "Reconhecimento de fala online desativado",
        ["privacy.searchHighlights"] = "Destaques da pesquisa desativados",
        ["privacy.searchHistory"] = "Histórico e pesquisa na nuvem desativados",
        ["privacy.skipQuestions"] = "Perguntas de privacidade respondidas na instalação",
        ["privacy.tailored"] = "Experiências personalizadas desativadas",
        ["privacy.telemetryServices"] = "Serviços e tarefas de telemetria desativados",
        ["search.bing"] = "Pesquisa sem resultados da web",
        ["security.deviceEncryption"] = "Criptografia automática impedida",
        ["security.memoryIntegrity"] = "Integridade de Memória",
        ["security.smartAppControl"] = "Controle Inteligente de Aplicativos desativado",
        ["security.smartScreenEdge"] = "SmartScreen do Edge desativado",
        ["security.smartScreenWindows"] = "SmartScreen do Windows desativado",
        ["security.uac"] = "Nível do Controle de Conta de Usuário",
        ["start.emptyPins"] = "Iniciar sem aplicativos fixados",
        ["start.hideRecommended"] = "Seção Recomendados oculta",
        ["system.bypassRequirements"] = "Instalação sem conferir TPM, Inicialização Segura e memória",
        ["system.crashDetails"] = "Tela azul com detalhes",
        ["system.fastStartup"] = "Inicialização rápida desativada",
        ["system.hardwareApps"] = "Sem download de apps do hardware",
        ["system.longPaths"] = "Caminhos longos ativados",
        ["system.rdp"] = "Área de Trabalho Remota ativada",
        ["system.remoteSigned"] = "PowerShell RemoteSigned",
        ["system.storageSense"] = "Sensor de Armazenamento desativado",
        ["system.wpbt"] = "WPBT desativada",
        ["taskbar.endTask"] = "Finalizar tarefa na barra de tarefas",
        ["taskbar.left"] = "Iniciar alinhado à esquerda",
        ["taskbar.search"] = "Pesquisa na barra de tarefas",
        ["taskbar.taskView"] = "Botão Visão de Tarefas oculto",
        ["taskbar.widgets"] = "Widgets desativados",
        ["update.delivery"] = "Otimização de Entrega",
        ["update.latest"] = "Atualizações assim que disponíveis",
        ["update.noAutoRestart"] = "Sem reinício automático após atualizações",
        ["update.policy"] = "Política do Windows Update",
        ["updates.blockDrivers"] = "Windows Update sem baixar drivers",
    };

    public static string For(string settingId) => Labels.TryGetValue(settingId, out var label) ? label : settingId;

    public static IReadOnlyCollection<string> KnownIds => Labels.Keys;
}
