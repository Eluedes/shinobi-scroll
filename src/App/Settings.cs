using System.IO;
using System.Web.Script.Serialization;
using NinBossTimer.Core;

namespace NinBossTimer;

/// <summary>Tudo que o programa guarda, em %AppData%\NinBossTimer.</summary>
public sealed class Settings
{
    static readonly JavaScriptSerializer Json = new();
    public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NinBossTimer");
    static string FilePath => Path.Combine(Folder, "config.json");

    public int DataVersion { get; set; }
    public List<Boss> Bosses { get; set; } = [];
    public List<RespawnTimer> Timers { get; set; } = [];
    /// <summary>Área marcada, em frações da janela do jogo.</summary>
    public Area? Region { get; set; }
    public BarSpec? Bar { get; set; }
    /// <summary>Título da janela escolhida à mão, quando o jogo não foi reconhecido sozinho.</summary>
    public string GameTitle { get; set; } = "";
    public string FallbackBoss { get; set; } = "";
    public double KillThreshold { get; set; } = 25;
    public double OverlayOpacity { get; set; } = 55;
    public bool Sound { get; set; } = true;
    public double OverlayX { get; set; } = System.Windows.SystemParameters.WorkArea.Right - 330;
    public double OverlayY { get; set; } = 160;

    public static Settings Load()
    {
        Settings s;
        try { s = Json.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new(); }
        catch (Exception e) when (e is IOException or ArgumentException or InvalidOperationException or UnauthorizedAccessException)
        {
            // Um arquivo ilegível é guardado ao lado, para não perder o que a pessoa digitou.
            if (e is ArgumentException or InvalidOperationException) try { File.Copy(FilePath, FilePath + ".bak", true); } catch (IOException) { }
            s = new();
        }
        // Versões antigas traziam tempos do fórum. Os que a pessoa não mudou dão lugar aos do NinScroll.
        if (s.DataVersion < 3) s.Bosses.RemoveAll(b => b.OtherNames == "" && (b.Minutes is null || (b.Name, b.Minutes) is ("Chei", 8) or ("Rat Kage", 10) or ("Gafuki", 30) or ("Dark Monkey King", 60) or ("Dark Weasel", 60)));
        s.DataVersion = 3;

        // Junta a lista que vem no programa com a da pessoa. O que ela digitou sempre vale mais.
        using var r = new StreamReader(typeof(Settings).Assembly.GetManifestResourceStream("bosses.json")!);
        foreach (var b in Json.Deserialize<List<Boss>>(r.ReadToEnd()))
        {
            if (s.Bosses.FirstOrDefault(x => x.Name == b.Name) is not { } mine) { s.Bosses.Add(b); continue; }
            mine.Minutes ??= b.Minutes;
            mine.Place = b.Place;
            if (mine.OtherNames == "") mine.OtherNames = b.OtherNames;
        }
        s.Bosses.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
        return s;
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath + ".tmp", Json.Serialize(this));
            File.Copy(FilePath + ".tmp", FilePath, true);
            File.Delete(FilePath + ".tmp");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public static string ImagePath(string boss) => Path.Combine(Folder, "imagens", NameMatcher.Normalize(boss) + ".png");
}

public sealed record Area(double X, double Y, double W, double H)
{
    public Area() : this(0, 0, 0, 0) { } // para ler do arquivo de configuração
}
