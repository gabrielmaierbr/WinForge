using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Core.Diagnostics;
using WinForge.Windows.Diagnostics;
using WinForge.Core.Text;

namespace WinForge.SetupCenter.ViewModels;

/// <summary>Linha da saúde do hardware: <see cref="Kind"/> (ok, warn, error, info) colore o selo.</summary>
public sealed record HealthRow(string Title, string Summary, string Details, HealthLevel Level)
{
    public string Kind => Level switch { HealthLevel.Good => "ok", HealthLevel.Warning => "warn", HealthLevel.Bad => "error", _ => "info" };

    public string LevelText => HardwareHealthRules.LevelLabel(Level);

    public bool HasDetails => Details.Length > 0;
}

/// <summary>Seção "Saúde do hardware": discos (SMART), bateria e memória. Somente leitura.</summary>
public sealed partial class PanelViewModel
{
    public ObservableCollection<HealthRow> HealthRows { get; } = [];

    public ObservableCollection<string> MemoryModules { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ReadHealthCommand))]
    private bool _isReadingHealth;

    [ObservableProperty] private string _healthText = "Ainda não lido";

    [ObservableProperty] private string _memoryText = string.Empty;

    [ObservableProperty] private HardwareHealthSnapshot? _health;

    public bool IsHealth => SelectedSection.Key == "health";

    private bool CanReadHealth() => !IsReadingHealth;

    [RelayCommand(CanExecute = nameof(CanReadHealth))]
    private async Task ReadHealthAsync()
    {
        IHardwareHealthReader reader = Queue.IsDemo ? new Services.DemoData.SimulatedHardwareHealth() : new HardwareHealthReader();
        IsReadingHealth = true;
        HealthText = "Lendo discos, bateria e memória…";
        try
        {
            var snapshot = await reader.ReadAsync(CancellationToken.None).ConfigureAwait(true);
            Health = snapshot;
            HealthRows.Clear();
            foreach (var disk in snapshot.Disks)
            {
                var v = HardwareHealthRules.Assess(disk);
                HealthRows.Add(new HealthRow(disk.Name, v.Summary, v.Details, v.Level));
            }

            foreach (var battery in snapshot.Batteries)
            {
                var v = HardwareHealthRules.Assess(battery);
                HealthRows.Add(new HealthRow("Bateria" + (battery.Name is { Length: > 0 } n && n != "Bateria" ? $" ({n})" : string.Empty), v.Summary, v.Details, v.Level));
            }

            MemoryText = HardwareHealthRules.MemorySummary(snapshot.Memory, snapshot.MemorySlots);
            MemoryModules.Clear();
            foreach (var module in snapshot.Memory)
            {
                MemoryModules.Add(HardwareHealthRules.ModuleText(module));
            }

            var bad = HealthRows.Count(static r => r.Level == HealthLevel.Bad);
            var warn = HealthRows.Count(static r => r.Level == HealthLevel.Warning);
            HealthText = $"Lido às {DateTime.Now:HH:mm}" + (bad > 0 ? " · " + Plural.Count(bad, "item ruim", "itens ruins") : string.Empty) + (warn > 0 ? " · " + Plural.Count(warn, "pede atenção", "pedem atenção") : string.Empty)
                + (snapshot.Batteries.Count == 0 ? " · sem bateria" : string.Empty);
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or System.Text.Json.JsonException or System.ComponentModel.Win32Exception)
        {
            HealthText = "Não foi possível ler: " + ex.Message;
        }
        finally
        {
            IsReadingHealth = false;
        }
    }

    /// <summary>Diagnóstico de Memória do Windows: ele mesmo pergunta se reinicia agora ou na próxima vez.</summary>
    [RelayCommand]
    private void TestMemory()
    {
        if (Queue.IsDemo)
        {
            Toast("Teste de memória", "Simulado: o Diagnóstico de Memória do Windows não foi aberto");
            return;
        }

        Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "mdsched.exe")) { UseShellExecute = true })?.Dispose();
    }
}
