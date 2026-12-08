using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using QCEditor.Core;
using QCEditor.Nrbf;
using QCEditor.UI;
using QCEditor.UI.Pages;

namespace QCEditor;

public partial class MainWindow : Window, Ui.IHost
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
    private bool _gameRunning;

    public MainWindow()
    {
        InitializeComponent();
        Ui.Host = this;
        _current = _pages[0];

        BtnMin.Click += (_, _) => WindowState = WindowState.Minimized;
        BtnMax.Click += (_, _) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        BtnClose.Click += (_, _) => Close();
        StateChanged += (_, _) => UpdateMaxState();
        SourceInitialized += (_, _) =>
        {
            HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(WndProc);
            DarkTitle();
        };
        PathChip.MouseLeftButtonUp += (_, _) => { if (_save != null && Directory.Exists(_save.Folder)) System.Diagnostics.Process.Start("explorer.exe", _save.Folder); };

        Loc.Changed += () => { Prefs.Current.Language = Loc.En ? "en" : "de"; Prefs.Current.Save(); BuildChrome(); ShowPage(_current, false); };
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control) { SaveAll(); e.Handled = true; }
            if (e.Key == Key.F5) { Reload(); e.Handled = true; }
        };
        Closing += OnClosing;

        _gameTimer.Tick += (_, _) => UpdateGameStatus();
        _gameTimer.Start();

        if (Prefs.Current.Maximized) WindowState = WindowState.Maximized;
        BuildChrome();
        GameAssets.Changed += () => Dispatcher.BeginInvoke(() =>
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
        Loaded += (_, _) =>
        {
            var cl = Environment.GetCommandLineArgs();
            if (!cl.Contains("--noassets")) _assetsTask = Task.Run(() => GameAssets.Load(Prefs.Current.GameDir));
            var folder = Prefs.Current.LastFolder;
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) folder = SaveSet.DefaultFolder;
            if (Directory.Exists(folder)) TryLoad(folder, quiet: true);
            else ShowPage(_current, false);
            UpdateGameStatus();
            var args = Environment.GetCommandLineArgs();
            int si = Array.IndexOf(args, "--shots");
            if (si >= 0 && si + 1 < args.Length) _ = Shots(args[si + 1], si + 2 < args.Length ? args[si + 2].Split(',').Select(int.Parse).ToHashSet() : null);
        };
    }

    /// <summary>Developer self-test: renders every page to PNG and exits.</summary>
    private Task _assetsTask = Task.CompletedTask;
    private bool _assetsHintShown;

    /// <summary>Let the user point at the game installation (install folder or Quadrillion_Carrots_Data).</summary>
    public void ChooseGameFolder()
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog { Title = Loc.T("Installationsordner von Quadrillion Carrots wählen", "Choose the Quadrillion Carrots install folder") };
        if (dlg.ShowDialog(this) != true) return;
        if (GamePaths.FindDataDir(dlg.FolderName) == null) { Toast(Loc.T("Dort wurde das Spiel nicht gefunden.", "The game was not found there."), true); return; }
        Prefs.Current.GameDir = dlg.FolderName; Prefs.Current.Save();
        _assetsHintShown = true;
        _assetsTask = Task.Run(() => GameAssets.Load(Prefs.Current.GameDir));
        Toast(Loc.T("Spielgrafiken werden geladen…", "Loading game graphics…"));
    }

    private async Task Shots(string dir, HashSet<int> only = null)
    {
        await _assetsTask;
        await Task.Delay(400);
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
                await Task.Delay(900);
                foreach (var scroll in new[] { 0.0, 0.5, 1.0 })
                {
                    PageScroll.ScrollToVerticalOffset(PageScroll.ScrollableHeight * scroll);
                    await Task.Delay(250);
                    UpdateLayout();
                    var dpi = VisualTreeHelper.GetDpi(this);
                    var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap((int)(ActualWidth * dpi.DpiScaleX), (int)(ActualHeight * dpi.DpiScaleY), 96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Pbgra32);
                    rtb.Render(this);
                    var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
                    using var fs = File.Create(Path.Combine(dir, $"{(en ? "en" : "de")}_{i:00}_{_pages[i].GetType().Name}_{(int)(scroll * 100)}.png"));
                    enc.Save(fs);
                    if (PageScroll.ScrollableHeight < 10) break;
                }
            }
        }
        Loc.Set(startEn);
        Application.Current.Shutdown();
    }

    // ------------------------------------------------------------------ chrome

    private void BuildChrome()
    {
        // navigation
        Nav.Children.Clear();
        Nav.Children.Add(Ui.Mute(Loc.T("EDITOR", "EDITOR"), 10).M(26, 4, 0, 8));
        foreach (var p in _pages)
        {
            if (p is GameSettingsPage) Nav.Children.Add(Ui.Mute(Loc.T("DATEIEN & SYSTEM", "FILES & SYSTEM"), 10).M(26, 18, 0, 8));
            var content = Ui.Row(Ui.Icon(p.Glyph, 15).M(0, 0, 14, 0), new TextBlock { Text = p.Title, FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center });
            foreach (var tb in content.Children.OfType<TextBlock>()) tb.ClearValue(TextBlock.ForegroundProperty);
            var rb = new RadioButton { Style = (Style)FindResource("NavItem"), Content = content, GroupName = "nav", IsChecked = p == _current, Tag = p };
            rb.Checked += (_, _) => ShowPage((PageBase)rb.Tag, true);
            Nav.Children.Add(rb);
        }

        // title actions
        TitleActions.Children.Clear();
        TitleActions.Children.Add(Ui.Ghost(Loc.T("Öffnen", "Open"), OpenFolder, "", Loc.T("Anderen Spielstand-Ordner öffnen", "Open another save folder")).M(0, 0, 4, 0));
        TitleActions.Children.Add(Ui.Ghost("", Reload, "", Loc.T("Neu laden (F5)", "Reload (F5)")).M(0, 0, 10, 0));
        TitleActions.Children.Add(Ui.Segmented(new[] { (true, "EN"), (false, "DE") }, Loc.En, en => Dispatcher.BeginInvoke(() => Loc.Set(en))).M(0, 0, 12, 0));
        var save = Ui.Accent(Loc.T("Speichern", "Save"), SaveAll, "");
        save.ToolTip = Loc.T("Speichern (Strg+S) – legt vorher automatisch ein Backup an", "Save (Ctrl+S) – creates a backup first");
        TitleActions.Children.Add(save);

        SubTitle.Text = Loc.T("SAVEGAME-EDITOR  ·  v1.0", "SAVEGAME EDITOR  ·  v1.0");
        BuildFooter();
        UpdatePath();
        UpdateGameStatus();
    }

    private void BuildFooter()
    {
        SideFooterContent.Children.Clear();
        if (_save?.World == null)
        {
            SideFooterContent.Children.Add(Ui.Dim(Loc.T("Kein Spielstand geladen", "No save loaded"), 12));
            return;
        }
        var inv = _save.World.Inventory;
        SideFooterContent.Children.Add(Ui.Mute(Loc.T("KONTOSTAND", "BALANCE"), 10));
        SideFooterContent.Children.Add(Ui.Row(Ui.Icon("$Coin", 15).M(0, 0, 8, 0), Ui.Display(Loc.Short(inv.Num("Money")), 20, Ui.R("Accent"))).M(0, 2, 0, 0));
        SideFooterContent.Children.Add(Ui.Mute(Loc.T("Karotten gesamt: ", "Carrots total: ") + Loc.Short(_save.World.Stats.Num("CarrotsCollected")), 11).M(0, 4, 0, 0));
    }

    private void UpdatePath()
    {
        PathText.Text = _save == null ? Loc.T("Kein Spielstand geladen", "No save loaded") : GamePaths.Display(_save.Folder);
        DirtyDot.Fill = _save?.Dirty == true ? (Brush)FindResource("Accent") : (Brush)FindResource("Leaf");
        DirtyDot.ToolTip = _save?.Dirty == true ? Loc.T("Ungespeicherte Änderungen", "Unsaved changes") : Loc.T("Alles gespeichert", "All saved");
        StatusRight.Text = _save == null ? "v1.0"
            : (_save.Dirty ? Loc.T("● Ungespeicherte Änderungen   ·   ", "● Unsaved changes   ·   ") : "") +
              Loc.T("Geladen ", "Loaded ") + _save.LoadedAt.ToString("HH:mm:ss") + "   ·   v1.0";
    }

    private void UpdateGameStatus()
    {
        _gameRunning = SaveSet.GameRunning();
        GameDot.Fill = _gameRunning ? (Brush)FindResource("Accent") : (Brush)FindResource("Leaf");
        GameStatus.Text = _gameRunning
            ? Loc.T("Spiel läuft – Änderungen erst nach dem Beenden speichern", "Game is running – save only after closing it")
            : Loc.T("Spiel ist geschlossen – sicher zum Bearbeiten", "Game is closed – safe to edit");
        Banner.Visibility = _gameRunning ? Visibility.Visible : Visibility.Collapsed;
        BannerText.Text = Loc.T("Quadrillion Carrots läuft gerade. Das Spiel überschreibt den Spielstand beim Beenden – schließe es vor dem Speichern.",
                                "Quadrillion Carrots is running. The game overwrites the save when it quits – close it before saving.");
    }

    // ------------------------------------------------------------------ pages

    private void ShowPage(PageBase p, bool animate)
    {
        _current = p;
        var tag = Ui.Text("QC://" + p.GetType().Name.Replace("Page", "").ToUpperInvariant(), 10.5, Ui.R("Neon"), FontWeights.SemiBold);
        tag.FontFamily = new FontFamily("Cascadia Mono, Consolas");
        var header = Ui.Stack(
            Ui.Row(Ui.IconTile(p.Glyph, Ui.AccentC, 54, 22).M(0, 0, 18, 0),
                   Ui.Stack(tag.M(0, 0, 0, 3), Ui.Display(p.Title.ToUpper(Loc.Cur), 30), Ui.Dim(p.Subtitle, 13, true).M(0, 2, 0, 0))));
        header.Margin = new Thickness(0, 0, 0, 6);

        UIElement body;
        bool missing = _save == null || (p.Needs == 0 && _save.World == null) || (p.Needs == 1 && _save.Settings == null) || (p.Needs == 2 && _save.Achievements == null);
        if (missing && p is not BackupsPage) body = EmptyState();
        else
        {
            try { body = p.Build(_session); }
            catch (Exception ex) { body = Ui.Card(Ui.Stack(Ui.Text(Loc.T("Diese Seite konnte nicht aufgebaut werden.", "This page could not be built."), 14, Ui.R("Danger")), Ui.Mute(ex.ToString(), 11, true))); }
        }
        var root = Ui.Stack(header, body);
        PageHost.Content = root;
        PageScroll.ScrollToTop();
        if (animate) Ui.FadeIn(root, 12);
        BuildFooter();
    }

    private UIElement EmptyState()
    {
        var s = Ui.Stack(
            Ui.Icon("", 46, Ui.R("Accent")).M(0, 10, 0, 14),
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
            _save.DirtyChanged += () => Dispatcher.BeginInvoke(() => { UpdatePath(); BuildFooter(); });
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

    private void OpenFolder()
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog
        {
            Title = Loc.T("Spielstand-Ordner von Quadrillion Carrots wählen", "Choose the Quadrillion Carrots save folder"),
            InitialDirectory = Directory.Exists(SaveSet.DefaultFolder) ? SaveSet.DefaultFolder : null,
        };
        if (dlg.ShowDialog(this) == true)
        {
            if (!ConfirmDiscard()) return;
            TryLoad(dlg.FolderName, false);
        }
    }

    private void Reload()
    {
        if (_save == null) { TryLoad(SaveSet.DefaultFolder, false); return; }
        if (!ConfirmDiscard()) return;
        TryLoad(_save.Folder, false);
    }

    private void SaveAll()
    {
        Keyboard.ClearFocus(); // commit pending text boxes
        if (_save == null) { Toast(Loc.T("Kein Spielstand geladen", "No save loaded"), true); return; }
        if (_gameRunning && !Dialog.Ask(this, Loc.T("Spiel läuft noch", "Game is still running"),
                Loc.T("Quadrillion Carrots ist geöffnet und wird deine Änderungen beim Beenden überschreiben. Trotzdem speichern?",
                      "Quadrillion Carrots is open and will overwrite your changes when it quits. Save anyway?"),
                Loc.T("Trotzdem speichern", "Save anyway"))) return;
        try
        {
            var backup = _save.Save();
            Toast(Loc.T("Gespeichert ✓  Backup: ", "Saved ✓  Backup: ") + Path.GetFileName(backup));
            UpdatePath();
            if (_current is BackupsPage) ShowPage(_current, false);
        }
        catch (Exception ex) { Toast(Loc.T("Speichern fehlgeschlagen: ", "Save failed: ") + ex.Message, true); }
    }

    private bool ConfirmDiscard()
        => _save?.Dirty != true || Dialog.Ask(this, Loc.T("Ungespeicherte Änderungen", "Unsaved changes"),
            Loc.T("Deine Änderungen gehen verloren. Fortfahren?", "Your changes will be lost. Continue?"), Loc.T("Verwerfen", "Discard"));

    private void OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        Keyboard.ClearFocus();
        if (_save?.Dirty == true)
        {
            var r = Dialog.Choice(this, Loc.T("Ungespeicherte Änderungen", "Unsaved changes"),
                Loc.T("Möchtest du deine Änderungen vor dem Beenden speichern?", "Save your changes before closing?"),
                Loc.T("Speichern", "Save"), Loc.T("Nicht speichern", "Don't save"), Loc.T("Abbrechen", "Cancel"));
            if (r == 2 || r == -1) { e.Cancel = true; return; }
            if (r == 0) { SaveAll(); if (_save.Dirty) { e.Cancel = true; return; } }
        }
        Prefs.Current.Maximized = WindowState == WindowState.Maximized;
        Prefs.Current.Save();
    }

    // ------------------------------------------------------------------ toasts

    public void Toast(string msg, bool error = false)
    {
        var c = error ? Ui.DangerC : Ui.LeafC;
        var b = new Border
        {
            Background = Ui.B(Ui.Hex("#131B28")),
            BorderBrush = Ui.B(c, 120),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 10, 16, 10),
            Margin = new Thickness(0, 8, 0, 0),
            MaxWidth = 520,
            Child = Ui.Row(Ui.Icon(error ? "" : "", 14, Ui.B(c)).M(0, 0, 10, 0), Ui.Text(msg, 13, null, null, true)),
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 24, ShadowDepth = 4, Opacity = 0.5, Color = Colors.Black },
        };
        Toasts.Children.Add(b);
        Ui.FadeIn(b, 14);
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(error ? 6 : 3.2) };
        t.Tick += (_, _) =>
        {
            t.Stop();
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(260));
            fade.Completed += (_, _) => Toasts.Children.Remove(b);
            b.BeginAnimation(OpacityProperty, fade);
        };
        t.Start();
    }

    // ------------------------------------------------------------------ window plumbing

    private void UpdateMaxState()
    {
        bool max = WindowState == WindowState.Maximized;
        BtnMax.Content = max ? "" : "";
        Frame.BorderThickness = new Thickness(max ? 0 : 1);
    }

    private void DarkTitle()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        int on = 1;
        DwmSetWindowAttribute(hwnd, 20, ref on, 4);              // immersive dark mode
        int color = 0x00352A26;                                  // border colour (BGR) #262A35
        DwmSetWindowAttribute(hwnd, 34, ref color, 4);
    }

    /// <summary>Keeps the maximised window inside the monitor work area (taskbar stays visible and clickable).</summary>
    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == 0x0024) // WM_GETMINMAXINFO
        {
            var mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);
            var mon = MonitorFromWindow(hwnd, 2);
            if (mon != IntPtr.Zero)
            {
                var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                GetMonitorInfo(mon, ref mi);
                var wa = mi.rcWork; var ma = mi.rcMonitor;
                mmi.ptMaxPosition.X = wa.Left - ma.Left;
                mmi.ptMaxPosition.Y = wa.Top - ma.Top;
                mmi.ptMaxSize.X = wa.Right - wa.Left;
                mmi.ptMaxSize.Y = wa.Bottom - wa.Top;
                var src = PresentationSource.FromVisual(this);
                double dpi = src?.CompositionTarget?.TransformToDevice.M11 ?? 1;
                mmi.ptMinTrackSize.X = (int)(MinWidth * dpi);
                mmi.ptMinTrackSize.Y = (int)(MinHeight * dpi);
                Marshal.StructureToPtr(mmi, lParam, true);
            }
            handled = true;
        }
        return IntPtr.Zero;
    }

    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct MINMAXINFO { public POINT ptReserved, ptMaxSize, ptMaxPosition, ptMinTrackSize, ptMaxTrackSize; }
    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public int dwFlags; }
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);
}
