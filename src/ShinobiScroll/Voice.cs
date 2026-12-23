using System.Speech.Synthesis;

namespace ShinobiScroll;

/// <summary>
/// Fala um aviso curto antes de o boss nascer, usando a voz do próprio Windows. Não lê nada da tela nem do jogo:
/// só diz o texto que o programa manda. Se o computador não tiver nenhuma voz instalada, fica em silêncio.
/// </summary>
static class Voice
{
    static SpeechSynthesizer? tts;

    public static void Say(string text, string language, double volume)
    {
        try
        {
            tts ??= new SpeechSynthesizer();
            tts.SpeakAsyncCancelAll(); // um aviso novo corta o anterior
            tts.Volume = (int)Math.Round(Math.Max(0, Math.Min(100, volume)));
            PickVoice(tts, language);
            tts.SpeakAsync(text);
        }
        catch (Exception) { } // sem voz instalada ou sem saída de som: silêncio
    }

    /// <summary>Escolhe uma voz do idioma, se houver. Senão, usa a voz padrão do Windows.</summary>
    static void PickVoice(SpeechSynthesizer s, string language)
    {
        try
        {
            foreach (var v in s.GetInstalledVoices())
            {
                if (!v.Enabled) continue;
                if (v.VoiceInfo.Culture.TwoLetterISOLanguageName.Equals(language, StringComparison.OrdinalIgnoreCase))
                {
                    s.SelectVoice(v.VoiceInfo.Name);
                    return;
                }
            }
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException) { }
    }
}
