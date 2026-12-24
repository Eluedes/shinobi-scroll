using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Windows;
using System.Windows.Media;

namespace ShinobiScroll;

/// <summary>
/// Tema sazonal controlado à distância, SEM a pessoa baixar nada. Ao abrir, o programa lê um
/// arquivinho "tema.json" (primeiro ao lado do exe, para testar; senão o do repositório) que diz
/// QUAIS CORES usar e até quando. Fora da validade, ou sem conseguir ler, fica o visual padrão.
///
/// O motor aqui é genérico e NÃO conhece nenhum tema por nome: ele só aplica o que vier no arquivo.
/// As cores de cada tema (Natal, Ano Novo…) ficam no próprio tema.json, não no código — assim quem
/// usar o código-fonte não leva os nossos temas, mas pode criar o seu, montando um tema.json.
///
/// Formato (todos os campos opcionais, menos quando quiser cor):
///   {
///     "nome": "Natal",         // só para referência
///     "cor":  "#D64541",       // cor dos botões (o resto do visual — madeira, verde, dourado — fica)
///     "neve": true,            // flocos caindo na janela
///     "fogos": true,           // fogos de artifício subindo e estourando (com o ano)
///     "emoji": "❄",            // enfeite ao lado do título
///     "de":   "2026-12-01",    // opcional: só liga a partir dessa data
///     "ate":  "2027-01-06"     // opcional: depois dessa data, volta ao padrão sozinho
///   }
/// Com "de" e "ate" o tema liga e desliga sozinho no período — pode deixar os dois já prontos no repositório.
///
/// Para TROCAR o tema de todo mundo: editar o tema.json no GitHub (a troca aparece na próxima vez que a
/// pessoa abre o programa). Para VOLTAR AO PADRÃO: apagar o tema.json do repositório, ou deixá-lo como
/// {"nome":"padrao"} (sem "cor"/"neve"), ou pôr uma data "ate" já passada. Nunca lança: falha = padrão.
/// </summary>
static class Tema
{
    const string Url = "https://raw.githubusercontent.com/Eluedes/shinobi-scroll/main/tema.json";
    static readonly string CacheFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ShinobiScroll", "tema.json");

    /// <summary>True quando o tema pede flocos de neve (a janela usa isso para os enfeites).</summary>
    public static bool Neve { get; private set; }

    /// <summary>True quando o tema pede fogos de artifício (foguete subindo e estourando, com o ano).</summary>
    public static bool Fogos { get; private set; }

    /// <summary>Enfeite para o título (ex.: "❄"), ou vazio quando o tema não pede nenhum.</summary>
    public static string Emoji { get; private set; } = "";

    /// <summary>Lê o tema e, quando houver, troca as cores no dicionário. Chamar ANTES de montar a janela.</summary>
    public static void Aplicar(ResourceDictionary res)
    {
        try
        {
            if (Ativo() is not { } info) return; // sem tema / expirado / falha → visual padrão
            Neve = info.neve ?? false;
            Fogos = info.fogos ?? false;
            Emoji = (info.emoji ?? "").Trim();
            if (!string.IsNullOrWhiteSpace(info.cor) && Parse(info.cor!) is { } c)
            {
                // Mantém a base de madeira, o verde e o dourado; só repinta os botões na cor do tema.
                res["Leaf"] = Grad(c, Mul(c, 0.78));
                res["LeafOver"] = Grad(Mul(c, 1.14), c);
            }
        }
        catch (Exception) { }
    }

    // Devolve os dados do tema ativo, ou null quando é padrão / expirou / não deu para ler.
    static Info? Ativo()
    {
        string? texto = Ler();
        if (texto == null) return null;
        try
        {
            using var s = new MemoryStream(Encoding.UTF8.GetBytes(texto));
            var info = (Info)new DataContractJsonSerializer(typeof(Info)).ReadObject(s)!;
            // Pode ser UM tema só (campos no topo) ou uma LISTA "temas" com vários, cada um com seu período.
            // Com a lista, você deixa Natal e Ano Novo prontos de uma vez e eles se revezam sozinhos pela data.
            if (info.temas is { Length: > 0 } lista)
                return lista.FirstOrDefault(NoPeriodo);
            return NoPeriodo(info) ? info : null;
        }
        catch (Exception) { return null; }
    }

    // 1) arquivo ao lado do exe (para testar); 2) busca no repositório (rápido) e guarda; 3) última cópia guardada.
    static string? Ler()
    {
        try
        {
            string local = Path.Combine(AppContext.BaseDirectory, "tema.json");
            if (File.Exists(local)) return File.ReadAllText(local);
        }
        catch (Exception) { }
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
            http.DefaultRequestHeaders.Add("User-Agent", "ShinobiScroll");
            string texto = http.GetStringAsync(Url).GetAwaiter().GetResult();
            try { Directory.CreateDirectory(Path.GetDirectoryName(CacheFile)!); File.WriteAllText(CacheFile, texto); }
            catch (Exception) { }
            return texto;
        }
        catch (Exception) { }
        try { if (File.Exists(CacheFile)) return File.ReadAllText(CacheFile); } catch (Exception) { }
        return null;
    }

    // Um tema vale hoje quando NÃO está desligado ("ativo": false) e a data de hoje está dentro de [de, ate]
    // (qualquer uma das datas pode faltar: sem "de" já vale; sem "ate" não expira).
    static bool NoPeriodo(Info t)
    {
        if (t.ativo == false) return false;
        var hoje = DateTime.UtcNow.Date;
        if (Data(t.de) is { } de && hoje < de) return false;   // ainda não começou
        if (Data(t.ate) is { } ate && hoje > ate) return false; // já terminou
        return true;
    }

    // Lê uma data "yyyy-MM-dd" (ou null se vazia/inválida), sempre comparada pela data em UTC.
    static DateTime? Data(string? txt)
    {
        if (!string.IsNullOrWhiteSpace(txt)
            && DateTime.TryParse(txt, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var d))
            return d.Date;
        return null;
    }

    static Color? Parse(string hex)
    {
        try { return (Color)ColorConverter.ConvertFromString(hex.Trim()); } catch (Exception) { return null; }
    }

    // Clareia (fator > 1) ou escurece (fator < 1) uma cor, para montar o gradiente do botão a partir de uma só cor.
    static Color Mul(Color c, double f) => Color.FromRgb(Byte(c.R * f), Byte(c.G * f), Byte(c.B * f));
    static byte Byte(double v) => (byte)Math.Max(0, Math.Min(255, Math.Round(v)));

    static LinearGradientBrush Grad(Color topo, Color baixo)
    {
        var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        g.GradientStops.Add(new GradientStop(topo, 0));
        g.GradientStops.Add(new GradientStop(baixo, 1));
        g.Freeze();
        return g;
    }

    [DataContract]
    sealed class Info
    {
        // Preenchidos pelo DataContractJsonSerializer (reflexão), por isso o CS0649 não se aplica.
#pragma warning disable CS0649
        [DataMember] public string? nome;
        [DataMember] public bool? ativo;
        [DataMember] public string? cor;
        [DataMember] public bool? neve;
        [DataMember] public bool? fogos;
        [DataMember] public string? emoji;
        [DataMember] public string? de;
        [DataMember] public string? ate;
        [DataMember] public Info[]? temas; // opcional: vários temas, cada um com seu período (de/ate) — revezam sozinhos
#pragma warning restore CS0649
    }
}
