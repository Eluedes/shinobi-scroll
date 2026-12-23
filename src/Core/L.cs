using System.Globalization;

namespace ShinobiScroll.Core;

/// <summary>Idioma da janela. Cada texto fica escrito nos três idiomas no lugar em que é usado: L.T("português", "inglês", "espanhol").</summary>
public static class L
{
    public static readonly string[] All = ["pt", "en", "es"];
    public static string Current { get; private set; } = "pt";
    /// <summary>O idioma que vem depois do atual, em volta: português, inglês, espanhol.</summary>
    public static string Next => All[(Array.IndexOf(All, Current) + 1) % All.Length];
    public static CultureInfo Culture { get; private set; } = CultureInfo.GetCultureInfo("pt-BR");

    /// <param name="language">Vazio usa o idioma do Windows. Um idioma sem tradução vira inglês.</param>
    public static void Use(string? language)
    {
        if (!All.Contains(language)) language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        Current = All.Contains(language) ? language! : "en";
        Culture = CultureInfo.GetCultureInfo(Current switch { "pt" => "pt-BR", "es" => "es-ES", _ => "en-US" });
    }

    public static string T(string pt, string en, string es) => Current switch { "pt" => pt, "es" => es, _ => en };
}
