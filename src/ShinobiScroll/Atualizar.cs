using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Windows;
using ShinobiScroll.Core;

namespace ShinobiScroll;

/// <summary>
/// Atualização NO LUGAR, sem instalação e sem duplicar o arquivo. Ao abrir, pergunta ao GitHub se há uma
/// versão mais nova; a MainWindow pergunta à pessoa na hora (Sim/Não) e mostra uma barra "atualização
/// disponível" se ela adiar. Ao atualizar: esconde as outras janelas, mostra a tela de atualização, baixa o
/// .exe novo, confere o SHA256, troca o arquivo no MESMO lugar (renomeia o antigo para .old) e reabre sozinho.
/// Qualquer falha fica quieta (offline, limite da API etc.) — nunca atrapalha quem só quer usar o programa.
/// </summary>
static class Atualizar
{
    const string Api = "https://api.github.com/repos/Eluedes/shinobi-scroll/releases/latest";
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(25) };

    static string? exeUrl, shaUrl, nomeApp, localNovo;
    static Version? nova;
    static bool instalando;

    static Atualizar() { Http.DefaultRequestHeaders.Add("User-Agent", "ShinobiScroll"); }

    /// <summary>Apaga a sobra de uma atualização anterior. Chamar ao abrir o programa.</summary>
    public static void LimparSobra()
    {
        string velho = ExePath() + ".old";
        for (int i = 0; i < 5; i++) // a versão antiga pode levar um instante para soltar o arquivo
        {
            try { if (File.Exists(velho)) File.Delete(velho); return; }
            catch (Exception) { System.Threading.Thread.Sleep(300); }
        }
    }

    /// <summary>Procura (rápido) e, se houver versão nova, chama aoAchar(versão) na thread da janela.</summary>
    public static async void Procurar(Action<Version> aoAchar)
    {
        try
        {
            var atualL = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version!;
            // Fonte LOCAL: se houver um "ShinobiScroll.novo.exe" de versão maior ao lado do programa,
            // ele vale como atualização (serve para atualizar offline e para testar a troca no mesmo computador).
            string local = Path.Combine(Path.GetDirectoryName(ExePath())!, "ShinobiScroll.novo.exe");
            if (File.Exists(local)
                && Version.TryParse(FileVersionInfo.GetVersionInfo(local).FileVersion, out var lv)
                && V3(lv) > V3(atualL))
            {
                localNovo = local; nova = lv;
                nomeApp = (string)Application.Current.FindResource("AppName");
                aoAchar(lv);
                return;
            }

            string json = await Http.GetStringAsync(Api);
            var tag = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
            if (!tag.Success || !Version.TryParse(tag.Groups[1].Value.TrimStart('v', 'V').Trim(), out var v)) return;
            if (V3(v) <= V3(atualL)) return; // já estamos na mais nova (ou acima)
            string? ex = Achar(json, "/ShinobiScroll.exe");
            if (ex == null) return;
            exeUrl = ex;
            shaUrl = Achar(json, "/SHA256.txt");
            nova = v;
            nomeApp = (string)Application.Current.FindResource("AppName");
            aoAchar(v);
        }
        catch (Exception) { } // offline, limite da API, sem Release etc.: fica quieto
    }

    /// <summary>Número da versão nova (ex.: "1.2.0"), ou vazio se não houver.</summary>
    public static string VersaoNova() => nova == null ? "" : $"{nova.Major}.{nova.Minor}.{Math.Max(nova.Build, 0)}";

    /// <summary>Baixa, confere e troca no lugar. Esconde as outras janelas e mostra só a tela de atualização.</summary>
    public static async void Instalar()
    {
        if (instalando || (exeUrl == null && localNovo == null)) return;
        instalando = true;
        string nome = nomeApp ?? "Shinobi Scroll";
        var escondidas = new List<Window>();
        foreach (Window w in Application.Current.Windows)
            if (w is not UpdateWindow && w.IsVisible) { w.Hide(); escondidas.Add(w); }
        var win = new UpdateWindow(L.T("Baixando a nova versão...", "Downloading the new version...", "Descargando la nueva versión..."));
        win.Show();
        var relogio = Stopwatch.StartNew();
        try
        {
            byte[] exe;
            if (localNovo != null) // atualização local: lê o arquivo ao lado (sem download, sem SHA)
            {
                exe = File.ReadAllBytes(localNovo);
                try { File.Delete(localNovo); } catch (Exception) { } // consumido: não oferece de novo
            }
            else
            {
                exe = await Http.GetByteArrayAsync(exeUrl!);
                if (shaUrl != null) // confere a integridade pelo SHA256 publicado no Release
                {
                    win.Say(L.T("Verificando o arquivo...", "Checking the file...", "Verificando el archivo..."));
                    var m = Regex.Match(await Http.GetStringAsync(shaUrl), "[A-Fa-f0-9]{64}");
                    string calc;
                    using (var sha = SHA256.Create()) calc = BitConverter.ToString(sha.ComputeHash(exe)).Replace("-", "");
                    if (m.Success && !string.Equals(calc, m.Value, StringComparison.OrdinalIgnoreCase))
                    {
                        win.Close(); Restaurar(escondidas); instalando = false;
                        MessageBox.Show(L.T("A verificação do arquivo falhou. A atualização foi cancelada.",
                            "File check failed. The update was cancelled.",
                            "La verificación del archivo falló. La actualización fue cancelada."),
                            nome, MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                }
            }
            win.Say(L.T("Instalando a atualização...", "Installing the update...", "Instalando la actualización..."));
            int faltam = 2600 - (int)relogio.ElapsedMilliseconds; // pausa mínima: a troca não é um flash
            if (faltam > 0) await Task.Delay(faltam);
            // A troca mexe num .exe recém-gravado que o antivírus pode estar varrendo; roda FORA da thread da
            // tela (com novas tentativas) para a janela não congelar e a renomeação não falhar na primeira.
            bool trocou = await Task.Run(() => Trocar(exe));
            if (trocou)
            {
                Process.Start(new ProcessStartInfo(ExePath(), "--atualizado") { UseShellExecute = true });
                Application.Current.Shutdown();
            }
            else
            {
                Falhar(win, escondidas, nome, L.T(
                    "Não consegui trocar o arquivo (o antivírus pode estar segurando). Tente de novo, ou baixe a versão nova no GitHub.",
                    "Couldn't swap the file (antivirus may be holding it). Try again, or download the new version from GitHub.",
                    "No pude cambiar el archivo (el antivirus puede estar reteniéndolo). Inténtalo de nuevo o descarga la versión nueva en GitHub."));
            }
        }
        catch (Exception) { Falhar(win, escondidas, nome, null); }
    }

    static void Falhar(UpdateWindow win, List<Window> escondidas, string nome, string? msg)
    {
        try { win.Close(); } catch (Exception) { }
        Restaurar(escondidas); instalando = false;
        if (msg != null) MessageBox.Show(msg, nome, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    // Troca o exe em uso pelo novo, no mesmo lugar. O Windows não deixa gravar por cima de um exe aberto, mas
    // deixa RENOMEAR: renomeia o atual para .old e move o novo (.new) para o nome original. O antivírus costuma
    // segurar o .exe recém-gravado por um instante, então as renomeações tentam de novo por alguns segundos.
    // Volta true se trocou; false (com rollback) se não deu. NÃO toca na interface — quem chama cuida disso.
    static bool Trocar(byte[] exeNovo)
    {
        string atual = ExePath(), novo = atual + ".new", velho = atual + ".old";
        try
        {
            if (File.Exists(novo)) File.Delete(novo);
            File.WriteAllBytes(novo, exeNovo);
            if (File.Exists(velho)) File.Delete(velho);
            MoverComRetry(atual, velho);          // renomeia o que está em uso (permitido)
            try { MoverComRetry(novo, atual); }   // põe o novo no lugar, com o mesmo nome
            catch (Exception) { MoverComRetry(velho, atual); throw; } // falhou: devolve o antigo
            return true;
        }
        catch (Exception)
        {
            try { if (File.Exists(novo)) File.Delete(novo); } catch (Exception) { }
            return false;
        }
    }

    // Tenta mover/renomear por até ~5s: o antivírus solta o arquivo recém-gravado em pouco tempo.
    static void MoverComRetry(string de, string para)
    {
        for (int i = 0; ; i++)
        {
            try { File.Move(de, para); return; }
            catch (IOException) when (i < 25) { System.Threading.Thread.Sleep(200); }
            catch (UnauthorizedAccessException) when (i < 25) { System.Threading.Thread.Sleep(200); }
        }
    }

    static void Restaurar(List<Window> ws) { foreach (var w in ws) try { w.Show(); } catch (Exception) { } }

    static string ExePath() => Process.GetCurrentProcess().MainModule!.FileName!;

    static string? Achar(string json, string fim)
    {
        foreach (Match m in Regex.Matches(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]+)\""))
            if (m.Groups[1].Value.EndsWith(fim, StringComparison.OrdinalIgnoreCase)) return m.Groups[1].Value;
        return null;
    }

    // Compara só Major.Minor.Build (a tag costuma vir sem o 4º número).
    static Version V3(Version v) => new(v.Major, v.Minor, v.Build < 0 ? 0 : v.Build);
}
