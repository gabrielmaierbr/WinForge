using System.Windows.Media;

namespace WinForge.Studio.Models;

/// <summary>Amostra de cor clicável ("#RRGGBB" e o pincel para desenhar).</summary>
public sealed record ColorSwatch(string Hex, Brush Brush);
