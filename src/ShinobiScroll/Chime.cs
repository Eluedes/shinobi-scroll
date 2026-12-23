using System.IO;
using System.Media;

namespace ShinobiScroll;

/// <summary>Três notas curtas, geradas aqui para o programa não precisar de um arquivo de som.</summary>
static class Chime
{
    static readonly SoundPlayer Player = new(Wave([880, 1175, 880]));

    public static void Play()
    {
        try { Player.Stream.Position = 0; Player.Play(); }
        catch (Exception e) when (e is InvalidOperationException or TimeoutException) { } // computador sem saída de som
    }

    static MemoryStream Wave(double[] notes)
    {
        const int Rate = 22050, Length = (int)(Rate * .22);
        var m = new MemoryStream();
        var w = new BinaryWriter(m);
        int bytes = notes.Length * Length * 2;
        w.Write("RIFF".ToCharArray()); w.Write(36 + bytes); w.Write("WAVEfmt ".ToCharArray());
        w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data".ToCharArray()); w.Write(bytes);
        foreach (double note in notes)
            for (int i = 0; i < Length; i++)
                w.Write((short)(Math.Sin(2 * Math.PI * note * i / Rate) * Math.Exp(-5.0 * i / Length) * 6000));
        return m;
    }
}
