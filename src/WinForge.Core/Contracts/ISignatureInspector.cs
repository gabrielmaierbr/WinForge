namespace WinForge.Core.Contracts;

/// <summary>Verifica assinatura Authenticode sem executar o arquivo.</summary>
public interface ISignatureInspector
{
    /// <summary>Nome do editor quando a assinatura é válida; nulo se ausente ou inválida.</summary>
    Task<string?> GetValidSignerAsync(string path, CancellationToken cancellationToken);
}
