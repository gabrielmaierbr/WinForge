using System.Text;

namespace WinForge.Core.Applications;

/// <summary>
/// Converte a linha de argumentos digitada pelo usuário em lista (aspas agrupam) e volta.
/// A lista é passada ao processo por ArgumentList; nunca vai para um shell.
/// </summary>
public static class ArgumentLine
{
    public static IReadOnlyList<string> Split(string? line)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(line))
        {
            return result;
        }

        var current = new StringBuilder();
        var inQuotes = false;
        var hasToken = false;
        foreach (var c in line)
        {
            if (c == '"')
            {
                inQuotes = !inQuotes;
                hasToken = true;
            }
            else if (char.IsWhiteSpace(c) && !inQuotes)
            {
                if (hasToken)
                {
                    result.Add(current.ToString());
                    current.Clear();
                    hasToken = false;
                }
            }
            else
            {
                current.Append(c);
                hasToken = true;
            }
        }

        if (hasToken)
        {
            result.Add(current.ToString());
        }

        return result;
    }

    public static string Join(IEnumerable<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        return string.Join(' ', arguments.Select(static a =>
            a.Length == 0 || a.Any(char.IsWhiteSpace) ? "\"" + a + "\"" : a));
    }
}
