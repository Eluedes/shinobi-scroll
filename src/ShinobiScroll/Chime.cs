using System.IO;
using System.Media;
using ShinobiScroll.Core;

namespace ShinobiScroll;

/// <summary>Toca o aviso escolhido. Um som novo interrompe o anterior.</summary>
static class Chime
{
    static SoundPlayer? player; // guardado, para o som não ser cortado no meio

    public static void Play(string id, double volume)
    {
        try
        {
            player?.Stop();
            player = new(new MemoryStream(Sounds.Wav(id, volume)));
            player.Play();
        }
        catch (Exception e) when (e is InvalidOperationException or TimeoutException) { } // computador sem saída de som
    }
}
