using System.IO;
using System.Text.Json;
using NinBossTimer.Core;

namespace NinBossTimer;

/// <summary>Tudo que o programa guarda, em %AppData%\NinBossTimer.</summary>
public sealed class Settings
{
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NinBossTimer");
    static string FilePath => Path.Combine(Folder, "config.json");

    public List<Boss> Bosses { get; set; } = [];
    public List<RespawnTimer> Timers { get; set; } = [];
    /// <summary>Área marcada, em frações da janela do jogo.</summary>
    public Area? Region { get; set; }
    public BarSpec? Bar { get; set; }
    public string FallbackBoss { get; set; } = "";
    public double KillThreshold { get; set; } = 25;
    public double OverlayOpacity { get; set; } = 55;
    public bool Sound { get; set; } = true;
    public double OverlayX { get; set; } = System.Windows.SystemParameters.WorkArea.Right - 330;
    public double OverlayY { get; set; } = 160;

    public static Settings Load()
    {
        Settings s;
        try { s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new(); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            // Um arquivo ilegível é guardado ao lado, para não perder o que a pessoa digitou.
            if (e is JsonException) try { File.Copy(FilePath, FilePath + ".bak", true); } catch (IOException) { }
            s = new();
        }
        if (s.Bosses.Count == 0)
        {
            using var r = typeof(Settings).Assembly.GetManifestResourceStream("bosses.json")!;
            s.Bosses = JsonSerializer.Deserialize<List<Boss>>(r)!;
        }
        return s;
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath + ".tmp", JsonSerializer.Serialize(this, Json));
            File.Move(FilePath + ".tmp", FilePath, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public static string ImagePath(string boss) => Path.Combine(Folder, "imagens", NameMatcher.Normalize(boss) + ".png");
}

public sealed record Area(double X, double Y, double W, double H);
