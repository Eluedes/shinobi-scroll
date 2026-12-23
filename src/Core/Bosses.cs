using System.Globalization;
using System.Text;

namespace NinBossTimer.Core;

public sealed class Boss
{
    public string Name { get; set; } = "";
    /// <summary>Nome em português ou outras grafias, separados por ponto e vírgula.</summary>
    public string OtherNames { get; set; } = "";
    /// <summary>Respawn em minutos. Vazio quando ainda não se sabe.</summary>
    public double? Minutes { get; set; }

    public IEnumerable<string> AllNames() =>
        OtherNames.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Prepend(Name);
}

public sealed class RespawnTimer
{
    public string Boss { get; set; } = "";
    public DateTime DiedAt { get; set; }
    public double? Minutes { get; set; }
    public bool Rang { get; set; }

    public TimeSpan? Left(DateTime now) => Minutes is { } m ? DiedAt.AddMinutes(m) - now : null;
}

public static class NameMatcher
{
    /// <summary>Acha o boss no texto lido da tela, aceitando pequenos erros de leitura.</summary>
    public static Boss? Find(string text, IEnumerable<Boss> bosses)
    {
        Boss? best = null;
        double bestScore = 0;
        var words = text.Split([' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries).Select(Normalize).Where(w => w != "").ToArray();
        foreach (var boss in bosses)
            foreach (var alias in boss.AllNames())
            {
                string a = Normalize(alias);
                if (a.Length < 3) continue;
                int n = alias.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
                for (int size = Math.Max(1, n - 1); size <= n + 1; size++)
                    for (int i = 0; i + size <= words.Length; i++)
                    {
                        string w = string.Concat(words.Skip(i).Take(size));
                        double s = 1 - Distance(w, a) / (double)Math.Max(w.Length, a.Length);
                        if (s >= 0.78 && s > bestScore) (best, bestScore) = (boss, s);
                    }
            }
        return best;
    }

    /// <summary>Nome provável quando o boss não está na lista: a linha com mais letras.</summary>
    public static string? Guess(string text)
    {
        var line = text.Split('\n').Select(l => new string(l.Where(c => char.IsLetter(c) || c is ' ' or '\'' or '-').ToArray()).Trim())
            .Select(l => string.Join(' ', l.Split(' ').Where(w => w.Length > 1 && !w.Equals("HP", StringComparison.OrdinalIgnoreCase))))
            .MaxBy(l => l.Length);
        return line is { Length: >= 3 and <= 40 } ? line : null;
    }

    /// <summary>Tira acentos, espaços e símbolos, e une letras que a leitura de tela costuma confundir.</summary>
    public static string Normalize(string s)
    {
        var sb = new StringBuilder();
        foreach (char c in s.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            char l = char.ToLowerInvariant(c) switch { 'l' or '1' or '|' or '!' => 'i', '0' => 'o', '5' => 's', var o => o };
            if (char.IsLetterOrDigit(l)) sb.Append(l);
        }
        return sb.ToString();
    }

    static int Distance(string a, string b)
    {
        var d = Enumerable.Range(0, b.Length + 1).ToArray();
        for (int i = 1; i <= a.Length; i++)
        {
            int diag = d[0];
            d[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int up = d[j];
                d[j] = Math.Min(Math.Min(d[j] + 1, d[j - 1] + 1), diag + (a[i - 1] == b[j - 1] ? 0 : 1));
                diag = up;
            }
        }
        return d[b.Length];
    }
}
