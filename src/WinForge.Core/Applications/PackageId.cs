using System.Text;

namespace WinForge.Core.Applications;

/// <summary>Gera IDs estáveis e seguros para pastas a partir de nomes de arquivo.</summary>
public static class PackageId
{
    public static string FromName(string name, ISet<string> taken)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(taken);
        var normalized = name.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var c in normalized)
        {
            if (char.IsAsciiLetterOrDigit(c))
            {
                sb.Append(char.ToLowerInvariant(c));
            }
            else if (c is '.' or '-' or '_' or ' ' && sb.Length > 0 && sb[^1] != '-')
            {
                sb.Append('-');
            }
        }

        var baseId = sb.ToString().Trim('-');
        if (baseId.Length == 0)
        {
            baseId = "pacote";
        }

        if (baseId.Length > 48)
        {
            baseId = baseId[..48].TrimEnd('-');
        }

        var id = baseId;
        for (var n = 2; taken.Contains(id); n++)
        {
            id = $"{baseId}-{n}";
        }

        taken.Add(id);
        return id;
    }
}
