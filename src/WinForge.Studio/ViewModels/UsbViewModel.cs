using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Core.Media;
using WinForge.Studio.Services;
using WinForge.Windows.Iso;
using Wpf.Ui.Controls;

namespace WinForge.Studio.ViewModels;

/// <summary>Etapa opcional depois de Gerar ISO: grava a ISO num pendrive (FAT32, install.wim dividido quando passa de 4 GB).</summary>
public sealed partial class UsbViewModel : ObservableObject
{
    private readonly IDialogService _dialogs;
    private readonly IToastService _toast;
    private readonly ProjectSession _session;

    public UsbViewModel(IDialogService dialogs, IToastService toast, ProjectSession session)
    {
        _dialogs = dialogs;
        _toast = toast;
        _session = session;
    }

    public ObservableCollection<UsbDisk> UsbDisks { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UsbProblem), nameof(HasUsbProblem))]
    [NotifyCanExecuteChangedFor(nameof(WriteUsbCommand))]
    private UsbDisk? _selectedUsbDisk;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UsbIdle))]
    [NotifyCanExecuteChangedFor(nameof(WriteUsbCommand), nameof(RefreshUsbCommand), nameof(ChooseUsbIsoCommand), nameof(UseGeneratedIsoCommand))]
    private bool _isWritingUsb;

    [ObservableProperty]
    private bool _isListingUsb;

    [ObservableProperty]
    private string _usbStageText = string.Empty;

    [ObservableProperty]
    private double _usbPercent;

    [ObservableProperty]
    private bool _usbIndeterminate = true;

    [ObservableProperty]
    private string? _usbListText;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUsbStatus))]
    private StatusMessage? _usbStatus;

    public bool HasUsbStatus => UsbStatus is not null;

    /// <summary>ISO a gravar: a recém-gerada ou uma escolhida (gerada antes).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UsbProblem), nameof(HasUsbProblem), nameof(CanUseGeneratedIso))]
    [NotifyCanExecuteChangedFor(nameof(WriteUsbCommand))]
    private string? _usbIsoPath;

    /// <summary>ISO gerada nesta sessão (Gerar ISO), oferecida como atalho.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanUseGeneratedIso))]
    private string? _generatedIso;

    /// <summary>Gerar ISO em andamento: não grava ao mesmo tempo.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(WriteUsbCommand))]
    private bool _isIsoBuilding;

    private bool _usbListed;

    public bool CanUseGeneratedIso => GeneratedIso is not null && !string.Equals(GeneratedIso, UsbIsoPath, StringComparison.OrdinalIgnoreCase);

    public bool UsbIdle => !IsWritingUsb;

    public string? UsbProblem => SelectedUsbDisk is { } disk && UsbIsoPath is { } iso && File.Exists(iso)
        ? UsbMedia.Problem(disk, new FileInfo(iso).Length, iso, _session.Project.SourceIso.Path)
        : SelectedUsbDisk is { } d && UsbMedia.Holds(d, _session.Project.SourceIso.Path)
            ? UsbMedia.Problem(d, 0, null, _session.Project.SourceIso.Path)
            : null;

    public bool HasUsbProblem => UsbProblem is not null;

    /// <summary>Chamado por Gerar ISO ao terminar: a ISO nova já fica escolhida.</summary>
    public void OfferGeneratedIso(string path)
    {
        GeneratedIso = path;
        if (!IsWritingUsb)
        {
            UsbIsoPath = path;
        }
    }

    [RelayCommand(CanExecute = nameof(UsbIdle))]
    private void UseGeneratedIso()
    {
        if (GeneratedIso is not null)
        {
            UsbIsoPath = GeneratedIso;
        }
    }

    /// <summary>Lista os pendrives na primeira visita à tela.</summary>
    public void ListUsbOnce()
    {
        // A ISO de origem pode ter mudado desde a última visita.
        OnPropertyChanged(nameof(UsbProblem));
        OnPropertyChanged(nameof(HasUsbProblem));
        WriteUsbCommand.NotifyCanExecuteChanged();

        if (!_usbListed && RefreshUsbCommand.CanExecute(null))
        {
            _usbListed = true;
            RefreshUsbCommand.Execute(null);
        }
    }

    [RelayCommand(CanExecute = nameof(UsbIdle))]
    private void ChooseUsbIso()
    {
        var file = _dialogs.OpenFile("Imagem ISO|*.iso", "ISO para gravar no pendrive");
        if (file is not null)
        {
            UsbIsoPath = file;
        }
    }

    [RelayCommand(CanExecute = nameof(UsbIdle))]
    private async Task RefreshUsbAsync()
    {
        IsListingUsb = true;
        var previous = SelectedUsbDisk?.Number;
        try
        {
            var disks = await UsbMediaWriter.ListAsync(CancellationToken.None).ConfigureAwait(true);
            UsbDisks.Clear();
            foreach (var d in disks)
            {
                UsbDisks.Add(d);
            }

            SelectedUsbDisk = UsbDisks.FirstOrDefault(d => d.Number == previous) ?? UsbDisks.FirstOrDefault();
            UsbListText = UsbDisks.Count == 0 ? "Nenhum pendrive conectado. Conecte um e clique em Atualizar" : null;
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or IOException or System.ComponentModel.Win32Exception or System.Text.Json.JsonException)
        {
            UsbDisks.Clear();
            SelectedUsbDisk = null;
            UsbListText = "Não foi possível listar os pendrives: " + ex.Message;
        }
        finally
        {
            IsListingUsb = false;
        }
    }

    private bool CanWriteUsb() => !IsWritingUsb && !IsIsoBuilding && SelectedUsbDisk is not null && UsbIsoPath is not null && UsbProblem is null;

    [RelayCommand(CanExecute = nameof(CanWriteUsb))]
    private async Task WriteUsbAsync()
    {
        if (SelectedUsbDisk is not { } disk || UsbIsoPath is not { } iso || !File.Exists(iso))
        {
            return;
        }

        if (!_dialogs.Confirm("Apagar o pendrive",
                $"Tudo em \"{disk.Label}\" será apagado e não poderá ser recuperado.\n\nCriar o pendrive de instalação com {Path.GetFileName(iso)}?"))
        {
            return;
        }

        IsWritingUsb = true;
        UsbStatus = null;
        UsbIndeterminate = true;
        UsbPercent = 0;
        UsbStageText = UsbMedia.StageText(UsbWriteStage.Preparing);
        try
        {
            var note = await UsbMediaWriter.WriteAsync(disk, iso, new Progress<UsbWriteProgress>(OnUsbProgress), CancellationToken.None).ConfigureAwait(true);
            _toast.Success("Pendrive pronto", note ?? $"{disk.Name} já pode instalar o Windows (UEFI e BIOS)");
        }
        catch (OperationCanceledException)
        {
            UsbStatus = new StatusMessage("Pendrive não criado", "A permissão de administrador foi recusada. Nada foi apagado.", InfoBarSeverity.Warning);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException or TimeoutException or System.ComponentModel.Win32Exception)
        {
            UsbStatus = new StatusMessage("Não foi possível criar o pendrive", ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            IsWritingUsb = false;
            UsbStageText = string.Empty;
        }

        await RefreshUsbAsync().ConfigureAwait(true);
    }

    private void OnUsbProgress(UsbWriteProgress p)
    {
        UsbStageText = UsbMedia.StageText(p.Stage);
        UsbIndeterminate = p.Percent is null;
        UsbPercent = p.Percent ?? 0;
    }
}
