namespace WinForge.Core.Security;

/// <summary>
/// Sistema, segurança, sugestões e Edge (docs/01 §4.4.7–4.4.8). Tudo desmarcado por padrão.
/// Defender e firewall global nunca são alterados; o UAC só muda de nível (nunca desligado); o Windows Update pode ser configurado, nunca desativado (ADR-0029).
/// </summary>
public sealed record SecuritySettings
{
    public static SecuritySettings None { get; } = new();

    public bool DisableSmartAppControl { get; init; }

    public bool DisableSmartScreenWindows { get; init; }

    public bool DisableSmartScreenEdge { get; init; }

    public bool PreventDeviceEncryption { get; init; }

    public MemoryIntegrityMode MemoryIntegrity { get; init; }

    public bool DisableFastStartup { get; init; }

    public bool EnableLongPaths { get; init; }

    public bool EnableRemoteDesktop { get; init; }

    public bool SetRemoteSignedPolicy { get; init; }

    public bool DisableWpbt { get; init; }

    public bool BlockHardwareApps { get; init; }

    public SuggestionsMode Suggestions { get; init; }

    public bool HideEdgeFirstRun { get; init; }

    public bool DisableEdgeStartupBoost { get; init; }

    public bool DisableEdgeBackgroundMode { get; init; }

    // Jogos (mesmos valores do Winhance): HKLM Multimedia\SystemProfile
    public bool GamingSystemResponsiveness { get; init; }

    public bool GamingCpuPriority { get; init; }

    public bool GamingHighScheduling { get; init; }

    // Inteligência artificial: cada opção reúne todas as políticas do grupo
    public bool DisableWindowsAi { get; init; }

    public bool DisableEdgeAi { get; init; }

    public bool DisableOfficeAi { get; init; }

    // Privacidade (Diagnóstico e comentários)
    public bool DisableDiagnosticData { get; init; }

    public bool DisableInkingTypingImprovement { get; init; }

    public bool DisableTailoredExperiences { get; init; }

    public bool DisableFeedbackRequests { get; init; }

    public bool BlockOneDriveBackup { get; init; }

    // Windows Update
    public UpdatePolicy UpdatePolicy { get; init; }

    public bool UpdatesAsSoonAsAvailable { get; init; }

    public bool PreventUpdateAutoRestart { get; init; }

    public DeliveryOptimizationMode DeliveryOptimization { get; init; }

    /// <summary>Plano de energia definido na instalação (comando powercfg no specialize).</summary>
    public PowerPlan PowerPlan { get; init; }

    // Instalação e sistema
    /// <summary>Instalar sem conferir TPM 2.0, Inicialização Segura e memória (LabConfig no windowsPE). Experimental.</summary>
    public bool BypassHardwareRequirements { get; init; }

    /// <summary>Senhas das contas locais nunca expiram (<c>net accounts /maxpwage:UNLIMITED</c>).</summary>
    public bool PasswordsNeverExpire { get; init; }

    /// <summary>Tela azul mostra os parâmetros técnicos do erro.</summary>
    public bool ShowCrashDetails { get; init; }

    public bool DisableStorageSense { get; init; }

    public SysMainMode SysMain { get; init; }

    // Privacidade extra
    /// <summary>Serviços DiagTrack e dmwappushservice, tarefas agendadas de telemetria e telemetria do PowerShell.</summary>
    public bool DisableTelemetryServices { get; init; }

    public bool DisableAdvertisingId { get; init; }

    public bool DisableAppLaunchTracking { get; init; }

    public bool DisableLanguageListAccess { get; init; }

    public bool DisableOnlineSpeech { get; init; }

    public bool DisableSearchHistory { get; init; }

    public bool DisableSearchHighlights { get; init; }

    public bool DenyLocation { get; init; }

    public bool DisableGameDvr { get; init; }

    // Edge (políticas)
    public bool DisableEdgeRecommendations { get; init; }

    public bool DisableEdgeTelemetry { get; init; }

    public bool DisableEdgeSidebar { get; init; }

    public bool DisableEdgeDefaultBrowserPrompt { get; init; }

    /// <summary>Tarefas agendadas da IA (Recall) desativadas e página "Componentes de IA" oculta nas Configurações.</summary>
    public bool RemoveAiExtras { get; init; }

    /// <summary>Nível do UAC (controle deslizante); o UAC continua ligado em qualquer nível.</summary>
    public UacLevel Uac { get; init; }

    /// <summary>
    /// Responde as perguntas de privacidade da instalação (OOBE, ProtectYourPC = 3) e não as repete no primeiro
    /// logon (DisablePrivacyExperience). Os itens de privacidade marcados também são gravados no registro.
    /// </summary>
    public bool SkipPrivacyQuestions { get; init; }

    /// <summary>"Localizar meu dispositivo" desligado.</summary>
    public bool DisableFindMyDevice { get; init; }

    /// <summary>
    /// Durante a instalação, o Windows Update aponta para um endereço local e a busca falha logo (sem baixar nada).
    /// O primeiro logon desfaz isso antes da área de trabalho. Experimental.
    /// </summary>
    public bool SkipSetupUpdates { get; init; }

    /// <summary>
    /// O Windows Update não baixa drivers (política ExcludeWUDriversInQualityUpdate e "Configurações de instalação
    /// de dispositivo" em Não). Vale desde a instalação, para os drivers do backup não serem trocados.
    /// </summary>
    public bool BlockDriverUpdates { get; init; }

    /// <summary>Com <see cref="BlockDriverUpdates"/>: o Setup Center libera de novo quando a fila e os drivers terminarem.</summary>
    public bool RestoreDriverUpdatesAfterSetup { get; init; }

    /// <summary>Botão Xbox/Home do controle não abre a Game Bar nem apps Xbox (fica para a Steam).</summary>
    public bool ControllerHomeIgnoresXbox { get; init; }

    public bool IsEmpty => this == None;

    /// <summary>Opções escolhidas que reduzem a proteção (exigem aviso e confirmação na revisão).</summary>
    public IReadOnlyList<string> WeakeningChoices()
    {
        var list = new List<string>();
        if (DisableSmartAppControl)
        {
            list.Add("Controle Inteligente de Aplicativos desativado");
        }

        if (DisableSmartScreenWindows)
        {
            list.Add("SmartScreen do Windows desativado");
        }

        if (DisableSmartScreenEdge)
        {
            list.Add("SmartScreen do Edge desativado");
        }

        if (PreventDeviceEncryption)
        {
            list.Add("Criptografia automática do dispositivo impedida");
        }

        if (Uac == UacLevel.NeverNotify)
        {
            list.Add("UAC sem avisos (programas são elevados sem perguntar)");
        }

        if (MemoryIntegrity == MemoryIntegrityMode.Disable)
        {
            list.Add("Integridade de Memória desativada");
        }

        if (EnableRemoteDesktop)
        {
            list.Add("Área de Trabalho Remota ativada");
        }

        if (SetRemoteSignedPolicy)
        {
            list.Add("PowerShell com política RemoteSigned");
        }

        return list;
    }
}
