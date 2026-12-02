namespace WinForge.Core.Project;

/// <summary>
/// Imagem de destino. <see cref="Build"/> nulo significa desconhecido/não validado
/// (docs/06): validação limitada até a ISO ser inspecionada (Etapa 2).
/// </summary>
public sealed record WindowsTarget(TargetArchitecture Architecture, int? Build, string? Edition)
{
    public static WindowsTarget Unknown { get; } = new(TargetArchitecture.Amd64, null, null);

    public string ProcessorArchitecture => Architecture switch
    {
        TargetArchitecture.Amd64 => "amd64",
        TargetArchitecture.Arm64 => "arm64",
        _ => throw new InvalidOperationException($"Arquitetura não suportada: {Architecture}"),
    };
}
