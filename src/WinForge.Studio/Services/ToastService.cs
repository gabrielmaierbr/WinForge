using Wpf.Ui;
using Wpf.Ui.Controls;

namespace WinForge.Studio.Services;

/// <summary>Notificação rápida de sucesso (toast no rodapé da janela, some sozinha).</summary>
public interface IToastService
{
    void Success(string title, string message);

    /// <summary>Aviso neutro (ex.: atualização disponível); fica um pouco mais na tela.</summary>
    void Info(string title, string message) => Success(title, message);
}

/// <summary>Toast do WPF UI (Snackbar). Erros e avisos continuam nos painéis da própria tela.</summary>
public sealed class ToastService(ISnackbarService snackbar) : IToastService
{
    private static readonly TimeSpan Duration = TimeSpan.FromSeconds(4);

    public void Success(string title, string message) =>
        snackbar.Show(title, message, ControlAppearance.Secondary, new SymbolIcon(SymbolRegular.CheckmarkCircle24) { Filled = true }, Duration);

    public void Info(string title, string message) =>
        snackbar.Show(title, message, ControlAppearance.Info, new SymbolIcon(SymbolRegular.ArrowDownload24), TimeSpan.FromSeconds(8));
}
