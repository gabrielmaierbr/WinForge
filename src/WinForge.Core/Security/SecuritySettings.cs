namespace WinForge.Core.Security;

/// <summary>
/// Sistema, segurança, sugestões e Edge (docs/01 §4.4.7–4.4.8). Tudo desmarcado por padrão.
/// Defender, UAC e firewall global nunca são alterados; o Windows Update pode ser configurado, nunca desativado (ADR-0029).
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
