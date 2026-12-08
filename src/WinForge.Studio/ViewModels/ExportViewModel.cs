using System.IO;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Core.Validation;
using WinForge.Studio.Services;
using WinForge.Unattend.Features;
using WinForge.Unattend.Features.Handlers;
using WinForge.Unattend.Output;
using WinForge.Unattend.Xml;
using Wpf.Ui.Controls;

namespace WinForge.Studio.ViewModels;

/// <summary>
/// Revisão e exportação do <c>autounattend.xml</c> final (somente leitura + SHA-256, ADR-0005).
/// A geração da ISO chega na Etapa 2.
/// </summary>
public sealed partial class ExportViewModel : ObservableObject
{
    private readonly IToastService _toast;
    private readonly ProjectSession _session;
    private readonly AccountsViewModel _accounts;
    private readonly IDialogService _dialogs;
    private readonly FeatureCompiler _compiler = FeatureCompiler.CreateDefault();
    private UnattendDocument? _compiled;

    [ObservableProperty]
    private string _previewText = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand))]
    private bool _canExport;

    [ObservableProperty]
    private string _sourceLabel = string.Empty;

    [ObservableProperty]
    private bool _hasIssues;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    private StatusMessage? _status;

    public bool HasStatus => Status is not null;

    public ExportViewModel(ProjectSession session, AccountsViewModel accounts, IDialogService dialogs, IToastService toast)
    {
        _toast = toast;
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(dialogs);
        _session = session;
        _accounts = accounts;
        _dialogs = dialogs;
    }

    public ObservableCollection<ValidationIssue> Issues { get; } = [];

    [RelayCommand]
    public void Refresh()
    {
        var source = _session.SourceDocument ?? UnattendDocument.CreateEmpty();
        var passwordIssues = _accounts.GetPasswordIssues();
        var result = _compiler.Compile(source, _session.Project, _accounts.BuildSecrets());

        Issues.Clear();
        foreach (var issue in passwordIssues.Concat(result.Report.Issues
                     .Where(i => !(i.Code == "accounts.password.missing" && passwordIssues.Count > 0)))
                     .Concat(StandaloneIssues(result)))
        {
            Issues.Add(issue);
        }

        HasIssues = Issues.Count > 0;
        // Sem a ISO: os scripts vão dentro do próprio XML e são extraídos no specialize.
        _compiled = result.Document is null ? null
            : StandaloneXml.Embed(result.Document, result.Assets, _session.Project.Target.ProcessorArchitecture);
        CanExport = result.Succeeded && !passwordIssues.Any(static i => i.IsError);
        PreviewText = _compiled is null
            ? "O arquivo não pode ser gerado enquanto houver erros. Corrija os itens abaixo."
            : RedactPasswords(UnattendWriter.ToText(_compiled));
        SourceLabel = _session.SourceFileName is null
            ? "Novo arquivo de resposta."
            : $"Baseado no XML importado \"{_session.SourceFileName}\" — o conteúdo que o WinForge não gerencia é preservado.";
    }

    [RelayCommand(CanExecute = nameof(CanExport))]
    private async Task ExportAsync()
    {
        Refresh();
        if (!CanExport || _compiled is null)
        {
            return;
        }

        var path = _dialogs.SaveFile("Arquivo de resposta (*.xml)|*.xml", "Exportar autounattend.xml", "autounattend.xml");
        if (path is null)
        {
            return;
        }

        try
        {
            // O diálogo já confirmou a sobrescrita (OverwritePrompt).
            var written = await FinalUnattendFileWriter.WriteAsync(_compiled.Xml, path, overwrite: true, CancellationToken.None)
                .ConfigureAwait(true);
            Status = null;
            _toast.Success("Arquivo exportado",
                $"{written.Path} · somente leitura · SHA-256 {written.Sha256}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Status = new StatusMessage("Não foi possível exportar", ex.Message, InfoBarSeverity.Error);
        }
    }

    /// <summary>O que o XML sozinho não leva (arquivos binários e o Setup Center só vão na ISO).</summary>
    private IEnumerable<ValidationIssue> StandaloneIssues(CompileResult result)
    {
        if (result.MediaFiles.Count > 0)
        {
            yield return new ValidationIssue("export.wallpaperFile", "personalization",
                "Papel de parede escolhido do PC só vai na ISO. No XML sozinho, use o endereço (URL) da imagem em Personalização.",
                ValidationSeverity.Warning);
        }

        if (_session.Project.NeedsSetupCenter)
        {
            yield return new ValidationIssue("export.setupCenter", "build",
                "Aplicativos, backup de drivers e o Setup Center só vão na ISO (Gerar ISO). O XML sozinho não instala nada disso.",
                ValidationSeverity.Warning);
        }

        if (result.Assets.Any(static a => a.RelativePath == WifiFeatureHandler.ProfileFile) && _session.Project.Wifi.NeedsPassword)
        {
            yield return new ValidationIssue("export.wifiPassword", "wifi",
                @"A senha do Wi-Fi fica no XML em texto puro (e numa cópia em C:\Windows\Panther no computador instalado).",
                ValidationSeverity.Warning);
        }
    }

    /// <summary>Na prévia, as senhas do ingresso no domínio e do Wi-Fi (texto puro no XML) aparecem ocultas.</summary>
    private static string RedactPasswords(string xml)
    {
        var doc = System.Xml.Linq.XDocument.Parse(xml, System.Xml.Linq.LoadOptions.PreserveWhitespace);
        var changed = false;
        foreach (var credentials in doc.Descendants().Where(static e => e.Name.LocalName == "Credentials"))
        {
            foreach (var password in credentials.Elements().Where(static e => e.Name.LocalName == "Password"))
            {
                password.Value = "********";
                changed = true;
            }
        }

        foreach (var file in doc.Descendants(StandaloneXml.Ns + "File").Where(static f => (string?)f.Attribute("path") == WifiFeatureHandler.ProfileFile))
        {
            file.Value = System.Text.RegularExpressions.Regex.Replace(file.Value, "(<keyMaterial>).*?(</keyMaterial>)", "$1********$2");
            changed = true;
        }

        return changed ? doc.ToString(System.Xml.Linq.SaveOptions.DisableFormatting) : xml;
    }
}
