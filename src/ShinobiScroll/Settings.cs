using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using ShinobiScroll.Core;

namespace ShinobiScroll;

/// <summary>Tudo que o programa lembra, em %AppData%\ShinobiScroll\config.json.</summary>
[DataContract]
public sealed class Settings
{
    static readonly DataContractJsonSerializer Json = new(typeof(Settings));
    static readonly string FilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ShinobiScroll", "config.json");

    [DataMember] public List<BossTimer> Bosses = [];
    [DataMember] public string Selected = "";
    [DataMember] public double Background = 60;
    [DataMember] public bool Sound = true;
    /// <summary>Aviso falado a 20s e a 10s do nascimento. Vazio (configurações antigas) começa ligado.</summary>
    [DataMember] public bool? Voice;
    /// <summary>Estilo da voz gravada: "feminina" ou "masculina".</summary>
    [DataMember] public string? VoiceStyle;
    /// <summary>Aviso extra ~1 minuto antes do nascimento. Vazio começa ligado.</summary>
    [DataMember] public bool? VoiceEarly;
    /// <summary>Aviso falado no instante em que o boss nasce. Vazio começa ligado.</summary>
    [DataMember] public bool? VoiceSpawn;
    /// <summary>Aviso curto: fala só o nome do boss (sem "nasce em X segundos"). Vazio começa desligado.</summary>
    [DataMember] public bool? VoiceNameOnly;
    /// <summary>Um dos nomes de Sounds.All. Vazio usa o primeiro.</summary>
    [DataMember] public string? Chime;
    /// <summary>De 0 a 100. Vazio em configurações salvas antes de o volume existir.</summary>
    [DataMember] public double? Volume;
    [DataMember] public bool Compact;
    /// <summary>Ao minimizar, mostra um botão flutuante na tela em vez de ir para a bandeja. Vazio começa ligado (botão flutuante).</summary>
    [DataMember] public bool? MinimizePip;
    /// <summary>Deslocamento do botão flutuante a partir do canto da janela do Nin Online. NaN usa o canto do jogo.</summary>
    [DataMember] public double PipX = double.NaN, PipY = double.NaN;
    /// <summary>pt, en ou es. Vazio usa o idioma do Windows.</summary>
    [DataMember] public string? Language;
    /// <summary>Modificadores do atalho (Ctrl=2, Alt=1, Shift=4, Win=8, somados). Vazio usa Ctrl+Shift.</summary>
    [DataMember] public uint? HotkeyMods;
    /// <summary>Código Windows da tecla do atalho (virtual-key). Vazio usa o 1.</summary>
    [DataMember] public uint? HotkeyKey;
    [DataMember] public double X = double.NaN, Y = double.NaN, Width = 330, Height = 400;

    public static Settings Load()
    {
        try
        {
            using var f = File.OpenRead(FilePath);
            var s = (Settings)Json.ReadObject(f)!;
            s.Bosses ??= [];
            s.Selected ??= "";
            return s;
        }
        catch (Exception e) when (e is IOException or SerializationException or UnauthorizedAccessException) { return new(); }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            using (var f = File.Create(FilePath + ".tmp")) Json.WriteObject(f, this);
            File.Copy(FilePath + ".tmp", FilePath, true);
            File.Delete(FilePath + ".tmp");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
