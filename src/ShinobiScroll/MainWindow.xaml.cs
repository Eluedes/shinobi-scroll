using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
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
    bool snowStarted;
    bool fogosStarted;
    enum Tab { Bosses, Monsters, Items }
    Tab showing;
    DateTime? published;   // versão dos dados do NinScroll que está na tela

    bool inTray;                 // minimizado para a bandeja (ao lado do relógio)
    public bool InTray => inTray; // enquanto true, o App não reabre a janela sozinho
    System.Windows.Forms.NotifyIcon? tray;
    Balloon? balloon;            // balão de aviso que aparece sobre o jogo
    FloatingPip? pip;            // botão flutuante que aparece ao minimizar (em vez da bandeja)
    string balloonId = "";       // boss que o balão está mostrando agora

    bool loading = true;
    string loadError = "";

    sealed record BossRow(Border Root, TextBlock Clock, UIElement Actions);

    public MainWindow()
    {
        InitializeComponent();
        if (Tema.Emoji.Length > 0)
            TitleText.Text = (string)FindResource("AppName") + "  " + Tema.Emoji; // enfeite do tema no título
        if (Tema.Neve)
            Loaded += (_, _) => StartSnow(); // neve caindo por cima da janela
        if (Tema.Fogos)
            Loaded += (_, _) => StartFogos(); // fogos de artifício subindo e estourando
        UpdateBar.MouseLeftButtonUp += (_, _) => Atualizar.Instalar(); // clicar na barra "atualização disponível" atualiza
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
        VoiceEarlySwitch.Click += (_, _) => { settings.VoiceEarly = !(settings.VoiceEarly ?? true); ShowSound(); Save(); };
        VoiceSpawnSwitch.Click += (_, _) => { settings.VoiceSpawn = !(settings.VoiceSpawn ?? true); ShowSound(); Save(); };
        VoiceNameOnlySwitch.Click += (_, _) => { settings.VoiceNameOnly = !(settings.VoiceNameOnly ?? false); ShowSound(); Save(); };
        if (settings.Voice ?? true) Vozes.Prepare(); // baixa/importa o pacote de áudios cedo, sem travar o 1º aviso
        VolumeSlider.ValueChanged += (_, _) => { settings.Volume = VolumeSlider.Value; ShowVolume(); };
        VolumeSlider.PreviewMouseLeftButtonUp += (_, _) => { Save(); TrySound(); };
        HotkeyButton.Click += (_, _) => StartCaptureHotkey();
        PreviewKeyDown += CaptureHotkey;
        CloseButton.Click += (_, _) => Close();
        CreditsButton.Click += (_, _) => ShowCredits(CreditsPage.Visibility != Visibility.Visible);
        SiteButton.Click += (_, _) => Process.Start(new ProcessStartInfo("https://ninscroll.app/") { UseShellExecute = true });
        CreditsClose.Click += (_, _) => ShowCredits(false);
        GuimaButton.Click += (_, _) => Process.Start(new ProcessStartInfo("https://guima.net") { UseShellExecute = true }); // site da Guima
        ConfigClose.Click += (_, _) => ShowConfig(false);
        var ver = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
        VersionLabel.Text = "Shinobi Scroll v" + ver!.Major + "." + ver.Minor;
        CompactButton.Click += (_, _) => { settings.Compact = !settings.Compact; ShowCompact(); Save(); };
        TrayButton.Click += (_, _) => Minimize();
        MinModeSwitch.Click += (_, _) => { settings.MinimizePip = !(settings.MinimizePip ?? true); ShowSound(); Save(); };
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
        Closed += (_, _) => { Save(); tray?.Dispose(); balloon?.Close(); pip?.Close(); };
        Loaded += async (_, _) => await LoadCatalog();

        ShowTab(Tab.Bosses);
        ShowCompact();
        ShowTexts();
        var tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        int n = 0;
        tick.Tick += (_, _) =>
        {
            var now = DateTime.UtcNow;
            // No instante do nascimento: se a voz está ligada (ela mesma anuncia "nasceu"), NÃO toca o barulho padrão
            // — a voz entra no lugar do barulho, como o Rafael idealizou. TakeSpawned precisa ser chamado de qualquer
            // jeito (marca o boss como já anunciado), por isso guardo o resultado antes de decidir pelo som.
            bool nasceu = timers.TakeSpawned(now);
            bool vozNoNascimento = (settings.Voice ?? true) && (settings.VoiceSpawn ?? true);
            if (nasceu && (IsVisible || inTray) && !vozNoNascimento) TrySound();
            AnnounceVoice(now);
            UpdateBalloon(now);
            DrawClocks();
            if (n++ % 8 == 0 && IsVisible) Native.KeepOnTop(this); // alguns jogos se colocam na frente ao ganhar o foco
        };
        tick.Start();
        var news = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        news.Tick += async (_, _) => { await LookForNews(); news.Interval = TimeSpan.FromMinutes(catalog == null ? 1 : 15); }; // sem dados, tenta de novo mais cedo
        news.Start();
        // Procura atualização logo ao abrir (a busca é assíncrona e não trava a janela). Se houver versão nova,
        // OnUpdateFound pergunta na hora e mostra a barra "atualização disponível". O pequeno atraso só deixa a
        // janela aparecer antes da pergunta.
        var upd = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        upd.Tick += (_, _) => { upd.Stop(); Atualizar.Procurar(OnUpdateFound); };
        upd.Start();
    }

    // Chamado quando há uma versão nova: pergunta na hora e deixa a barra visível para atualizar depois.
    void OnUpdateFound(Version nova)
    {
        string v = Atualizar.VersaoNova(), nome = (string)FindResource("AppName");
        UpdateBarText.Text = L.T($"Atualização disponível ({v}) — clique aqui para atualizar",
                                 $"Update available ({v}) — click here to update",
                                 $"Actualización disponible ({v}) — haz clic aquí para actualizar");
        UpdateBar.Visibility = Visibility.Visible;
        var r = MessageBox.Show(
            L.T($"Saiu a versão {v}. Quer atualizar agora?",
                $"Version {v} is out. Update now?",
                $"Salió la versión {v}. ¿Actualizar ahora?"),
            nome, MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (r == MessageBoxResult.Yes) Atualizar.Instalar();
        // Se clicar Não, a barra continua visível; clicar nela atualiza (ver o construtor).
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

    /// <summary>Minimiza do jeito escolhido nas Configurações: botão flutuante (padrão) ou bandeja.</summary>
    void Minimize()
    {
        if (settings.MinimizePip ?? true) HideToPip();
        else HideToTray();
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

    /// <summary>Esconde a janela e deixa um botãozinho flutuante na tela, por cima do jogo. Os tempos continuam contando.</summary>
    void HideToPip()
    {
        inTray = true;
        pip ??= NewPip();
        pip.Show();
        pip.Place(settings.PipX, settings.PipY); // depois do Show: só aí dá para converter as coordenadas e ancorar na janela do jogo
        Native.CanTakeFocus(pip, false);
        Hide();
    }

    /// <summary>Minimizado no botão flutuante: some com o botão quando o jogo fecha ou é minimizado, e traz de volta (no canto do jogo) quando ele reaparece.</summary>
    public void SyncPip(bool gameForeground)
    {
        if (!inTray || pip == null) return; // só vale quando está minimizado no botão flutuante
        if (gameForeground)
        {
            if (!pip.IsVisible) { pip.Show(); pip.Place(settings.PipX, settings.PipY); Native.CanTakeFocus(pip, false); }
        }
        else if (pip.IsVisible) pip.Hide(); // jogo em segundo plano (alt-tab, clicou noutra janela): esconde o botão
    }

    FloatingPip NewPip()
    {
        var p = new FloatingPip();
        p.Clicked += RestoreFromTray;
        p.Moved += (x, y) => { settings.PipX = x; settings.PipY = y; Save(); };
        return p;
    }

    /// <summary>Volta da bandeja ou do botão flutuante: fecha o balão, some o ícone/botão e mostra a janela de novo.</summary>
    public void RestoreFromTray()
    {
        inTray = false;
        balloon?.Hide();
        balloonId = "";
        if (tray != null) tray.Visible = false;
        pip?.Hide();
        Show();
        Native.KeepOnTop(this);
    }

    void ExitApp()
    {
        if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }
        balloon?.Close();
        pip?.Close();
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

    readonly Dictionary<string, int> voiceSaid = []; // menor marca de voz já falada para cada boss (60, 20, 10 ou 0=nasceu); 999 = nada ainda
    readonly Dictionary<string, DateTime> voiceWhen = []; // o SpawnsUtc que estou seguindo; se mudar, foi uma morte nova e a contagem de voz recomeça

    /// <summary>
    /// Avisa por voz a 20s e a 10s de cada nascimento, uma vez cada. Ao marcar o boss de novo, recomeça.
    /// A frase começa <b>antes</b> do alvo, pela duração do áudio (nome do boss + frase do aviso), para
    /// <b>terminar</b> exatamente nos 20s e nos 10s — sem um aviso atropelar o outro.
    /// </summary>
    void AnnounceVoice(DateTime now)
    {
        if (!(settings.Voice ?? true) || !(IsVisible || inTray) || catalog == null) return;
        string style = settings.VoiceStyle == "masculina" ? "masculina" : "feminina";
        string lang = L.Current;
        bool early = settings.VoiceEarly ?? true;     // aviso ~1 min antes
        bool spawned = settings.VoiceSpawn ?? true;    // aviso no instante do nascimento
        bool onlyName = settings.VoiceNameOnly ?? false; // aviso curto: só o nome
        foreach (var t in timers.List)
        {
            if (t.SpawnsUtc is not { } at) { voiceSaid.Remove(t.Id); voiceWhen.Remove(t.Id); continue; }
            double rem = (at - now).TotalSeconds;
            // Morte nova (SpawnsUtc mudou): recomeça a contagem de voz. Sem isso, um boss de respawn curto (<=66s, como
            // o Guima de 60s) nunca passava por "rem > 66" e, depois do 1º nascimento, ficava com voiceSaid=0 para sempre
            // — aí nenhum aviso (nem o "nasceu") tocava nas mortes seguintes.
            if (!voiceWhen.TryGetValue(t.Id, out var quando) || quando != at) { voiceWhen[t.Id] = at; voiceSaid.Remove(t.Id); }
            if (rem > 66) { voiceSaid[t.Id] = 999; continue; } // longe ainda: nada a fazer (e rearma para o próximo ciclo)
            // Antecipa pela duração da frase (nome do boss + aviso) para TERMINAR na marca. No modo curto conta só o nome.
            // Cada clipe dá 0 quando o pacote ainda não chegou (aí o aviso sai em cima da hora, sem antecipar).
            double nome = Vozes.DurationMs(style, lang, t.Id + ".mp3") / 1000.0;
            double lead60 = nome + (onlyName ? 0 : Vozes.DurationMs(style, lang, "aviso-60.mp3") / 1000.0);
            double lead20 = nome + (onlyName ? 0 : Vozes.DurationMs(style, lang, "aviso-20.mp3") / 1000.0);
            double lead10 = nome + (onlyName ? 0 : Vozes.DurationMs(style, lang, "aviso-10.mp3") / 1000.0);
            // Primeira vez que vejo este boss já dentro da janela (respawn curto, tipo Kiritomo ~15s, ou o app
            // acabou de abrir): só anuncio as marcas que ainda estão À FRENTE. As que já passaram eu marco sem
            // falar — assim nunca digo "20 segundos" quando faltam 15, nem "1 minuto" num boss que nasce em 40s.
            if (!voiceSaid.TryGetValue(t.Id, out int said))
            {
                said = 999;
                if (rem <= 60 + lead60) said = 60;
                if (rem <= 20 + lead20) said = 20;
                if (rem <= 10 + lead10) said = 10;
                if (rem <= 0) said = 0;
                voiceSaid[t.Id] = said;
            }
            if (early && rem <= 60 + lead60 && rem > 20 + lead20 && said > 60) { voiceSaid[t.Id] = 60; SayIn(t.Id, 60); }
            else if (rem <= 20 + lead20 && rem > 10 + lead10 && said > 20) { voiceSaid[t.Id] = 20; SayIn(t.Id, 20); }
            else if (rem <= 10 + lead10 && rem > 0 && said > 10) { voiceSaid[t.Id] = 10; SayIn(t.Id, 10); }
            else if (spawned && rem <= 0 && rem > -15 && said > 0) { voiceSaid[t.Id] = 0; SayIn(t.Id, 0); } // nasceu agora
        }
    }

    // seconds: 60/20/10 = aviso antes do nascimento; 0 = anúncio no instante em que nasce ("nasceu").
    async void SayIn(string id, int seconds)
    {
        if (catalog?.Boss(id) is not { } boss) return;
        bool onlyName = settings.VoiceNameOnly ?? false;
        // Texto de reserva (voz do Windows), caso falte algum clipe gravado.
        string text = seconds switch
        {
            60 => L.T($"Fica de olho. O {boss.Name} nasce em um minuto.",
                      $"Heads up. {boss.Name} spawns in one minute.",
                      $"Atento. El {boss.Name} aparece en un minuto."),
            0  => L.T($"O {boss.Name} nasceu agora.",
                      $"{boss.Name} just spawned.",
                      $"El {boss.Name} acaba de aparecer."),
            > 10 => L.T($"Fica de olho. O {boss.Name} vai renascer em {seconds} segundos.",
                      $"Heads up. {boss.Name} is about to respawn in {seconds} seconds.",
                      $"Atento. El {boss.Name} va a reaparecer en {seconds} segundos."),
            _  => L.T($"Prepara, que o {boss.Name} renasce em {seconds} segundos.",
                      $"Get ready, {boss.Name} respawns in {seconds} seconds.",
                      $"Prepárate, el {boss.Name} reaparece en {seconds} segundos."),
        };
        if (onlyName && seconds != 0) text = boss.Name; // aviso curto: só o nome (o "nasceu" é o próprio momento, mantém a frase)
        // Áudios gravados e protegidos (ver Vozes): toca o nome do boss e depois a frase (aviso-60/20/10 ou "nasceu"),
        // decifrando cada clipe num arquivo temporário. No modo curto, só o nome. Faltando clipe, cai para a voz do Windows.
        string style = settings.VoiceStyle == "masculina" ? "masculina" : "feminina";
        string? nome = await Vozes.Clip(style, L.Current, id + ".mp3");
        string? segundo = null;
        if (seconds == 0) segundo = await Vozes.Clip(style, L.Current, "nasceu.mp3");
        else if (!onlyName) segundo = await Vozes.Clip(style, L.Current, $"aviso-{seconds}.mp3");
        bool curtoSoNome = onlyName && seconds != 0; // só o nome: não precisa do segundo clipe
        if (nome != null && (segundo != null || curtoSoNome))
            Voice.PlayTemp(segundo != null ? new[] { nome, segundo } : new[] { nome }, settings.Volume ?? 70);
        else if (nome == null && segundo != null) // nome não gravado (ex.: boss de teste "Guima"), mas o aviso sim: toca só o aviso gravado
            Voice.PlayTemp(new[] { segundo }, settings.Volume ?? 70);
        else { Vozes.Discard(nome); Vozes.Discard(segundo); Voice.Say(text, L.Current, settings.Volume ?? 70); }
    }

    // Neve do tema de Natal: flocos brancos caindo de leve por cima da janela. Só roda com o tema ligado.
    void StartSnow()
    {
        if (snowStarted) return;
        snowStarted = true;
        var rnd = new Random();
        string[] flocos = { "\u2744", "\u2745", "\u2746" }; // ❄ ❅ ❆
        for (int i = 0; i < 18; i++)
        {
            var floco = new TextBlock
            {
                Text = flocos[rnd.Next(flocos.Length)],
                Foreground = Brushes.White,
                FontSize = rnd.Next(8, 18),
                Opacity = 0.35 + rnd.NextDouble() * 0.5,
                IsHitTestVisible = false,
            };
            floco.Effect = new DropShadowEffect { ShadowDepth = 0, BlurRadius = 3, Color = Colors.White, Opacity = 0.6 };
            Snow.Children.Add(floco);
            Cair(floco, rnd);
        }
    }

    // Faz um floco cair do topo até embaixo com uma leve oscilação; ao chegar embaixo, recomeça no topo noutro lugar.
    void Cair(TextBlock floco, Random rnd)
    {
        double w = Snow.ActualWidth > 0 ? Snow.ActualWidth : Width;
        double h = Snow.ActualHeight > 0 ? Snow.ActualHeight : Height;
        double x = rnd.NextDouble() * Math.Max(w - 12, 12);
        double dur = 6 + rnd.NextDouble() * 7;      // 6–13s para descer
        double atraso = rnd.NextDouble() * 6;        // começa espalhado no tempo
        Canvas.SetLeft(floco, x);
        var descer = new DoubleAnimation(-20, h + 20, TimeSpan.FromSeconds(dur)) { BeginTime = TimeSpan.FromSeconds(atraso) };
        descer.Completed += (_, _) => Cair(floco, rnd); // recomeça no topo, nova posição
        var balancar = new DoubleAnimation(x - 11, x + 11, TimeSpan.FromSeconds(dur / 2)) { BeginTime = TimeSpan.FromSeconds(atraso), AutoReverse = true };
        floco.BeginAnimation(Canvas.TopProperty, descer);
        floco.BeginAnimation(Canvas.LeftProperty, balancar);
    }

    // ---- Fogos de artifício (tema de Ano Novo) ----
    static readonly string[] CoresFogos = { "#FFD36A", "#FF6B5E", "#F2EEE6", "#7FD08A", "#6AB8FF", "#D64541" };
    int fogosN; // conta os estouros, para mostrar o "2027" de vez em quando

    void StartFogos()
    {
        if (fogosStarted) return;
        fogosStarted = true;
        AgendarFoguete(new Random());
    }

    // Agenda o próximo foguete num intervalo aleatório, para não saírem todos juntos.
    void AgendarFoguete(Random rnd)
    {
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900 + rnd.Next(1500)) };
        t.Tick += (_, _) => { t.Stop(); Foguete(rnd); AgendarFoguete(rnd); };
        t.Start();
    }

    // Um foguete sobe do rodapé até um ponto alto e, ao chegar lá, estoura.
    void Foguete(Random rnd)
    {
        double w = Snow.ActualWidth > 0 ? Snow.ActualWidth : Width;
        double h = Snow.ActualHeight > 0 ? Snow.ActualHeight : Height;
        if (w < 24 || h < 24) return;
        double bx = 24 + rnd.NextDouble() * Math.Max(w - 48, 1); // onde vai estourar (x)
        double by = h * (0.16 + rnd.NextDouble() * 0.30);        // altura do estouro
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(CoresFogos[rnd.Next(CoresFogos.Length)]));
        var foguete = new TextBlock { Text = "\u2022", Foreground = brush, FontSize = 10, IsHitTestVisible = false }; // •
        foguete.Effect = new DropShadowEffect { ShadowDepth = 0, BlurRadius = 6, Color = brush.Color, Opacity = 0.9 };
        Canvas.SetLeft(foguete, bx);
        Canvas.SetTop(foguete, h);
        Snow.Children.Add(foguete);
        var subir = new DoubleAnimation(h, by, TimeSpan.FromSeconds(0.55 + rnd.NextDouble() * 0.25))
            { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
        subir.Completed += (_, _) => { Snow.Children.Remove(foguete); Estourar(bx, by, brush.Color, rnd); };
        foguete.BeginAnimation(Canvas.TopProperty, subir);
    }

    // Estouro: várias partículas saindo do ponto, com leve queda, sumindo. De vez em quando mostra o ano.
    void Estourar(double bx, double by, Color cor, Random rnd)
    {
        int n = 20 + rnd.Next(10);
        for (int i = 0; i < n; i++)
        {
            double ang = Math.PI * 2 * i / n + rnd.NextDouble() * 0.2;
            double raio = 24 + rnd.NextDouble() * 46;
            double tx = bx + Math.Cos(ang) * raio;
            double ty = by + Math.Sin(ang) * raio + 14; // +14 = leve gravidade para baixo
            var p = new TextBlock { Text = "\u2022", Foreground = new SolidColorBrush(cor), FontSize = rnd.Next(7, 12), IsHitTestVisible = false };
            p.Effect = new DropShadowEffect { ShadowDepth = 0, BlurRadius = 5, Color = cor, Opacity = 0.9 };
            Canvas.SetLeft(p, bx);
            Canvas.SetTop(p, by);
            Snow.Children.Add(p);
            double dur = 0.8 + rnd.NextDouble() * 0.6;
            var ax = new DoubleAnimation(bx, tx, TimeSpan.FromSeconds(dur)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
            var ay = new DoubleAnimation(by, ty, TimeSpan.FromSeconds(dur)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
            var af = new DoubleAnimation(1, 0, TimeSpan.FromSeconds(dur)) { BeginTime = TimeSpan.FromSeconds(dur * 0.4) };
            af.Completed += (_, _) => Snow.Children.Remove(p);
            p.BeginAnimation(Canvas.LeftProperty, ax);
            p.BeginAnimation(Canvas.TopProperty, ay);
            p.BeginAnimation(UIElement.OpacityProperty, af);
        }
        if (++fogosN % 3 == 0) MostrarAno(bx, by);
    }

    // Mostra "2027" no ponto do estouro, crescendo e sumindo.
    void MostrarAno(double bx, double by)
    {
        var ano = new TextBlock
        {
            Text = "2027",
            Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFD36A")),
            FontSize = 20,
            FontWeight = FontWeights.Bold,
            IsHitTestVisible = false,
            RenderTransformOrigin = new Point(0.5, 0.5),
        };
        ano.Effect = new DropShadowEffect { ShadowDepth = 0, BlurRadius = 8, Color = Colors.Orange, Opacity = 0.9 };
        var escala = new ScaleTransform(0.6, 0.6);
        ano.RenderTransform = escala;
        Canvas.SetLeft(ano, bx - 24);
        Canvas.SetTop(ano, by - 14);
        Snow.Children.Add(ano);
        var cresce = new DoubleAnimation(0.6, 1.25, TimeSpan.FromSeconds(1.3)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
        var some = new DoubleAnimation(1, 0, TimeSpan.FromSeconds(1.3)) { BeginTime = TimeSpan.FromSeconds(0.5) };
        some.Completed += (_, _) => Snow.Children.Remove(ano);
        escala.BeginAnimation(ScaleTransform.ScaleXProperty, cresce);
        escala.BeginAnimation(ScaleTransform.ScaleYProperty, cresce);
        ano.BeginAnimation(UIElement.OpacityProperty, some);
    }

    void ShowSound()
    {
        SoundState.Text = settings.Sound ? L.T("O som está ligado.", "Sound is on.", "El sonido está activado.") : L.T("O som está desligado.", "Sound is off.", "El sonido está desactivado.");
        SoundSwitch.Content = settings.Sound ? L.T("Desligar", "Turn off", "Apagar") : L.T("Ligar", "Turn on", "Encender");
        VoiceLabel.Text = L.T("Aviso por voz", "Voice alert", "Aviso por voz");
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
        VoiceMoreLabel.Text = L.T("Mais avisos (quando a voz está ligada)", "More alerts (when voice is on)", "Más avisos (con la voz activada)");
        bool early = settings.VoiceEarly ?? true, spawned = settings.VoiceSpawn ?? true, onlyName = settings.VoiceNameOnly ?? false;
        VoiceEarlyLabel.Text = L.T("Avisar 1 min antes", "Warn 1 min before", "Avisar 1 min antes");
        VoiceSpawnLabel.Text = L.T("Avisar quando nascer", "Announce on spawn", "Avisar al aparecer");
        VoiceNameOnlyLabel.Text = L.T("Aviso curto (só o nome)", "Short alert (name only)", "Aviso corto (solo el nombre)");
        string on = L.T("Ligado", "On", "Activado"), off = L.T("Desligado", "Off", "Desactivado");
        VoiceEarlySwitch.Style = Look(early ? "Main" : "Choice"); VoiceEarlySwitch.Content = early ? on : off;
        VoiceSpawnSwitch.Style = Look(spawned ? "Main" : "Choice"); VoiceSpawnSwitch.Content = spawned ? on : off;
        VoiceNameOnlySwitch.Style = Look(onlyName ? "Main" : "Choice"); VoiceNameOnlySwitch.Content = onlyName ? on : off;
        ConfigWindowLabel.Text = L.T("Janela", "Window", "Ventana");
        MinModeLabel.Text = L.T("Ao minimizar", "When minimized", "Al minimizar");
        MinModeSwitch.Content = (settings.MinimizePip ?? true)
            ? L.T("Botão flutuante", "Floating button", "Botón flotante")
            : L.T("Bandeja", "Tray", "Bandeja");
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
        Label(TrayButton, L.T("Minimizar", "Minimize", "Minimizar"));
        Label(CompactButton, settings.Compact ? L.T("Mostrar tudo", "Show everything", "Mostrar todo") : L.T("Mostrar só os tempos", "Show only the timers", "Mostrar solo los tiempos"));
        GuimaLabel.Text = L.T("Uma ferramenta da Guima", "A Guima tool", "Una herramienta de Guima");
        GuimaButton.Content = "guima.net";
        GuimaButton.ToolTip = L.T("Abrir o site da Guima (guima.net)", "Open the Guima site (guima.net)", "Abrir el sitio de Guima (guima.net)");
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

    /// <summary>Abre a ficha de uma entrada na aba a que ela pertence: item vai para a aba Itens, monstro/boss para a aba Monstros. Assim, clicar num item que o monstro dropa leva a pessoa direto para a aba Itens já mostrando aquele item.</summary>
    void OpenRouted(Entry e)
    {
        bool item = e.Category == "items";
        var f = item ? items : monsters;
        ShowTab(item ? Tab.Items : Tab.Monsters);
        Open(f, e);
    }

    void ShowEntry(Finder f, Entry entry)
    {
        var back = new Button { Style = Look("Flat"), Content = "← " + L.T("Voltar", "Back", "Volver"), Foreground = Paint("Soft"), HorizontalAlignment = HorizontalAlignment.Left };
        back.Click += (_, _) => { f.Opened.Pop(); Show(f); };
        f.View.Children.Add(back);
        f.View.Children.Add(new Border { Padding = new(8, 2, 8, 8), Child = Columns(Picture(entry, 40), Lines(entry.Name, catalog!.Detail(entry, full: true)), null) });
        // Item que vem em várias raridades de mesmo nome: os atributos aparecem em abas (uma por raridade), aqui na própria ficha.
        var variants = catalog.Variants(entry);
        if (variants.Count > 0) f.View.Children.Add(VariantCard(variants));
        var sections = catalog.Describe(entry);
        foreach (var s in sections)
        {
            f.View.Children.Add(new Border { Background = Paint("Band"), Padding = new(8, 4, 8, 4), Child = new TextBlock { Text = s.Title, FontWeight = FontWeights.SemiBold, Foreground = Paint("Soft") } });
            foreach (var l in s.Lines)
                f.View.Children.Add(
                    l.Item is { } other ? Row(other, l.Title, l.Detail, l.Right, () => OpenRouted(other))
                    : l.Map != "" ? MapRow(l.Title, l.Map, l.MapId)
                    : new Border { Padding = new(8, 5, 8, 5), BorderBrush = Paint("Line"), BorderThickness = new(0, 0, 0, 1), Child = Columns(null, Lines(l.Title, l.Detail, 0), Right(l.Right)) });
        }
        if (sections.Count == 0 && variants.Count == 0) f.View.Children.Add(Text(L.T("O NinScroll ainda não informa de onde vem este item.", "NinScroll does not list where this item comes from yet.", "NinScroll todavía no indica de dónde sale este objeto."), 10));
    }

    /// <summary>Cartão de atributos com abas de raridade: uma aba por raridade (Raro, Único…); clicar troca os status mostrados, tudo dentro da própria ficha do item.</summary>
    UIElement VariantCard(List<(string Rarity, List<Core.Line> Stats)> variants)
    {
        var card = new StackPanel();
        card.Children.Add(new Border { Background = Paint("Band"), Padding = new(8, 4, 8, 4), Child = new TextBlock { Text = L.T("Atributos", "Attributes", "Atributos"), FontWeight = FontWeights.SemiBold, Foreground = Paint("Soft") } });
        var tabs = new WrapPanel { Margin = new(8, 6, 8, 0) };
        var body = new StackPanel { Margin = new(0, 2, 0, 0) };
        var buttons = new List<Button>();
        void Select(int pick)
        {
            body.Children.Clear();
            foreach (var l in variants[pick].Stats)
                body.Children.Add(new Border { Padding = new(8, 5, 8, 5), BorderBrush = Paint("Line"), BorderThickness = new(0, 0, 0, 1), Child = Columns(null, Lines(l.Title, l.Detail, 0), Right(l.Right)) });
            for (int j = 0; j < buttons.Count; j++) buttons[j].BorderBrush = j == pick ? Paint("Hot") : Brushes.Transparent;
        }
        for (int i = 0; i < variants.Count; i++)
        {
            int idx = i;
            var b = new Button { Style = Look("Flat"), Content = variants[i].Rarity, Margin = new(0, 0, 6, 4), Padding = new(8, 3, 8, 3), BorderThickness = new(0, 0, 0, 2), FontWeight = FontWeights.SemiBold };
            b.Click += (_, _) => Select(idx);
            AutomationProperties.SetName(b, variants[i].Rarity);
            buttons.Add(b);
            tabs.Children.Add(b);
        }
        card.Children.Add(tabs);
        card.Children.Add(body);
        Select(0);
        return card;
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
