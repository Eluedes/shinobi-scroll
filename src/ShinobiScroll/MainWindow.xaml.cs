using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ShinobiScroll.Core;

namespace ShinobiScroll;

public partial class MainWindow : Window
{
    readonly Settings settings = Settings.Load();
    readonly BossTimers timers;
    readonly Dictionary<string, BossRow> rows = [];
    readonly Finder monsters, items;
    readonly TextBlock bossHint = new() { Margin = new(10), TextWrapping = TextWrapping.Wrap };
    Catalog? catalog;
    double fullHeight;
    enum Tab { Bosses, Monsters, Items }
    Tab showing;
    DateTime? published;   // versão dos dados do NinScroll que está na tela

    bool inTray;                 // minimizado para a bandeja (ao lado do relógio)
    public bool InTray => inTray; // enquanto true, o App não reabre a janela sozinho
    System.Windows.Forms.NotifyIcon? tray;
    Balloon? balloon;            // balão de aviso que aparece sobre o jogo
    string balloonId = "";       // boss que o balão está mostrando agora

    bool loading = true;
    string loadError = "";

    sealed record BossRow(Border Root, TextBlock Clock, UIElement Actions);

    public MainWindow()
    {
        InitializeComponent();
        L.Use(settings.Language);
        timers = new(settings.Bosses, settings.Selected);
        Width = settings.Width;
        Height = fullHeight = settings.Height;
        PlaceOnScreen();

        BackSlider.Value = settings.Background;
        BackSlider.ValueChanged += (_, _) => { settings.Background = BackSlider.Value; PaintBack(); };
        PaintBack();
        settings.Chime = Sounds.Known(settings.Chime);
        VolumeSlider.Value = settings.Volume ??= 70;
        ConfigButton.Click += (_, _) => ShowConfig(ConfigPage.Visibility != Visibility.Visible);
        SoundSwitch.Click += (_, _) => { settings.Sound = !settings.Sound; ShowSound(); Save(); TrySound(); };
        VoiceSwitch.Click += (_, _) => { settings.Voice = !(settings.Voice ?? true); ShowSound(); Save(); if (settings.Voice ?? true) Vozes.Prepare(); };
        if (settings.Voice ?? true) Vozes.Prepare(); // baixa/importa o pacote de áudios cedo, sem travar o 1º aviso
        VolumeSlider.ValueChanged += (_, _) => { settings.Volume = VolumeSlider.Value; ShowVolume(); };
        VolumeSlider.PreviewMouseLeftButtonUp += (_, _) => { Save(); TrySound(); };
        HotkeyButton.Click += (_, _) => StartCaptureHotkey();
        PreviewKeyDown += CaptureHotkey;
        CloseButton.Click += (_, _) => Close();
        CreditsButton.Click += (_, _) => ShowCredits(CreditsPage.Visibility != Visibility.Visible);
        SiteButton.Click += (_, _) => Process.Start(new ProcessStartInfo("https://ninscroll.app/") { UseShellExecute = true });
        CreditsClose.Click += (_, _) => ShowCredits(false);
        ConfigClose.Click += (_, _) => ShowConfig(false);
        var ver = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
        VersionLabel.Text = "Shinobi Scroll v" + ver!.Major + "." + ver.Minor;
        CompactButton.Click += (_, _) => { settings.Compact = !settings.Compact; ShowCompact(); Save(); };
        TrayButton.Click += (_, _) => HideToTray();
        BossesTab.Click += (_, _) => ShowTab(Tab.Bosses);
        MonstersTab.Click += (_, _) => ShowTab(Tab.Monsters);
        ItemsTab.Click += (_, _) => ShowTab(Tab.Items);
        Header.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) { DragMove(); Save(); } };

        foreach (var box in new[] { BossSearch, MonsterSearch, ItemSearch }) box.PreviewMouseLeftButtonDown += (_, _) => StartTyping(box);
        BossSearch.TextChanged += (_, _) => ListBosses();
        BossSearch.KeyDown += (_, e) => { if (e.Key == Key.Enter && catalog?.SearchBosses(BossSearch.Text).FirstOrDefault() is { } b) AddBoss(b); };
        monsters = new(MonsterSearch, MonsterScroll, MonsterView, (c, text) => c.SearchMonsters(text));
        items = new(ItemSearch, ItemScroll, ItemView, (c, text) => c.SearchItems(text));
        foreach (var f in new[] { monsters, items })
        {
            f.Search.TextChanged += (_, _) => { f.Opened.Clear(); Show(f); };
            f.Search.KeyDown += (_, e) => { if (e.Key == Key.Enter && f.Opened.Count == 0 && catalog is { } c && f.Find(c, f.Search.Text).FirstOrDefault() is { } first) Open(f, first); };
        }

        SourceInitialized += (_, _) =>
        {
            Native.CanTakeFocus(this, false);
            Native.ListenShortcut(this, () => { if (IsVisible) Kill(timers.Selected); });
            if (!Native.UseShortcut(this, HotMods, HotKey)) Tell(L.T($"Outro programa já usa {HotkeyName(HotMods, HotKey)}. O botão Matei continua funcionando.", $"Another program already uses {HotkeyName(HotMods, HotKey)}. The Killed button still works.", $"Otro programa ya usa {HotkeyName(HotMods, HotKey)}. El botón Lo maté sigue funcionando."));
        };
        Deactivated += (_, _) => Native.CanTakeFocus(this, false);
        SizeChanged += (_, _) => { if (!settings.Compact) fullHeight = Height; };
        Closed += (_, _) => { Save(); tray?.Dispose(); balloon?.Close(); };
        Loaded += async (_, _) => await LoadCatalog();

        ShowTab(Tab.Bosses);
        ShowCompact();
        ShowTexts();
        var tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        int n = 0;
        tick.Tick += (_, _) =>
        {
            var now = DateTime.UtcNow;
            if (timers.TakeSpawned(now) && (IsVisible || inTray)) TrySound();
            AnnounceVoice(now);
            UpdateBalloon(now);
            DrawClocks();
            if (n++ % 8 == 0 && IsVisible) Native.KeepOnTop(this); // alguns jogos se colocam na frente ao ganhar o foco
        };
        tick.Start();
        var news = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        news.Tick += async (_, _) => { await LookForNews(); news.Interval = TimeSpan.FromMinutes(catalog == null ? 1 : 15); }; // sem dados, tenta de novo mais cedo
        news.Start();
    }

    // ---------- janela ----------
    void PlaceOnScreen()
    {
        double left = SystemParameters.VirtualScreenLeft, top = SystemParameters.VirtualScreenTop;
        bool visible = settings.X > left - 50 && settings.X < left + SystemParameters.VirtualScreenWidth - 100 && settings.Y >= top && settings.Y < top + SystemParameters.VirtualScreenHeight - 50;
        Left = visible ? settings.X : SystemParameters.WorkArea.Right - Width - 20;
        Top = visible ? settings.Y : SystemParameters.WorkArea.Top + 120;
    }

    // ---------- bandeja e balão ----------
    void EnsureTray()
    {
        if (tray != null) return;
        tray = new System.Windows.Forms.NotifyIcon { Text = "Shinobi Scroll", Visible = false };
        try
        {
            using var s = Application.GetResourceStream(new Uri("icone.ico", UriKind.Relative))?.Stream;
            tray.Icon = s != null ? new System.Drawing.Icon(s) : System.Drawing.SystemIcons.Application;
        }
        catch (Exception) { tray.Icon = System.Drawing.SystemIcons.Application; }
        tray.MouseClick += (_, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) RestoreFromTray(); };
        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add(L.T("Abrir", "Open", "Abrir"), null, (_, _) => RestoreFromTray());
        menu.Items.Add(L.T("Sair", "Quit", "Salir"), null, (_, _) => ExitApp());
        tray.ContextMenuStrip = menu;
    }

    /// <summary>Esconde a janela e deixa só o ícone na bandeja. Os tempos continuam contando.</summary>
    void HideToTray()
    {
        EnsureTray();
        inTray = true;
        tray!.Text = L.T("Shinobi Scroll — clique para abrir", "Shinobi Scroll — click to open", "Shinobi Scroll — clic para abrir");
        tray.Visible = true;
        Hide();
    }

    /// <summary>Volta da bandeja: fecha o balão, some o ícone e mostra a janela de novo.</summary>
    public void RestoreFromTray()
    {
        inTray = false;
        balloon?.Hide();
        balloonId = "";
        if (tray != null) tray.Visible = false;
        Show();
        Native.KeepOnTop(this);
    }

    void ExitApp()
    {
        if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }
        balloon?.Close();
        Application.Current.Shutdown();
    }

    /// <summary>Na bandeja, mostra um balão sobre o jogo para o boss mais perto de nascer (dentro de 40s). Só um por vez.</summary>
    void UpdateBalloon(DateTime now)
    {
        const int WindowSeconds = 40;
        BossTimer? next = inTray && catalog != null
            ? timers.Ordered(now).FirstOrDefault(t => t.SpawnsUtc is { } at && at > now && (at - now).TotalSeconds <= WindowSeconds)
            : null;
        if (next == null) { balloon?.Hide(); balloonId = ""; return; }

        balloon ??= NewBalloon();
        if (balloonId != next.Id)
        {
            balloonId = next.Id;
            var boss = catalog!.Boss(next.Id);
            balloon.SetBoss(boss?.Name ?? next.Id);
            balloon.SetImage(null);
            if (boss != null) FillBalloonImage(boss);
        }
        balloon.SetTime(BossTimers.Clock(next, now).Text);
        if (!balloon.IsVisible) balloon.Show();
        balloon.Place();
    }

    Balloon NewBalloon()
    {
        var b = new Balloon();
        b.Clicked += RestoreFromTray;
        return b;
    }

    async void FillBalloonImage(Entry boss)
    {
        string wanted = boss.Id;
        var img = await Site.Picture(boss);
        if (balloon != null && balloonId == wanted) balloon.SetImage(img);
    }
    void PaintBack()
    {
        double a = settings.Background / 100;
        Back.Background = new SolidColorBrush(Color.FromArgb((byte)(255 * a), 0x24, 0x2B, 0x25));
        Frame.Opacity = HeaderBack.Opacity = .4 + .6 * a; // a moldura nunca some por completo
    }
    static void Label(Control c, string text) { c.ToolTip = text; AutomationProperties.SetName(c, text); }
    void TrySound() { if (settings.Sound) Chime.Play(settings.Chime!, settings.Volume!.Value); }
    void ShowVolume() => VolumeText.Text = Math.Round(settings.Volume!.Value) + "%";

    readonly Dictionary<string, int> voiceSaid = []; // menor aviso de voz já falado para cada boss (20 ou 10)

    /// <summary>Avisa por voz a 20s e a 10s de cada nascimento, uma vez cada. Ao marcar o boss de novo, recomeça.</summary>
    void AnnounceVoice(DateTime now)
    {
        if (!(settings.Voice ?? true) || !(IsVisible || inTray) || catalog == null) return;
        foreach (var t in timers.List)
        {
            if (t.SpawnsUtc is not { } at) { voiceSaid.Remove(t.Id); continue; }
            int r = (int)Math.Ceiling((at - now).TotalSeconds);
            int said = voiceSaid.TryGetValue(t.Id, out int v) ? v : 99;
            if (r > 20) voiceSaid[t.Id] = 99;
            else if (r > 10 && said > 20) { voiceSaid[t.Id] = 20; SayIn(t.Id, 20); }
            else if (r > 0 && r <= 10 && said > 10) { voiceSaid[t.Id] = 10; SayIn(t.Id, 10); }
        }
    }

    async void SayIn(string id, int seconds)
    {
        if (catalog?.Boss(id) is not { } boss) return;
        // Frases mais humanas: um aviso ao longe (20s) e um lembrete próximo (10s), com pausas naturais.
        string text = seconds > 10
            ? L.T($"Fica de olho. O {boss.Name} vai renascer em {seconds} segundos.",
                  $"Heads up. {boss.Name} is about to respawn in {seconds} seconds.",
                  $"Atento. El {boss.Name} va a reaparecer en {seconds} segundos.")
            : L.T($"Prepara, que o {boss.Name} renasce em {seconds} segundos.",
                  $"Get ready, {boss.Name} respawns in {seconds} seconds.",
                  $"Prepárate, el {boss.Name} reaparece en {seconds} segundos.");
        // Áudios gravados e protegidos (ver Vozes): toca o nome do boss e depois a frase do aviso, decifrando
        // cada clipe num arquivo temporário. Faltando algum, cai para a voz do Windows com o texto acima.
        string style = settings.VoiceStyle == "masculina" ? "masculina" : "feminina";
        string? nome = await Vozes.Clip(style, L.Current, id + ".mp3");
        string? aviso = await Vozes.Clip(style, L.Current, $"aviso-{seconds}.mp3");
        if (nome != null && aviso != null) Voice.PlayTemp(new[] { nome, aviso }, settings.Volume ?? 70);
        else { Vozes.Discard(nome); Vozes.Discard(aviso); Voice.Say(text, L.Current, settings.Volume ?? 70); }
    }

    void ShowSound()
    {
        SoundState.Text = settings.Sound ? L.T("O som está ligado.", "Sound is on.", "El sonido está activado.") : L.T("O som está desligado.", "Sound is off.", "El sonido está desactivado.");
        SoundSwitch.Content = settings.Sound ? L.T("Desligar", "Turn off", "Apagar") : L.T("Ligar", "Turn on", "Encender");
        VoiceLabel.Text = L.T("Aviso por voz (20s e 10s antes)", "Voice alert (20s and 10s before)", "Aviso por voz (20s y 10s antes)");
        VoiceSwitch.Content = (settings.Voice ?? true) ? L.T("Desligar", "Turn off", "Apagar") : L.T("Ligar", "Turn on", "Encender");
        VoiceStyleLabel.Text = L.T("Estilo da voz", "Voice style", "Estilo de voz");
        VoiceChoices.Children.Clear();
        string style = settings.VoiceStyle == "masculina" ? "masculina" : "feminina";
        foreach (var (id, name) in new[] {
            ("feminina", L.T("Feminina", "Female", "Femenina")),
            ("masculina", L.T("Masculina", "Male", "Masculina")) })
        {
            var b = new Button { Style = Look(id == style ? "Main" : "Choice"), Content = name, FontSize = 12, Height = 24, Padding = new(0), Margin = new(2, 0, 2, 0) };
            AutomationProperties.SetAutomationId(b, "voz-" + id);
            b.Click += async (_, _) =>
            {
                settings.VoiceStyle = id; settings.Voice = true; ShowSound(); Save();
                // Toca uma amostra na hora (nome de um boss + a frase de 20s), para ouvir a voz escolhida.
                if (catalog?.Bosses.FirstOrDefault() is { } sample)
                {
                    string? n = await Vozes.Clip(id, L.Current, sample.Id + ".mp3");
                    string? a = await Vozes.Clip(id, L.Current, "aviso-20.mp3");
                    if (n != null && a != null) Voice.PlayTemp(new[] { n, a }, settings.Volume ?? 70);
                    else { Vozes.Discard(n); Vozes.Discard(a); }
                }
            };
            VoiceChoices.Children.Add(b);
        }
        VolumeLabel.Text = L.T("Volume", "Volume", "Volumen");
        Label(VolumeSlider, L.T("Volume do aviso", "Alert volume", "Volumen del aviso"));
        ShowVolume();
        SoundChoices.Children.Clear();
        foreach (string id in Sounds.All)
        {
            var b = new Button { Style = Look(id == settings.Chime ? "Main" : "Choice"), Content = Sounds.Name(id), FontSize = 12, Height = 24, Padding = new(0), Margin = new(2, 0, 2, 0) };
            AutomationProperties.SetAutomationId(b, "som-" + id);
            b.Click += (_, _) => { settings.Chime = id; settings.Sound = true; ShowSound(); Save(); TrySound(); }; // escolher já toca
            SoundChoices.Children.Add(b);
        }
    }

    // ---------- idioma ----------
    void ShowLangChoices()
    {
        LangChoices.Children.Clear();
        foreach (var (code, name) in new[] { ("pt", "Português"), ("en", "English"), ("es", "Español") })
        {
            var flag = new Image { Source = (ImageSource)FindResource("Flag-" + code), Width = 18, Height = 12, Margin = new(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
            RenderOptions.SetBitmapScalingMode(flag, BitmapScalingMode.HighQuality);
            var b = new Button
            {
                Style = Look(code == L.Current ? "Main" : "Choice"),
                FontSize = 11, Height = 30, Padding = new(2, 0, 2, 0), Margin = new(2, 0, 2, 0),
                Content = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Children = { flag, new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center } } }
            };
            AutomationProperties.SetAutomationId(b, "idioma-" + code);
            AutomationProperties.SetName(b, name);
            b.Click += (_, _) => { settings.Language = code; L.Use(code); ShowTexts(); Save(); };
            LangChoices.Children.Add(b);
        }
    }

    // ---------- atalho ----------
    const uint ModAlt = 1, ModCtrl = 2, ModShift = 4, ModWin = 8;
    uint HotMods => settings.HotkeyMods ?? (ModCtrl | ModShift);
    uint HotKey => settings.HotkeyKey ?? 0x31; // tecla 1
    bool capturingHotkey;

    void ShowHotkey()
    {
        HotkeyText.Text = HotkeyName(HotMods, HotKey);
        HotkeyButton.Content = L.T("Mudar", "Change", "Cambiar");
        HotkeyWarn.Text = L.T("Uma tecla sozinha pode ser capturada enquanto você digita no jogo. Prefira uma com Ctrl, Shift ou Alt.",
            "A single key may be captured while you type in the game. Prefer one with Ctrl, Shift or Alt.",
            "Una tecla sola puede captarse mientras escribes en el juego. Prefiere una con Ctrl, Shift o Alt.");
        HotkeyWarn.Visibility = HotMods == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    static string HotkeyName(uint mods, uint key)
    {
        var parts = new List<string>();
        if ((mods & ModCtrl) != 0) parts.Add("Ctrl");
        if ((mods & ModShift) != 0) parts.Add("Shift");
        if ((mods & ModAlt) != 0) parts.Add("Alt");
        if ((mods & ModWin) != 0) parts.Add("Win");
        parts.Add(KeyLabel(key));
        return string.Join(" + ", parts);
    }

    static string KeyLabel(uint vk)
    {
        var k = KeyInterop.KeyFromVirtualKey((int)vk);
        if (k >= Key.D0 && k <= Key.D9) return ((char)('0' + (k - Key.D0))).ToString();
        if (k >= Key.NumPad0 && k <= Key.NumPad9) return "Num " + (k - Key.NumPad0);
        return k.ToString();
    }

    /// <summary>A pessoa clica em Mudar e aperta a combinação nova. Esc cancela.</summary>
    void StartCaptureHotkey()
    {
        capturingHotkey = true;
        Native.StopShortcut(this); // o atalho antigo não dispara enquanto escolhe
        Native.CanTakeFocus(this, true);
        Activate();
        Focus();
        HotkeyButton.Content = "…";
        HotkeyText.Text = L.T("Pressione a tecla ou combinação…", "Press the key or combination…", "Pulsa la tecla o combinación…");
    }

    void CaptureHotkey(object sender, KeyEventArgs e)
    {
        if (!capturingHotkey) return;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin) return; // espera a tecla principal
        e.Handled = true;
        capturingHotkey = false;
        Native.CanTakeFocus(this, false);
        if (key == Key.Escape) { Native.UseShortcut(this, HotMods, HotKey); ShowHotkey(); return; } // cancelou: devolve o anterior

        uint mods = 0;
        var m = Keyboard.Modifiers;
        if (m.HasFlag(ModifierKeys.Control)) mods |= ModCtrl;
        if (m.HasFlag(ModifierKeys.Shift)) mods |= ModShift;
        if (m.HasFlag(ModifierKeys.Alt)) mods |= ModAlt;
        if (m.HasFlag(ModifierKeys.Windows)) mods |= ModWin;
        uint vk = (uint)KeyInterop.VirtualKeyFromKey(key);

        if (Native.UseShortcut(this, mods, vk))
        {
            settings.HotkeyMods = mods;
            settings.HotkeyKey = vk;
            Save();
            DrawBosses(); // a dica de cada boss passa a mostrar o novo atalho
        }
        else
        {
            Native.UseShortcut(this, HotMods, HotKey); // deu ruim: devolve o anterior
            Tell(L.T("Esse atalho já está em uso por outro programa. Mantive o anterior.", "That shortcut is already used by another program. Kept the previous one.", "Ese atajo ya lo usa otro programa. Mantuve el anterior."));
        }
        ShowHotkey();
    }

    /// <summary>Escreve tudo de novo no idioma escolhido. Os nomes dos bosses e itens também mudam, porque o NinScroll traz os três.</summary>
    void ShowTexts()
    {
        BossSearch.Tag = L.T("Adicionar boss", "Add boss", "Añadir jefe");
        ItemSearch.Tag = L.T("Buscar item", "Search item", "Buscar objeto");
        AutomationProperties.SetName(BossSearch, (string)BossSearch.Tag);
        AutomationProperties.SetName(ItemSearch, (string)ItemSearch.Tag);
        MonsterSearch.Tag = L.T("Buscar monstro", "Search monster", "Buscar monstruo");
        AutomationProperties.SetName(MonsterSearch, (string)MonsterSearch.Tag);
        MonstersTab.Content = L.T("Monstros", "Monsters", "Monstruos");
        monsters.Hint = L.T("Digite o nome do monstro ou boss para ver o que ele dropa.", "Type a monster or boss name to see its drops.", "Escribe el nombre del monstruo o jefe para ver qué suelta.");
        monsters.Nothing = L.T("Nenhum monstro com esse nome.", "No monster with that name.", "Ningún monstruo con ese nombre.");
        items.Hint = L.T("Digite o nome do item, em português, inglês ou espanhol.", "Type the item name in English, Portuguese or Spanish.", "Escribe el nombre del objeto en español, inglés o portugués.");
        items.Nothing = L.T("Nenhum item com esse nome.", "No item with that name.", "Ningún objeto con ese nombre.");
        BossesTab.Content = L.T("Bosses", "Bosses", "Jefes");
        ItemsTab.Content = L.T("Itens", "Items", "Objetos");
        BackLabel.Text = L.T("Fundo", "Opacity", "Fondo");
        Label(BackSlider, L.T("Transparência do fundo", "Background opacity", "Transparencia del fondo"));
        SiteButton.ToolTip = L.T("Abrir o site ninscroll.app no navegador", "Open ninscroll.app in the browser", "Abrir ninscroll.app en el navegador");
        Label(CreditsButton, L.T("Créditos", "Credits", "Créditos"));
        Label(CloseButton, L.T("Fechar", "Close", "Cerrar"));
        Label(TrayButton, L.T("Minimizar para a bandeja", "Minimize to the tray", "Minimizar a la bandeja"));
        Label(CompactButton, settings.Compact ? L.T("Mostrar tudo", "Show everything", "Mostrar todo") : L.T("Mostrar só os tempos", "Show only the timers", "Mostrar solo los tiempos"));
        AuthorLabel.Text = L.T("Criador", "Creator", "Creador");
        SourceLabel.Text = L.T("Fontes", "Sources", "Fuentes");
        Disclaimer.Text = L.T("Projeto independente, de fã para fã. Não temos vínculo com o Nin Online nem com o NinScroll.",
            "Independent project, by fans for fans. We are not affiliated with Nin Online or NinScroll.",
            "Proyecto independiente, de fans para fans. No tenemos vínculo con Nin Online ni con NinScroll.");
        CreditsClose.Content = L.T("Voltar", "Back", "Volver");
        Label(ConfigButton, L.T("Configurações", "Settings", "Configuración"));
        ConfigSoundLabel.Text = L.T("Som do aviso", "Alert sound", "Sonido del aviso");
        ConfigLangLabel.Text = L.T("Idioma", "Language", "Idioma");
        ConfigHotkeyLabel.Text = L.T("Atalho para marcar \"Matei\"", "Shortcut for \"Killed\"", "Atajo para marcar \"Lo maté\"");
        HotkeyHelp.Text = L.T("A tecla que marca o boss escolhido, mesmo com o jogo na frente.", "The key that marks the selected boss, even with the game in front.", "La tecla que marca el jefe elegido, aunque el juego esté delante.");
        ConfigClose.Content = L.T("Voltar", "Back", "Volver");
        ShowSound();
        ShowLangChoices();
        ShowHotkey();
        ShowPublished(published);
        ShowHint();
        DrawBosses();
        ListBosses();
        Show(monsters);
        Show(items);
    }
    void ShowHint() => bossHint.Text =
        loading ? L.T("Carregando os bosses do NinScroll…", "Loading bosses from NinScroll…", "Cargando los jefes de NinScroll…")
        : catalog != null ? L.T("Digite acima o nome de um boss para adicionar.", "Type a boss name above to add it.", "Escribe arriba el nombre de un jefe para añadirlo.")
        : L.T("Não consegui baixar os dados do NinScroll. Vou tentar de novo a cada minuto.", "Could not download the NinScroll data. Trying again every minute.", "No pude descargar los datos de NinScroll. Lo intentaré cada minuto.") + "\n(" + loadError + ")";
    void ShowCredits(bool yes)
    {
        if (!yes) { ShowTab(showing); return; }
        BossesPage.Visibility = MonstersPage.Visibility = ItemsPage.Visibility = ConfigPage.Visibility = Visibility.Collapsed;
        CreditsPage.Visibility = Visibility.Visible;
        Tabs.Visibility = Visibility.Collapsed;
    }

    /// <summary>A aba de configuração: som, idioma e o atalho. Abre no lugar das abas, como os créditos.</summary>
    void ShowConfig(bool yes)
    {
        if (!yes) { capturingHotkey = false; Native.CanTakeFocus(this, false); ShowTab(showing); return; }
        BossesPage.Visibility = MonstersPage.Visibility = ItemsPage.Visibility = CreditsPage.Visibility = Visibility.Collapsed;
        ConfigPage.Visibility = Visibility.Visible;
        Tabs.Visibility = Visibility.Collapsed;
        ShowSound();
        ShowLangChoices();
        ShowHotkey();
    }
    void Save()
    {
        settings.Selected = timers.Selected;
        (settings.X, settings.Y, settings.Width, settings.Height) = (Left, Top, Width, fullHeight);
        settings.Save();
    }
    async void Tell(string text)
    {
        Notice.Text = text;
        Notice.Visibility = Visibility.Visible;
        await Task.Delay(TimeSpan.FromSeconds(12));
        if (Notice.Text == text) Notice.Visibility = Visibility.Collapsed;
    }

    void StartTyping(TextBox box)
    {
        Native.CanTakeFocus(this, true);
        Activate();
        box.Focus();
    }

    void ShowTab(Tab tab)
    {
        showing = tab;
        CreditsPage.Visibility = ConfigPage.Visibility = Visibility.Collapsed;
        Tabs.Visibility = settings.Compact ? Visibility.Collapsed : Visibility.Visible;
        foreach (var (t, button, page) in new (Tab, Button, UIElement)[] { (Tab.Bosses, BossesTab, BossesPage), (Tab.Monsters, MonstersTab, MonstersPage), (Tab.Items, ItemsTab, ItemsPage) })
        {
            page.Visibility = t == tab ? Visibility.Visible : Visibility.Collapsed;
            button.BorderBrush = t == tab ? Paint("Hot") : Brushes.Transparent;
        }
    }

    /// <summary>Compacta: some tudo menos os tempos, e a janela fica do tamanho da lista.</summary>
    void ShowCompact()
    {
        bool c = settings.Compact;
        if (c) ShowTab(Tab.Bosses);
        foreach (UIElement e in new UIElement[] { BossSearch, BossFound, Footer, Tabs }) e.Visibility = c ? Visibility.Collapsed : Visibility.Visible;
        // Seta que inverte: janela cheia -> para cima (recolher); compacta -> para baixo (expandir)
        CompactIcon.Data = Geometry.Parse(c ? "M0,2 L4,6 L8,2" : "M0,6 L4,2 L8,6");
        Label(CompactButton, c ? L.T("Mostrar tudo", "Show everything", "Mostrar todo") : L.T("Mostrar só os tempos", "Show only the timers", "Mostrar solo los tiempos"));
        SizeToContent = c ? SizeToContent.Height : SizeToContent.Manual;
        if (!c) Height = fullHeight;
        DrawBosses();
    }

    /// <summary>O NinScroll diz quando publicou dados novos. Só baixa o catálogo de novo quando essa hora muda.</summary>
    async Task LookForNews()
    {
        if (!IsVisible || await Site.Published() is not { } at || (catalog != null && at == published)) return;
        bool first = catalog == null;
        try { (catalog, bool fresh) = await Site.Load(); if (!fresh) return; } catch (Exception) { return; }
        ShowPublished(at);
        ShowHint();
        DrawBosses();
        if (first) { ListBosses(); Show(monsters); Show(items); } else Tell(L.T("O NinScroll publicou dados novos. Já estão valendo aqui.", "NinScroll published new data. It is already in use here.", "NinScroll publicó datos nuevos. Ya se usan aquí."));
    }
    void ShowPublished(DateTime? at)
    {
        published = at;
        DataDate.Text = at is { } t ? L.T("Dados de ", "Data from ", "Datos de ") + t.ToLocalTime().ToString("g", L.Culture) : L.T("Dados da última vez que o site respondeu", "Data from the last time the site answered", "Datos de la última vez que el sitio respondió");
    }

    async Task LoadCatalog()
    {
        try
        {
            var at = await Site.Published(); // antes do catálogo: se publicarem no meio, a próxima conferência percebe
            (catalog, bool fresh) = await Site.Load();
            ShowPublished(fresh ? at : null);
            if (!fresh) Tell(L.T("Sem acesso ao NinScroll agora. Usando os dados da última vez.", "NinScroll is not reachable now. Using the last saved data.", "Sin acceso a NinScroll ahora. Usando los últimos datos guardados."));
        }
        catch (Exception e)
        {
            loadError = (e.InnerException ?? e).Message;
        }
        loading = false;
        ShowHint();
        DrawBosses();
        ListBosses();
        Show(monsters);
        Show(items);
    }

    // ---------- bosses ----------
    void Kill(string id)
    {
        if (catalog?.Boss(id) is not { } boss) return;
        timers.Killed(id, boss.RespawnSeconds!.Value, DateTime.UtcNow);
        DrawBosses();
        Save();
    }
    void AddBoss(Entry boss) { timers.Add(boss.Id); BossSearch.Text = ""; DrawBosses(); Save(); }

    void ListBosses()
    {
        BossFound.Children.Clear();
        foreach (var b in catalog?.SearchBosses(BossSearch.Text) ?? []) BossFound.Children.Add(Row(b, b.Name, catalog!.BossDetail(b), "", () => AddBoss(b)));
    }

    /// <summary>Refaz a lista quando algo muda. O relógio, que muda sempre, é escrito por DrawClocks sem refazer nada.</summary>
    void DrawBosses()
    {
        BossList.Children.Clear();
        rows.Clear();
        foreach (var t in timers.Ordered(DateTime.UtcNow))
        {
            if (catalog?.Boss(t.Id) is not { } boss) continue;
            var row = rows[t.Id] = NewBossRow(boss);
            BossList.Children.Add(row.Root);
        }
        if (rows.Count == 0) BossList.Children.Add(bossHint);
        DrawClocks();
    }

    BossRow NewBossRow(Entry boss)
    {
        var clock = new TextBlock { FontWeight = FontWeights.Bold };
        AutomationProperties.SetAutomationId(clock, "tempo-" + boss.Id);
        var name = new Button { Style = Look("Flat"), Padding = new(0), HorizontalContentAlignment = HorizontalAlignment.Left, ToolTip = catalog!.BossDetail(boss) + "\n" + L.T($"Clique para usar no atalho {HotkeyName(HotMods, HotKey)}", $"Click to use with {HotkeyName(HotMods, HotKey)}", $"Haz clic para usarlo con {HotkeyName(HotMods, HotKey)}"), Content = new TextBlock { Text = boss.Name, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis } };
        name.Click += (_, _) => { timers.Select(boss.Id); DrawBosses(); Save(); };
        var kill = new Button { Style = Look("Main"), Content = L.T("Matei", "Killed", "Lo maté"), VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetAutomationId(kill, "matei-" + boss.Id);
        kill.Click += (_, _) => Kill(boss.Id);
        var remove = new Button { Style = Look("Flat"), Content = "×", FontSize = 17, Foreground = Paint("Dim"), ToolTip = L.T("Tirar da lista", "Remove from the list", "Quitar de la lista"), Padding = new(7, 6, 7, 6), VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(remove, L.T("Tirar ", "Remove ", "Quitar ") + boss.Name);
        remove.Click += (_, _) => { timers.Remove(boss.Id); DrawBosses(); Save(); };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Children = { kill, remove } };
        var root = new Border { Padding = new(8, 5, 4, 5), BorderBrush = Paint("Line"), BorderThickness = new(0, 0, 0, 1), Child = Columns(Picture(boss, 38), new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(8, 0, 8, 0), Children = { name, clock } }, actions) };
        if (boss.Id == timers.Selected) root.Background = Paint("Picked");
        return new(root, clock, actions);
    }

    void DrawClocks()
    {
        var now = DateTime.UtcNow;
        var order = timers.Ordered(now).Where(t => rows.ContainsKey(t.Id)).ToList();
        for (int i = 0; i < order.Count; i++)
        {
            var row = rows[order[i].Id];
            var (text, state) = BossTimers.Clock(order[i], now);
            row.Clock.Text = text;
            row.Clock.FontSize = state == BossState.Waiting ? 13 : 20;
            row.Clock.Foreground = Paint(state switch { BossState.Soon => "Soft", BossState.Spawned => "Good", BossState.Waiting => "Dim", _ => "Ink" });
            row.Actions.Visibility = settings.Compact ? Visibility.Collapsed : Visibility.Visible;
            if (BossList.Children[i] != row.Root) { BossList.Children.Remove(row.Root); BossList.Children.Insert(i, row.Root); }
        }
    }

    // ---------- monstros e itens ----------
    /// <summary>Uma aba de busca. Cada uma guarda a própria pesquisa e as próprias fichas abertas.</summary>
    sealed class Finder(TextBox search, ScrollViewer scroll, StackPanel view, Func<Catalog, string, List<Entry>> find)
    {
        public readonly TextBox Search = search;
        public readonly ScrollViewer Scroll = scroll;
        public readonly StackPanel View = view;
        public readonly Func<Catalog, string, List<Entry>> Find = find;
        public readonly Stack<Entry> Opened = new();   // fichas abertas, para o Voltar
        public string Hint = "", Nothing = "";
    }

    void Show(Finder f)
    {
        f.View.Children.Clear();
        f.Scroll.ScrollToTop();
        if (catalog == null) { f.View.Children.Add(Text(bossHint.Text, 10)); return; }
        if (f.Opened.Count > 0) { ShowEntry(f, f.Opened.Peek()); return; }
        var found = f.Find(catalog, f.Search.Text);
        foreach (var e in found) f.View.Children.Add(Row(e, e.Name, catalog.Detail(e), "", () => Open(f, e)));
        if (found.Count == 0) f.View.Children.Add(Text(Catalog.Normalize(f.Search.Text).Length < 2 ? f.Hint : f.Nothing, 10));
    }

    void Open(Finder f, Entry e) { f.Opened.Push(e); Show(f); }

    void ShowEntry(Finder f, Entry entry)
    {
        var back = new Button { Style = Look("Flat"), Content = "← " + L.T("Voltar", "Back", "Volver"), Foreground = Paint("Soft"), HorizontalAlignment = HorizontalAlignment.Left };
        back.Click += (_, _) => { f.Opened.Pop(); Show(f); };
        f.View.Children.Add(back);
        f.View.Children.Add(new Border { Padding = new(8, 2, 8, 8), Child = Columns(Picture(entry, 40), Lines(entry.Name, catalog!.Detail(entry, full: true)), null) });
        var sections = catalog.Describe(entry);
        foreach (var s in sections)
        {
            f.View.Children.Add(new Border { Background = Paint("Band"), Padding = new(8, 4, 8, 4), Child = new TextBlock { Text = s.Title, FontWeight = FontWeights.SemiBold, Foreground = Paint("Soft") } });
            foreach (var l in s.Lines)
                f.View.Children.Add(
                    l.Item is { } other ? Row(other, l.Title, l.Detail, l.Right, () => Open(f, other))
                    : l.Map != "" ? MapRow(l.Title, l.Map, l.MapId)
                    : new Border { Padding = new(8, 5, 8, 5), BorderBrush = Paint("Line"), BorderThickness = new(0, 0, 0, 1), Child = Columns(null, Lines(l.Title, l.Detail, 0), Right(l.Right)) });
        }
        if (sections.Count == 0) f.View.Children.Add(Text(L.T("O NinScroll ainda não informa de onde vem este item.", "NinScroll does not list where this item comes from yet.", "NinScroll todavía no indica de dónde sale este objeto."), 10));
    }

    // ---------- peças ----------
    Brush Paint(string key) => (Brush)FindResource(key);
    Style Look(string key) => (Style)FindResource(key);
    static TextBlock Text(string text, double margin) => new() { Text = text, Margin = new(margin), TextWrapping = TextWrapping.Wrap };
    TextBlock Right(string text) => new() { Text = text, Foreground = Paint("Good"), FontWeight = FontWeights.SemiBold };

    StackPanel Lines(string title, string detail, double left = 8)
    {
        var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(left, 0, 8, 0), Children = { new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap } } };
        if (detail != "") p.Children.Add(new TextBlock { Text = detail, Style = Look("Small") });
        return p;
    }

    Button Row(Entry e, string title, string detail, string right, Action click)
    {
        var b = new Button { Style = Look("Flat"), HorizontalContentAlignment = HorizontalAlignment.Stretch, BorderBrush = Paint("Line"), BorderThickness = new(0, 0, 0, 1), Content = Columns(Picture(e, 32), Lines(title, detail), Right(right)) };
        AutomationProperties.SetName(b, e.Name);
        AutomationProperties.SetAutomationId(b, e.Id);
        b.Click += (_, _) => click();
        return b;
    }

    /// <summary>Linha de mapa clicável: abre o lugar no ninscroll.app. "slug" é o Id do lugar (ex.: iron-forest) e "mapId" é o número do mapa.</summary>
    Button MapRow(string name, string slug, string mapId = "")
    {
        var text = new TextBlock { Text = name, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Foreground = Paint("Soft"), TextDecorations = TextDecorations.Underline };
        var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(8, 0, 8, 0), Children = { text } };
        var b = new Button
        {
            Style = Look("Flat"),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            BorderBrush = Paint("Line"),
            BorderThickness = new(0, 0, 0, 1),
            ToolTip = L.T("Abrir este mapa no ninscroll.app", "Open this map on ninscroll.app", "Abrir este mapa en ninscroll.app"),
            Content = Columns(null, panel, null), // o texto dourado sublinhado já indica que é um link para o site
        };
        AutomationProperties.SetName(b, name);
        AutomationProperties.SetAutomationId(b, "map-" + slug);
        b.Click += (_, _) => OpenMap(slug, mapId);
        return b;
    }

    static void OpenMap(string slug, string mapId = "")
    {
        // O ninscroll aponta direto para o local com /map/places/<slug>/<número do mapa>; sem o número, cai só na busca.
        string url = "https://ninscroll.app/map/places/" + Uri.EscapeDataString(slug);
        if (mapId != "") url += "/" + Uri.EscapeDataString(mapId);
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception) { } // sem navegador ou link inválido: não faz nada
    }

    static Grid Columns(UIElement? left, UIElement middle, UIElement? right)
    {
        var g = new Grid { ColumnDefinitions = { new() { Width = GridLength.Auto }, new(), new() { Width = GridLength.Auto } } };
        foreach (var (e, i) in new[] { (left, 0), (middle, 1), (right, 2) }) if (e != null) { Grid.SetColumn(e, i); g.Children.Add(e); }
        return g;
    }

    static Image Picture(Entry e, double size)
    {
        var img = new Image { Width = size, Height = size, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center };
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
        async void Fill() => img.Source = await Site.Picture(e); // Picture nunca falha: devolve null
        Fill();
        return img;
    }
}
