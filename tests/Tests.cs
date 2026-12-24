using Xunit;
using ShinobiScroll.Core;
[assembly: CollectionBehavior(DisableTestParallelization = true)] // o idioma vale para o programa todo

/// <summary>catalogo-exemplo.json é um pedaço real do catálogo do ninscroll.app (22/12/2026), para testar sem internet.</summary>
public class CatalogTests
{
    static readonly Catalog Data = Open("catalogo-exemplo.json");
    static Catalog Open(string file) { using var f = File.OpenRead(file); return Catalog.Load(f); }
    static Entry Item(string id) => Data.Items.First(i => i.Id == id);
    static Section Part(string id, string title) => Data.Describe(Item(id)).Single(s => s.Title == title);

    [Theory]
    [InlineData("cocoon", "cocoon")]
    [InlineData("CASULO", "cocoon")]
    [InlineData("katana sangue", "blood-katana")]
    [InlineData("minério de cobre", "copper-ore")]
    [InlineData("minerio de cobre", "copper-ore")]
    public void Acha_item_em_portugues_e_ingles(string text, string id) => Assert.Equal(id, Data.SearchItems(text)[0].Id);

    [Theory]
    [InlineData("")]
    [InlineData("a")]
    [InlineData("zzzz")]
    public void Busca_vazia_ou_sem_resultado(string text) => Assert.Empty(Data.SearchItems(text));

    [Fact]
    public void Busca_de_boss_so_traz_boss_e_o_tempo()
    {
        var b = Assert.Single(Data.SearchBosses("gafuki"));
        Assert.Equal(600, b.RespawnSeconds);
        Assert.EndsWith("renasce em 10 min", Data.BossDetail(b));
        Assert.EndsWith("renasce em 15 s", Data.BossDetail(Data.Boss("kiritomo")!));
        Assert.Empty(Data.SearchBosses("cocoon"));
    }

    [Fact]
    public void Drop_mostra_chance_e_mapa()
    {
        var larva = Part("cocoon", "Quem dropa").Lines.Single(l => l.Title == "Larva");
        Assert.Equal("20%", larva.Right);
        Assert.StartsWith("Mapa: ", larva.Detail);
    }

    [Fact]
    public void Monstro_mostra_o_que_dropa_e_onde_fica()
    {
        var larva = Data.SearchMonsters("larva")[0];
        var s = Data.Describe(larva);
        Assert.Equal(["O que dropa", "Onde fica"], s.Select(x => x.Title));
        Assert.Equal(("Casulo", "20%", "cocoon"), (s[0].Lines[0].Title, s[0].Lines[0].Right, s[0].Lines[0].Item!.Id)); // o mais fácil primeiro
        Assert.NotEmpty(s[1].Lines);
        // O mapa em "Onde fica" vira link: slug do lugar + número do mapa (gameId), que viram a URL direta no ninscroll.
        Assert.Contains(s[1].Lines, l => l.Map == "leaf-village-southern-outskirts" && l.MapId == "15");
        Assert.All(s[1].Lines, l => Assert.NotEqual("", l.Title)); // o link mostra o nome do mapa
        // Boss também aparece aqui, e a linha "Quem dropa" do item abre o monstro.
        Assert.StartsWith("Boss · Nível 40", Data.Detail(Data.SearchMonsters("gafuki")[0]));
        Assert.Equal("larva", Part("cocoon", "Quem dropa").Lines.Single(l => l.Title == "Larva").Item!.Id);
    }

    [Fact]
    public void Campo_com_formato_novo_nao_derruba_o_resto()
    {
        string json = """{"entries":[{"id":"a","category":"items","name":{"pt":"Pedra","en":"Stone"},"stats":{"level":[8,20]},"links":"x","recipes":null},{"id":"b","category":"bestiary","group":"bosses","name":{"en":"Rei"},"stats":{"respawnSeconds":[8,20]}}]}""";
        var c = Catalog.Load(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json)));
        Assert.Empty(c.Describe(Assert.Single(c.SearchItems("stone"))));
        Assert.Equal(0, c.BossCount);
    }

    [Fact]
    public void Drop_sem_chance_exata() => Assert.Contains(Part("hokuto-sphere-ii", "Quem dropa").Lines, l => l.Right == "menos de 1%");

    [Fact]
    public void Craft_mostra_oficio_e_ingredientes_que_abrem()
    {
        var c = Part("blood-katana", "Craft").Lines;
        Assert.Equal(("Fūinjutsu nível 5", "100% de sucesso", "Personagem nível 50 · Precisa de bancada · Precisa desbloquear a receita"), (c[0].Title, c[0].Right, c[0].Detail));
        Assert.Equal(["1×", "60×", "50×", "40×", "1×"], c.Skip(1).Select(l => l.Right));
        Assert.All(c.Skip(1), l => Assert.NotNull(l.Item));
    }

    [Fact]
    public void Os_tres_idiomas()
    {
        try
        {
            foreach (var (language, name, title, craft, clock) in new[] { ("pt", "Katana de Sangue", "Craft", "Fūinjutsu nível 5", "Nasceu"), ("en", "Blood Katana", "Craft", "Fūinjutsu level 5", "Spawned"), ("es", "Katana de sangre", "Craft", "Fūinjutsu nivel 5", "Apareció") })
            {
                L.Use(language);
                // A busca aceita qualquer idioma, não só o da janela.
                foreach (string text in new[] { "katana de sangue", "blood katana", "katana de sangre" }) Assert.Equal(name, Data.SearchItems(text)[0].Name);
                Assert.Equal(craft, Part("blood-katana", title).Lines[0].Title);
                Assert.Equal(clock, BossTimers.Clock(new() { SpawnsUtc = DateTime.MinValue }, DateTime.UtcNow).Text);
                Assert.Equal(language == "en" ? "" : "Blood Katana", Item("blood-katana").English);
            }
            L.Use("fr");
            Assert.Contains(L.Current, L.All);
        }
        finally { L.Use("pt"); }
    }

    [Fact]
    public void Coleta_nao_se_mistura_com_outros_mapas()
    {
        Assert.NotEmpty(Part("copper-ore", "Coleta").Lines);
        Assert.DoesNotContain(Data.Describe(Item("angel-wings")), s => s.Title == "Coleta");
        Assert.NotEmpty(Part("angel-wings", "Onde conseguir").Lines);
    }

    /// <summary>Com CATALOGO apontando para o arquivo completo do site, abre todas as fichas.</summary>
    [Fact]
    public void Todas_as_fichas_abrem()
    {
        var c = Environment.GetEnvironmentVariable("CATALOGO") is { Length: > 0 } full ? Open(full) : Data;
        foreach (var i in c.Items)
        {
            Assert.All(c.Describe(i), s => Assert.All(s.Lines, l => Assert.NotEqual("", l.Title)));
            Assert.Contains(i, c.SearchItems(i.English != "" ? i.English : i.Name, 1000));
        }
        foreach (var m in c.Monsters)
        {
            Assert.All(c.Describe(m), s => Assert.All(s.Lines, l => Assert.NotEqual("", l.Title)));
            Assert.Contains(m, c.SearchMonsters(m.English != "" ? m.English : m.Name, 1000));
        }
        if (c != Data) Assert.Equal(190, c.Monsters.Count());
        if (c != Data) Assert.True(c.ItemCount > 2000 && c.BossCount == 82, c.ItemCount + " itens, " + c.BossCount + " bosses");
    }
}

public class SoundTests
{
    static short[] Samples(string id, double volume)
    {
        byte[] wav = Sounds.Wav(id, volume);
        Assert.Equal(wav.Length - 8, BitConverter.ToInt32(wav, 4));
        Assert.Equal(wav.Length - 44, BitConverter.ToInt32(wav, 40));
        var s = new short[(wav.Length - 44) / 2];
        Buffer.BlockCopy(wav, 44, s, 0, wav.Length - 44);
        return s;
    }
    static int Peak(short[] s) => s.Max(x => Math.Abs((int)x));

    [Fact]
    public void Cada_som_obedece_ao_volume_sem_estourar_nem_estalar()
    {
        foreach (string id in Sounds.All)
        {
            var loud = Samples(id, 100);
            Assert.InRange(Peak(loud), 25000, 28000);
            Assert.InRange(Peak(Samples(id, 50)), 6500, 7000);
            Assert.Equal(0, Peak(Samples(id, 0)));
            Assert.InRange(loud.Length / (double)Sounds.Rate, .5, 4);
            Assert.True(Math.Abs((int)loud[0]) < 500 && Math.Abs((int)loud[loud.Length - 1]) < 500, id);
        }
        Assert.Equal("gong", Sounds.Known("nao-existe"));
    }
}

public class TimerTests
{
    static readonly DateTime T0 = new(2026, 12, 23, 18, 0, 0, DateTimeKind.Utc);
    static BossTimers New(params string[] ids) { var t = new BossTimers([], ""); foreach (var i in ids) t.Add(i); return t; }

    [Fact]
    public void Nada_conta_antes_do_clique() => Assert.Equal(("Esperando a morte", BossState.Waiting), BossTimers.Clock(New("a").List[0], T0));

    [Theory]
    [InlineData(0, "10:00", BossState.Counting)]
    [InlineData(1, "9:59", BossState.Counting)]
    [InlineData(540, "1:00", BossState.Soon)]
    [InlineData(599.5, "0:01", BossState.Soon)]
    [InlineData(600, "Nasceu", BossState.Spawned)]
    public void Relogio(double after, string text, BossState state)
    {
        var t = New("a");
        t.Killed("a", 600, T0);
        Assert.Equal((text, state), BossTimers.Clock(t.List[0], T0.AddSeconds(after)));
    }

    [Fact]
    public void Mais_de_uma_hora()
    {
        var t = New("a");
        t.Killed("a", 7265, T0);
        Assert.Equal("2:01:05", BossTimers.Clock(t.List[0], T0).Text);
    }

    [Fact]
    public void Avisa_uma_vez_e_nao_toca_atrasado()
    {
        var t = New("a");
        t.Killed("a", 60, T0);
        Assert.False(t.TakeSpawned(T0.AddSeconds(59)));
        Assert.True(t.TakeSpawned(T0.AddSeconds(60)));
        Assert.False(t.TakeSpawned(T0.AddSeconds(61)));
        t.Killed("a", 60, T0);
        Assert.False(t.TakeSpawned(T0.AddHours(3)));
    }

    [Fact]
    public void Ordem_e_atalho()
    {
        var t = New("espera", "tarde", "cedo", "nasceu");
        Assert.Equal("espera", t.Selected);
        t.Killed("nasceu", 10, T0);
        t.Killed("cedo", 100, T0);
        t.Killed("tarde", 500, T0);
        Assert.Equal("tarde", t.Selected);
        Assert.Equal(["cedo", "tarde", "nasceu", "espera"], t.Ordered(T0.AddSeconds(20)).Select(b => b.Id));
        t.Remove("tarde");
        t.Killed("tarde", 10, T0);
        Assert.Equal(3, t.List.Count);
    }
}
