using Microsoft.Win32;

namespace NinBossTimer;

/// <summary>
/// Diz se o Nin Online está instalado pela Steam. Só consulta o registro do Windows, onde a Steam anota os jogos instalados.
/// Não abre a pasta do jogo.
/// </summary>
static class GameInstall
{
    const string SteamAppId = "1674010"; // https://store.steampowered.com/app/1674010

    public static bool Found() =>
        Read(RegistryHive.CurrentUser, RegistryView.Default, $@"Software\Valve\Steam\Apps\{SteamAppId}", "Installed") is 1
        || new[] { RegistryView.Registry64, RegistryView.Registry32 }.Any(v =>
            Read(RegistryHive.LocalMachine, v, $@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App {SteamAppId}", "DisplayName") is not null);

    static object? Read(RegistryHive hive, RegistryView view, string path, string name)
    {
        try
        {
            using var root = RegistryKey.OpenBaseKey(hive, view);
            using var key = root.OpenSubKey(path);
            return key?.GetValue(name);
        }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException) { return null; }
    }
}
