using System.Windows;
using System.Windows.Controls;
using WinForge.Studio.Views;
using Wpf.Ui.Controls;
using Button = System.Windows.Controls.Button;

namespace WinForge.Studio.Controls;

/// <summary>
/// Moldura padrão de todas as telas: mesma largura máxima, título, espaço fixo do
/// subtítulo (mesmo vazio) e botão "Próxima etapa"/"Finalizar" no rodapé.
/// </summary>
public class PageShell : ContentControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(PageShell), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty SubtitleProperty =
        DependencyProperty.Register(nameof(Subtitle), typeof(string), typeof(PageShell), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty NextPageTypeProperty =
        DependencyProperty.Register(nameof(NextPageType), typeof(Type), typeof(PageShell), new PropertyMetadata(null));

    public static readonly DependencyProperty PreviousPageTypeProperty =
        DependencyProperty.Register(nameof(PreviousPageType), typeof(Type), typeof(PageShell), new PropertyMetadata(null));

    public static readonly DependencyProperty NextLabelProperty =
        DependencyProperty.Register(nameof(NextLabel), typeof(string), typeof(PageShell), new PropertyMetadata("Próxima etapa"));

    public static readonly DependencyProperty IsFinalProperty =
        DependencyProperty.Register(nameof(IsFinal), typeof(bool), typeof(PageShell), new PropertyMetadata(false));

    /// <summary>Mostra o escudo do UAC ao lado do título: a tela faz algo que pede administrador.</summary>
    public static readonly DependencyProperty RequiresAdminProperty =
        DependencyProperty.Register(nameof(RequiresAdmin), typeof(bool), typeof(PageShell), new PropertyMetadata(false));

    public bool RequiresAdmin
    {
        get => (bool)GetValue(RequiresAdminProperty);
        set => SetValue(RequiresAdminProperty, value);
    }

    /// <summary>Mostra o indicador de carregamento no canto superior direito da página.</summary>
    public static readonly DependencyProperty IsBusyProperty =
        DependencyProperty.Register(nameof(IsBusy), typeof(bool), typeof(PageShell), new PropertyMetadata(false));

    public bool IsBusy
    {
        get => (bool)GetValue(IsBusyProperty);
        set => SetValue(IsBusyProperty, value);
    }

    /// <summary>A página está terminando o que precisa antes de avançar: "Próxima etapa" travado.</summary>
    public static readonly DependencyProperty IsAdvancingProperty =
        DependencyProperty.Register(nameof(IsAdvancing), typeof(bool), typeof(PageShell), new PropertyMetadata(false));

    public bool IsAdvancing
    {
        get => (bool)GetValue(IsAdvancingProperty);
        set => SetValue(IsAdvancingProperty, value);
    }

    private Button? _nextButton;
    private Button? _previousButton;

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Subtitle
    {
        get => (string)GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }

    /// <summary>Página aberta pelo botão do rodapé. Nulo esconde o rodapé.</summary>
    public Type? NextPageType
    {
        get => (Type?)GetValue(NextPageTypeProperty);
        set => SetValue(NextPageTypeProperty, value);
    }

    /// <summary>Etapa anterior (botão à esquerda do rodapé). Nulo esconde o botão.</summary>
    public Type? PreviousPageType
    {
        get => (Type?)GetValue(PreviousPageTypeProperty);
        set => SetValue(PreviousPageTypeProperty, value);
    }

    public string NextLabel
    {
        get => (string)GetValue(NextLabelProperty);
        set => SetValue(NextLabelProperty, value);
    }

    /// <summary>Último passo de configuração: botão "Finalizar".</summary>
    public bool IsFinal
    {
        get => (bool)GetValue(IsFinalProperty);
        set => SetValue(IsFinalProperty, value);
    }

    /// <summary>Ícone do botão da etapa (padrão: seta). Ex.: download quando o botão vira "Baixar tudo".</summary>
    public static readonly DependencyProperty NextSymbolProperty =
        DependencyProperty.Register(nameof(NextSymbol), typeof(SymbolRegular), typeof(PageShell), new PropertyMetadata(SymbolRegular.ArrowRight24));

    public SymbolRegular NextSymbol
    {
        get => (SymbolRegular)GetValue(NextSymbolProperty);
        set => SetValue(NextSymbolProperty, value);
    }

    /// <summary>Conteúdo no rodapé, entre "Anterior" e o botão da etapa (ex.: progresso dos downloads).</summary>
    public static readonly DependencyProperty FooterContentProperty =
        DependencyProperty.Register(nameof(FooterContent), typeof(object), typeof(PageShell), new PropertyMetadata(null));

    public object? FooterContent
    {
        get => GetValue(FooterContentProperty);
        set => SetValue(FooterContentProperty, value);
    }

    public override void OnApplyTemplate()
    {
        if (_nextButton is not null)
        {
            _nextButton.Click -= OnNextClick;
        }

        if (_previousButton is not null)
        {
            _previousButton.Click -= OnPreviousClick;
        }

        base.OnApplyTemplate();
        _nextButton = GetTemplateChild("PART_Next") as Button;
        _previousButton = GetTemplateChild("PART_Previous") as Button;
        if (_nextButton is not null)
        {
            _nextButton.Click += OnNextClick;
        }

        if (_previousButton is not null)
        {
            _previousButton.Click += OnPreviousClick;
        }
    }

    private async void OnNextClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is IPageNextGuard guard)
        {
            // Botão travado enquanto a página termina o que precisa (ex.: downloads); avança só se der certo.
            IsAdvancing = true;
            try
            {
                if (!await guard.BeforeNextAsync().ConfigureAwait(true))
                {
                    return;
                }
            }
            finally
            {
                IsAdvancing = false;
            }
        }

        Go(NextPageType);
    }

    private void OnPreviousClick(object sender, RoutedEventArgs e) => Go(PreviousPageType);

    private void Go(Type? pageType)
    {
        if (pageType is not null && Window.GetWindow(this) is MainWindow window)
        {
            window.NavigateTo(pageType);
        }
    }
}
