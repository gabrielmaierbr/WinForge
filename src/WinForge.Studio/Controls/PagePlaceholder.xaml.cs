using System.Collections;
using System.Windows;
using System.Windows.Controls;

namespace WinForge.Studio.Controls;

/// <summary>
/// Conteúdo padrão das páginas ainda não implementadas. Apenas descreve o escopo;
/// não contém controles que aparentam aplicar ações (Etapa 0).
/// </summary>
public partial class PagePlaceholder : UserControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(PagePlaceholder), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty DescriptionProperty =
        DependencyProperty.Register(nameof(Description), typeof(string), typeof(PagePlaceholder), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty StageProperty =
        DependencyProperty.Register(nameof(Stage), typeof(string), typeof(PagePlaceholder), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty RequirementsProperty =
        DependencyProperty.Register(nameof(Requirements), typeof(string), typeof(PagePlaceholder), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty PlannedProperty =
        DependencyProperty.Register(nameof(Planned), typeof(IEnumerable), typeof(PagePlaceholder), new PropertyMetadata(null));

    public PagePlaceholder()
    {
        InitializeComponent();
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Description
    {
        get => (string)GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    public string Stage
    {
        get => (string)GetValue(StageProperty);
        set => SetValue(StageProperty, value);
    }

    public string Requirements
    {
        get => (string)GetValue(RequirementsProperty);
        set => SetValue(RequirementsProperty, value);
    }

    public IEnumerable? Planned
    {
        get => (IEnumerable?)GetValue(PlannedProperty);
        set => SetValue(PlannedProperty, value);
    }
}
