namespace WinForge.Deployment.Build;

/// <summary>Progresso: etapa, mensagem e porcentagem quando houver métrica real (cópia em bytes).</summary>
public sealed record IsoBuildProgress(IsoBuildStage Stage, string Message, double? Percent);
