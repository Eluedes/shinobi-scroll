using System.Globalization;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace NinAuxiliar.Core;

// Só os campos do catálogo do ninscroll.app que o programa mostra. O resto do arquivo é ignorado.
public sealed record Link(string Label, string Category, string Id, string Source, double? Chance, double? Amount, string Rate);
public sealed record Amount(string Id, double Quantity);
public sealed record Recipe(string Skill, double Level, double? CharacterLevel, double? SuccessRate, bool Workbench, bool Unlock, double Yield, double YieldMax, List<Amount> Ingredients);

public sealed class Entry
{
    public string Id { get; }
    public string Category { get; }
    public string Name { get; }
    /// <summary>Nome em inglês, ou vazio quando é igual ao nome em português.</summary>
    public string English { get; }
    public string Group { get; }
    public string Rarity { get; }
    public string? FirstPlace { get; }
    public double? Level { get; }
    public double? RespawnSeconds { get; }
    public bool InStoryArc { get; }
    public bool Cash { get; }
    public bool Coupon { get; }
    public List<string> Aliases { get; }
    public List<string> Events { get; }
    public List<Link> Links { get; }
    public List<List<Amount>> Trades { get; }
    public Recipe? Recipe { get; }
    public string Key => Category + "/" + Id;

    // Lê campo a campo: se o site mudar o formato de um deles, só aquele some, e o resto do catálogo continua abrindo.
    public Entry(XElement x)
    {
        (Id, Category, Group, Rarity) = (Text(x, "id"), Text(x, "category"), Text(x, "group"), Text(x, "rarity"));
        string pt = Text(x.Element("name"), "pt"), en = Text(x.Element("name"), "en");
        Name = pt != "" ? pt : en != "" ? en : Id;
        English = en != Name ? en : "";
        FirstPlace = Items(x, "points").Select(p => Text(p, "place")).FirstOrDefault();
        Level = Number(x.Element("itemDetails"), "level") ?? Number(x.Element("stats"), "level");
        RespawnSeconds = Number(x.Element("stats"), "respawnSeconds");
        InStoryArc = Items(x, "storyArcs").Any();
        var origins = x.Element("origins");
        (Cash, Coupon) = (origins?.Element("cash") != null, origins?.Element("coupon") != null);
        Events = [.. Items(origins, "event").Select(e => e.Value)];
        Aliases = [.. Items(x, "aliases").Select(e => e.Value)];
        Links = [.. Items(x, "links").Select(l => new Link(Text(l, "label"), Text(l, "category"), Text(l, "id"), Text(l, "source"), Number(l, "chance"), Number(l, "amount"), Text(l, "rate")))];
        Trades = [.. Items(x, "snowfallTrades").Select(t => Amounts(t, "costs", "quantity"))];
        if (Items(x, "recipes").FirstOrDefault() is { } r)
        {
            double min = Number(r, "yield") ?? 1;
            Recipe = new(Text(r, "skill"), Number(r, "level") ?? 0, Number(r, "characterLevel"), Number(r, "successRate"), Text(r, "workbench") == "true", Text(r, "unlock") == "true", min, Number(r, "yieldMax") ?? min, Amounts(r, "ingredients", "qty"));
        }
    }

    static IEnumerable<XElement> Items(XElement? x, string name) => x?.Element(name)?.Elements("item") ?? [];
    static List<Amount> Amounts(XElement x, string list, string quantity) => [.. Items(x, list).Select(i => new Amount(Text(i, "id"), Number(i, quantity) ?? 1))];
    static string Text(XElement? x, string name) => x?.Element(name) is { HasElements: false } e ? e.Value : "";
    static double? Number(XElement? x, string name) => double.TryParse(Text(x, name), NumberStyles.Float, CultureInfo.InvariantCulture, out double n) ? n : null;
}

/// <summary>Uma linha da ficha do item. Item preenchido quer dizer que a linha abre a ficha dele.</summary>
public sealed record Line(string Title, string Right = "", string Detail = "", Entry? Item = null);
public sealed record Section(string Title, IReadOnlyList<Line> Lines);

public sealed class Catalog
{
    const string NoMap = "Mapa não informado no NinScroll";
    static readonly Dictionary<string, string> Skills = new() { ["weaving"] = "Tecelagem", ["carpentry"] = "Carpintaria", ["cooking"] = "Culinária", ["forging"] = "Forja", ["transmutation"] = "Transmutação", ["fuinjutsu"] = "Fūinjutsu", ["engineering"] = "Engenharia" };
    static readonly Dictionary<string, string> EventNames = new() { ["eventHalloween"] = "Halloween", ["eventSnowfall"] = "Natal, Snowfall Village", ["eventChristmas"] = "Natal", ["eventWinter"] = "Inverno", ["eventZodiac"] = "Zodíaco", ["eventWar"] = "Guerra", ["eventLevelUp"] = "Level Up" };
    static readonly Dictionary<string, string> Rarities = new() { ["common"] = "Comum", ["uncommon"] = "Incomum", ["rare"] = "Raro", ["unique"] = "Único", ["enchanted"] = "Encantado", ["legendary"] = "Lendário", ["premium"] = "Premium", ["organization"] = "Organização", ["events"] = "Evento" };
    static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    readonly Dictionary<string, Entry> index;
    readonly List<(Entry Entry, string[] Keys)> items, bosses;

    public Catalog(IReadOnlyCollection<Entry> entries)
    {
        index = entries.GroupBy(e => e.Key).ToDictionary(g => g.Key, g => g.First());
        items = [.. entries.Where(e => e.Category == "items").Select(Keyed)];
        bosses = [.. entries.Where(e => e.Category == "bestiary" && e.Group == "bosses" && e.RespawnSeconds > 0).Select(Keyed)];
    }

    public static Catalog Load(Stream json)
    {
        using var reader = JsonReaderWriterFactory.CreateJsonReader(json, XmlDictionaryReaderQuotas.Max);
        var entries = XElement.Load(reader).Element("entries")?.Elements("item").Select(x => new Entry(x)).ToList() ?? [];
        return entries.Count > 0 ? new(entries) : throw new InvalidDataException("o catálogo do NinScroll veio vazio");
    }
    public static Dictionary<string, string> LoadImages(Stream json) =>
        (Dictionary<string, string>)new DataContractJsonSerializer(typeof(Dictionary<string, string>), new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true }).ReadObject(json)!;

    public int ItemCount => items.Count;
    public int BossCount => bosses.Count;
    public IEnumerable<Entry> Items => items.Select(i => i.Entry);
    public Entry? Boss(string id) => bosses.FirstOrDefault(b => b.Entry.Id == id).Entry;
    public List<Entry> SearchItems(string text, int limit = 30) => Search(items, text, limit);
    public List<Entry> SearchBosses(string text, int limit = 5) => Search(bosses, text, limit);

    static (Entry, string[]) Keyed(Entry e) => (e, [.. new[] { e.Name, e.English }.Concat(e.Aliases).Select(Normalize).Where(k => k != "").Distinct()]);

    public static string Normalize(string s)
    {
        var sb = new StringBuilder();
        foreach (char c in s.Normalize(NormalizationForm.FormD).ToLowerInvariant())
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (c is >= 'a' and <= 'z' or >= '0' and <= '9') sb.Append(c);
            else if (sb.Length > 0 && sb[sb.Length - 1] != ' ') sb.Append(' ');
        }
        return sb.ToString().Trim();
    }

    static List<Entry> Search(List<(Entry Entry, string[] Keys)> list, string text, int limit)
    {
        string q = Normalize(text);
        if (q.Length < 2) return [];
        var words = q.Split(' ');
        // 0 = nome igual, 1 = começa com o texto, 2 = uma palavra começa com ele, 3 = contém todas as palavras
        int Score(string k) => k == q ? 0 : k.StartsWith(q, StringComparison.Ordinal) ? 1 : (" " + k).Contains(" " + q) ? 2 : words.All(k.Contains) ? 3 : 9;
        return [.. list.Select(i => (i.Entry, i.Keys, Score: i.Keys.Min(Score))).Where(x => x.Score < 9)
            .OrderBy(x => x.Score).ThenBy(x => x.Keys[0].Length).ThenBy(x => x.Keys[0], StringComparer.Ordinal).Take(limit).Select(x => x.Entry)];
    }

    IEnumerable<(Link Link, Entry Target)> Linked(Entry e, string label, string? category = null) =>
        from l in e.Links
        where l.Label == label && (category == null || l.Category == category)
        let t = index.TryGetValue(l.Category + "/" + l.Id, out var found) ? found : null
        where t != null
        select (l, t);

    List<string> Maps(Entry e) => [.. Linked(e, "locatedIn", "places").Select(x => x.Target.Name).Distinct()];
    static string MapText(List<string> maps, string missing = NoMap) => maps.Count > 0 ? "Mapa: " + string.Join(", ", maps) : missing;

    public string BossDetail(Entry boss)
    {
        // O site usa o primeiro ponto do mapa como lugar do boss.
        string where = index.TryGetValue("places/" + boss.FirstPlace, out var p) ? p.Name : string.Join(", ", Maps(boss).Take(1));
        return Join(where, "renasce em " + Duration(boss.RespawnSeconds!.Value));
    }

    static string Duration(double seconds)
    {
        var t = TimeSpan.FromSeconds(seconds);
        return t.TotalSeconds < 60 ? t.Seconds + " s" : string.Join(" ", new[] { t.TotalHours >= 1 ? (int)t.TotalHours + " h" : "", t.Minutes > 0 ? t.Minutes + " min" : "", t.Seconds > 0 ? t.Seconds + " s" : "" }.Where(s => s != ""));
    }

    static string Join(params string?[] parts) => string.Join(" · ", parts.Where(p => !string.IsNullOrEmpty(p)));
    static string Number(double n) => n.ToString("#,0.###", Br);

    public string ItemDetail(Entry item, bool level = false) =>
        Join(item.English, Rarities.TryGetValue(item.Rarity, out var r) ? r : "", level && item.Level is > 0 and { } n ? "Nível " + Number(n) : "");

    public List<Section> Describe(Entry item)
    {
        var list = new List<Section>();
        void Add(string title, IEnumerable<Line> lines) { var l = lines.ToList(); if (l.Count > 0) list.Add(new(title, l)); }

        Line Creature((Link Link, Entry Target) x) => new(x.Target.Name + (x.Target.Group == "bosses" ? " (boss)" : ""),
            Join(x.Link.Amount > 1 ? Number(x.Link.Amount!.Value) + "×" : "", x.Link.Chance is { } c ? Number(c) + "%" : x.Link.Rate == "Below 1%" ? "menos de 1%" : ""),
            Lines(x.Target.English, MapText(Maps(x.Target), x.Target.InStoryArc ? "Aparece em arco de história. " + NoMap : NoMap)));

        Add("Quem dropa", Linked(item, "droppedBy").OrderByDescending(x => x.Link.Chance ?? -1).Select(Creature));
        if (item.Recipe is { } r)
        {
            string detail = Join(r.CharacterLevel > 0 ? "Personagem nível " + Number(r.CharacterLevel!.Value) : "", r.Workbench ? "Precisa de bancada" : "", r.Unlock ? "Precisa desbloquear a receita" : "",
                r.YieldMax > 1 ? "Rende " + (r.Yield == r.YieldMax ? "" : Number(r.Yield) + " a ") + Number(r.YieldMax) : "");
            Add("Craft", new[] { new Line((Skills.TryGetValue(r.Skill, out var s) ? s : r.Skill) + " nível " + Number(r.Level), r.SuccessRate is { } ok ? Number(ok) + "% de sucesso" : "", detail) }
                .Concat(r.Ingredients.Select(g => index.TryGetValue("items/" + g.Id, out var e) ? new Line(e.Name, Number(g.Quantity) + "×", ItemDetail(e), e) : new Line(g.Id, Number(g.Quantity) + "×"))));
        }
        var places = Linked(item, "locatedIn", "places").ToList();
        foreach (var (title, gathered) in new[] { ("Coleta", true), ("Onde conseguir", false) })
        {
            var maps = places.Where(x => x.Link.Source == "client-resource" == gathered).Select(x => x.Target.Name).Distinct().ToList();
            Add(title, maps.Select(m => new Line(m)));
        }
        Add("Domar", Linked(item, "tamedFrom").Select(Creature));
        Add("À venda", Linked(item, "soldAt").Concat(Linked(item, "soldBy")).GroupBy(x => x.Target.Name).Select(g => g.First().Target)
            .Select(shop => new Line(shop.Name, "", MapText([.. new[] { shop }.Concat(Linked(shop, "merchant").Select(m => m.Target)).SelectMany(Maps).Distinct()]))));
        Add("Troca no Snowfall", item.Trades.Select(t => new Line(string.Join(" + ", t.Select(c => Number(c.Quantity) + "× " + (index.TryGetValue("items/" + c.Id, out var e) ? e.Name : c.Id))))));
        var other = new List<string>();
        if (item.Group == "fishGroup") other.Add("Pesca. O NinScroll não informa o mapa.");
        if (item.Cash) other.Add("Loja de NC");
        if (item.Coupon) other.Add("Loja de Cupom de Evento");
        other.AddRange(item.Events.Select(e => "Evento: " + (EventNames.TryGetValue(e, out var n) ? n : e)));
        Add("Outras origens", other.Select(o => new Line(o)));
        return list;
    }
    static string Lines(params string[] parts) => string.Join("\n", parts.Where(p => p != ""));
}
