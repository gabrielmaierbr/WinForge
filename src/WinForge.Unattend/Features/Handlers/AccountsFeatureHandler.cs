using System.Xml.Linq;
using WinForge.Core.Accounts;
using WinForge.Core.Validation;
using WinForge.Unattend.Security;
using WinForge.Unattend.Xml;
using static WinForge.Unattend.Xml.UnattendNames;

namespace WinForge.Unattend.Features.Handlers;

/// <summary>
/// Contas locais predefinidas em oobeSystem / Shell-Setup / UserAccounts / LocalAccounts.
/// Senhas sempre ocultadas (ADR-0004). Modos interativos não alteram o XML.
/// </summary>
public sealed class AccountsFeatureHandler : IFeatureHandler
{
    public string Id => "accounts";

    public void Apply(FeatureCompilationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var settings = context.Project.Accounts;

        switch (settings.Mode)
        {
            case AccountCreationMode.Interactive:
                return;

            case AccountCreationMode.OfflineInteractive:
                context.Report(new ValidationIssue("accounts.offlineInteractive.notImplemented", "accounts",
                    "Conta offline interativa ainda não é gerada (Etapa 6). O XML segue sem alterar o OOBE.",
                    ValidationSeverity.Warning));
                return;

            case AccountCreationMode.Predefined:
                WritePredefined(context, settings);
                return;

            default:
                throw new InvalidOperationException($"Modo de contas desconhecido: {settings.Mode}");
        }
    }

    private static void WritePredefined(FeatureCompilationContext context, AccountsSettings settings)
    {
        context.Document.EnsureWcmNamespace();
        var shell = ComponentLocator.GetOrCreate(context.Document, Passes.OobeSystem, Components.ShellSetup, context.Architecture);
        var localAccounts = XmlPath.GetOrCreate(shell, "UserAccounts", "LocalAccounts");

        if (localAccounts.HasElements)
        {
            context.Report(new ValidationIssue("accounts.imported.replaced", "accounts",
                "As contas locais do XML importado foram substituídas pelas contas definidas no Studio.",
                ValidationSeverity.Warning));
        }

        localAccounts.RemoveNodes();

        foreach (var account in settings.Accounts)
        {
            if (!context.Secrets.TryGetLocalAccountPassword(account.UserName, out var password))
            {
                context.Report(new ValidationIssue("accounts.password.missing", "accounts",
                    $"Informe a senha da conta '{account.UserName}' para exportar.", ValidationSeverity.Error));
                continue;
            }

            var element = new XElement(U("LocalAccount"),
                new XAttribute(Wcm + "action", "add"),
                new XElement(U("Password"),
                    new XElement(U("Value"), UnattendPasswordEncoder.Encode(password, UnattendPasswordKind.Password)),
                    new XElement(U("PlainText"), UnattendPasswordEncoder.PlainTextValue)),
                new XElement(U("Group"), account.Group == LocalAccountGroup.Administrators ? "Administrators" : "Users"),
                new XElement(U("Name"), account.UserName.Trim()));

            if (!string.IsNullOrWhiteSpace(account.DisplayName))
            {
                element.Add(new XElement(U("DisplayName"), account.DisplayName));
            }

            localAccounts.Add(element);

            if (account.RequirePasswordChangeAtFirstLogon)
            {
                context.Report(new ValidationIssue("accounts.passwordChange.pending", "accounts",
                    $"A troca obrigatória de senha de '{account.UserName}' ainda depende do teste no notebook (ADR-0011) e não é aplicada nesta versão.",
                    ValidationSeverity.Warning));
            }
        }
    }
}
