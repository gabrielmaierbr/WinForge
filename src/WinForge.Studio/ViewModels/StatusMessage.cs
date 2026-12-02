using Wpf.Ui.Controls;

namespace WinForge.Studio.ViewModels;

/// <summary>Mensagem de resultado exibida num InfoBar.</summary>
public sealed record StatusMessage(string Title, string Message, InfoBarSeverity Severity);
