using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Application.Projects;
using WinForge.Application.Updates;
using WinForge.Studio.Services;
using MessageBox = System.Windows.MessageBox;
using MessageBoxButton = System.Windows.MessageBoxButton;
using MessageBoxImage = System.Windows.MessageBoxImage;
using MessageBoxResult = System.Windows.MessageBoxResult;

namespace WinForge.Studio.ViewModels;

/// <summary>
/// Botão de atualização na barra de título: verifica ao abrir (em silêncio) e no clique.
/// Com versão nova: baixa o zip do Release, confere o SHA-256, troca os arquivos e reabre o Studio atualizado.
/// </summary>
public sealed partial class UpdateViewModel(IToastService toast, ProjectSession session, IDialogService dialogs) : ObservableObject
{
    private const string Title = "WinForge Studio";

    /// <summary>Argumento com que a versão nova é aberta depois de atualizar.</summary>
    public const string UpdatedArgument = "--atualizado";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private static readonly HttpClient Download = new() { Timeout = TimeSpan.FromMinutes(30) };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUpdate), nameof(ButtonText), nameof(ToolTip))]
    private UpdateInfo? _available;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ClickCommand))]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ButtonText))]
    private string? _progressText;

    public static Version Current { get; } = UpdateChecker.CurrentFrom(
        Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

    /// <summary>Pasta do WinForge portátil (onde está o "WinForge Studio.exe").</summary>
    public static string AppFolder => AppContext.BaseDirectory;

    /// <summary>Rodando do código-fonte (DLLs soltas): não se atualiza sozinho, só abre a página.</summary>
    public static bool IsDevelopmentBuild => File.Exists(Path.Combine(AppFolder, "WinForge.Core.dll"));

    public bool HasUpdate => Available is not null;

    public string ButtonText => ProgressText ?? (Available is { } u ? $"Atualização {u.Version.ToString(3)}" : string.Empty);

    public string ToolTip => Available is { } u
        ? $"Versão {u.Version.ToString(3)} disponível (você tem a {Current.ToString(3)}). Clique para atualizar"
        : $"Verificar atualizações (versão {Current.ToString(3)})";

    /// <summary>Verificação automática ao abrir: sem avisos se falhar (ex.: sem internet).</summary>
    public async Task CheckSilentlyAsync()
    {
        try
        {
            Available = await new UpdateChecker(Http).CheckAsync(Current, CancellationToken.None).ConfigureAwait(true);
            if (Available is { } update)
            {
                toast.Info("Atualização disponível", $"WinForge {update.Version.ToString(3)}: clique no botão ao lado do título");
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            // Sem internet ou GitHub indisponível: tenta de novo na próxima abertura ou no botão.
        }
    }

    /// <summary>Limpa os arquivos da versão anterior e avisa que a atualização terminou.</summary>
    public async Task AfterStartupAsync(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var updated = args.Contains(UpdatedArgument, StringComparer.OrdinalIgnoreCase);
        if (updated)
        {
            toast.Success("WinForge atualizado", $"Você está na versão {Current.ToString(3)}");
        }

        if (IsDevelopmentBuild)
        {
            return;
        }

        UpdateInstaller.CleanupOld(AppFolder);
        if (updated)
        {
            // A versão antiga pode levar alguns segundos para fechar e liberar o próprio .old.
            await Task.Delay(TimeSpan.FromSeconds(5)).ConfigureAwait(true);
            UpdateInstaller.CleanupOld(AppFolder);
        }
    }

    private bool CanClick() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanClick))]
    private async Task ClickAsync()
    {
        if (Available is null)
        {
            IsBusy = true;
            try
            {
                Available = await new UpdateChecker(Http).CheckAsync(Current, CancellationToken.None).ConfigureAwait(true);
                if (Available is null)
                {
                    toast.Success("Você está na versão mais recente", $"WinForge {Current.ToString(3)}");
                    return;
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
            {
                MessageBox.Show("Não foi possível verificar atualizações agora. Confira a conexão com a internet.", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            finally
            {
                IsBusy = false;
            }
        }

        await OfferAsync(Available).ConfigureAwait(true);
    }

    private async Task OfferAsync(UpdateInfo update)
    {
        var canInstall = !IsDevelopmentBuild && update.DownloadUrl is not null && update.DownloadSha256 is not null && UpdateInstaller.IsWritable(AppFolder);
        if (!canInstall)
        {
            var reason = IsDevelopmentBuild ? "Esta cópia roda a partir do código-fonte." : "Não é possível atualizar esta pasta automaticamente.";
            if (MessageBox.Show($"A versão {update.Version.ToString(3)} está disponível (você tem a {Current.ToString(3)}).\n\n{reason} Abrir a página de download?",
                    Title, MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
            {
                OpenPage(update);
            }

            return;
        }

        var choice = MessageBox.Show(
            $"A versão {update.Version.ToString(3)} está disponível (você tem a {Current.ToString(3)}).\n\n" +
            "Sim: baixar e instalar agora (o Studio reinicia sozinho)\nNão: abrir a página de download\nCancelar: depois",
            Title, MessageBoxButton.YesNoCancel, MessageBoxImage.Information);
        if (choice == MessageBoxResult.No)
        {
            OpenPage(update);
            return;
        }

        if (choice != MessageBoxResult.Yes || !await SaveIfNeededAsync().ConfigureAwait(true))
        {
            return;
        }

        IsBusy = true;
        try
        {
            ProgressText = "Baixando…";
            var zip = Path.Combine(Path.GetTempPath(), "WinForge-update", $"WinForge-{update.Version.ToString(3)}.zip");
            var progress = new Progress<double>(p => ProgressText = $"Baixando {p:P0}");
            await UpdateInstaller.DownloadAsync(Download, update, zip, progress, CancellationToken.None).ConfigureAwait(true);

            ProgressText = "Instalando…";
            await Task.Run(() => UpdateInstaller.Install(zip, AppFolder)).ConfigureAwait(true);
            File.Delete(zip);

            var studio = Path.Combine(AppFolder, "WinForge Studio.exe");
            var start = new ProcessStartInfo(studio) { UseShellExecute = false, WorkingDirectory = AppFolder };
            start.ArgumentList.Add(UpdatedArgument);
            Process.Start(start)?.Dispose();
            System.Windows.Application.Current.Shutdown();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException
                                       or InvalidDataException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            ProgressText = null;
            if (MessageBox.Show($"A atualização não foi concluída e o WinForge continua na versão {Current.ToString(3)}.\n\n{ex.Message}\n\nAbrir a página de download?",
                    Title, MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
            {
                OpenPage(update);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Projeto com alterações: salvar antes de reiniciar. Falso = usuário cancelou.</summary>
    private async Task<bool> SaveIfNeededAsync()
    {
        if (!session.IsDirty)
        {
            return true;
        }

        var answer = MessageBox.Show("O projeto tem alterações não salvas. Salvar antes de atualizar?", Title, MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        if (answer == MessageBoxResult.Cancel)
        {
            return false;
        }

        if (answer == MessageBoxResult.No)
        {
            return true;
        }

        var path = session.FilePath ?? dialogs.SaveFile("Projeto WinForge (*.winforge.json)|*.winforge.json", "Salvar projeto WinForge", "projeto" + JsonProjectStore.FileExtension);
        if (path is null)
        {
            return false;
        }

        try
        {
            await JsonProjectStore.SaveAsync(session.Project, path, CancellationToken.None).ConfigureAwait(true);
            session.MarkSaved(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show("Não foi possível salvar o projeto: " + ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
    }

    private static void OpenPage(UpdateInfo update) =>
        Process.Start(new ProcessStartInfo { FileName = update.PageUrl, UseShellExecute = true })?.Dispose();
}
