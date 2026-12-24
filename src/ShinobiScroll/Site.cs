using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;
using ShinobiScroll.Core;

namespace ShinobiScroll;

/// <summary>
/// O único acesso à internet do programa: baixa o catálogo e as imagens que o ninscroll.app publica. Nada é enviado.
/// O que baixa fica em %LocalAppData%\ShinobiScroll, para abrir mesmo sem internet.
/// </summary>
static class Site
{
    static readonly string Cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ShinobiScroll");
    static readonly HttpClient Http = new(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate, AllowAutoRedirect = false })
    {
        BaseAddress = new Uri("https://ninscroll.app/"), Timeout = TimeSpan.FromSeconds(30), DefaultRequestHeaders = { { "User-Agent", "ShinobiScroll" } },
    };
    static readonly Dictionary<string, Task<BitmapImage?>> Loaded = [];
    static readonly SemaphoreSlim FewAtATime = new(4);
    static Dictionary<string, string> images = [];
    // Modo teste: só quando existe um arquivo "teste.txt" ao lado do programa. Liga o boss de teste "Guima".
    static readonly bool Teste = File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "teste.txt"));

    /// <summary>Quando o NinScroll publicou os dados pela última vez, ou null se o site não respondeu.</summary>
    public static async Task<DateTime?> Published()
    {
        try
        {
            string json = await Http.GetStringAsync("dados/publicacao.json");
            var m = Regex.Match(json, "\"atualizadoEm\"\\s*:\\s*\"([^\"]+)\"");
            return m.Success && DateTime.TryParse(m.Groups[1].Value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var at) ? at : null;
        }
        catch (Exception) { return null; }
    }

    /// <param name="fresh">Falso quando o site não respondeu e os dados são os da última vez.</param>
    public static async Task<(Catalog Catalog, bool Fresh)> Load()
    {
        var catalog = Read("catalogo.json", s => Catalog.Load(s, Teste));
        var pictures = Read("imagens.json", Catalog.LoadImages);
        await Task.WhenAll(catalog, pictures);
        images = pictures.Result.Data;
        return (catalog.Result.Data, catalog.Result.Fresh);
    }

    static Task<(T Data, bool Fresh)> Read<T>(string name, Func<Stream, T> parse) => Task.Run(async () =>
    {
        string file = Path.Combine(Cache, name);
        try
        {
            // Só substitui a cópia guardada depois de conseguir ler o arquivo novo.
            byte[] bytes = await Http.GetByteArrayAsync("dados/" + name);
            var data = parse(new MemoryStream(bytes));
            Save(file, bytes);
            return (data, true);
        }
        catch (Exception) when (File.Exists(file))
        {
            return (parse(new MemoryStream(Vault.Read(file))), false);
        }
    });

    static void Save(string file, byte[] bytes) => Vault.Write(file, bytes);

    // Carrega uma imagem embutida no programa (Resource), como a arte do boss de teste. Nunca lança.
    static BitmapImage? Local(string nome)
    {
        try
        {
            using var s = System.Windows.Application.GetResourceStream(new Uri(nome, UriKind.Relative))?.Stream;
            if (s == null) return null;
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.StreamSource = s;
            img.EndInit();
            img.Freeze();
            return img;
        }
        catch (Exception) { return null; }
    }

    /// <summary>Imagem de um item ou boss, ou null se o site não tiver uma.</summary>
    public static Task<BitmapImage?> Picture(Entry e)
    {
        if (e.Id == "guima") return Task.FromResult(Local("guima.png")); // boss de teste: arte própria embutida (não vem do site)
        if (!images.TryGetValue(e.Key, out var path) || !Regex.IsMatch(path, @"^[a-z0-9/_-]+\.png$", RegexOptions.IgnoreCase)) return Task.FromResult<BitmapImage?>(null);
        return Loaded.TryGetValue(path, out var t) ? t : Loaded[path] = Task.Run(async () =>
        {
            string file = Vault.PathFor(Path.Combine(Cache, "imagens"), path);
            await FewAtATime.WaitAsync();
            try
            {
                byte[] bytes;
                if (File.Exists(file)) bytes = Vault.Read(file);
                else Save(file, bytes = await Http.GetByteArrayAsync(path));
                var img = new BitmapImage();
                img.BeginInit();
                img.CacheOption = BitmapCacheOption.OnLoad;
                img.StreamSource = new MemoryStream(bytes);
                img.EndInit();
                img.Freeze();
                return img;
            }
            catch (Exception) { return null; } // sem imagem, a linha mostra só o texto
            finally { FewAtATime.Release(); }
        });
    }
}
