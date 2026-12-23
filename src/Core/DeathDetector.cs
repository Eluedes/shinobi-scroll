namespace NinBossTimer.Core;

public enum FightResult { None, Killed, Unsure }

/// <param name="At">Momento em que a barra sumiu, e não quando a morte foi confirmada.</param>
public sealed record FightEvent(FightResult Result, string? Boss, DateTime At, double LastFill);

/// <summary>
/// Decide se o boss morreu. Barra que some quase vazia é morte. Barra que some com muita vida
/// é dúvida: o jogador pode ter se afastado, trocado de mapa ou morrido.
/// </summary>
public sealed class DeathDetector
{
    const double Visible = 0.01;
    static readonly TimeSpan MinFight = TimeSpan.FromSeconds(1), Confirm = TimeSpan.FromSeconds(1.2);

    readonly Dictionary<string, int> votes = [];
    DateTime? start, gone;
    double last;

    public double KillThreshold { get; set; } = 0.25;
    public bool InFight => start is not null;
    public string? Boss => votes.Count == 0 ? null : votes.OrderByDescending(v => v.Value).First().Key;

    /// <summary>O nome é lido várias vezes na luta. Vale o mais votado, para um erro de leitura não decidir.</summary>
    public void SawName(string name) { if (InFight) votes[name] = votes.TryGetValue(name, out int n) ? n + 1 : 1; }

    public FightEvent? Feed(DateTime now, double fill)
    {
        if (fill >= Visible)
        {
            start ??= now;
            gone = null;
            last = fill;
            return null;
        }
        if (start is null) return null;
        gone ??= now;
        if (now - gone < Confirm) return null;

        var e = new FightEvent(last <= KillThreshold ? FightResult.Killed : FightResult.Unsure, Boss, gone.Value, last);
        bool tooShort = gone.Value - start.Value < MinFight;
        Reset();
        return tooShort ? null : e;
    }

    public void Reset() { start = gone = null; last = 0; votes.Clear(); }

    /// <summary>O jogo ficou atrás de outra janela: o que sumiu nesse intervalo não conta.</summary>
    public void Pause() => gone = null;
}
