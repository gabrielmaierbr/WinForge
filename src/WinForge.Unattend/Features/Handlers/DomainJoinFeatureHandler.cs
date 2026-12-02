using WinForge.Core.Validation;
using WinForge.Unattend.Xml;
using static WinForge.Unattend.Xml.UnattendNames;

namespace WinForge.Unattend.Features.Handlers;

/// <summary>
/// Ingresso no domínio durante a instalação: <c>Microsoft-Windows-UnattendedJoin</c> no specialize
/// (Identification/Credentials + JoinDomain). O Windows exige a senha em texto puro neste componente,
/// então ela vai na ISO: aviso obrigatório. "Configurar depois" não toca em ingresso já existente no XML importado.
/// </summary>
public sealed class DomainJoinFeatureHandler : IFeatureHandler
{
    public const string UnattendedJoin = "Microsoft-Windows-UnattendedJoin";

    public string Id => "domainJoin";

    public void Apply(FeatureCompilationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var join = context.Project.DomainJoin;
        if (!join.JoinsDuringSetup)
        {
            return;
        }

        var password = context.Secrets.DomainJoinPassword;
        if (password is null)
        {
            context.Report(new ValidationIssue("domain.password.missing", "domain",
                "Informe a senha da conta do domínio em Windows e idioma.", ValidationSeverity.Error));
            return;
        }

        var domain = join.Domain!.Trim();
        var (credentialDomain, user) = SplitAccount(join.Account!, domain);
        var component = ComponentLocator.GetOrCreate(context.Document, Passes.Specialize, UnattendedJoin, context.Architecture);
        XmlPath.SetValue(component, credentialDomain, "Identification", "Credentials", "Domain");
        XmlPath.SetValue(component, password, "Identification", "Credentials", "Password");
        XmlPath.SetValue(component, user, "Identification", "Credentials", "Username");
        XmlPath.SetValue(component, domain, "Identification", "JoinDomain");

        context.Report(new ValidationIssue("domain.passwordInMedia", "domain",
            "A ISO vai conter a senha da conta do domínio em texto puro (exigência do Windows). Guarde a ISO e o pendrive em local seguro e prefira uma conta só com permissão de adicionar computadores.",
            ValidationSeverity.Warning));
        context.Report(new ValidationIssue("domain.network", "domain",
            "Durante a instalação o computador precisa estar no cabo da rede do domínio, com DNS que encontre o domínio.",
            ValidationSeverity.Warning));
    }

    /// <summary>"EMPRESA\joao" → (EMPRESA, joao); "joao@empresa.local" → (empresa.local, joao); "joao" → (domínio, joao).</summary>
    public static (string Domain, string User) SplitAccount(string account, string domain)
    {
        ArgumentNullException.ThrowIfNull(account);
        var a = account.Trim();
        var slash = a.IndexOf('\\', StringComparison.Ordinal);
        if (slash > 0)
        {
            return (a[..slash], a[(slash + 1)..]);
        }

        var at = a.IndexOf('@', StringComparison.Ordinal);
        return at > 0 ? (a[(at + 1)..], a[..at]) : (domain, a);
    }
}
