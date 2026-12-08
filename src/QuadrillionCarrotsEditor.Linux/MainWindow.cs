using System.Diagnostics;
using Avalonia.Controls.Primitives;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using QCEditor.Core;
using QCEditor.Nrbf;
using QCEditor.UI.Pages;

namespace QCEditor;

/// <summary>Main window of the Linux build. Same pages and behaviour as the Windows editor; the window frame comes from the desktop.</summary>
public sealed class MainWindow : Window, Ui.IHost
{
    private readonly List<PageBase> _pages = new()
    {
        new OverviewPage(), new UpgradesPage(), new ToolsPage(), new RobotsPage(), new WorldPage(), new CreaturesPage(),
        new StatsPage(), new AchievementsPage(), new GameSettingsPage(), new ExpertPage(), new BackupsPage(),
    };
    private PageBase _current;
    private SaveSet _save;
    private Session _session;
    private readonly DispatcherTimer _gameTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private bool _gameRunning, _assetsHintShown, _closingConfirmed;
    private Task _assetsTask = Task.CompletedTask;

    // chrome parts
    private readonly StackPanel _nav = new() { Margin = new Thickness(0, 12, 0, 12) };
    private readonly StackPanel _titleActions = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
    private readonly TextBlock _subTitle = new() { FontSize = 9.5, Foreground = Ui.R("Neon"), FontFamily = Ui.Mono };
    private readonly TextBlock _pathText = new() { FontSize = 11.5, Foreground = Ui.R("TextDim"), TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 460, VerticalAlignment = VerticalAlignment.Center };
    private readonly Avalonia.Controls.Shapes.Ellipse _dirtyDot = new() { Width = 7, Height = 7, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly Avalonia.Controls.Shapes.Ellipse _gameDot = new() { Width = 7, Height = 7, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _gameStatus = new() { FontSize = 11.5, Foreground = Ui.R("TextMute"), VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _statusRight = new() { FontSize = 11.5, Foreground = Ui.R("TextMute"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _footer = new();
    private readonly Border _banner = new() { IsVisible = false, Background = Ui.B(Ui.AccentC, 0x33), BorderBrush = Ui.B(Ui.AccentC, 0x66), BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(20, 9) };
    private readonly TextBlock _bannerText = new() { FontSize = 12.5, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
    private readonly ScrollViewer _scroll = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly ContentControl _pageHost = new() { Margin = new Thickness(32, 24, 32, 40) };
    private readonly StackPanel _toasts = new() { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 24, 20), IsHitTestVisible = false };

    public MainWindow()
    {
        Title = "Quadrillion Carrots – Savegame Editor v1.0";
        Width = 1400; Height = 900; MinWidth = 980; MinHeight = 620;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Ui.R("Bg");
        try { Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://QuadrillionCarrotsEditor/Assets/app.ico"))); } catch { }
        Ui.Host = this;
        Dialog.Owner = this;
        _current = _pages[0];
        Content = BuildLayout();

        Loc.Changed += () => { Prefs.Current.Language = Loc.En ? "en" : "de"; Prefs.Current.Save(); BuildChrome(); ShowPage(_current, false); };
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.S && e.KeyModifiers.HasFlag(KeyModifiers.Control)) { SaveAll(); e.Handled = true; }
            if (e.Key == Key.F5) { Reload(); e.Handled = true; }
        };
        Closing += OnClosing;
        _gameTimer.Tick += (_, _) => UpdateGameStatus();
        _gameTimer.Start();
        if (Prefs.Current.Maximized) WindowState = WindowState.Maximized;

        GameAssets.Changed += () => Dispatcher.UIThread.Post(() =>
        {
            GameText.Reset(); Ui.ResetImages(); MapView.ResetCache();
            BuildChrome(); ShowPage(_current, false);
            if (!GameAssets.Ready && !_assetsHintShown)
            {
                _assetsHintShown = true;
                Toast(Loc.T("Spielordner nicht gefunden – Karte und Icons werden selbst generiert. Unter „Backups & Info“ kannst du ihn wählen.",
                            "Game folder not found – map and icons are generated instead. You can pick it under “Backups & info”."), true);
            }
        });

        BuildChrome();
        Opened += (_, _) =>
        {
            var args = Environment.GetCommandLineArgs();
            if (!args.Contains("--noassets")) _assetsTask = Task.Run(() => GameAssets.Load(Prefs.Current.GameDir));
            var folder = Prefs.Current.LastFolder;
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) folder = SaveSet.DefaultFolder;
            if (Directory.Exists(folder)) TryLoad(folder, quiet: true); else ShowPage(_current, false);
            UpdateGameStatus();
            int si = Array.IndexOf(args, "--shots");
            if (si >= 0 && si + 1 < args.Length) _ = Shots(args[si + 1], si + 2 < args.Length ? args[si + 2].Split(',').Select(int.Parse).ToHashSet() : null);
        };
    }

    // ------------------------------------------------------------------ layout

    private Control BuildLayout()
    {
        var root = new Grid { RowDefinitions = new RowDefinitions("48,*,30"), ColumnDefinitions = new ColumnDefinitions("236,*") };

        // title bar
        var titleBg = new Border { Background = Ui.R("Surface"), BorderBrush = Ui.R("LineSoft"), BorderThickness = new Thickness(0, 0, 0, 1) };
        Grid.SetColumnSpan(titleBg, 2);
        root.Children.Add(titleBg);
        var logo = new Image { Width = 26, Height = 26 };
        try { logo.Source = new Bitmap(AssetLoader.Open(new Uri("avares://QuadrillionCarrotsEditor/Assets/logo.png"))); } catch { }
        var brandTitle = new TextBlock { Text = "QUADRILLION CARROTS", FontSize = 14, FontWeight = FontWeight.SemiBold, FontFamily = Ui.Font("DisplayFont") };
        root.Children.Add(Ui.Row(logo, Ui.Stack(brandTitle, _subTitle).M(10, 0, 0, 0)).M(16, 0, 0, 0));

        var pathChip = new Border
        {
            Background = Ui.B(Ui.Hex("#080C13")), BorderBrush = Ui.R("LineSoft"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14),
            Padding = new Thickness(10, 4, 12, 4), Margin = new Thickness(8, 0, 12, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
            Child = Ui.Row(_dirtyDot, _pathText), Cursor = new Cursor(StandardCursorType.Hand),
        };
        Ui.OnClick(pathChip, () => { if (_save != null && Directory.Exists(_save.Folder)) OpenInFileManager(_save.Folder); });
        var titleRight = Ui.Columns((pathChip, 1), (_titleActions, 0));
        Grid.SetColumn(titleRight, 1);
        root.Children.Add(titleRight);

        // sidebar
        var footerCard = new Border
        {
            Margin = new Thickness(12), CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 12),
            Background = Ui.Grad(Color.FromArgb(0x2A, 0xFF, 0x8A, 0x3D), Color.FromArgb(0x0A, 0xFF, 0x8A, 0x3D), 45), Child = _footer,
        };
        var side = new Grid { RowDefinitions = new RowDefinitions("*,Auto") };
        side.Children.Add(new ScrollViewer { Content = _nav, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Grid.SetRow(footerCard, 1);
        side.Children.Add(footerCard);
        var sideBorder = new Border { Background = Ui.R("Surface"), BorderBrush = Ui.R("LineSoft"), BorderThickness = new Thickness(0, 0, 1, 0), Child = side };
        Grid.SetRow(sideBorder, 1);
        root.Children.Add(sideBorder);

        // page area with blueprint grid and glows
        var page = new Grid { ClipToBounds = true, RowDefinitions = new RowDefinitions("Auto,*") };
        var grid = new Border { IsHitTestVisible = false, Background = GridBrush() };
        Grid.SetRowSpan(grid, 2); page.Children.Add(grid);
        var glow1 = new Border { IsHitTestVisible = false, Background = new RadialGradientBrush { Center = new RelativePoint(0.92, 0.02, RelativeUnit.Relative), GradientOrigin = new RelativePoint(0.92, 0.02, RelativeUnit.Relative), GradientStops = { new GradientStop(Color.Parse("#22FF8A3D"), 0), new GradientStop(Color.Parse("#00FF8A3D"), 1) } } };
        var glow2 = new Border { IsHitTestVisible = false, Background = new RadialGradientBrush { Center = new RelativePoint(0.05, 1, RelativeUnit.Relative), GradientOrigin = new RelativePoint(0.05, 1, RelativeUnit.Relative), GradientStops = { new GradientStop(Color.Parse("#1C3FE0FF"), 0), new GradientStop(Color.Parse("#003FE0FF"), 1) } } };
        Grid.SetRowSpan(glow1, 2); Grid.SetRowSpan(glow2, 2);
        page.Children.Add(glow1); page.Children.Add(glow2);
        _banner.Child = Ui.Row(Ui.Icon("", 14, Ui.R("Accent")), _bannerText);
        page.Children.Add(_banner);
        _scroll.Content = _pageHost;
        Grid.SetRow(_scroll, 1); page.Children.Add(_scroll);
        Grid.SetRow(_toasts, 1); page.Children.Add(_toasts);
        Grid.SetRow(page, 1); Grid.SetColumn(page, 1);
        root.Children.Add(page);

        // status bar
        var status = new Border { Background = Ui.R("Surface"), BorderBrush = Ui.R("LineSoft"), BorderThickness = new Thickness(0, 1, 0, 0), Child = new Grid { Margin = new Thickness(16, 0), Children = { Ui.Row(_gameDot, _gameStatus), _statusRight } } };
        Grid.SetRow(status, 2); Grid.SetColumnSpan(status, 2);
        root.Children.Add(status);
        return root;
    }

    private static IBrush GridBrush()
    {
        var wb = new WriteableBitmap(new PixelSize(44, 44), new Vector(96, 96), Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Premul);
        using (var fb = wb.Lock())
        {
            var px = new byte[44 * 44 * 4];
            for (int i = 0; i < 44; i++)
                foreach (var q in new[] { i * 4, (i * 44) * 4 }) { px[q] = 0x26; px[q + 1] = 0x18; px[q + 2] = 0x0D; px[q + 3] = 0xFF; }
            for (int y = 0; y < 44; y++) System.Runtime.InteropServices.Marshal.Copy(px, y * 44 * 4, fb.Address + y * fb.RowBytes, 44 * 4);
        }
        // only the first row/column are lines; the rest stays transparent
        return new ImageBrush(wb) { TileMode = TileMode.Tile, DestinationRect = new RelativeRect(0, 0, 44, 44, RelativeUnit.Absolute), Stretch = Stretch.None, Opacity = 1 };
    }

    // ------------------------------------------------------------------ chrome

    private void BuildChrome()
    {
        _nav.Children.Clear();
        _nav.Children.Add(Ui.Mute("EDITOR", 10).M(26, 4, 0, 8));
        foreach (var p in _pages)
        {
            if (p is GameSettingsPage) _nav.Children.Add(Ui.Mute(Loc.T("DATEIEN & SYSTEM", "FILES & SYSTEM"), 10).M(26, 18, 0, 8));
            var content = Ui.Row(Ui.Icon(p.Glyph, 15).M(0, 0, 14, 0), new TextBlock { Text = p.Title, FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center });
            var rb = new RadioButton { Content = content, GroupName = "nav", IsChecked = p == _current, Tag = p };
            rb.Classes.Add("nav");
            rb.IsCheckedChanged += (_, _) => { if (rb.IsChecked == true && rb.Tag != _current) ShowPage((PageBase)rb.Tag, true); };
            _nav.Children.Add(rb);
        }

        _titleActions.Children.Clear();
        _titleActions.Children.Add(Ui.Ghost(Loc.T("Öffnen", "Open"), OpenFolder, "", Loc.T("Anderen Spielstand-Ordner öffnen", "Open another save folder")).M(0, 0, 4, 0));
        _titleActions.Children.Add(Ui.Ghost("", Reload, "", Loc.T("Neu laden (F5)", "Reload (F5)")).M(0, 0, 10, 0));
        _titleActions.Children.Add(Ui.Segmented(new[] { (true, "EN"), (false, "DE") }, Loc.En, en => Dispatcher.UIThread.Post(() => Loc.Set(en))).M(0, 0, 12, 0));
        _titleActions.Children.Add(Ui.Accent(Loc.T("Speichern", "Save"), SaveAll, "").Tip(Loc.T("Speichern (Strg+S) – legt vorher automatisch ein Backup an", "Save (Ctrl+S) – creates a backup first")));

        _subTitle.Text = Loc.T("SAVEGAME-EDITOR  ·  v1.0", "SAVEGAME EDITOR  ·  v1.0");
        BuildFooter();
        UpdatePath();
        UpdateGameStatus();
    }

    private void BuildFooter()
    {
        _footer.Children.Clear();
        if (_save?.World == null) { _footer.Children.Add(Ui.Dim(Loc.T("Kein Spielstand geladen", "No save loaded"), 12)); return; }
        var inv = _save.World.Inventory;
        _footer.Children.Add(Ui.Mute(Loc.T("KONTOSTAND", "BALANCE"), 10));
        _footer.Children.Add(Ui.Row(Ui.Icon("$Coin", 15).M(0, 0, 8, 0), Ui.Display(Loc.Short(inv.Num("Money")), 20, Ui.R("Accent"))).M(0, 2, 0, 0));
        _footer.Children.Add(Ui.Mute(Loc.T("Karotten gesamt: ", "Carrots total: ") + Loc.Short(_save.World.Stats.Num("CarrotsCollected")), 11).M(0, 4, 0, 0));
    }

    private void UpdatePath()
    {
        _pathText.Text = _save == null ? Loc.T("Kein Spielstand geladen", "No save loaded") : GamePaths.Display(_save.Folder);
        _dirtyDot.Fill = _save?.Dirty == true ? Ui.R("Accent") : Ui.R("Leaf");
        _statusRight.Text = _save == null ? "v1.0"
            : (_save.Dirty ? Loc.T("● Ungespeicherte Änderungen   ·   ", "● Unsaved changes   ·   ") : "") +
              Loc.T("Geladen ", "Loaded ") + _save.LoadedAt.ToString("HH:mm:ss") + "   ·   v1.0";
    }

    private void UpdateGameStatus()
    {
        _gameRunning = SaveSet.GameRunning();
        _gameDot.Fill = _gameRunning ? Ui.R("Accent") : Ui.R("Leaf");
        _gameStatus.Text = _gameRunning
            ? Loc.T("Spiel läuft – Änderungen erst nach dem Beenden speichern", "Game is running – save only after closing it")
            : Loc.T("Spiel ist geschlossen – sicher zum Bearbeiten", "Game is closed – safe to edit");
        _banner.IsVisible = _gameRunning;
        _bannerText.Text = Loc.T("Quadrillion Carrots läuft gerade. Das Spiel überschreibt den Spielstand beim Beenden – schließe es vor dem Speichern.",
                                 "Quadrillion Carrots is running. The game overwrites the save when it quits – close it before saving.");
    }

    // ------------------------------------------------------------------ pages

    private void ShowPage(PageBase p, bool animate)
    {
        _current = p;
        foreach (var rb in _nav.Children.OfType<RadioButton>()) rb.IsChecked = rb.Tag == p;
        var tag = Ui.Text("QC://" + p.GetType().Name.Replace("Page", "").ToUpperInvariant(), 10.5, Ui.R("Neon"), FontWeight.SemiBold);
        tag.FontFamily = Ui.Mono;
        var header = Ui.Stack(Ui.Row(Ui.IconTile(p.Glyph, Ui.AccentC, 54, 22).M(0, 0, 18, 0),
                                     Ui.Stack(tag.M(0, 0, 0, 3), Ui.Display(p.Title.ToUpper(Loc.Cur), 30), Ui.Dim(p.Subtitle, 13, true).M(0, 2, 0, 0))));
        header.Margin = new Thickness(0, 0, 0, 6);

        Control body;
        bool missing = _save == null || (p.Needs == 0 && _save.World == null) || (p.Needs == 1 && _save.Settings == null) || (p.Needs == 2 && _save.Achievements == null);
        if (missing && p is not BackupsPage) body = EmptyState();
        else
        {
            try { body = p.Build(_session); }
            catch (Exception ex) { body = Ui.Card(Ui.Stack(Ui.Text(Loc.T("Diese Seite konnte nicht aufgebaut werden.", "This page could not be built."), 14, Ui.R("Danger")), Ui.Mute(ex.ToString(), 11, true))); }
        }
        var root = Ui.Stack(header, body);
        _pageHost.Content = root;
        _scroll.Offset = new Vector(0, 0);
        if (animate) Ui.FadeIn(root, 12);
        BuildFooter();
    }

    private Control EmptyState()
    {
        var s = Ui.Stack(
            Ui.Icon("", 46, Ui.R("Accent")).M(0, 10, 0, 14),
            Ui.Display(Loc.T("Noch kein Spielstand geladen", "No savegame loaded yet"), 22).HA(HorizontalAlignment.Center),
            Ui.Dim(Loc.T("Standardpfad: ", "Default path: ") + SaveSet.DefaultFolder, 12.5, true).HA(HorizontalAlignment.Center).M(0, 6, 0, 18),
            Ui.Row(Ui.Accent(Loc.T("Standard-Ordner laden", "Load default folder"), () => TryLoad(SaveSet.DefaultFolder, false), "").M(0, 0, 8, 0),
                   Ui.Btn(Loc.T("Ordner wählen…", "Choose folder…"), OpenFolder, "")).HA(HorizontalAlignment.Center));
        return Ui.Card(s, new Thickness(40)).M(0, 24, 0, 0);
    }

    // ------------------------------------------------------------------ file ops

    private void TryLoad(string folder, bool quiet)
    {
        try
        {
            var set = new SaveSet(SaveSet.NormalizeFolder(folder));
            set.Load();
            _save = set;
            _save.DirtyChanged += () => Dispatcher.UIThread.Post(() => { UpdatePath(); BuildFooter(); });
            _session = new Session { Save = _save, ToastSink = Toast, RefreshSink = () => ShowPage(_current, false) };
            Prefs.Current.LastFolder = _save.Folder; Prefs.Current.Save();
            UpdatePath();
            ShowPage(_current, true);
            if (!quiet) Toast(Loc.T("Spielstand geladen", "Savegame loaded"));
        }
        catch (Exception ex)
        {
            if (!quiet) Toast(ex.Message, true);
            ShowPage(_current, false);
        }
    }

    private async Task<string> PickFolder(string title)
    {
        var res = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title, AllowMultiple = false });
        return res.Count > 0 ? res[0].TryGetLocalPath() : null;
    }

    private async void OpenFolder()
    {
        var path = await PickFolder(Loc.T("Spielstand-Ordner von Quadrillion Carrots wählen", "Choose the Quadrillion Carrots save folder"));
        if (path == null || !await ConfirmDiscard()) return;
        TryLoad(path, false);
    }

    public async void ChooseGameFolder()
    {
        var path = await PickFolder(Loc.T("Installationsordner von Quadrillion Carrots wählen", "Choose the Quadrillion Carrots install folder"));
        if (path == null) return;
        if (GamePaths.FindDataDir(path) == null) { Toast(Loc.T("Dort wurde das Spiel nicht gefunden.", "The game was not found there."), true); return; }
        Prefs.Current.GameDir = path; Prefs.Current.Save();
        _assetsHintShown = true;
        _assetsTask = Task.Run(() => GameAssets.Load(Prefs.Current.GameDir));
        Toast(Loc.T("Spielgrafiken werden geladen…", "Loading game graphics…"));
    }

    private async void Reload()
    {
        if (_save == null) { TryLoad(SaveSet.DefaultFolder, false); return; }
        if (!await ConfirmDiscard()) return;
        TryLoad(_save.Folder, false);
    }

    private async void SaveAll() => await SaveAllAsync();

    private async Task<bool> SaveAllAsync()
    {
        FocusManager?.ClearFocus(); // commit pending text boxes
        await Task.Yield();
        if (_save == null) { Toast(Loc.T("Kein Spielstand geladen", "No save loaded"), true); return false; }
        if (_gameRunning && !await Dialog.Ask(Loc.T("Spiel läuft noch", "Game is still running"),
                Loc.T("Quadrillion Carrots ist geöffnet und wird deine Änderungen beim Beenden überschreiben. Trotzdem speichern?",
                      "Quadrillion Carrots is open and will overwrite your changes when it quits. Save anyway?"),
                Loc.T("Trotzdem speichern", "Save anyway"))) return false;
        try
        {
            var backup = _save.Save();
            Toast(Loc.T("Gespeichert ✓  Backup: ", "Saved ✓  Backup: ") + Path.GetFileName(backup));
            UpdatePath();
            if (_current is BackupsPage) ShowPage(_current, false);
            return true;
        }
        catch (Exception ex) { Toast(Loc.T("Speichern fehlgeschlagen: ", "Save failed: ") + ex.Message, true); return false; }
    }

    private async Task<bool> ConfirmDiscard()
        => _save?.Dirty != true || await Dialog.Ask(Loc.T("Ungespeicherte Änderungen", "Unsaved changes"),
            Loc.T("Deine Änderungen gehen verloren. Fortfahren?", "Your changes will be lost. Continue?"), Loc.T("Verwerfen", "Discard"));

    private async void OnClosing(object sender, WindowClosingEventArgs e)
    {
        Prefs.Current.Maximized = WindowState == WindowState.Maximized;
        Prefs.Current.Save();
        if (_closingConfirmed || _save?.Dirty != true) return;
        e.Cancel = true;
        var r = await Dialog.Choice(Loc.T("Ungespeicherte Änderungen", "Unsaved changes"),
            Loc.T("Möchtest du deine Änderungen vor dem Beenden speichern?", "Save your changes before closing?"),
            Loc.T("Speichern", "Save"), Loc.T("Nicht speichern", "Don't save"), Loc.T("Abbrechen", "Cancel"));
        if (r == 2 || r == -1) return;
        if (r == 0 && !await SaveAllAsync()) return;
        _closingConfirmed = true;
        Close();
    }

    private static void OpenInFileManager(string path)
    {
        try { Process.Start(new ProcessStartInfo(OperatingSystem.IsWindows() ? "explorer.exe" : "xdg-open", $"\"{path}\"") { UseShellExecute = false }); } catch { }
    }

    // ------------------------------------------------------------------ toasts

    public void Toast(string msg, bool error = false)
    {
        var c = error ? Ui.DangerC : Ui.LeafC;
        var b = new Border
        {
            Background = Ui.B(Ui.Hex("#131B28")), BorderBrush = Ui.B(c, 120), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 10, 16, 10), Margin = new Thickness(0, 8, 0, 0), MaxWidth = 520,
            Child = Ui.Row(Ui.Icon(error ? "" : "", 14, Ui.B(c)).M(0, 0, 10, 0), Ui.Text(msg, 13, null, null, true)),
            BoxShadow = BoxShadows.Parse("0 4 24 0 #80000000"),
        };
        _toasts.Children.Add(b);
        Ui.FadeIn(b, 14);
        DispatcherTimer.RunOnce(() => { b.Opacity = 0; DispatcherTimer.RunOnce(() => _toasts.Children.Remove(b), TimeSpan.FromMilliseconds(350)); }, TimeSpan.FromSeconds(error ? 6 : 3.2));
    }

    // ------------------------------------------------------------------ self test

    /// <summary>Developer self-test: renders pages to PNG and exits (same switch as the Windows build).</summary>
    private async Task Shots(string dir, HashSet<int> only)
    {
        await _assetsTask;
        await Task.Delay(600);
        Directory.CreateDirectory(dir);
        bool startEn = Loc.En;
        foreach (var en in new[] { true, false })
        {
            Loc.Set(en);
            for (int i = 0; i < _pages.Count; i++)
            {
                if (!en && i > 1) break;
                if (only != null && !only.Contains(i)) continue;
                ShowPage(_pages[i], false);
                await Task.Delay(1200);
                foreach (var scroll in new[] { 0.0, 0.5, 1.0 })
                {
                    double max = Math.Max(0, _scroll.Extent.Height - _scroll.Viewport.Height);
                    _scroll.Offset = new Vector(0, max * scroll);
                    await Task.Delay(400);
                    var size = new PixelSize((int)Bounds.Width, (int)Bounds.Height);
                    using var rtb = new RenderTargetBitmap(size, new Vector(96, 96));
                    rtb.Render(this);
                    rtb.Save(Path.Combine(dir, $"linux_{(en ? "en" : "de")}_{i:00}_{_pages[i].GetType().Name}_{(int)(scroll * 100)}.png"));
                    if (max < 10) break;
                }
            }
        }
        Loc.Set(startEn);
        _closingConfirmed = true;
        Close();
    }
}
