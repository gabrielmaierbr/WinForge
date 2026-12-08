using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace WinForge.Core.Localization;

/// <summary>
/// Tradução na exibição: o português é a língua do código; o dicionário leva cada texto (ou modelo com
/// <c>{0}</c>, <c>{1}</c>…) ao inglês. Texto sem tradução aparece como está.
/// </summary>
public sealed partial class Translator
{
    private static readonly string[] Separators = ["\n", " · ", "; ", " — "];
    private readonly Dictionary<string, string> _exact = new(StringComparer.Ordinal);
    private readonly List<(Regex Pattern, string Template, int Literal)> _patterns = [];
    private readonly ConcurrentDictionary<string, string> _cache = new(StringComparer.Ordinal);

    public Translator(IReadOnlyDictionary<string, string> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        foreach (var (key, value) in entries)
        {
            if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(value))
            {
                continue;
            }

            if (HoleRegex().IsMatch(key))
            {
                // Modelo sem texto fixo ("{0}: {1}") casaria com qualquer coisa.
                if (!HasLetter(HoleRegex().Replace(key, string.Empty)))
                {
                    continue;
                }

                _patterns.Add((BuildPattern(key), value, HoleRegex().Replace(key, string.Empty).Length));
            }
            else
            {
                _exact[key] = value;
            }
        }

        // Mais texto fixo primeiro: o modelo mais específico ganha.
        _patterns.Sort(static (a, b) => b.Literal.CompareTo(a.Literal));
    }

    public int Count => _exact.Count + _patterns.Count;

    /// <summary>Carrega um dicionário JSON (objeto plano texto-em-português → tradução).</summary>
    public static Translator Load(Stream json)
    {
        var entries = JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? [];
        return new Translator(entries);
    }

    public string Translate(string? text)
    {
        if (string.IsNullOrEmpty(text) || !HasLetter(text))
        {
            return text ?? string.Empty;
        }

        if (_cache.TryGetValue(text, out var cached))
        {
            return cached;
        }

        var result = TranslateCore(text, depth: 0) ?? text;
        if (_cache.Count > 20_000)
        {
            _cache.Clear();
        }

        _cache[text] = result;
        return result;
    }

    /// <summary>Tradução ou null quando nenhuma regra serve.</summary>
    private string? TranslateCore(string text, int depth)
    {
        if (_exact.TryGetValue(text, out var exact))
        {
            return exact;
        }

        // Espaços nas pontas (inclui o CR das linhas de log): traduz o miolo inteiro.
        var trimmed = text.Trim();
        if (trimmed.Length > 0 && trimmed.Length < text.Length)
        {
            var inner = TranslateCore(trimmed, depth);
            if (inner is not null)
            {
                var lead = text.Length - text.TrimStart().Length;
                return text[..lead] + inner + text[(lead + trimmed.Length)..];
            }

            return null;
        }

        // Várias linhas: cada uma por si (um modelo não pode engolir o texto inteiro).
        if (text.Contains('\n', StringComparison.Ordinal))
        {
            var lines = text.Split('\n');
            var any = false;
            for (var i = 0; i < lines.Length; i++)
            {
                var line = TranslateCore(lines[i], depth);
                if (line is not null)
                {
                    lines[i] = line;
                    any = true;
                }
            }

            return any ? string.Join('\n', lines) : null;
        }

        // Linha de log com hora ("07:40:11  ✓ …"): a hora sai antes dos modelos, senão um modelo curto
        // como "{0} de {1}" engoliria a linha inteira.
        var clock = LogClockRegex().Match(text);
        if (clock.Success && clock.Length < text.Length)
        {
            var rest = TranslateCore(text[clock.Length..], depth);
            if (rest is not null)
            {
                return text[..clock.Length] + rest;
            }
        }

        if (depth > 2)
        {
            return null;
        }

        // Partes com " · " que se traduzem todas: cada uma por si, senão um modelo curto como
        // "{0} em {1}" engoliria a linha e deixaria o resto sem tradução.
        if (text.Contains(" · ", StringComparison.Ordinal))
        {
            var pieces = text.Split(" · ");
            var translated = new string[pieces.Length];
            var all = true;
            for (var i = 0; i < pieces.Length && all; i++)
            {
                translated[i] = pieces[i].Length == 0 || !HasLetter(pieces[i]) ? pieces[i] : TranslateCore(pieces[i], depth)!;
                all = translated[i] is not null;
            }

            if (all)
            {
                return string.Join(" · ", translated);
            }
        }

        foreach (var (pattern, template, _) in _patterns)
        {
            var match = pattern.Match(text);
            if (!match.Success)
            {
                continue;
            }

            var values = new object[match.Groups.Count - 1];
            for (var i = 1; i < match.Groups.Count; i++)
            {
                var value = match.Groups[i].Value;
                values[i - 1] = TranslateCore(value, depth + 1) ?? value;
            }

            return string.Format(System.Globalization.CultureInfo.InvariantCulture, template, values);
        }

        // Hora ou contagem na frente (linhas de log: "12:30:05  → Instalando …").
        var prefix = 0;
        while (prefix < text.Length && (char.IsDigit(text[prefix]) || text[prefix] == ':' || char.IsWhiteSpace(text[prefix])))
        {
            prefix++;
        }

        if (prefix > 0 && prefix < text.Length && text[..prefix].Any(char.IsDigit))
        {
            var rest = TranslateCore(text[prefix..], depth + 1);
            if (rest is not null)
            {
                return text[..prefix] + rest;
            }
        }

        // Pontuação nas pontas ("Salvar:", "• Item", "Concluído."): traduz o miolo e devolve as pontas.
        var start = 0;
        var end = text.Length;
        while (start < end && (char.IsWhiteSpace(text[start]) || text[start] is '•' or '·'))
        {
            start++;
        }

        while (end > start && (char.IsWhiteSpace(text[end - 1]) || text[end - 1] is '.' or ':' or '…' or '!' or '?'))
        {
            end--;
        }

        if ((start > 0 || end < text.Length) && end > start)
        {
            var core = TranslateCore(text[start..end], depth + 1);
            if (core is not null)
            {
                return text[..start] + core + text[end..];
            }
        }

        foreach (var separator in Separators)
        {
            if (!text.Contains(separator, StringComparison.Ordinal))
            {
                continue;
            }

            var parts = text.Split(separator);
            var changed = false;
            for (var i = 0; i < parts.Length; i++)
            {
                var part = TranslateCore(parts[i], depth + 1);
                if (part is not null)
                {
                    parts[i] = part;
                    changed = true;
                }
            }

            return changed ? string.Join(separator, parts) : null;
        }

        return null;
    }

    private static Regex BuildPattern(string key)
    {
        var sb = new StringBuilder("^");
        var last = 0;
        var holes = HoleRegex().Matches(key);
        for (var i = 0; i < holes.Count; i++)
        {
            var hole = holes[i];
            sb.Append(Regex.Escape(key[last..hole.Index]));
            sb.Append(i == holes.Count - 1 ? "(.*)" : "(.*?)");
            last = hole.Index + hole.Length;
        }

        sb.Append(Regex.Escape(key[last..])).Append('$');
        return new Regex(sb.ToString(), RegexOptions.Singleline | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200));
    }

    private static bool HasLetter(string text)
    {
        foreach (var c in text)
        {
            if (char.IsLetter(c))
            {
                return true;
            }
        }

        return false;
    }

    [GeneratedRegex(@"^\d{1,2}:\d{2}(:\d{2})?\s+")]
    private static partial Regex LogClockRegex();

    [GeneratedRegex(@"\{\d+\}")]
    private static partial Regex HoleRegex();
}
