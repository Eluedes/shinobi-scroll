using System.IO;
using System.IO.Compression;
using System.Net.Http;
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

    static string PathFor(string rel) => Vault.PathFor(Dir, rel);

    static async Task<bool> Ensure()
    {
        if (ready) return true;
        await One.WaitAsync();
        try
        {
            if (ready) return true;
            if (File.Exists(Done)) { ready = true; return true; }

            byte[] pack = await Fetch();
            if (pack.Length == 0) return false;

            byte[] zip = Decrypt(pack);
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
            File.WriteAllText(Done, "");
            ready = true;
            return true;
        }
        catch (Exception) { return false; } // sem internet nem pacote local: cai para a voz do Windows
        finally { One.Release(); }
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
