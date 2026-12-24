using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace ShinobiScroll;

/// <summary>
/// Áudios de voz gravados, protegidos. O programa baixa UMA vez um pacote <b>cifrado</b> (anexo do Release no
/// GitHub) — ou lê um "vozes.pack" ao lado do programa, se existir — e guarda cada clipe cifrado com DPAPI em
/// %LocalAppData%\ShinobiScroll\vozes, do mesmo jeito que as imagens. Nunca fica um .mp3 solto na pasta.
/// Para tocar, decifra o clipe para um arquivo temporário e, logo depois, apaga (quem cuida disso é o Voice).
///
/// Não é segurança absoluta: como o programa é aberto, quem ler o código e estiver decidido consegue extrair
/// (no limite, gravando o som). Mas tira os arquivos abertos da pasta, prende ao computador (DPAPI) e barra a
/// cópia casual. A proteção de verdade é a licença (CC BY-NC-SA: não comercial, com crédito).
/// </summary>
static class Vozes
{
    // Onde o programa busca o pacote quando não tem um "vozes.pack" local (Rafael anexa este arquivo ao Release).
    // "latest/download" pega o anexo da última versão publicada, então basta anexar vozes.pack ao Release de cada versão.
    const string PackUrl = "https://github.com/Eluedes/nin-boss-timer/releases/latest/download/vozes.pack";

    static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ShinobiScroll", "vozes");
    static readonly string Done = Path.Combine(Dir, "pronto"); // marca que o pacote já foi importado
    static readonly byte[] Key = SHA256.Create().ComputeHash(Encoding.UTF8.GetBytes("ShinobiScroll/vozes/1")); // chave AES do pacote
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(120), DefaultRequestHeaders = { { "User-Agent", "ShinobiScroll" } } };
    static readonly SemaphoreSlim One = new(1, 1);
    static readonly Dictionary<string, int> durations = new(); // duração de cada clipe em ms, já calculada
    static bool ready;

    /// <summary>Começa a preparar os áudios em segundo plano (baixar/importar o pacote), para não travar o 1º aviso.</summary>
    public static void Prepare() => _ = Task.Run(Ensure);

    /// <summary>
    /// Devolve o caminho de um clipe pronto para tocar (um .mp3 temporário já decifrado), ou null se não houver.
    /// Importa o pacote na 1ª vez. Quem chamou deve apagar o temporário depois (o Voice faz isso ao terminar).
    /// </summary>
    public static Task<string?> Clip(string estilo, string idioma, string nome) => Task.Run<string?>(async () =>
    {
        try
        {
            if (!await Ensure()) return null;
            string dat = PathFor(estilo + "/" + idioma + "/" + nome);
            if (!File.Exists(dat)) return null;
            byte[] mp3 = Vault.Read(dat);
            string tmp = Path.Combine(Path.GetTempPath(), "ss-voz-" + Guid.NewGuid().ToString("N") + ".mp3");
            File.WriteAllBytes(tmp, mp3);
            return tmp;
        }
        catch (Exception) { return null; }
    });

    /// <summary>Apaga um temporário devolvido por Clip() que não chegou a tocar.</summary>
    public static void Discard(string? tmp)
    {
        try { if (tmp != null && File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { }
    }

    /// <summary>
    /// Quanto tempo o clipe dura, em milissegundos — para começar o aviso cedo e a frase terminar na hora certa.
    /// Devolve 0 enquanto o pacote não estiver pronto ou se o clipe não existir (aí o aviso sai sem antecipar).
    /// </summary>
    public static int DurationMs(string estilo, string idioma, string nome)
    {
        string key = estilo + "/" + idioma + "/" + nome;
        lock (durations) { if (durations.TryGetValue(key, out int cached)) return cached; }
        int ms = 0;
        try
        {
            if (ready)
            {
                string dat = PathFor(key);
                if (File.Exists(dat)) ms = Mp3Ms(Vault.Read(dat));
            }
        }
        catch (Exception) { }
        if (ms > 0) lock (durations) { durations[key] = ms; } // só guarda depois que conseguiu ler de verdade
        return ms;
    }

    // Soma a duração dos quadros de um mp3 (MPEG-1/2/2.5, Layer III). Confere com o ffprobe dentro de um quadro.
    static readonly int[,] Bitrates = {
        { 0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320, 0 }, // MPEG-1 Layer III
        { 0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160, 0 }      // MPEG-2/2.5 Layer III
    };
    static readonly int[,] Rates = { { 44100, 48000, 32000, 0 }, { 22050, 24000, 16000, 0 }, { 11025, 12000, 8000, 0 } };
    static int Mp3Ms(byte[] b)
    {
        int i = 0, n = b.Length;
        if (n > 10 && b[0] == 'I' && b[1] == 'D' && b[2] == '3') // pula a etiqueta ID3v2 do início
            i = 10 + ((b[6] & 0x7F) << 21 | (b[7] & 0x7F) << 14 | (b[8] & 0x7F) << 7 | (b[9] & 0x7F));
        double ms = 0;
        while (i + 4 <= n)
        {
            if (b[i] != 0xFF || (b[i + 1] & 0xE0) != 0xE0) { i++; continue; } // procura o sincronismo do quadro
            int ver = (b[i + 1] >> 3) & 3, layer = (b[i + 1] >> 1) & 3;
            if (ver == 1 || layer != 1) { i++; continue; } // só Layer III
            int brIdx = (b[i + 2] >> 4) & 0xF, srIdx = (b[i + 2] >> 2) & 3, pad = (b[i + 2] >> 1) & 1;
            if (brIdx == 0 || brIdx == 15 || srIdx == 3) { i++; continue; }
            bool mpeg1 = ver == 3;
            int bitrate = Bitrates[mpeg1 ? 0 : 1, brIdx] * 1000;
            int rate = Rates[ver == 3 ? 0 : ver == 2 ? 1 : 2, srIdx];
            int samples = mpeg1 ? 1152 : 576;
            int len = samples / 8 * bitrate / rate + pad;
            if (len <= 0) { i++; continue; }
            ms += 1000.0 * samples / rate;
            i += len;
        }
        return (int)Math.Round(ms);
    }

    static string PathFor(string rel) => Vault.PathFor(Dir, rel);

    static async Task<bool> Ensure()
    {
        if (ready) return true;
        await One.WaitAsync();
        try
        {
            if (ready) return true;
            // "Impressão" do pacote esperado (barata, sem baixar): pacote local = tamanho+data; senão a versão do app.
            // Se o marcador "pronto" guarda a MESMA impressão, o cache está bom. Se mudou (pacote novo ao lado do exe,
            // ou atualização do app), reimporta — foi isso que deixava a voz "nasceu"/aviso-60 caírem no TTS: o cache
            // antigo (504 clipes) nunca reimportava o pacote novo (516 clipes).
            string want = Fingerprint();
            if (File.Exists(Done) && SafeRead(Done) == want) { ready = true; return true; }

            byte[] pack = await Fetch();
            if (pack.Length == 0) return false;

            byte[] zip = Decrypt(pack);
            try { if (Directory.Exists(Dir)) Directory.Delete(Dir, true); } catch (Exception) { } // limpa o cache antigo
            Directory.CreateDirectory(Dir);
            using (var archive = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read))
                foreach (var entry in archive.Entries)
                {
                    if (!entry.FullName.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)) continue;
                    using var s = entry.Open();
                    using var ms = new MemoryStream();
                    s.CopyTo(ms);
                    Vault.Write(PathFor(entry.FullName.Replace('\\', '/')), ms.ToArray());
                }
            lock (durations) durations.Clear(); // durações do pacote antigo não valem mais
            File.WriteAllText(Done, want);
            ready = true;
            return true;
        }
        catch (Exception) { return false; } // sem internet nem pacote local: cai para a voz do Windows
        finally { One.Release(); }
    }

    // Identifica o pacote de forma barata, para saber se o cache precisa ser refeito. Pacote local (teste): tamanho +
    // data de modificação. Sem pacote local (produção): a versão do app — cada atualização renova a voz uma vez.
    static string Fingerprint()
    {
        try
        {
            string local = Path.Combine(AppContext.BaseDirectory, "vozes.pack");
            if (File.Exists(local)) { var fi = new FileInfo(local); return $"L|{fi.Length}|{fi.LastWriteTimeUtc.Ticks}"; }
        }
        catch (Exception) { }
        return "R|" + (Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0");
    }

    static string SafeRead(string path)
    {
        try { return File.ReadAllText(path).Trim(); } catch (Exception) { return ""; }
    }

    /// <summary>Pega os bytes do pacote: primeiro um "vozes.pack" ao lado do programa (para testar), senão baixa do Release.</summary>
    static async Task<byte[]> Fetch()
    {
        string local = Path.Combine(AppContext.BaseDirectory, "vozes.pack");
        if (File.Exists(local)) return File.ReadAllBytes(local);
        try { return await Http.GetByteArrayAsync(PackUrl); }
        catch (Exception) { return []; }
    }

    // Pacote = [16 bytes de IV][texto cifrado AES-256-CBC, com preenchimento PKCS7].
    static byte[] Decrypt(byte[] data)
    {
        using var aes = Aes.Create();
        aes.Key = Key;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;
        byte[] iv = new byte[16];
        Array.Copy(data, 0, iv, 0, 16);
        aes.IV = iv;
        using var dec = aes.CreateDecryptor();
        return dec.TransformFinalBlock(data, 16, data.Length - 16);
    }
}
