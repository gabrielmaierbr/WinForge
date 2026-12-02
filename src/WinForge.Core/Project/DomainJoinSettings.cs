namespace WinForge.Core.Project;

public enum DomainJoinMode
{
    /// <summary>Não entrar no domínio na instalação (pode ser feito depois no Setup Center).</summary>
    Later,

    /// <summary>Ingressar durante a instalação (UnattendedJoin no specialize).</summary>
    Now,
}

/// <summary>Ingresso no domínio pela instalação. A senha nunca fica no projeto: só em memória até gerar a ISO.</summary>
public sealed record DomainJoinSettings(DomainJoinMode Mode, string? Domain, string? Account)
{
    public static DomainJoinSettings Later { get; } = new(DomainJoinMode.Later, null, null);

    public bool JoinsDuringSetup => Mode == DomainJoinMode.Now;
}
