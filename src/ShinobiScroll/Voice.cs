using System.IO;
using Windows.Media.SpeechSynthesis; // voz clássica de reserva quando não há áudio gravado

namespace ShinobiScroll;

/// <summary>
/// Dá voz aos avisos. O caminho principal são os áudios gravados (ver Vozes): toca arquivos temporários já
/// decifrados e os apaga em seguida. Quando não há áudio (pacote ausente, idioma sem clipe), cai para a voz do
/// próprio Windows com o texto do aviso. Não lê nada da tela nem do jogo: só diz o que o programa manda.
/// </summary>
static class Voice
{
    static readonly object gate = new();
    static System.Media.SoundPlayer? player;                 // toca a voz do Windows (WinRT gera um WAV)
    static System.Speech.Synthesis.SpeechSynthesizer? sapi;  // voz clássica (SAPI), de reserva
    static readonly SpeechSynthesizer? natural = TryNatural();
    static string pickedFor = "";

    static SpeechSynthesizer? TryNatural()
    {
        try { return new SpeechSynthesizer(); }
        catch (Exception) { return null; } // Windows sem suporte: usa a clássica
    }

    // --- Áudios gravados: toca arquivos temporários (já decifrados) e apaga cada um ao terminar. ---
    static System.Windows.Media.MediaPlayer? clips; // toca os .mp3 temporários, em sequência
    static readonly Queue<string> queue = new();    // temporários que ainda faltam tocar deste aviso
    static string? playing;                         // temporário tocando agora, a apagar quando acabar

    /// <summary>
    /// Toca em sequência os arquivos temporários (nome do boss + a frase), apagando cada um assim que termina.
    /// Um aviso novo corta o anterior. Os arquivos vêm decifrados de Vozes e não devem ser reusados.
    /// </summary>
    public static void PlayTemp(string[] files, double volume)
    {
        try
        {
            if (clips == null)
            {
                clips = new System.Windows.Media.MediaPlayer();
                clips.MediaEnded += (_, _) => { FinishCurrent(); PlayNext(); };
            }
            Drain(); // corta e apaga o que estava tocando ou na fila
            foreach (string f in files) queue.Enqueue(f);
            clips.Volume = Math.Max(0, Math.Min(1, volume / 100.0));
            PlayNext();
        }
        catch (Exception) { foreach (string f in files) TryDelete(f); } // sem áudio: ao menos não deixa lixo
    }

    static void PlayNext()
    {
        if (clips == null || queue.Count == 0) { playing = null; return; }
        playing = queue.Dequeue();
        clips.Open(new Uri(playing, UriKind.Absolute));
        clips.Play();
    }

    static void FinishCurrent()
    {
        if (playing == null) return;
        try { clips?.Close(); } catch (Exception) { } // libera o arquivo para poder apagar
        TryDelete(playing);
        playing = null;
    }

    static void Drain()
    {
        try { clips?.Stop(); } catch (Exception) { }
        FinishCurrent();
        while (queue.Count > 0) TryDelete(queue.Dequeue());
    }

    static void TryDelete(string? file)
    {
        try { if (file != null && File.Exists(file)) File.Delete(file); } catch (Exception) { }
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
            catch (Exception) { } // qualquer falha na voz do WinRT cai para a clássica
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
