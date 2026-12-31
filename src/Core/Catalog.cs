using System.Globalization;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace ShinobiScroll.Core;

// Só os campos do catálogo do ninscroll.app que o programa mostra. O resto do arquivo é ignorado.
public sealed record Link(string Label, string Category, string Id, string Source, double? Chance, double? Amount, string Rate);
public sealed record Amount(string Id, double Quantity);
public sealed record Recipe(string Skill, double Level, double? CharacterLevel, double? SuccessRate, bool Workbench, bool Unlock, double Yield, double YieldMax, List<Amount> Ingredients);

public sealed class Entry
{
    public string Id { get; }
    public string Category { get; }
    /// <summary>Nomes em português, inglês e espanhol.</summary>
    public (string Pt, string En, string Es) Names { get; }
    public string Name => new[] { L.T(Names.Pt, Names.En, Names.Es), Names.En, Names.Pt }.FirstOrDefault(n => n != "") ?? Id;
    /// <summary>Nome em inglês, ou vazio quando é igual ao que já aparece.</summary>
    public string English => string.Equals(Names.En, Name, StringComparison.OrdinalIgnoreCase) ? "" : Names.En;
    public string Group { get; }
    public string Rarity { get; }
    public string? FirstPlace { get; }
    /// <summary>Número do mapa do lugar no NinScroll (gameId). Vai na URL: /map/places/&lt;id&gt;/&lt;MapId&gt;.</summary>
    public string MapId { get; }
    public double? Level { get; }
    public double? RespawnSeconds { get; }
    public double? Health { get; }
    public double? Experience { get; }
    public bool InStoryArc { get; }
    public bool Cash { get; }
    public bool Coupon { get; }
    public List<string> Aliases { get; }
    public List<string> Events { get; }
    public List<Link> Links { get; }
    public List<List<Amount>> Trades { get; }
    public Recipe? Recipe { get; }
    public string Key => Category + "/" + Id;

    /// <summary>Tipo do item no jogo (Ring, Vest, ...), vazio quando não informado.</summary>
    public string GameType { get; }
    public double? Price { get; }
    /// <summary>Atributos exigidos para usar o item (ex.: Força 60).</summary>
    public List<(string Stat, double Value)> Requirements { get; }
    /// <summary>Bônus de atributo que o item dá (ex.: +2 Fortitude).</summary>
    public List<(string Stat, double Value)> Bonuses { get; }
    /// <summary>Efeitos especiais (roubo de vida, crítico, roubo de chakra, chakra, vida).</summary>
    public List<(string Stat, double Value)> Specials { get; }
    /// <summary>Tem atributos de verdade para mostrar (não é só preço).</summary>
    public bool HasStats => Requirements.Count > 0 || Bonuses.Count > 0 || Specials.Count > 0;

    // Lê campo a campo: se o site mudar o formato de um deles, só aquele some, e o resto do catálogo continua abrindo.
    public Entry(XElement x)
    {
        (Id, Category, Group, Rarity) = (Text(x, "id"), Text(x, "category"), Text(x, "group"), Text(x, "rarity"));
        var name = x.Element("name");
        Names = (Text(name, "pt"), Text(name, "en"), Text(name, "es"));
        FirstPlace = Items(x, "points").Select(p => Text(p, "place")).FirstOrDefault();
        MapId = Items(x, "gameIds").Select(g => g.Value).FirstOrDefault(v => v != "")
             ?? Items(x, "points").Select(p => Text(p, "id")).FirstOrDefault(v => v != "")
             ?? "";
        Level = Number(x.Element("itemDetails"), "level") ?? Number(x.Element("stats"), "level");
        RespawnSeconds = Number(x.Element("stats"), "respawnSeconds");
        Health = Number(x.Element("stats"), "npcHealth");
        Experience = Number(x.Element("stats"), "npcExperience");
        InStoryArc = Items(x, "storyArcs").Any();
        var origins = x.Element("origins");
        (Cash, Coupon) = (origins?.Element("cash") != null, origins?.Element("coupon") != null);
        Events = [.. Items(origins, "event").Select(e => e.Value)];
        Aliases = [.. Items(x, "aliases").Select(e => e.Value)];
        Links = [.. Items(x, "links").Select(l => new Link(Text(l, "label"), Text(l, "category"), Text(l, "id"), Text(l, "source"), Number(l, "chance"), Number(l, "amount"), Text(l, "rate")))];
        Trades = [.. Items(x, "snowfallTrades").Select(t => Amounts(t, "costs", "quantity"))];
        GameType = Text(x, "gameType");
        var det = x.Element("itemDetails");
        Price = Number(det, "price");
        Requirements = Pairs(det?.Element("requirements"));
        Bonuses = Pairs(det?.Element("bonuses"));
        Specials = [.. new[] { "lifeStealPercent", "criticalRateBonus", "chakraStealPercent", "chakra", "hp" }
            .Select(k => (Stat: k, Value: Number(det, k))).Where(s => s.Value is > 0).Select(s => (s.Stat, s.Value!.Value))];
        if (Items(x, "recipes").FirstOrDefault() is { } r)
        {
            double min = Number(r, "yield") ?? 1;
            Recipe = new(Text(r, "skill"), Number(r, "level") ?? 0, Number(r, "characterLevel"), Number(r, "successRate"), Text(r, "workbench") == "true", Text(r, "unlock") == "true", min, Number(r, "yieldMax") ?? min, Amounts(r, "ingredients", "qty"));
        }
    }

    // Lê um objeto do JSON (ex.: bonuses, requirements) como pares atributo→número.
    static List<(string, double)> Pairs(XElement? obj) =>
        [.. (obj?.Elements() ?? []).Select(e => (e.Name.LocalName, V: double.TryParse(e.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double n) ? (double?)n : null))
            .Where(p => p.V is > 0 or < 0).Select(p => (p.Item1, p.V!.Value))];

    static IEnumerable<XElement> Items(XElement? x, string name) => x?.Element(name)?.Elements("item") ?? [];
    static List<Amount> Amounts(XElement x, string list, string quantity) => [.. Items(x, list).Select(i => new Amount(Text(i, "id"), Number(i, quantity) ?? 1))];
    static string Text(XElement? x, string name) => x?.Element(name) is { HasElements: false } e ? e.Value : "";
    static double? Number(XElement? x, string name) => double.TryParse(Text(x, name), NumberStyles.Float, CultureInfo.InvariantCulture, out double n) ? n : null;
}

/// <summary>Uma linha da ficha. Item preenchido quer dizer que a linha abre a ficha dele.</summary>
public sealed record Line(string Title, string Right = "", string Detail = "", Entry? Item = null, string Map = "", string MapId = "");
public sealed record Section(string Title, IReadOnlyList<Line> Lines);

public sealed class Catalog
{
    static string NoMap => L.T("Mapa não informado no NinScroll", "Map not listed on NinScroll", "Mapa no indicado en NinScroll");
    static string Skill(string id) => id switch
    {
        "weaving" => L.T("Tecelagem", "Weaving", "Tejido"),
        "carpentry" => L.T("Carpintaria", "Carpentry", "Carpintería"),
        "cooking" => L.T("Culinária", "Cooking", "Cocina"),
        "forging" => L.T("Forja", "Forging", "Forja"),
        "transmutation" => L.T("Transmutação", "Transmutation", "Transmutación"),
        "fuinjutsu" => "Fūinjutsu",
        "engineering" => L.T("Engenharia", "Engineering", "Ingeniería"),
        _ => id,
    };
    static string EventName(string id) => id switch
    {
        "eventHalloween" => "Halloween",
        "eventSnowfall" => L.T("Natal, Snowfall Village", "Christmas, Snowfall Village", "Navidad, Snowfall Village"),
        "eventChristmas" => L.T("Natal", "Christmas", "Navidad"),
        "eventWinter" => L.T("Inverno", "Winter", "Invierno"),
        "eventZodiac" => L.T("Zodíaco", "Zodiac", "Zodiaco"),
        "eventWar" => L.T("Guerra", "War", "Guerra"),
        "eventLevelUp" => L.T("Nível", "Level-up", "Nivel"),
        _ => id,
    };
    static string Rarity(string id) => id switch
    {
        "common" => L.T("Comum", "Common", "Común"),
        "uncommon" => L.T("Incomum", "Uncommon", "Poco común"),
        "rare" => L.T("Raro", "Rare", "Raro"),
        "unique" => L.T("Único", "Unique", "Único"),
        "enchanted" => L.T("Encantado", "Enchanted", "Encantado"),
        "legendary" => L.T("Lendário", "Legendary", "Legendario"),
        "premium" => L.T("Premium", "Premium", "Prémium"),
        "organization" => L.T("Organização", "Organization", "Organización"),
        "events" => L.T("Evento", "Event", "Evento"),
        _ => "",
    };

    static readonly string[] RarityOrder = ["common", "uncommon", "rare", "unique", "enchanted", "legendary", "premium", "organization", "events"];
    static int RarityRank(string r) { int i = Array.IndexOf(RarityOrder, r); return i < 0 ? RarityOrder.Length : i; }
    // "Raro", ou "Raro a Único" quando o mesmo item vem em várias raridades.
    string RaritySpan(IEnumerable<string> rarities)
    {
        var d = rarities.Where(r => r != "").Distinct().OrderBy(RarityRank).ToList();
        return d.Count == 0 ? "" : d.Count == 1 ? Rarity(d[0]) : Rarity(d[0]) + L.T(" a ", " to ", " a ") + Rarity(d[d.Count - 1]);
    }

    // Nome do atributo do jogo (STR/FORT/INT/AGI/CHI e os efeitos especiais).
    static string Attr(string k) => k switch
    {
        "strength" => L.T("Força", "Strength", "Fuerza"),
        "fortitude" => L.T("Fortitude", "Fortitude", "Fortaleza"),
        "agility" => L.T("Agilidade", "Agility", "Agilidad"),
        "intellect" => L.T("Intelecto", "Intellect", "Intelecto"),
        "chakra" => "Chakra",
        "hp" => L.T("Vida", "HP", "Vida"),
        "lifeStealPercent" => L.T("Roubo de vida", "Life steal", "Robo de vida"),
        "criticalRateBonus" => L.T("Crítico", "Critical rate", "Crítico"),
        "chakraStealPercent" => L.T("Roubo de chakra", "Chakra steal", "Robo de chakra"),
        _ => k,
    };

    static string ItemType(string g) => g switch
    {
        "Ring" => L.T("Anel", "Ring", "Anillo"),
        "Vest" => L.T("Colete", "Vest", "Chaleco"),
        "Shirt" => L.T("Camisa", "Shirt", "Camisa"),
        "Hat" => L.T("Chapéu", "Hat", "Sombrero"),
        "Pants" => L.T("Calça", "Pants", "Pantalón"),
        "Shoes" => L.T("Calçado", "Shoes", "Calzado"),
        "Mask" => L.T("Máscara", "Mask", "Máscara"),
        "Accessory" => L.T("Acessório", "Accessory", "Accesorio"),
        "Rod" => L.T("Vara de pesca", "Fishing rod", "Caña"),
        "Manual" => "Manual",
        "Cast" => L.T("Molde", "Cast", "Molde"),
        "Scroll" => L.T("Pergaminho", "Scroll", "Pergamino"),
        "Consumable" => L.T("Consumível", "Consumable", "Consumible"),
        _ => g,
    };

    static bool IsPercent(string k) => k is "lifeStealPercent" or "chakraStealPercent";
    static string SpecialText((string Stat, double Value) s) => IsPercent(s.Stat) ? Attr(s.Stat) + " " + Number(s.Value) + "%" : Attr(s.Stat) + " +" + Number(s.Value);

    // Linhas de atributos de um item (tipo, nível, raridade, requisitos, bônus, efeitos, preço).
    IEnumerable<Line> StatLines(Entry e)
    {
        var lines = new List<Line>();
        void Row(string s) { if (s != "") lines.Add(new Line(s)); }
        Row(Join(ItemType(e.GameType), e.Level is > 0 and { } n ? L.T("Nível ", "Level ", "Nivel ") + Number(n) : "", Rarity(e.Rarity)));
        if (e.Requirements.Count > 0) Row(L.T("Requer: ", "Requires: ", "Requiere: ") + string.Join(", ", e.Requirements.Select(r => Attr(r.Stat) + " " + Number(r.Value))));
        foreach (var b in e.Bonuses) Row("+" + Number(b.Value) + " " + Attr(b.Stat));
        foreach (var s in e.Specials) Row(SpecialText(s));
        if (e.Price is > 0 and { } p) Row(L.T("Preço: ", "Price: ", "Precio: ") + Number(p));
        return lines;
    }

    // Atributos de uma raridade (um grupo de variantes de mesmo nome e mesma raridade), SEM repetir a raridade (ela é o rótulo da aba).
    // Usa a variante mais completa como base e junta os efeitos (ex.: roubo de vida) de todas, sem duplicar linhas.
    IEnumerable<Line> GroupStatLines(List<Entry> group, string gameType)
    {
        var b = group.OrderByDescending(e => (e.GameType != "" ? 2 : 0) + e.Requirements.Count + e.Bonuses.Count + (e.Price is > 0 ? 1 : 0)).First();
        var lines = new List<Line>();
        void Row(string s) { if (s != "" && lines.All(l => l.Title != s)) lines.Add(new Line(s)); }
        Row(Join(ItemType(b.GameType != "" ? b.GameType : gameType), b.Level is > 0 and { } n ? L.T("Nível ", "Level ", "Nivel ") + Number(n) : ""));
        if (b.Requirements.Count > 0) Row(L.T("Requer: ", "Requires: ", "Requiere: ") + string.Join(", ", b.Requirements.Select(r => Attr(r.Stat) + " " + Number(r.Value))));
        foreach (var bo in b.Bonuses) Row("+" + Number(bo.Value) + " " + Attr(bo.Stat));
        foreach (var e in group) foreach (var s in e.Specials) Row(SpecialText(s));
        if (b.Price is > 0 and { } p) Row(L.T("Preço: ", "Price: ", "Precio: ") + Number(p));
        return lines;
    }

    // Todas as variantes de mesmo nome de um item (ex.: o anel Raro e o Único), ordenadas por raridade.
    List<Entry> Family(Entry item) => [.. items.Where(i => i.Entry.Name == item.Name).Select(i => i.Entry).OrderBy(e => RarityRank(e.Rarity))];

    /// <summary>Para a ficha do item: as variantes de mesmo nome agrupadas por raridade, cada grupo com o rótulo da raridade e os seus atributos,
    /// para a interface mostrar em abas. Vazio quando o item não tem variantes de mesmo nome com atributos.</summary>
    public List<(string Rarity, List<Line> Stats)> Variants(Entry item)
    {
        if (item.Category != "items") return [];
        var family = Family(item);
        if (family.Count <= 1 || !family.Any(e => e.HasStats)) return [];
        var gameType = family.Select(e => e.GameType).FirstOrDefault(g => g != "") ?? "";
        return family.GroupBy(e => e.Rarity).OrderBy(g => RarityRank(g.Key)).Select(g =>
            (Rarity(g.Key) is { Length: > 0 } r ? r : g.First().Name, GroupStatLines([.. g], gameType).ToList())).ToList();
    }

    readonly Dictionary<string, Entry> index;
    readonly List<(Entry Entry, string[] Keys)> items, bosses, monsters;

    public Catalog(IReadOnlyCollection<Entry> entries)
    {
        index = entries.GroupBy(e => e.Key).ToDictionary(g => g.Key, g => g.First());
        items = [.. entries.Where(e => e.Category == "items").Select(Keyed)];
        bosses = [.. entries.Where(e => e.Category == "bestiary" && e.Group == "bosses" && e.RespawnSeconds > 0).Select(Keyed)];
        // Invocação é técnica de jogador, não monstro do mapa.
        monsters = [.. entries.Where(e => e.Category == "bestiary" && e.Group != "summons").Select(Keyed)];
    }

    public static Catalog Load(Stream json, bool withTest = false)
    {
        using var reader = JsonReaderWriterFactory.CreateJsonReader(json, XmlDictionaryReaderQuotas.Max);
        var entries = XElement.Load(reader).Element("entries")?.Elements("item").Select(x => new Entry(x)).ToList() ?? [];
        if (entries.Count == 0) throw new InvalidDataException("o catálogo do NinScroll veio vazio");
        if (withTest) entries.Add(TestBoss());
        return new(entries);
    }

    // Boss de teste "Guima": entra SÓ quando pedido (um arquivo teste.txt ao lado do programa — ver Site). Renasce
    // em 60s para testar rapidinho os avisos por voz, sem esperar o tempo real de um boss. Nunca vai para os jogadores.
    static Entry TestBoss() => new(new XElement("item",
        new XElement("id", "guima"),
        new XElement("category", "bestiary"),
        new XElement("group", "bosses"),
        new XElement("rarity", "legendary"),
        new XElement("name", new XElement("pt", "Guima"), new XElement("en", "Guima"), new XElement("es", "Guima")),
        new XElement("stats", new XElement("respawnSeconds", "60"))));
    public static Dictionary<string, string> LoadImages(Stream json) =>
        (Dictionary<string, string>)new DataContractJsonSerializer(typeof(Dictionary<string, string>), new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true }).ReadObject(json)!;

    public int ItemCount => items.Count;
    public int BossCount => bosses.Count;
    public IEnumerable<Entry> Monsters => monsters.Select(m => m.Entry);
    public IEnumerable<Entry> Items => items.Select(i => i.Entry);
    public IEnumerable<Entry> Bosses => bosses.Select(b => b.Entry);
    public Entry? Boss(string id) => bosses.FirstOrDefault(b => b.Entry.Id == id).Entry;
    public List<Entry> SearchItems(string text, int limit = 30) => Search(items, text, limit);
    public List<Entry> SearchMonsters(string text, int limit = 30) => Search(monsters, text, limit);
    public List<Entry> SearchBosses(string text, int limit = 5) => Search(bosses, text, limit);

    static (Entry, string[]) Keyed(Entry e) => (e, [.. new[] { e.Names.Pt, e.Names.En, e.Names.Es }.Concat(e.Aliases).Select(Normalize).Where(k => k != "").Distinct()]);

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
            .OrderBy(x => x.Score).ThenBy(x => x.Entry.Name.Length).ThenBy(x => x.Entry.Name, StringComparer.Ordinal).Take(limit).Select(x => x.Entry)];
    }

    IEnumerable<(Link Link, Entry Target)> Linked(Entry e, string label, string? category = null) =>
        from l in e.Links
        where l.Label == label && (category == null || l.Category == category)
        let t = index.TryGetValue(l.Category + "/" + l.Id, out var found) ? found : null
        where t != null
        select (l, t);

    List<string> Maps(Entry e) => [.. Linked(e, "locatedIn", "places").Select(x => x.Target.Name).Distinct()];
    // Mapas como linhas clicáveis: cada uma leva o "slug" do lugar (o Id), que vira a URL do mapa no ninscroll.
    List<Line> MapLines(Entry e) => [.. Linked(e, "locatedIn", "places").Select(x => (x.Target.Name, x.Target.Id, x.Target.MapId)).Distinct().Select(m => new Line(m.Name, Map: m.Id, MapId: m.MapId))];
    static string MapText(List<string> maps, string? missing = null) => maps.Count > 0 ? L.T("Mapa: ", "Map: ", "Mapa: ") + string.Join(", ", maps) : missing ?? NoMap;

    public string BossDetail(Entry boss)
    {
        // O site usa o primeiro ponto do mapa como lugar do boss.
        string where = index.TryGetValue("places/" + boss.FirstPlace, out var p) ? p.Name : string.Join(", ", Maps(boss).Take(1));
        return Join(where, L.T("renasce em ", "respawns in ", "reaparece en ") + Duration(boss.RespawnSeconds!.Value));
    }

    static string Duration(double seconds)
    {
        var t = TimeSpan.FromSeconds(seconds);
        return t.TotalSeconds < 60 ? t.Seconds + " s" : string.Join(" ", new[] { t.TotalHours >= 1 ? (int)t.TotalHours + " h" : "", t.Minutes > 0 ? t.Minutes + " min" : "", t.Seconds > 0 ? t.Seconds + " s" : "" }.Where(s => s != ""));
    }

    static string Join(params string?[] parts) => string.Join(" · ", parts.Where(p => !string.IsNullOrEmpty(p)));
    static string Number(double n) => n.ToString("#,0.###", L.Culture);

    /// <summary>A linha de baixo do nome. Com full, a da ficha aberta, que traz mais informação.</summary>
    public string Detail(Entry e, bool full = false) => e.Category != "bestiary" ? ItemDetail(e, full) : Lines(
        Join(e.English, e.Group == "bosses" ? "Boss" : "", e.Level is > 0 and { } n ? L.T("Nível ", "Level ", "Nivel ") + Number(n) : "", e.RespawnSeconds is > 0 and { } s ? L.T("renasce em ", "respawns in ", "reaparece en ") + Duration(s) : ""),
        full ? Join(e.Health is > 0 and { } hp ? Number(hp) + L.T(" de vida", " HP", " de vida") : "", e.Experience is > 0 and { } xp ? Number(xp) + " XP" : "") : "");

    string ItemDetail(Entry item, bool level = false) =>
        Join(item.English, Rarity(item.Rarity), level && item.Level is > 0 and { } n ? L.T("Nível ", "Level ", "Nivel ") + Number(n) : "");

    static string Odds(Link l) => Join(l.Amount > 1 ? Number(l.Amount!.Value) + "×" : "", l.Chance is { } c ? Number(c) + "%" : l.Rate == "Below 1%" ? L.T("menos de 1%", "under 1%", "menos de 1%") : "");

    // O mesmo item vem no jogo em várias raridades (mesmo nome, ids diferentes). O NinScroll mostra uma linha só;
    // aqui também: juntamos as variantes de mesmo nome numa linha, com a chance da mais comum e a faixa de raridade.
    (Line Line, double Chance) DropLine(List<(Link Link, Entry Target)> group)
    {
        var best = group.OrderByDescending(x => x.Link.Chance ?? -1).First();
        bool item = best.Target.Category == "items";
        string detail = group.Count > 1 && item ? RaritySpan(group.Select(g => g.Target.Rarity))
            : item ? ItemDetail(best.Target) : L.T("Título", "Title", "Título");
        return (new Line(best.Target.Name, Odds(best.Link), detail, item ? best.Target : null), best.Link.Chance ?? -1);
    }

    List<Section> DescribeMonster(Entry monster)
    {
        var drops = Linked(monster, "drops").GroupBy(x => (x.Target.Name, x.Target.Category == "items")).Select(g => DropLine([.. g]))
            .OrderByDescending(d => d.Chance).ThenBy(d => d.Line.Title, StringComparer.Ordinal).Select(d => d.Line).ToList();
        if (drops.Count == 0) drops.Add(new(L.T("O NinScroll ainda não informa drops.", "NinScroll lists no drops yet.", "NinScroll todavía no indica objetos.")));
        var maps = MapLines(monster);
        if (maps.Count == 0) maps.Add(new(monster.InStoryArc ? L.T("Aparece em arco de história", "Appears in a story arc", "Aparece en un arco de historia") : NoMap));
        return [new(L.T("O que dropa", "Drops", "Qué suelta"), drops), new(L.T("Onde fica", "Where to find it", "Dónde está"), maps)];
    }

    public List<Section> Describe(Entry item)
    {
        if (item.Category == "bestiary") return DescribeMonster(item);
        var list = new List<Section>();
        void Add(string title, IEnumerable<Line> lines) { var l = lines.ToList(); if (l.Count > 0) list.Add(new(title, l)); }

        // Atributos: se o item vem em várias raridades de mesmo nome (ex.: anel Raro e Único), a interface mostra em abas (Variants());
        // aqui só entra a seção de atributos quando é item único.
        if (Variants(item).Count == 0 && item.HasStats) Add(L.T("Atributos", "Attributes", "Atributos"), StatLines(item));

        Line Creature((Link Link, Entry Target) x) => new(x.Target.Name + (x.Target.Group == "bosses" ? " (boss)" : ""),
            Odds(x.Link),
            Lines(x.Target.English, MapText(Maps(x.Target), x.Target.InStoryArc ? L.T("Aparece em arco de história. ", "Appears in a story arc. ", "Aparece en un arco de historia. ") + NoMap : NoMap)), x.Target.Category == "bestiary" ? x.Target : null);

        Add(L.T("Quem dropa", "Dropped by", "Quién lo suelta"), Linked(item, "droppedBy").OrderByDescending(x => x.Link.Chance ?? -1).Select(Creature));
        if (item.Recipe is { } r)
        {
            string detail = Join(r.CharacterLevel > 0 ? L.T("Personagem nível ", "Character level ", "Personaje nivel ") + Number(r.CharacterLevel!.Value) : "", r.Workbench ? L.T("Precisa de bancada", "Needs a workbench", "Necesita banco de trabajo") : "", r.Unlock ? L.T("Precisa desbloquear a receita", "Recipe must be unlocked", "Hay que desbloquear la receta") : "",
                r.YieldMax > 1 ? L.T("Rende ", "Makes ", "Produce ") + (r.Yield == r.YieldMax ? "" : Number(r.Yield) + L.T(" a ", " to ", " a ")) + Number(r.YieldMax) : "");
            Add("Craft", new[] { new Line(Skill(r.Skill) + L.T(" nível ", " level ", " nivel ") + Number(r.Level), r.SuccessRate is { } ok ? Number(ok) + L.T("% de sucesso", "% success", "% de éxito") : "", detail) }
                .Concat(r.Ingredients.Select(g => index.TryGetValue("items/" + g.Id, out var e) ? new Line(e.Name, Number(g.Quantity) + "×", ItemDetail(e), e) : new Line(g.Id, Number(g.Quantity) + "×"))));
        }
        var places = Linked(item, "locatedIn", "places").ToList();
        foreach (var (title, gathered) in new[] { (L.T("Coleta", "Gathering", "Recolección"), true), (L.T("Onde conseguir", "Where to get it", "Dónde conseguirlo"), false) })
        {
            var maps = places.Where(x => x.Link.Source == "client-resource" == gathered).Select(x => (x.Target.Name, x.Target.Id, x.Target.MapId)).Distinct().ToList();
            Add(title, maps.Select(m => new Line(m.Name, Map: m.Id, MapId: m.MapId)));
        }
        Add(L.T("Domar", "Taming", "Domar"), Linked(item, "tamedFrom").Select(Creature));
        Add(L.T("À venda", "Sold at", "A la venta"), Linked(item, "soldAt").Concat(Linked(item, "soldBy")).GroupBy(x => x.Target.Name).Select(g => g.First().Target)
            .Select(shop => new Line(shop.Name, "", MapText([.. new[] { shop }.Concat(Linked(shop, "merchant").Select(m => m.Target)).SelectMany(Maps).Distinct()]))));
        Add(L.T("Troca no Snowfall", "Snowfall trade", "Intercambio en Snowfall"), item.Trades.Select(t => new Line(string.Join(" + ", t.Select(c => Number(c.Quantity) + "× " + (index.TryGetValue("items/" + c.Id, out var e) ? e.Name : c.Id))))));
        var other = new List<string>();
        if (item.Group == "fishGroup") other.Add(L.T("Pesca. O NinScroll não informa o mapa.", "Fishing. NinScroll does not list the map.", "Pesca. NinScroll no indica el mapa."));
        if (item.Cash) other.Add(L.T("Loja de NC", "NC shop", "Tienda de NC"));
        if (item.Coupon) other.Add(L.T("Loja de Cupom de Evento", "Event Coupon shop", "Tienda de Cupón de Evento"));
        other.AddRange(item.Events.Select(e => L.T("Evento: ", "Event: ", "Evento: ") + EventName(e)));
        Add(L.T("Outras origens", "Other sources", "Otros orígenes"), other.Select(o => new Line(o)));
        return list;
    }
    static string Lines(params string[] parts) => string.Join("\n", parts.Where(p => p != ""));
}
