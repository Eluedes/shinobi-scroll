using System.Runtime.Serialization;

namespace ShinobiScroll.Core;

/// <summary>Um boss da lista. As horas são guardadas em UTC, para a contagem continuar certa se o programa for fechado.</summary>
[DataContract]
public sealed class BossTimer
{
    [DataMember] public string Id = "";
    [DataMember] public DateTime? SpawnsUtc;
    [DataMember] public bool Announced = true;
}

public enum BossState { Waiting, Counting, Soon, Spawned }

/// <summary>A lista de bosses e as contagens. Nada começa sozinho: Killed só é chamado pelo botão Matei ou pelo atalho.</summary>
public sealed class BossTimers(List<BossTimer> list, string selected)
{
    public List<BossTimer> List { get; } = list;
    public string Selected { get; private set; } = selected;

    public void Add(string id)
    {
        if (List.All(b => b.Id != id)) List.Add(new() { Id = id });
        if (List.All(b => b.Id != Selected)) Selected = id;
    }
    public void Remove(string id) => List.RemoveAll(b => b.Id == id);
    public void Select(string id) => Selected = id;

    public void Killed(string id, double respawnSeconds, DateTime now)
    {
        if (List.FirstOrDefault(b => b.Id == id) is not { } b) return;
        b.SpawnsUtc = now.AddSeconds(respawnSeconds);
        b.Announced = false;
        Selected = id;
    }

    /// <summary>Verdadeiro uma vez para cada nascimento. Se o programa estava fechado na hora, não toca atrasado.</summary>
    public bool TakeSpawned(DateTime now)
    {
        bool ring = false;
        foreach (var b in List.Where(b => !b.Announced && b.SpawnsUtc <= now))
        {
            b.Announced = true;
            ring |= now - b.SpawnsUtc < TimeSpan.FromSeconds(10);
        }
        return ring;
    }

    /// <summary>Quem nasce primeiro fica em cima, depois os que já nasceram e por fim os que esperam a morte.</summary>
    public List<BossTimer> Ordered(DateTime now) =>
        [.. List.OrderBy(b => b.SpawnsUtc == null ? 2 : b.SpawnsUtc <= now ? 1 : 0).ThenBy(b => b.SpawnsUtc ?? DateTime.MaxValue)];

    public static (string Text, BossState State) Clock(BossTimer b, DateTime now)
    {
        if (b.SpawnsUtc is not { } at) return (L.T("Esperando a morte", "Waiting for the kill", "Esperando la muerte"), BossState.Waiting);
        int s = (int)Math.Ceiling((at - now).TotalSeconds);
        if (s <= 0) return (L.T("Nasceu", "Spawned", "Apareció"), BossState.Spawned);
        string text = s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";
        return (text, s <= 60 ? BossState.Soon : BossState.Counting);
    }
}
