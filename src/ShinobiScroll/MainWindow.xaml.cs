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
    readonly Stack<Entry> opened = new();   // fichas abertas, para o Voltar
    readonly TextBlock bossHint = new() { Margin = new(10), TextWrapping = TextWrapping.Wrap };
    Catalog? catalog;
    double fullHeight;
    bool showingItems;
    DateTime? published;   // versão dos dados do NinScroll que está na tela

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
        SoundBox.IsChecked = settings.Sound;
        SoundBox.Click += (_, _) => { settings.Sound = SoundBox.IsChecked == true; ShowSound(); Save(); };
        foreach (var (button, language) in new[] { (LangPt, "pt"), (LangEn, "en"), (LangEs, "es") })
            button.Click += (_, _) => { settings.Language = language; L.Use(language); ShowTexts(); Save(); };
        CloseButton.Click += (_, _) => Close();
        CreditsButton.Click += (_, _) => ShowCredits(CreditsPage.Visibility != Visibility.Visible);
        SiteButton.Click += (_, _) => Process.Start(new ProcessStartInfo("https://ninscroll.app/") { UseShellExecute = true });
        CreditsClose.Click += (_, _) => ShowCredits(false);
        CompactButton.Click += (_, _) => { settings.Compact = !settings.Compact; ShowCompact(); Save(); };
        BossesTab.Click += (_, _) => ShowTab(items: false);
        ItemsTab.Click += (_, _) => ShowTab(items: true);
        Header.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) { DragMove(); Save(); } };

        foreach (var box in new[] { BossSearch, ItemSearch }) box.PreviewMouseLeftButtonDown += (_, _) => StartTyping(box);
        BossSearch.TextChanged += (_, _) => ListBosses();
        ItemSearch.TextChanged += (_, _) => { opened.Clear(); ListItems(); };
        BossSearch.KeyDown += (_, e) => { if (e.Key == Key.Enter && catalog?.SearchBosses(BossSearch.Text).FirstOrDefault() is { } b) AddBoss(b); };
        ItemSearch.KeyDown += (_, e) => { if (e.Key == Key.Enter && opened.Count == 0 && catalog?.SearchItems(ItemSearch.Text, 1).FirstOrDefault() is { } i) Open(i); };

        SourceInitialized += (_, _) =>
        {
            Native.CanTakeFocus(this, false);
            if (!Native.ListenShortcut(this, () => { if (IsVisible) Kill(timers.Selected); })) Tell(L.T("Outro programa já usa Ctrl+Shift+1. O botão Matei continua funcionando.", "Another program already uses Ctrl+Shift+1. The Killed button still works.", "Otro programa ya usa Ctrl+Shift+1. El botón Lo maté sigue funcionando."));
        };
        Deactivated += (_, _) => Native.CanTakeFocus(this, false);
        SizeChanged += (_, _) => { if (!settings.Compact) fullHeight = Height; };
        Closed += (_, _) => Save();
        Loaded += async (_, _) => await LoadCatalog();

        ShowTab(items: false);
        ShowCompact();
        ShowTexts();
        var tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        int n = 0;
        tick.Tick += (_, _) =>
        {
            if (timers.TakeSpawned(DateTime.UtcNow) && settings.Sound && IsVisible) Chime.Play();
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
    void PaintBack()
    {
        double a = settings.Background / 100;
        Back.Background = new SolidColorBrush(Color.FromArgb((byte)(255 * a), 0x24, 0x2B, 0x25));
        Frame.Opacity = HeaderBack.Opacity = .4 + .6 * a; // a moldura nunca some por completo
    }
    static void Label(Control c, string text) { c.ToolTip = text; AutomationProperties.SetName(c, text); }
    void ShowSound() => Label(SoundBox, settings.Sound ? L.T("Som ligado", "Sound on", "Sonido activado") : L.T("Som desligado", "Sound off", "Sonido desactivado"));

    /// <summary>Escreve tudo de novo no idioma escolhido. Os nomes dos bosses e itens também mudam, porque o NinScroll traz os três.</summary>
    void ShowTexts()
    {
        BossSearch.Tag = L.T("Adicionar boss", "Add boss", "Añadir jefe");
        ItemSearch.Tag = L.T("Buscar item", "Search item", "Buscar objeto");
        AutomationProperties.SetName(BossSearch, (string)BossSearch.Tag);
        AutomationProperties.SetName(ItemSearch, (string)ItemSearch.Tag);
        BossesTab.Content = L.T("Bosses", "Bosses", "Jefes");
        ItemsTab.Content = L.T("Itens", "Items", "Objetos");
        BackLabel.Text = L.T("Fundo", "Opacity", "Fondo");
        Label(BackSlider, L.T("Transparência do fundo", "Background opacity", "Transparencia del fondo"));
        SiteButton.ToolTip = L.T("Abrir o site ninscroll.app no navegador", "Open ninscroll.app in the browser", "Abrir ninscroll.app en el navegador");
        CreditsButton.Content = L.T("Créditos", "Credits", "Créditos");
        Label(CloseButton, L.T("Fechar", "Close", "Cerrar"));
        Label(CompactButton, settings.Compact ? L.T("Mostrar tudo", "Show everything", "Mostrar todo") : L.T("Mostrar só os tempos", "Show only the timers", "Mostrar solo los tiempos"));
        AuthorLabel.Text = L.T("Criador", "Creator", "Creador");
        SourceLabel.Text = L.T("Fontes", "Sources", "Fuentes");
        LanguageLabel.Text = L.T("Idioma", "Language", "Idioma");
        Disclaimer.Text = L.T("Projeto independente, de fã para fã. Não temos vínculo com o Nin Online nem com o NinScroll.",
            "Independent project, by fans for fans. We are not affiliated with Nin Online or NinScroll.",
            "Proyecto independiente, de fans para fans. No tenemos vínculo con Nin Online ni con NinScroll.");
        CreditsClose.Content = L.T("Voltar", "Back", "Volver");
        foreach (var (button, language) in new[] { (LangPt, "pt"), (LangEn, "en"), (LangEs, "es") }) button.Style = Look(L.Current == language ? "Main" : "Choice");
        ShowSound();
        ShowPublished(published);
        ShowHint();
        DrawBosses();
        ListBosses();
        if (opened.Count > 0) ShowItem(opened.Peek()); else ListItems();
    }
    void ShowHint() => bossHint.Text =
        loading ? L.T("Carregando os bosses do NinScroll…", "Loading bosses from NinScroll…", "Cargando los jefes de NinScroll…")
        : catalog != null ? L.T("Digite acima o nome de um boss para adicionar.", "Type a boss name above to add it.", "Escribe arriba el nombre de un jefe para añadirlo.")
        : L.T("Não consegui baixar os dados do NinScroll. Vou tentar de novo a cada minuto.", "Could not download the NinScroll data. Trying again every minute.", "No pude descargar los datos de NinScroll. Lo intentaré cada minuto.") + "\n(" + loadError + ")";
    void ShowCredits(bool yes)
    {
        if (!yes) { ShowTab(showingItems); return; }
        BossesPage.Visibility = ItemsPage.Visibility = Visibility.Collapsed;
        CreditsPage.Visibility = Visibility.Visible;
        Tabs.Visibility = Visibility.Collapsed;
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

    void ShowTab(bool items)
    {
        showingItems = items;
        CreditsPage.Visibility = Visibility.Collapsed;
        Tabs.Visibility = settings.Compact ? Visibility.Collapsed : Visibility.Visible;
        BossesPage.Visibility = items ? Visibility.Collapsed : Visibility.Visible;
        ItemsPage.Visibility = items ? Visibility.Visible : Visibility.Collapsed;
        BossesTab.BorderBrush = items ? Brushes.Transparent : Paint("Hot");
        ItemsTab.BorderBrush = items ? Paint("Hot") : Brushes.Transparent;
        if (items && opened.Count == 0) ListItems();
    }

    /// <summary>Compacta: some tudo menos os tempos, e a janela fica do tamanho da lista.</summary>
    void ShowCompact()
    {
        bool c = settings.Compact;
        if (c) ShowTab(items: false);
        foreach (UIElement e in new UIElement[] { BossSearch, BossFound, Footer, Tabs }) e.Visibility = c ? Visibility.Collapsed : Visibility.Visible;
        CompactIcon.Data = Geometry.Parse(c ? "M0,4 H8 M4,0 V8" : "M0,4 H8");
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
        if (first) ListBosses(); else Tell(L.T("O NinScroll publicou dados novos. Já estão valendo aqui.", "NinScroll published new data. It is already in use here.", "NinScroll publicó datos nuevos. Ya se usan aquí."));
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
        if (opened.Count == 0) ListItems();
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
        foreach (var b in catalog?.SearchBosses(BossSearch.Text) ?? []) BossFound.Children.Add(Row(b, catalog!.BossDetail(b), "", () => AddBoss(b)));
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
        var name = new Button { Style = Look("Flat"), Padding = new(0), HorizontalContentAlignment = HorizontalAlignment.Left, ToolTip = catalog!.BossDetail(boss) + "\n" + L.T("Clique para usar no atalho Ctrl+Shift+1", "Click to use with Ctrl+Shift+1", "Haz clic para usarlo con Ctrl+Shift+1"), Content = new TextBlock { Text = boss.Name, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis } };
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

    // ---------- itens ----------
    void ListItems()
    {
        ItemView.Children.Clear();
        ItemScroll.ScrollToTop();
        if (catalog == null) { ItemView.Children.Add(Text(bossHint.Text, 10)); return; }
        var found = catalog.SearchItems(ItemSearch.Text);
        foreach (var i in found) ItemView.Children.Add(Row(i, catalog.ItemDetail(i), "", () => Open(i)));
        if (found.Count == 0) ItemView.Children.Add(Text(Catalog.Normalize(ItemSearch.Text).Length < 2 ? L.T("Digite o nome do item, em português, inglês ou espanhol.", "Type the item name in English, Portuguese or Spanish.", "Escribe el nombre del objeto en español, inglés o portugués.") : L.T("Nenhum item com esse nome.", "No item with that name.", "Ningún objeto con ese nombre."), 10));
    }

    void Open(Entry item) { opened.Push(item); ShowItem(item); }

    void ShowItem(Entry item)
    {
        ItemView.Children.Clear();
        ItemScroll.ScrollToTop();
        var back = new Button { Style = Look("Flat"), Content = "← " + L.T("Voltar", "Back", "Volver"), Foreground = Paint("Soft"), HorizontalAlignment = HorizontalAlignment.Left };
        back.Click += (_, _) => { opened.Pop(); if (opened.Count > 0) ShowItem(opened.Peek()); else ListItems(); };
        ItemView.Children.Add(back);
        ItemView.Children.Add(new Border { Padding = new(8, 2, 8, 8), Child = Columns(Picture(item, 40), Lines(item.Name, catalog!.ItemDetail(item, level: true)), null) });
        var sections = catalog.Describe(item);
        foreach (var s in sections)
        {
            ItemView.Children.Add(new Border { Background = Paint("Band"), Padding = new(8, 4, 8, 4), Child = new TextBlock { Text = s.Title, FontWeight = FontWeights.SemiBold, Foreground = Paint("Soft") } });
            foreach (var l in s.Lines)
                ItemView.Children.Add(l.Item is { } other ? Row(other, l.Detail, l.Right, () => Open(other))
                    : new Border { Padding = new(8, 5, 8, 5), BorderBrush = Paint("Line"), BorderThickness = new(0, 0, 0, 1), Child = Columns(null, Lines(l.Title, l.Detail, 0), Right(l.Right)) });
        }
        if (sections.Count == 0) ItemView.Children.Add(Text(L.T("O NinScroll ainda não informa de onde vem este item.", "NinScroll does not list where this item comes from yet.", "NinScroll todavía no indica de dónde sale este objeto."), 10));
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

    Button Row(Entry e, string detail, string right, Action click)
    {
        var b = new Button { Style = Look("Flat"), HorizontalContentAlignment = HorizontalAlignment.Stretch, BorderBrush = Paint("Line"), BorderThickness = new(0, 0, 0, 1), Content = Columns(Picture(e, 32), Lines(e.Name, detail), Right(right)) };
        AutomationProperties.SetName(b, e.Name);
        AutomationProperties.SetAutomationId(b, e.Id);
        b.Click += (_, _) => click();
        return b;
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
