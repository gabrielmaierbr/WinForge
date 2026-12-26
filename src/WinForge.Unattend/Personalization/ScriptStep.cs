namespace WinForge.Unattend.Personalization;

/// <summary>Passos fixos (código do WinForge, nunca texto do usuário) executados após os valores de registro.</summary>
public enum ScriptStep
{
    RemoveEdgeDesktopShortcut,
    EnableRemoteDesktopFirewallRules,

    /// <summary>Cria <c>%SystemRoot%\blank.ico</c>, usado no lugar da seta dos atalhos.</summary>
    CreateBlankIcon,

    /// <summary>DiagTrack e dmwappushservice desativados; tarefas agendadas de telemetria desativadas.</summary>
    DisableTelemetryServices,

    /// <summary><c>net accounts /maxpwage:UNLIMITED</c>.</summary>
    PasswordsNeverExpire,

    SysMainEnable,
    SysMainDisable,

    /// <summary>Ligado se houver HD; desligado se todos os discos forem SSD; tipo desconhecido não altera.</summary>
    SysMainByDiskType,

    /// <summary>Tarefas agendadas em <c>\Microsoft\Windows\WindowsAI\</c> (Recall) desativadas.</summary>
    DisableAiTasks,
}
