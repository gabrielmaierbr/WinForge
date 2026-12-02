namespace WinForge.Core.Applications;

/// <summary>
/// Instalador baixado direto do fabricante quando o winget não tem a versão útil (ex.: DirectX clássico).
/// O hash é fixo: arquivo diferente é recusado. Pacotes IExpress são extraídos sem executar.
/// </summary>
/// <param name="Url">Endereço oficial (https).</param>
/// <param name="Sha256">SHA-256 esperado do arquivo baixado (hex).</param>
/// <param name="Publisher">Editor exigido na assinatura Authenticode.</param>
/// <param name="FileName">Nome do arquivo baixado.</param>
/// <param name="MainFile">Arquivo executado depois da extração.</param>
/// <param name="Arguments">Argumentos silenciosos do arquivo principal.</param>
/// <param name="Version">Versão exibida.</param>
public sealed record DirectInstaller(
    string Url,
    string Sha256,
    string Publisher,
    string FileName,
    string MainFile,
    IReadOnlyList<string> Arguments,
    string Version)
{
    /// <summary>Identificador gravado no pacote da fila (no lugar do ID do winget).</summary>
    public static string SourceId(string libraryId) => "direct:" + libraryId;
}
