using Wpf.Ui.Controls;

namespace WinForge.Studio.Models;

/// <summary>Passo do fluxo do Studio exibido na página inicial.</summary>
/// <param name="Number">Ordem no fluxo; sem número para Revisar, Gerar ISO e Pendrive.</param>
/// <param name="Title">Título curto.</param>
/// <param name="Description">O que o passo faz.</param>
/// <param name="Icon">Ícone Fluent.</param>
/// <param name="PageType">Página de destino na navegação.</param>
public sealed record FlowStep(
    int? Number,
    string Title,
    string Description,
    SymbolRegular Icon,
    Type PageType);
