namespace WinForge.Studio.Services;

/// <summary>Diálogos do sistema, isolados para os ViewModels não dependerem de janelas.</summary>
public interface IDialogService
{
    string? OpenFile(string filter, string title);

    /// <summary>Mostra "Salvar como" com confirmação nativa de sobrescrita.</summary>
    string? SaveFile(string filter, string title, string defaultFileName);

    string? OpenFolder(string title);

    bool Confirm(string title, string message);
}
