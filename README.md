# Shinobi Scroll

A boss timer and item search for [Nin Online](https://www.ninonline.com), in a transparent window on top of the game. An independent, fan-made project, not affiliated with Nin Online or NinScroll.

Data comes from [NinScroll](https://ninscroll.app), by [Maiq](https://maiq.dev).

## Features

- **Boss timer** — mark a kill with one click or a hotkey and track the respawn.
- **Warnings** — sound and recorded voice (female or male) warn you 20 and 10 seconds before a boss spawns.
- **Tray notification** — minimize to the tray and a balloon pops up over the game when a boss is about to spawn.
- **Search** — monsters and items with drops, drop chance, map, craft and shops. The map name opens the location on NinScroll.
- **Three languages** — English, Portuguese and Spanish.
- **Transparent, adjustable window** on top of the game, in windowed or borderless fullscreen mode.

## How to use

1. Download `ShinobiScroll.exe` from the [latest release](../../releases) and run it. No install needed; works on Windows 10 and 11.
2. Open Nin Online: the window appears on top of the game by itself.
3. On the **Bosses** tab, add a boss and mark the kill (button or hotkey) when it dies.
4. On the **Monsters** and **Items** tabs, search to see drops, maps, craft and shops.
5. From the **gear** button, adjust sound, voice (female or male style), language and hotkey.

## Privacy

Shinobi Scroll does not interfere with the game:

- Nothing starts on its own: the timer only counts when you mark a kill.
- To know whether the game is open, it only checks the titles of open windows. It does not read the game's screen, memory or files, and it sends no keystrokes or clicks.
- It only connects to `ninscroll.app`, to download the catalog and images. Nothing is sent.
- Your boss list and preferences stay only on your computer.

Nin Online support confirmed that this kind of overlay — manually started timers, no screen or memory reading, no automation, no input sent — is acceptable to share with players.

## Build it yourself

Requires the [.NET SDK](https://dotnet.microsoft.com/download).

```
dotnet publish src/ShinobiScroll/ShinobiScroll.csproj -c Release -o publish
```

The executable is produced at `publish/ShinobiScroll.exe`. Final versions are published under `v*` tags.

The recorded-voice pack is not stored in the repository; the program downloads it on first run from the release. If it can't, it falls back to the Windows voice.

## Credits

Created by **Eluedes**. Boss, monster and item data and images: [NinScroll](https://ninscroll.app). The frame, buttons and icons are drawn in code, in the game's style — no images extracted from the game are included.

## License

Code under [CC BY-NC-SA 4.0](LICENSE): non-commercial use, keeping the credits; anyone who modifies and distributes it must keep the same license.

The program is provided "as is", without warranty. If anyone modifies or uses this code to break the rules, Terms of Use or license of Nin Online, that is their responsibility; Eluedes is not responsible and has no connection to anyone who does so.

Boss, monster and item data, names and images belong to Nin Online and [NinScroll](https://ninscroll.app).
