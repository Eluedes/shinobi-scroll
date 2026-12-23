using System.IO;

namespace ShinobiScroll.Core;

/// <summary>Os sons do aviso, gerados por conta. Nenhum vem do jogo nem de um arquivo.</summary>
public static class Sounds
{
    public const int Rate = 44100;
    public static readonly string[] All = ["gong", "taiko", "bell", "flute", "beep"];
    /// <summary>O som pedido ou, se o nome não existir, o primeiro.</summary>
    public static string Known(string? id) => All.Contains(id) ? id! : All[0];
    public static string Name(string id) => id switch
    {
        "gong" => L.T("Gongo", "Gong", "Gong"),
        "taiko" => L.T("Tambor", "Drum", "Tambor"),
        "bell" => L.T("Sino", "Bell", "Campana"),
        "flute" => L.T("Flauta", "Flute", "Flauta"),
        _ => L.T("Bipe", "Beep", "Pitido"),
    };

    /// <summary>Arquivo WAV pronto para tocar. Volume de 0 a 100.</summary>
    public static byte[] Wav(string id, double volume)
    {
        double[] s = id switch { "taiko" => Taiko(), "bell" => Ring(740, 2.2, Bell), "flute" => Flute(), "beep" => Beep(), _ => Ring(147, 3.5, Gong) };
        // O ouvido percebe volume em curva: ao quadrado, 50 soa perto da metade de 100.
        double v = Math.Max(0, Math.Min(100, volume)) / 100, gain = v * v * .85 * short.MaxValue / s.Max(Math.Abs);
        var m = new MemoryStream();
        var w = new BinaryWriter(m);
        w.Write("RIFF".ToCharArray()); w.Write(36 + s.Length * 2); w.Write("WAVEfmt ".ToCharArray());
        w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data".ToCharArray()); w.Write(s.Length * 2);
        int fade = Rate / 50; // os últimos 20 ms descem até zero, para não estalar
        for (int i = 0; i < s.Length; i++) w.Write((short)(s[i] * gain * Math.Min(1, (s.Length - 1 - i) / (double)fade)));
        return m.ToArray();
    }

    // Metal: várias vibrações que não são múltiplas exatas umas das outras. (proporção, força, quanto dura)
    static readonly (double Ratio, double Level, double Decay)[] Bell = [(.5, .5, 1), (1, 1, .8), (1.19, .5, .6), (1.5, .3, .5), (2, .6, .45), (2.74, .35, .3), (3.76, .2, .2), (5.2, .12, .12)];
    static readonly (double Ratio, double Level, double Decay)[] Gong = [(1, 1, 1.3), (1.48, .8, 1.1), (1.93, .7, 1), (2.36, .7, .9), (2.91, .6, .8), (3.57, .5, .7), (4.31, .4, .6), (5.63, .35, .45), (7.12, .25, .35), (9.4, .15, .25)];
    static double[] Ring(double note, double seconds, (double Ratio, double Level, double Decay)[] parts)
    {
        var s = new double[(int)(Rate * seconds)];
        foreach (var (ratio, level, decay) in parts)
            for (int i = 0; i < s.Length; i++)
            {
                double t = i / (double)Rate;
                s[i] += level * Math.Sin(2 * Math.PI * note * ratio * t) * Math.Exp(-t / decay) * Math.Min(1, t / .004);
            }
        return s;
    }

    static double[] Taiko()
    {
        var s = new double[(int)(Rate * 1.7)];
        var noise = new Random(7);
        foreach (var (at, level) in new[] { (0.0, 1.0), (.42, .7), (.6, .75), (.8, 1.0) })
        {
            double phase = 0;
            for (int i = 0, start = (int)(at * Rate); start + i < s.Length && i < Rate * .85; i++)
            {
                double t = i / (double)Rate;
                phase += 2 * Math.PI * (85 + 90 * Math.Exp(-t / .035)) / Rate; // a pele do tambor começa mais aguda e assenta
                double body = (Math.Sin(phase) + .45 * Math.Sin(phase * 1.6) + .3 * Math.Sin(phase * 2.3)) * Math.Exp(-t / .16);
                s[start + i] += level * (body + .5 * (noise.NextDouble() * 2 - 1) * Math.Exp(-t / .008)) * Math.Min(1, t / .001);
            }
        }
        return s;
    }

    static double[] Flute()
    {
        var notes = new[] { (587.33, .22), (698.46, .22), (783.99, .22), (880.0, .8) };
        var s = new double[(int)(Rate * (notes.Sum(n => n.Item2) + .1))];
        var noise = new Random(7);
        double phase = 0, breath = 0;
        int at = 0;
        foreach (var (note, seconds) in notes)
        {
            int length = (int)(Rate * seconds);
            for (int i = 0; i < length; i++, at++)
            {
                double t = i / (double)Rate, left = seconds - t;
                phase += 2 * Math.PI * note * (1 + .006 * Math.Sin(2 * Math.PI * 5.2 * t) * Math.Min(1, t / .3)) / Rate;
                breath += .15 * (noise.NextDouble() * 2 - 1 - breath);
                s[at] = (Math.Sin(phase) + .28 * Math.Sin(2 * phase) + .1 * Math.Sin(3 * phase) + .25 * breath) * Math.Min(1, t / .03) * Math.Min(1, left / (seconds > .5 ? .35 : .03));
            }
        }
        return s;
    }

    static double[] Beep()
    {
        int length = (int)(Rate * .22);
        return [.. new[] { 880.0, 1175, 880 }.SelectMany(note => Enumerable.Range(0, length).Select(i => Math.Sin(2 * Math.PI * note * i / Rate) * Math.Exp(-5.0 * i / length)))];
    }
}
