using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NinBossTimer.Core;

namespace NinBossTimer;

public partial class MainWindow : Window
{
    const string Unnamed = "Boss sem nome";
    readonly Settings settings = Settings.Load();
    readonly ObservableCollection<Boss> bosses;
    readonly Dictionary<string, string> shown = [];
    readonly DeathDetector detector = new();
    readonly Ocr ocr = new();
    readonly OverlayWindow overlay;
    readonly DispatcherTimer loop = new() { Interval = TimeSpan.FromMilliseconds(150) };
    readonly bool ready;
    DateTime nextRead, nextDraw, nextSearch;
    bool reading, filling;
    int fight;
    DemoWindow? demo;

    public MainWindow()
    {
        InitializeComponent();
        bosses = new(settings.Bosses);
        BossGrid.ItemsSource = new ListCollectionView(bosses); // visão própria: a busca não pode mexer na lista de Timers
        Fallback.ItemsSource = bosses;
        Fallback.SelectedValue = settings.FallbackBoss;
        OpacitySlider.Value = settings.OverlayOpacity;
        ThresholdSlider.Value = settings.KillThreshold;
        SoundBox.IsChecked = settings.Sound;
        overlay = new OverlayWindow { Left = settings.OverlayX, Top = settings.OverlayY };
        ready = true;
        ApplySliders();
        RefreshGames();
        Say(!ocr.Available ? "Este Windows não tem leitura de texto. O timer vai usar o boss escolhido em Timers."
            : settings.Bar is null ? "Marque a barra de HP para começar." : "Pronto. Esperando um boss.");
        Loaded += (_, _) => { overlay.Show(); loop.Start(); };
        loop.Tick += (_, _) => Tick();
    }

    void Say(string s) => Status.Text = s;

    void Save()
    {
        settings.Bosses = [.. bosses.Where(b => b.Name.Trim() != "")];
        if (overlay.IsLoaded) (settings.OverlayX, settings.OverlayY) = (overlay.Left, overlay.Top);
        settings.Save();
    }

    protected override void OnClosing(CancelEventArgs e) { loop.Stop(); BossGrid.CommitEdit(DataGridEditingUnit.Row, true); Save(); overlay.Close(); demo?.Close(); base.OnClosing(e); }

    // ---- janela do jogo ----

    void RefreshGames()
    {
        var old = (Games.SelectedItem as GameWindow)?.Handle;
        var list = Native.Windows();
        filling = true;
        Games.ItemsSource = list;
        Games.SelectedItem = list.FirstOrDefault(w => w.Handle == old) ?? Native.FindGame(list, settings.GameTitle);
        filling = false;
        ShowGame();
    }

    void ShowGame() => GameState.Text = Games.SelectedItem is GameWindow g ? $"Jogo encontrado: {g.Title}" : "Procurando o Nin Online. Abra o jogo e ele será reconhecido.";

    void Games_Changed(object s, SelectionChangedEventArgs e)
    {
        if (filling || !ready) return;
        if (Games.SelectedItem is GameWindow g && demo is null) { settings.GameTitle = g.Title; Save(); }
        ShowGame();
    }

    void Refresh_Click(object s, RoutedEventArgs e) => RefreshGames();

    async Task<(BitmapSource Shot, Area Area)?> Snip(string hint)
    {
        if (Games.SelectedItem is not GameWindow g || Native.ClientArea(g.Handle) is not { } rect) { Say("Abra o Nin Online primeiro."); return null; }
        WindowState = WindowState.Minimized;
        overlay.Hide();
        Native.BringToFront(g.Handle);
        await Task.Delay(400);
        var shot = Native.Capture(rect);
        (BitmapSource, Area)? result = null;
        if (shot is not null)
        {
            var w = new SnipWindow(shot, rect, hint);
            if (w.ShowDialog() == true && w.Selected is { } a) result = (shot, a);
        }
        overlay.Show();
        WindowState = WindowState.Normal;
        Activate();
        return result;
    }

    static int Clamp(int v, int min, int max) => Math.Max(min, Math.Min(max, v));

    static Int32Rect Pixel(Area a, int w, int h)
    {
        int x = Clamp((int)(a.X * w), 0, w - 1), y = Clamp((int)(a.Y * h), 0, h - 1);
        return new(x, y, Clamp((int)(a.W * w), 1, w - x), Clamp((int)(a.H * h), 1, h - y));
    }

    static BitmapSource Crop(BitmapSource b, Area a) { var c = new CroppedBitmap(b, Pixel(a, b.PixelWidth, b.PixelHeight)); c.Freeze(); return c; }

    async void Mark_Click(object s, RoutedEventArgs e)
    {
        if (await Snip("Arraste em volta do nome e da barra de HP do boss. Esc cancela.") is not { } r) return;
        Calibrate(Crop(r.Shot, r.Area), r.Area);
    }

    void Calibrate(BitmapSource img, Area area)
    {
        if (BarReader.Calibrate(Native.ToPixels(img)) is not { } bar) { Say("Não achei uma barra colorida nessa área. Tente de novo com a vida do boss cheia."); return; }
        (settings.Region, settings.Bar) = (area, bar);
        detector.Reset();
        Save();
        Say("Barra marcada. Volte para o jogo.");
    }

    // ---- leitura contínua ----

    void Tick()
    {
        var now = DateTime.UtcNow;
        if (Games.SelectedItem is null && now >= nextSearch) { nextSearch = now.AddSeconds(2); if (!Games.IsDropDownOpen) RefreshGames(); }
        if (settings.Region is { } area && settings.Bar is { } bar && Games.SelectedItem is GameWindow g)
        {
            if (!Native.Exists(g.Handle)) { filling = true; Games.SelectedItem = null; filling = false; ShowGame(); detector.Reset(); Say("O jogo foi fechado."); }
            else if (!Native.InFront(g.Handle)) detector.Pause(); // outra janela está na frente: não dá para saber o que houve
            else if (Native.ClientArea(g.Handle) is { } c)
            {
                var p = Pixel(area, c.Width, c.Height);
                if (Native.Capture(new(c.X + p.X, c.Y + p.Y, p.Width, p.Height)) is { } img) Observe(now, img, bar);
            }
        }
        if (now >= nextDraw) { nextDraw = now.AddMilliseconds(450); DrawTimers(now); }
    }

    void Observe(DateTime now, BitmapSource img, BarSpec bar)
    {
        bool before = detector.InFight;
        double fill = BarReader.Fill(Native.ToPixels(img), bar);
        var e = detector.Feed(now, fill);
        Hp.Value = fill;
        if (detector.InFight && !before) { fight++; nextRead = now; }
        if (fill > 0)
        {
            Say($"{detector.Boss ?? "Boss"} na tela, {fill:P0} de vida.");
            if (now >= nextRead && !reading) { nextRead = now.AddSeconds(1); _ = ReadName(img, fight); }
        }
        if (e is null) return;
        string? name = e.Boss ?? (settings.FallbackBoss == "" ? null : settings.FallbackBoss);
        if (e.Result == FightResult.Killed) AddTimer(name ?? Unnamed, e.At);
        else Say($"A barra de {name ?? "um boss"} sumiu com {e.LastFill:P0} de vida. Se foi morte, use Matei agora.");
    }

    async Task ReadName(BitmapSource img, int forFight)
    {
        reading = true;
        try
        {
            string text = await ocr.Read(img);
            var hit = NameMatcher.FindName(text, bosses);
            if ((hit?.Boss.Name ?? NameMatcher.Guess(text)) is not { } name || forFight != fight) return;
            shown[name] = hit?.Name ?? name;
            detector.SawName(name);
        }
        catch (Exception ex) { Say("Falha ao ler o nome: " + ex.Message); }
        finally { reading = false; }
    }

    // ---- timers ----

    void AddTimer(string name, DateTime at)
    {
        var boss = bosses.FirstOrDefault(b => b.Name == name);
        if (boss is null)
        {
            boss = new Boss { Name = name };
            if (name != Unnamed) bosses.Add(boss); // boss novo entra na lista para a pessoa completar o tempo
        }
        settings.Timers.RemoveAll(t => t.Boss == name);
        settings.Timers.Add(new RespawnTimer { Boss = name, Shown = shown.TryGetValue(name, out var n) ? n : name, DiedAt = at, Minutes = boss.Minutes });
        Say(name == Unnamed ? "Boss derrotado, mas não li o nome. Escolha qual usar nesse caso, em Timers."
            : boss.Minutes is null ? $"{name} derrotado. Preencha os minutos de respawn na lista." : $"{name} derrotado. Respawn iniciado.");
        Save();
        DrawTimers(DateTime.UtcNow);
    }

    void DrawTimers(DateTime now)
    {
        if (settings.Timers.RemoveAll(t => (t.Left(now) ?? TimeSpan.FromHours(3) - (now - t.DiedAt)) < TimeSpan.FromMinutes(-5)) > 0) Save();
        foreach (var t in settings.Timers.Where(t => !t.Rang && t.Left(now) <= TimeSpan.Zero))
        {
            t.Rang = true;
            if (settings.Sound) SystemSounds.Exclamation.Play();
        }
        var order = settings.Timers.OrderBy(t => t.Left(now) ?? TimeSpan.MaxValue).ToList();
        overlay.Show(order, now);
        TimerList.Text = order.Count == 0 ? "Nenhum timer rodando." : string.Join("\n", order.Select(t => $"{(t.Shown == "" ? t.Boss : t.Shown)}: {OverlayWindow.Describe(t, now)}"));
        UndoButton.IsEnabled = order.Count > 0;
    }

    void Kill_Click(object s, RoutedEventArgs e)
    {
        if (Fallback.SelectedValue is string { Length: > 0 } n) AddTimer(n, DateTime.UtcNow); else Say("Escolha o boss logo abaixo do botão.");
    }

    void Undo_Click(object s, RoutedEventArgs e)
    {
        if (settings.Timers.Count > 0) settings.Timers.RemoveAt(settings.Timers.Count - 1);
        Save();
        DrawTimers(DateTime.UtcNow);
    }

    // ---- lista e ajustes ----

    void Grid_Edited(object? s, DataGridCellEditEndingEventArgs e) => Dispatcher.BeginInvoke(() =>
    {
        foreach (var t in settings.Timers) if (bosses.FirstOrDefault(b => b.Name == t.Boss) is { } b && t.Minutes != b.Minutes) (t.Minutes, t.Rang) = (b.Minutes, false);
        Save();
    }, DispatcherPriority.Background);

    void Search_Changed(object s, TextChangedEventArgs e)
    {
        BossGrid.CommitEdit(DataGridEditingUnit.Row, true);
        string q = NameMatcher.Normalize(Search.Text);
        BossGrid.Items.Filter = q == "" ? null : o => o is Boss b && NameMatcher.Normalize(b.Name + b.OtherNames + b.Place).Contains(q);
    }

    void Fallback_Changed(object s, SelectionChangedEventArgs e) { if (ready) { settings.FallbackBoss = Fallback.SelectedValue as string ?? ""; Save(); } }
    void Slider_Changed(object s, RoutedPropertyChangedEventArgs<double> e) { if (ready) ApplySliders(); }

    void ApplySliders()
    {
        settings.OverlayOpacity = Math.Round(OpacitySlider.Value);
        settings.KillThreshold = Math.Round(ThresholdSlider.Value);
        detector.KillThreshold = settings.KillThreshold / 100;
        overlay.SetOpacity(settings.OverlayOpacity / 100);
        OpacityText.Text = $"Fundo do pop-up: {settings.OverlayOpacity}% opaco";
        ThresholdText.Text = $"Contar como morte se a barra sumir com até {settings.KillThreshold}% de vida";
    }

    void Move_Click(object s, RoutedEventArgs e) { overlay.SetMovable(MoveBox.IsChecked == true); Save(); }
    void Sound_Click(object s, RoutedEventArgs e) { settings.Sound = SoundBox.IsChecked == true; Save(); }

    async void Portrait_Click(object s, RoutedEventArgs e)
    {
        if (BossGrid.SelectedItem is not Boss { Name.Length: > 0 } b) { Say("Selecione um boss na lista primeiro."); return; }
        if (await Snip($"Arraste em volta do personagem de {b.Name}. Esc cancela.") is not { } r) return;
        try
        {
            string path = Settings.ImagePath(b.Name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(Crop(r.Shot, r.Area)));
            using (var f = File.Create(path)) enc.Save(f);
            overlay.ForgetImages();
            Say($"Imagem de {b.Name} salva.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Say("Não consegui salvar a imagem: " + ex.Message); }
    }

    void ClearPortrait_Click(object s, RoutedEventArgs e)
    {
        if (BossGrid.SelectedItem is not Boss b) return;
        try { File.Delete(Settings.ImagePath(b.Name)); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        overlay.ForgetImages();
    }

    // ---- simulação ----

    void Demo_Click(object s, RoutedEventArgs e) => StartDemo();

    /// <summary>Abre um jogo falso para ver o ciclo completo. As marcações e os timers reais voltam no fim.</summary>
    public async void StartDemo()
    {
        if (demo is not null) return;
        var (region, bar, timers) = (settings.Region, settings.Bar, settings.Timers.ToList());
        demo = new DemoWindow();
        demo.Closed += (_, _) => { demo = null; (settings.Region, settings.Bar, settings.Timers) = (region, bar, timers); detector.Reset(); RefreshGames(); Save(); };
        demo.Show();
        demo.Activate();
        await Task.Delay(700);
        if (demo is null) return;
        RefreshGames();
        Games.SelectedItem = ((List<GameWindow>)Games.ItemsSource).FirstOrDefault(w => w.Title == demo.Title);
        if (Games.SelectedItem is GameWindow g && Native.ClientArea(g.Handle) is { } c && Native.Capture(c) is { } shot) Calibrate(Crop(shot, DemoWindow.BarArea), DemoWindow.BarArea);
        demo?.Fight();
    }
}
