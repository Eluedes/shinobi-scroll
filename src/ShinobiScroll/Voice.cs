using System.IO;
using Windows.Media.SpeechSynthesis; // vozes naturais (neural) do Windows

namespace ShinobiScroll;

/// <summary>
/// Fala um aviso curto antes de o boss nascer, com a voz do próprio Windows. Não lê nada da tela nem do jogo:
/// só diz o texto que o programa manda. Tenta primeiro as vozes naturais (neural) do Windows, que soam mais
/// humanas; se não houver nenhuma, usa a voz clássica. Sem nenhuma voz ou sem som, fica em silêncio.
/// </summary>
static class Voice
{
    static readonly object gate = new();
    static System.Media.SoundPlayer? player;                 // toca a voz natural (WinRT gera um WAV)
    static System.Speech.Synthesis.SpeechSynthesizer? sapi;  // voz clássica (SAPI), de reserva
    static readonly SpeechSynthesizer? natural = TryNatural();
    static string pickedFor = "";

    static SpeechSynthesizer? TryNatural()
    {
        try { return new SpeechSynthesizer(); }
        catch (Exception) { return null; } // Windows sem suporte a voz neural: usa a clássica
    }

    public static void Say(string text, string language, double volume) => _ = SayAsync(text, language, volume);

    static async Task SayAsync(string text, string language, double volume)
    {
        if (natural != null)
        {
            try
            {
                PickNatural(language);
                try { natural.Options.AudioVolume = Math.Max(0, Math.Min(1, volume / 100.0)); } catch (Exception) { }
                var speech = await natural.SynthesizeTextToStreamAsync(text);
                var mem = new MemoryStream();
                using (var wav = speech.AsStream()) await wav.CopyToAsync(mem);
                mem.Position = 0;
                lock (gate)
                {
                    player?.Stop();
                    player?.Dispose();
                    player = new System.Media.SoundPlayer(mem);
                    player.Play(); // um aviso novo corta o anterior
                }
                return;
            }
            catch (Exception) { } // qualquer falha na voz natural cai para a clássica
        }
        SayClassic(text, language, volume);
    }

    /// <summary>Escolhe a voz mais natural do idioma: primeiro uma "Natural" (neural), depois feminina, depois qualquer uma.</summary>
    static void PickNatural(string language)
    {
        if (natural == null || pickedFor == language) return;
        try
        {
            bool Lang(VoiceInformation v) => v.Language.StartsWith(language, StringComparison.OrdinalIgnoreCase);
            var all = SpeechSynthesizer.AllVoices;
            var pick =
                all.FirstOrDefault(v => Lang(v) && v.DisplayName.IndexOf("Natural", StringComparison.OrdinalIgnoreCase) >= 0) ??
                all.FirstOrDefault(v => Lang(v) && v.Gender == VoiceGender.Female) ??
                all.FirstOrDefault(Lang);
            if (pick != null) natural.Voice = pick;
            pickedFor = language;
        }
        catch (Exception) { }
    }

    static void SayClassic(string text, string language, double volume)
    {
        try
        {
            sapi ??= new System.Speech.Synthesis.SpeechSynthesizer();
            sapi.SpeakAsyncCancelAll();
            sapi.Volume = (int)Math.Round(Math.Max(0, Math.Min(100, volume)));
            sapi.Rate = -1; // um pouco mais devagar soa menos robótico
            PickClassic(sapi, language);
            sapi.SpeakAsync(text);
        }
        catch (Exception) { } // sem voz instalada ou sem saída de som: silêncio
    }

    static void PickClassic(System.Speech.Synthesis.SpeechSynthesizer s, string language)
    {
        try
        {
            var voices = s.GetInstalledVoices().Where(v => v.Enabled).Select(v => v.VoiceInfo).ToList();
            bool Lang(System.Speech.Synthesis.VoiceInfo v) => v.Culture.TwoLetterISOLanguageName.Equals(language, StringComparison.OrdinalIgnoreCase);
            var pick = voices.FirstOrDefault(v => Lang(v) && v.Gender == System.Speech.Synthesis.VoiceGender.Female) ?? voices.FirstOrDefault(Lang);
            if (pick != null) s.SelectVoice(pick.Name);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException) { }
    }
}
