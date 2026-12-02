using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Core.Accounts;
using WinForge.Core.Project;
using WinForge.Core.Validation;
using WinForge.Studio.Services;
using WinForge.Unattend.Security;
using Wpf.Ui.Controls;

namespace WinForge.Studio.ViewModels;

/// <summary>
/// Modo de contas (ADR-0011) e contas predefinidas. Troca de senha no 1º logon vem
/// marcada, mas o usuário pode desmarcar por conta.
/// </summary>
public sealed partial class AccountsViewModel : ObservableObject
{
    private readonly ProjectSession _session;
    private bool _loading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsInteractive), nameof(IsOfflineInteractive), nameof(IsPredefined))]
    private AccountCreationMode _mode;

    [ObservableProperty]
    private string _mediaSummary = string.Empty;

    [ObservableProperty]
    private InfoBarSeverity _mediaSummarySeverity;

    [ObservableProperty]
    private bool _hasIssues;

    public AccountsViewModel(ProjectSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
        Rows.CollectionChanged += OnRowsChanged;
        session.ProjectReplaced += (_, _) => Load();
        Load();
    }

    public ObservableCollection<AccountRowViewModel> Rows { get; } = [];

    public ObservableCollection<ValidationIssue> Issues { get; } = [];

    public bool IsInteractive
    {
        get => Mode == AccountCreationMode.Interactive;
        set
        {
            if (value)
            {
                Mode = AccountCreationMode.Interactive;
            }
        }
    }

    public bool IsOfflineInteractive
    {
        get => Mode == AccountCreationMode.OfflineInteractive;
        set
        {
            if (value)
            {
                Mode = AccountCreationMode.OfflineInteractive;
            }
        }
    }

    public bool IsPredefined
    {
        get => Mode == AccountCreationMode.Predefined;
        set
        {
            if (value)
            {
                Mode = AccountCreationMode.Predefined;
            }
        }
    }

    /// <summary>Senhas atuais, entregues ao compilador só no momento da prévia/exportação.</summary>
    public UnattendSecrets BuildSecrets() => new(
        Rows.Where(static r => !string.IsNullOrWhiteSpace(r.UserName) && r.Password.Length > 0)
            .GroupBy(static r => r.UserName.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(static g => g.Key, static g => g.First().Password, StringComparer.OrdinalIgnoreCase),
        _session.DomainJoinPassword);

    /// <summary>Problemas de senha (não fazem parte do modelo persistido).</summary>
    public IReadOnlyList<ValidationIssue> GetPasswordIssues()
    {
        if (Mode != AccountCreationMode.Predefined)
        {
            return [];
        }

        var issues = new List<ValidationIssue>();
        foreach (var row in Rows)
        {
            var label = string.IsNullOrWhiteSpace(row.UserName) ? "(sem nome)" : row.UserName;
            if (row.Password.Length == 0)
            {
                issues.Add(new ValidationIssue("accounts.password.empty", "accounts",
                    $"Informe a senha da conta '{label}'.", ValidationSeverity.Error));
            }
            else if (!string.Equals(row.Password, row.ConfirmPassword, StringComparison.Ordinal))
            {
                issues.Add(new ValidationIssue("accounts.password.mismatch", "accounts",
                    $"A confirmação de senha da conta '{label}' não confere.", ValidationSeverity.Error));
            }
        }

        return issues;
    }

    [RelayCommand(CanExecute = nameof(CanAddAccount))]
    private void AddAccount()
    {
        var row = new AccountRowViewModel();
        if (Rows.Count == 0)
        {
            row.Group = AccountRowViewModel.Groups[1];
        }

        Rows.Add(row);
    }

    private bool CanAddAccount() => Rows.Count < AccountsSettings.MaxPredefinedAccounts;

    [RelayCommand]
    private void RemoveAccount(AccountRowViewModel? row)
    {
        if (row is not null)
        {
            Rows.Remove(row);
        }
    }

    partial void OnModeChanged(AccountCreationMode value)
    {
        if (!_loading && value == AccountCreationMode.Predefined && Rows.Count == 0)
        {
            AddAccount();
        }

        Push();
    }

    private void OnRowsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (AccountRowViewModel row in e.OldItems ?? Array.Empty<AccountRowViewModel>())
        {
            row.PropertyChanged -= OnRowPropertyChanged;
        }

        foreach (AccountRowViewModel row in e.NewItems ?? Array.Empty<AccountRowViewModel>())
        {
            row.PropertyChanged += OnRowPropertyChanged;
        }

        AddAccountCommand.NotifyCanExecuteChanged();
        Push();
    }

    private void OnRowPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AccountRowViewModel.Password) or nameof(AccountRowViewModel.ConfirmPassword))
        {
            RefreshIssues();
        }
        else if (e.PropertyName is not nameof(AccountRowViewModel.PasswordMismatch))
        {
            Push();
        }
    }

    private void Push()
    {
        if (_loading)
        {
            return;
        }

        var settings = new AccountsSettings(Mode,
            Mode == AccountCreationMode.Predefined ? [.. Rows.Select(static r => r.ToDefinition())] : []);
        _session.Update(p => p with { Accounts = settings });
        RefreshIssues();
    }

    private void Load()
    {
        _loading = true;
        Rows.Clear();
        foreach (var account in _session.Project.Accounts.Accounts)
        {
            Rows.Add(AccountRowViewModel.From(account));
        }

        Mode = _session.Project.Accounts.Mode;
        _loading = false;
        RefreshIssues();
    }

    private void RefreshIssues()
    {
        Issues.Clear();
        foreach (var issue in ProjectValidator.Validate(_session.Project).Issues
                     .Where(static i => i.Field.StartsWith("accounts", StringComparison.Ordinal))
                     .Concat(GetPasswordIssues()))
        {
            Issues.Add(issue);
        }

        HasIssues = Issues.Count > 0;

        var count = Mode == AccountCreationMode.Predefined ? Rows.Count : 0;
        if (count == 0 && _session.Project.DomainJoin.JoinsDuringSetup)
        {
            MediaSummary = "A senha da conta do domínio vai dentro da ISO (Windows e idioma). Guarde a ISO em local seguro";
            MediaSummarySeverity = InfoBarSeverity.Warning;
        }
        else if (count == 0)
        {
            MediaSummary = "Suas informações não são compartilhadas e nem salvas na ISO";
            MediaSummarySeverity = InfoBarSeverity.Success;
        }
        else
        {
            var temporary = Rows.Count(static r => r.RequirePasswordChange);
            MediaSummary = $"A ISO vai conter {count} senha(s) ocultada(s) — ocultar não é criptografar. "
                + $"{temporary} de {count} exigirão troca no primeiro logon. Guarde a ISO ou o pendrive em local seguro.";
            MediaSummarySeverity = InfoBarSeverity.Warning;
        }
    }
}
