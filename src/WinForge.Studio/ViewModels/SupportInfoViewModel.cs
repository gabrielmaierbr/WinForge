using CommunityToolkit.Mvvm.ComponentModel;
using WinForge.Core.Catalogs;
using WinForge.Core.Personalization;
using WinForge.Core.Text;
using WinForge.Studio.Services;

namespace WinForge.Studio.ViewModels;

/// <summary>
/// Informações OEM no Windows instalado. Desligado por padrão; os dados digitados ficam salvos na configuração do
/// Studio e já vêm preenchidos no próximo projeto.
/// </summary>
public sealed partial class SupportInfoViewModel : ObservableObject
{
    private readonly ProjectSession _session;
    private bool _loading;

    [ObservableProperty] private bool _apply;
    [ObservableProperty] private string _manufacturer = string.Empty;
    [ObservableProperty] private string _phone = string.Empty;
    [ObservableProperty] private string _hours = string.Empty;
    [ObservableProperty] private string _url = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProblems))]
    private string _problems = string.Empty;

    public SupportInfoViewModel(ProjectSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
        session.ProjectReplaced += (_, _) => Load();
        session.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ProjectSession.Project))
            {
                PhoneCountry = CountryOf(_session.Project);
            }
        };
        Load();
    }

    /// <summary>País da máscara do telefone: o escolhido na etapa 2, o do idioma ou o deste Windows.</summary>
    [ObservableProperty]
    private string _phoneCountry = string.Empty;

    private static string CountryOf(Core.Project.WinForgeProject project) =>
        project.Locale.GeoLocation
        ?? RegionCatalog.ForLanguage(project.Locale.UiLanguage)
        ?? PhoneFormat.CurrentGeoId();

    public bool HasProblems => Problems.Length > 0;

    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPropertyChanged(e);
        if (!_loading && e.PropertyName is nameof(Apply) or nameof(Manufacturer) or nameof(Phone) or nameof(Hours) or nameof(Url))
        {
            Push();
        }
    }

    private SupportInfoSettings Build() => new()
    {
        Apply = Apply,
        Manufacturer = Clean(Manufacturer),
        Phone = Clean(Phone),
        Hours = Clean(Hours),
        Url = Clean(Url),
    };

    private void Push()
    {
        var settings = Build();
        _session.Update(p => p with { Support = settings });
        SupportInfoStore.Save(new SupportInfoDefaults(settings.Manufacturer, settings.Phone, settings.Hours, settings.Url));
        Problems = string.Join(Environment.NewLine, SupportInfoRules.Validate(settings));
    }

    /// <summary>Projeto com dados: usa os dele. Projeto sem dados: mostra os salvos; entram no projeto ao marcar ou editar.</summary>
    private void Load()
    {
        _loading = true;
        PhoneCountry = CountryOf(_session.Project);
        var s = _session.Project.Support;
        var empty = s.Manufacturer is null && s.Phone is null && s.Hours is null && s.Url is null;
        var saved = empty ? SupportInfoStore.Load() : null;
        Apply = s.Apply;
        Manufacturer = s.Manufacturer ?? saved?.Manufacturer ?? string.Empty;
        Phone = s.Phone ?? saved?.Phone ?? string.Empty;
        Hours = s.Hours ?? saved?.Hours ?? string.Empty;
        Url = s.Url ?? saved?.Url ?? string.Empty;
        _loading = false;
        Problems = string.Join(Environment.NewLine, SupportInfoRules.Validate(Build()));
    }

    private static string? Clean(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
