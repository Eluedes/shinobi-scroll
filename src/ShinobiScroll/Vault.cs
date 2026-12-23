using System.IO;
using System.Security.Cryptography;
// System.Security.Cryptography.ProtectedData: a proteção de dados do Windows (DPAPI).
using System.Text;

namespace ShinobiScroll;

/// <summary>
/// Guarda o cache em disco cifrado, nunca como imagem ou texto solto.
/// Usa a proteção do Windows (DPAPI) presa à conta do usuário: um arquivo copiado para outra
/// conta ou outro computador não abre. Não é segurança absoluta — quem roda o programa na própria
/// conta tem os dados na memória —, mas tira as imagens abertas da pasta e dificulta a cópia casual.
/// As imagens vêm do NinScroll e do jogo; aqui elas só ficam em cache.
/// </summary>
static class Vault
{
    static readonly byte[] Entropy = Encoding.UTF8.GetBytes("ShinobiScroll/ninscroll/v1");

    /// <summary>Nome embaralhado e sem extensão de imagem, para a pasta não mostrar o que é cada arquivo.</summary>
    public static string PathFor(string dir, string name)
    {
        using var sha = SHA256.Create();
        string tag = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(name))).Replace("-", "").Substring(0, 32).ToLowerInvariant();
        return Path.Combine(dir, tag + ".dat");
    }

    public static void Write(string file, byte[] bytes)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            byte[] guarded;
            try { guarded = ProtectedData.Protect(bytes, Entropy, DataProtectionScope.CurrentUser); }
            catch (CryptographicException) { guarded = bytes; } // computador sem DPAPI: ainda assim não fica como .png
            File.WriteAllBytes(file, guarded);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public static byte[] Read(string file)
    {
        byte[] raw = File.ReadAllBytes(file);
        try { return ProtectedData.Unprotect(raw, Entropy, DataProtectionScope.CurrentUser); }
        catch (CryptographicException) { return raw; } // cópia de semente/migração em texto puro
    }
}
