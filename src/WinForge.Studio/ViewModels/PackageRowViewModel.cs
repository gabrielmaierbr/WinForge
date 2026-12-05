using System.IO;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using WinForge.Core.Applications;
using WinForge.Studio.Models;

namespace WinForge.Studio.ViewModels;

/// <summary>Linha da fila de instalação (edita modo, argumentos e marcação).</summary>
public sealed partial class PackageRowViewModel : ObservableObject
{
    private readonly InstallerPackage _package;

    [ObservableProperty]
    private bool _include;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ArgumentsEnabled))]
    private ChoiceOption<InstallMode> _mode;

    [ObservableProperty]
    private string _argumentsText;

    [ObservableProperty]
    private int _order;

    public PackageRowViewModel(InstallerPackage package)
    {
        ArgumentNullException.ThrowIfNull(package);
        _package = package;
        _include = package.Include;
        _mode = Modes.First(m => m.Value == package.Mode);
        _argumentsText = ArgumentLine.Join(package.Arguments);
    }

    public static IReadOnlyList<ChoiceOption<InstallMode>> Modes { get; } =
    [
        new(InstallMode.Interactive, "Interativo"),
        new(InstallMode.Silent, "Silencioso"),
        new(InstallMode.Custom, "Personalizado"),
    ];

    public string Name => _package.Name;

    public string? WingetId => _package.WingetId;

    public bool IsLibrary => _package.Source == PackageSource.Library;

    public string Detail => IsLibrary
        ? $"Biblioteca · {_package.WingetId}"
        : _package.PackageFolder is null ? Path.GetFileName(_package.MainFile) : $"Pasta · {Path.GetFileName(_package.MainFile)}";

    public string KindLabel => _package.Kind switch
    {
        InstallerKind.Msi => "MSI",
        InstallerKind.Msix => "MSIX",
        InstallerKind.Portable => "Portátil",
        _ => _package.PackageFolder is null ? "EXE" : "Pacote",
    };

    public string SizeLabel => FormatSize(_package.SizeBytes);

    public string SignatureLabel => _package.Signer ?? "Não assinado";

    public bool IsSigned => _package.Signer is not null;

    /// <summary>MSI silencioso já recebe /qn /norestart; argumentos extras ficam opcionais.</summary>
    public bool ArgumentsEnabled => _package.Kind is not (InstallerKind.Msix or InstallerKind.Portable) && (Mode.Value != InstallMode.Interactive || _package.Kind == InstallerKind.Msi);

    public InstallerPackage ToPackage() => _package with
    {
        Include = Include,
        Mode = Mode.Value,
        Arguments = ArgumentLine.Split(ArgumentsText),
    };

    public static string FormatSize(long bytes) => bytes switch
    {
        >= 1L << 30 => (bytes / (double)(1L << 30)).ToString("0.0 'GB'", CultureInfo.GetCultureInfo("pt-BR")),
        >= 1L << 20 => (bytes / (double)(1L << 20)).ToString("0 'MB'", CultureInfo.GetCultureInfo("pt-BR")),
        _ => (bytes / 1024d).ToString("0 'KB'", CultureInfo.GetCultureInfo("pt-BR")),
    };

    public override string ToString() => Name;
}
