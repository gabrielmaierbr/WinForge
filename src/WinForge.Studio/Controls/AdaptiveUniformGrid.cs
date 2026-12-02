using System.Windows;
using System.Windows.Controls.Primitives;

namespace WinForge.Studio.Controls;

/// <summary>
/// UniformGrid responsivo: o número de colunas acompanha a largura disponível
/// (entre 1 e <see cref="MaxColumns"/>, cada coluna com pelo menos <see cref="MinColumnWidth"/>).
/// </summary>
public sealed class AdaptiveUniformGrid : UniformGrid
{
    public static readonly DependencyProperty MinColumnWidthProperty =
        DependencyProperty.Register(nameof(MinColumnWidth), typeof(double), typeof(AdaptiveUniformGrid),
            new FrameworkPropertyMetadata(240d, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty MaxColumnsProperty =
        DependencyProperty.Register(nameof(MaxColumns), typeof(int), typeof(AdaptiveUniformGrid),
            new FrameworkPropertyMetadata(4, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double MinColumnWidth
    {
        get => (double)GetValue(MinColumnWidthProperty);
        set => SetValue(MinColumnWidthProperty, value);
    }

    public int MaxColumns
    {
        get => (int)GetValue(MaxColumnsProperty);
        set => SetValue(MaxColumnsProperty, value);
    }

    protected override Size MeasureOverride(Size constraint)
    {
        if (!double.IsInfinity(constraint.Width) && MinColumnWidth > 0)
        {
            var columns = Math.Clamp((int)(constraint.Width / MinColumnWidth), 1, Math.Max(1, MaxColumns));
            if (Columns != columns)
            {
                Columns = columns;
            }
        }

        return base.MeasureOverride(constraint);
    }
}
