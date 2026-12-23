using NinBossTimer.Core;
using Xunit;

public class CoreTests
{
    static readonly Boss[] Bosses = [new() { Name = "Chei" }, new() { Name = "Rat Kage" }, new() { Name = "Dark Monkey King", OtherNames = "Rei Macaco Negro" }, new() { Name = "Guren" }, new() { Name = "Gafuki" }];

    // Área marcada de 500x60: fundo de mapa com ruído, barra de 460x20 com moldura e números brancos por cima.
    static Pixels Scene(double hp, bool bar = true, int seed = 1)
    {
        var r = new Random(seed);
        var d = new byte[500 * 60 * 4];
        void Set(int x, int y, int R, int G, int B) { int i = (y * 500 + x) * 4; d[i] = (byte)B; d[i + 1] = (byte)G; d[i + 2] = (byte)R; d[i + 3] = 255; }
        for (int y = 0; y < 60; y++) for (int x = 0; x < 500; x++) Set(x, y, 80 + r.Next(20), 100 + r.Next(20), 60 + r.Next(20));
        if (bar)
            for (int y = 30; y < 50; y++) for (int x = 20; x < 480; x++)
            {
                bool text = x is > 200 and < 280 && x % 9 < 3 && y is > 34 and < 46;
                if (text) Set(x, y, 255, 255, 255);
                else if (x < 20 + 460 * hp) Set(x, y, 210 - (y - 30), 30 + r.Next(10), 35);
                else Set(x, y, 40, 20, 20);
            }
        return new(d, 500, 60);
    }

    [Theory]
    [InlineData(1.0)] [InlineData(0.7)] [InlineData(0.5)] [InlineData(0.2)] [InlineData(0.03)] [InlineData(0.0)]
    public void ReadsFill(double hp)
    {
        var spec = BarReader.Calibrate(Scene(1))!;
        Assert.InRange(BarReader.Fill(Scene(hp, seed: 7), spec), hp - 0.03, hp + 0.03);
    }

    [Fact] public void NoBarReadsZero() => Assert.Equal(0, BarReader.Fill(Scene(0, false, 3), BarReader.Calibrate(Scene(1))!));
    [Fact] public void CalibrationFailsWithoutBar() => Assert.Null(BarReader.Calibrate(Scene(0, false)));

    static List<FightEvent> Run(params (double Seconds, double From, double To)[] steps)
    {
        var det = new DeathDetector();
        var now = new DateTime(2026, 1, 1);
        var list = new List<FightEvent>();
        foreach (var (sec, a, b) in steps)
            for (double t = 0; t < sec; t += 0.15, now = now.AddSeconds(0.15))
                if (det.Feed(now, a + (b - a) * t / sec) is { } e) list.Add(e);
        return list;
    }

    [Fact] public void EmptyBarIsKill() => Assert.Equal(FightResult.Killed, Assert.Single(Run((10, 1, 0), (3, 0, 0))).Result);
    [Fact] public void LastHitFrom20IsKill() => Assert.Equal(FightResult.Killed, Assert.Single(Run((8, 1, .2), (3, 0, 0))).Result);
    [Fact] public void LeavingAt70IsUnsure() => Assert.Equal(FightResult.Unsure, Assert.Single(Run((4, 1, .7), (3, 0, 0))).Result);
    [Fact] public void BriefCoverIsIgnored() => Assert.Empty(Run((4, 1, .1), (0.9, 0, 0), (2, .1, .1)));
    [Fact] public void FlashIsIgnored() => Assert.Empty(Run((0.4, .2, .1), (5, 0, 0)));
    [Fact] public void TwoFightsGiveTwoKills() => Assert.Equal(2, Run((5, 1, 0), (5, 0, 0), (5, 1, 0), (3, 0, 0)).Count);

    [Fact]
    public void KillTimeIsWhenBarVanished()
    {
        var e = Assert.Single(Run((6, 1, .1), (3, 0, 0)));
        Assert.InRange((e.At - new DateTime(2026, 1, 1)).TotalSeconds, 5.8, 6.3);
    }

    [Fact]
    public void PauseDoesNotKill()
    {
        var det = new DeathDetector();
        var t = new DateTime(2026, 1, 1);
        for (int i = 0; i < 20; i++) det.Feed(t.AddSeconds(i * .15), .1);
        det.Feed(t.AddSeconds(3), 0);
        det.Pause();
        Assert.Null(det.Feed(t.AddSeconds(60), .1));
    }

    [Theory]
    [InlineData("Chei", "Chei")] [InlineData("Lv. 47 Chei\n12000/12000", "Chei")] [InlineData("Rat Kage", "Rat Kage")]
    [InlineData("Rat Kaqe", "Rat Kage")] [InlineData("RatKage", "Rat Kage")] [InlineData("Dark Monkey Klng", "Dark Monkey King")]
    [InlineData("Rei Macaco Negro", "Dark Monkey King")] [InlineData("REI MACÁCO NEGR0", "Dark Monkey King")] [InlineData("Gurem", "Guren")]
    public void FindsBoss(string text, string expected) => Assert.Equal(expected, NameMatcher.Find(text, Bosses)?.Name);

    [Theory] [InlineData("Shizu")] [InlineData("8500/8500")] [InlineData("Bandit")] [InlineData("")]
    public void UnknownIsNotForced(string text) => Assert.Null(NameMatcher.Find(text, Bosses));

    static List<Boss> Real() => System.Text.Json.JsonSerializer.Deserialize<List<Boss>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "bosses.json")))!;

    [Fact]
    public void EveryRealBossIsFoundByEachName()
    {
        var all = Real();
        Assert.True(all.Count > 50);
        Assert.All(all, b => Assert.All(b.AllNames(), n => Assert.Equal(b.Name, NameMatcher.Find($"{n}\n8500/8500", all)?.Name)));
    }

    [Fact]
    public void OneWrongLetterStillFindsLongNames()
    {
        var all = Real();
        foreach (var b in all) foreach (var n in b.AllNames().Where(n => n.Length >= 7))
            Assert.Equal(b.Name, NameMatcher.Find(n[..3] + "x" + n[4..], all)?.Name);
    }

    [Fact] public void SaysTheNameShown() => Assert.Equal("Rei Macaco Negro", NameMatcher.FindName("Rei Macaco Negro", Bosses)?.Name);
    [Fact] public void GuessesUnknownName() => Assert.Equal("Shinkai Crab", NameMatcher.Guess("Shinkai Crab\n8500/8500 HP"));
}
