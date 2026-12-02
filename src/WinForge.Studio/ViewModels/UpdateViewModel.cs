using System.Diagnostics;
using System.Net.Http;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Application.Updates;
using WinForge.Studio.Services;

namespace WinForge.Studio.ViewModels;

/// <summary>
/// Botão de atualização na barra de título: verifica ao abrir (em silêncio) e quando o usuário clica.
/// Com versão nova, o botão fica em destaque e leva à página de download do GitHub.
/// </summary>
public sealed partial class UpdateViewModel(IToastService toast) : ObservableObject
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUpdate), nameof(ButtonText), nameof(ToolTip))]
    private UpdateInfo? _available;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ClickCommand))]
    private bool _isChecking;

    public static Version Current { get; } = UpdateChecker.CurrentFrom(
        Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

    public bool HasUpdate => Available is not null;

    public string ButtonText => Available is { } u ? $"Atualização {u.Version.ToString(3)}" : string.Empty;

    public string ToolTip => Available is { } u
        ? $"Versão {u.Version.ToString(3)} disponível (você tem a {Current.ToString(3)}). Clique para baixar"
        : $"Verificar atualizações (versão {Current.ToString(3)})";

    /// <summary>Verificação automática ao abrir: sem avisos se falhar (ex.: sem internet).</summary>
    public async Task CheckSilentlyAsync()
    {
        try
        {
            Available = await new UpdateChecker(Http).CheckAsync(Current, CancellationToken.None).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            // Sem internet ou GitHub indisponível: tenta de novo na próxima abertura ou no botão.
        }
    }

    private bool CanClick() => !IsChecking;

    [RelayCommand(CanExecute = nameof(CanClick))]
    private async Task ClickAsync()
    {
        if (Available is { } update)
        {
            OpenDownload(update);
            return;
        }

        IsChecking = true;
        try
        {
            Available = await new UpdateChecker(Http).CheckAsync(Current, CancellationToken.None).ConfigureAwait(true);
            if (Available is { } found)
            {
                OpenDownload(found);
            }
            else
            {
                toast.Success("Você está na versão mais recente", $"WinForge {Current.ToString(3)}");
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            System.Windows.MessageBox.Show("Não foi possível verificar atualizações agora. Confira a conexão com a internet.",
                "WinForge Studio", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
        }
        finally
        {
            IsChecking = false;
        }
    }

    private static void OpenDownload(UpdateInfo update)
    {
        var answer = System.Windows.MessageBox.Show(
            $"A versão {update.Version.ToString(3)} do WinForge está disponível (você tem a {Current.ToString(3)}).\n\nAbrir a página de download?",
            "WinForge Studio", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Information);
        if (answer == System.Windows.MessageBoxResult.Yes)
        {
            Process.Start(new ProcessStartInfo { FileName = update.PageUrl, UseShellExecute = true })?.Dispose();
        }
    }
}
