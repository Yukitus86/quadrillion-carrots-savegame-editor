using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using QCEditor.Core;

namespace QCEditor.UI;

/// <summary>One pin on the map.</summary>
public sealed class MapMarker
{
    public MapLayer Layer;
    public double X, Z;
    public string Category;      // filter group
    public string Glyph;         // icon key (see Ui.Icon)
    public Color Color;
    public string Title;
    public string Sub;
    public bool Done;            // true = achieved/unlocked (bright), false = open (dim ring)
    public double Size = 26;
    public object Tag;
    internal FrameworkElement Visual;
}

/// <summary>A category entry in the legend / filter bar.</summary>
public sealed record MapCategory(string Key, string Label, string Glyph, Color Color, bool VisibleByDefault = true);

/// <summary>
/// Interactive in-game map: the game's own top-down render, fog over unrevealed zones, zoom (wheel), pan (drag),
/// surface/cave layers, category filters and clickable markers.
/// </summary>
public sealed class MapView : Grid
{
    private readonly Border _viewport;
    private readonly Canvas _host;
    private readonly Image _image;
    private readonly Canvas _fog, _pins;
    private readonly ScaleTransform _scale = new(1, 1);
    private readonly TranslateTransform _move = new();
    private readonly StackPanel _legend;
    private readonly TextBlock _coords;
    private readonly List<MapMarker> _markers = new();
    private readonly List<MapCategory> _cats = new();
    private readonly HashSet<string> _hidden = new();
    private MapLayer _layer = MapLayer.Surface;
    private MapMarker _selected;
    private FrameworkElement _selRing;
    private Point? _dragStart; private Point _dragOrigin; private bool _dragged;
    private bool _fitted;

    public Func<MapZone, bool> ZoneRevealed { get; set; } = _ => true;
    public Action<MapZone> ZoneClicked { get; set; }
    public Action<MapMarker> MarkerClicked { get; set; }
    public event Action<MapLayer> LayerChanged;
    public MapLayer Layer => _layer;

    private static readonly Dictionary<MapLayer, ImageSource> Maps = new();
    private static readonly Dictionary<string, (ImageSource Img, Point Center)> Fog = new();

    public MapView(double maxHeight = 900)
    {
        Height = 600;
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        // ---------- toolbar
        _legend = new StackPanel { Orientation = Orientation.Horizontal };
        var layerSel = Ui.Segmented(new[] { (MapLayer.Surface, Loc.T("Oberfläche", "Surface")), (MapLayer.Cave, GameText.T("zone.cave.name", "Höhle", "Cave")) },
            _layer, l => SetLayer(l));
        var zoomIn = Ui.Ghost("", () => ZoomBy(1.35, null), "", Loc.T("Hineinzoomen", "Zoom in"));
        var zoomOut = Ui.Ghost("", () => ZoomBy(1 / 1.35, null), "", Loc.T("Herauszoomen", "Zoom out"));
        var fit = Ui.Ghost("", Fit, "", Loc.T("Ganze Karte", "Fit map"));
        var legendScroll = new ScrollViewer { Content = _legend, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Margin = new Thickness(12, 0, 12, 0) };
        var bar = Ui.Columns((layerSel, 0), (legendScroll, 1), (Ui.Row(zoomOut, zoomIn, fit), 0));
        bar.Margin = new Thickness(0, 0, 0, 10);
        Children.Add(bar);

        // ---------- viewport
        _image = new Image { Stretch = Stretch.Fill };
        RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.HighQuality);
        _fog = new Canvas { IsHitTestVisible = true };
        _pins = new Canvas();
        _host = new Canvas { RenderTransformOrigin = new Point(0, 0) };
        var tg = new TransformGroup(); tg.Children.Add(_scale); tg.Children.Add(_move);
        _host.RenderTransform = tg;
        _host.Children.Add(_image);
        _host.Children.Add(_fog);
        _host.Children.Add(_pins);

        var scan = new Rectangle { IsHitTestVisible = false, Opacity = 0.35, Fill = ScanLines() };
        var vignette = new Rectangle
        {
            IsHitTestVisible = false,
            Fill = new RadialGradientBrush(Color.FromArgb(0, 0, 0, 0), Color.FromArgb(150, 3, 6, 12)) { RadiusX = 0.75, RadiusY = 0.75 },
        };
        _coords = Ui.Text("", 10.5, Ui.R("Neon"));
        _coords.FontFamily = new FontFamily("Cascadia Mono, Consolas");
        _coords.HorizontalAlignment = HorizontalAlignment.Left; _coords.VerticalAlignment = VerticalAlignment.Bottom; _coords.Margin = new Thickness(12, 0, 0, 10);
        _coords.IsHitTestVisible = false;
        var hint = Ui.Mute(Loc.T("Mausrad: Zoom  ·  Ziehen: Verschieben  ·  Klick: Details", "Wheel: zoom  ·  Drag: pan  ·  Click: details"), 10.5);
        hint.HorizontalAlignment = HorizontalAlignment.Right; hint.VerticalAlignment = VerticalAlignment.Bottom; hint.Margin = new Thickness(0, 0, 12, 10);
        hint.IsHitTestVisible = false;

        var inner = new Grid { ClipToBounds = true, Background = new SolidColorBrush(Color.FromRgb(6, 10, 16)) };
        inner.Children.Add(_host);
        inner.Children.Add(vignette);
        inner.Children.Add(scan);
        inner.Children.Add(_coords);
        inner.Children.Add(hint);

        _viewport = new HudBorder
        {
            Accent = Color.FromRgb(63, 224, 255), Strong = true,
            BorderBrush = new SolidColorBrush(Color.FromArgb(90, 63, 224, 255)), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4), Child = inner, Cursor = Cursors.SizeAll, ClipToBounds = true,
        };
        SetRow(_viewport, 1);
        Children.Add(_viewport);

        inner.MouseWheel += (_, e) => { ZoomBy(e.Delta > 0 ? 1.2 : 1 / 1.2, e.GetPosition(inner)); e.Handled = true; };
        inner.MouseLeftButtonDown += (_, e) => { _dragStart = e.GetPosition(inner); _dragOrigin = new Point(_move.X, _move.Y); _dragged = false; inner.CaptureMouse(); };
        inner.MouseMove += (_, e) =>
        {
            var p = e.GetPosition(inner);
            var w = new Point((p.X - _move.X) / _scale.ScaleX, (p.Y - _move.Y) / _scale.ScaleY);
            var (wx, wz) = MapData.ToWorld(_layer, new MPoint(w.X, w.Y));
            _coords.Text = FormattableString.Invariant($"X {wx,7:0.0}   Z {wz,7:0.0}   ·   {_scale.ScaleX * 100:0}%");
            if (_dragStart is Point s && e.LeftButton == MouseButtonState.Pressed)
            {
                if ((p - s).Length > 3) _dragged = true;
                _move.X = _dragOrigin.X + p.X - s.X; _move.Y = _dragOrigin.Y + p.Y - s.Y;
                Clamp();
            }
        };
        inner.MouseLeftButtonUp += (_, _) => { _dragStart = null; inner.ReleaseMouseCapture(); };
        inner.SizeChanged += (_, _) => { if (!_fitted || _scale.ScaleX < FitScale()) Fit(); else Clamp(); };

        SetLayer(MapLayer.Surface, true);
        // grow with the available width so the map is never a thin strip
        SizeChanged += (_, e) => { if (e.WidthChanged) Height = Math.Clamp(e.NewSize.Width / 1.5 + 46, 540, Math.Max(540, maxHeight)); };
    }

    // ------------------------------------------------------------------ public API

    public void AddCategory(MapCategory c) { _cats.Add(c); if (!c.VisibleByDefault) _hidden.Add(c.Key); }

    public void SetMarkers(IEnumerable<MapMarker> markers)
    {
        _markers.Clear();
        _markers.AddRange(markers);
        BuildLegend();
        RenderFog();   // zone callbacks are set by now
        RenderPins();
    }

    public void Select(MapMarker m, bool center = false)
    {
        _selected = m;
        if (m != null && m.Layer != _layer) SetLayer(m.Layer);
        PlaceSelection();
        if (center && m != null)
        {
            var px = MapData.ToPixel(m.Layer, m.X, m.Z);
            var vw = _viewport.ActualWidth; var vh = _viewport.ActualHeight;
            if (vw > 0) { if (_scale.ScaleX < 1.0) { _scale.ScaleX = _scale.ScaleY = Math.Max(FitScale(), 1.0); RescalePins(); } _move.X = vw / 2 - px.X * _scale.ScaleX; _move.Y = vh / 2 - px.Y * _scale.ScaleY; Clamp(); }
        }
    }

    public void Refresh() { RenderFog(); RenderPins(); }

    // ------------------------------------------------------------------ layers & fog

    private void SetLayer(MapLayer l, bool force = false)
    {
        if (!force && l == _layer) return;
        _layer = l;
        var size = MapData.ImageSize(l);
        _image.Source = MapImage(l);
        _image.Width = size.Width; _image.Height = size.Height;
        _host.Width = size.Width; _host.Height = size.Height;
        _fog.Width = size.Width; _fog.Height = size.Height;
        RenderFog();
        RenderPins();
        _fitted = false;
        if (_viewport != null && _viewport.ActualWidth > 0) Fit();
        LayerChanged?.Invoke(l);
    }

    /// <summary>Forget cached map images (after the game assets were (re)loaded).</summary>
    public static void ResetCache() { Maps.Clear(); Fog.Clear(); }

    /// <summary>True when the in-game map from the player's installation is shown (false = generated map).</summary>
    public static bool UsingGameMap(MapLayer l) => GameAssets.MapPath(l) != null;

    private static ImageSource MapImage(MapLayer l)
    {
        if (Maps.TryGetValue(l, out var img)) return img;
        var path = GameAssets.MapPath(l);
        if (path != null)
        {
            try
            {
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.UriSource = new Uri(path);
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.EndInit(); bi.Freeze();
                return Maps[l] = bi;
            }
            catch { }
        }
        // generated hologram map (no game art)
        var gen = FallbackMap.Get(l);
        var wb = BitmapSource.Create(gen.W, gen.H, 96, 96, PixelFormats.Bgra32, null, gen.Px, gen.W * 4);
        wb.Freeze();
        return Maps[l] = wb;
    }

    private static (ImageSource Img, Point Center) FogImage(MapZone z)
    {
        if (Fog.TryGetValue(z.Guid, out var f)) return f;
        var fogPath = GameAssets.FogPath(z.Guid);
        if (fogPath == null) return (null, ZoneCenterFromObjects(z));
        try
        {
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.UriSource = new Uri(fogPath);
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.EndInit(); bi.Freeze();
            // centre of the opaque area (for the label)
            var fc = new FormatConvertedBitmap(bi, PixelFormats.Bgra32, null, 0);
            int w = fc.PixelWidth, h = fc.PixelHeight;
            var px = new byte[w * h * 4];
            fc.CopyPixels(px, w * 4, 0);
            double sx = 0, sy = 0, n = 0;
            for (int y = 0; y < h; y += 2)
                for (int x = 0; x < w; x += 2)
                    if (px[(y * w + x) * 4 + 3] > 128) { sx += x; sy += y; n++; }
            var c = n > 0 ? new Point(sx / n / w, sy / n / h) : new Point(0.5, 0.5);
            return Fog[z.Guid] = (bi, c);
        }
        catch { return Fog[z.Guid] = (null, ZoneCenterFromObjects(z)); }
    }

    /// <summary>Label position without fog art: centre of the zone's known objects (relative 0..1).</summary>
    private static Point ZoneCenterFromObjects(MapZone z)
    {
        var name = GameText.T(z.NameKey, z.NameDe ?? z.NameEn, z.NameEn);
        var objs = MapData.Objects.Where(o => MapData.LayerOf(o.X, o.Y, o.Z) == z.Layer && !(o.X == 0 && o.Z == 0) && MapData.AreaKey(o.Area) == z.NameKey).ToList();
        if (objs.Count == 0) return new Point(-1, -1);
        var size = MapData.ImageSize(z.Layer);
        var p = MapData.ToPixel(z.Layer, objs.Average(o => o.X), objs.Average(o => o.Z));
        return new Point(p.X / size.Width, p.Y / size.Height);
    }

    private void RenderFog()
    {
        _fog.Children.Clear();
        var size = MapData.ImageSize(_layer);
        foreach (var z in MapData.Zones.Where(z => z.Layer == _layer))
        {
            bool revealed = ZoneRevealed(z);
            var (img, c) = FogImage(z);
            if (c.X < 0) continue;
            if (!revealed && img != null)
            {
                var fogImg = new Image { Source = img, Width = size.Width, Height = size.Height, Stretch = Stretch.Fill, Opacity = 0.93, IsHitTestVisible = false };
                fogImg.Effect = null;
                _fog.Children.Add(fogImg);
                // dark tint on top of the parchment to match the theme
                var tint = new Rectangle { Width = size.Width, Height = size.Height, Fill = new SolidColorBrush(Color.FromArgb(120, 8, 14, 24)), IsHitTestVisible = false, OpacityMask = new ImageBrush(img) { Stretch = Stretch.Fill } };
                _fog.Children.Add(tint);
            }
            // zone label
            var name = GameText.T(z.NameKey, z.NameDe ?? z.NameEn, z.NameEn);
            var lbl = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(200, 6, 10, 16)),
                BorderBrush = new SolidColorBrush(revealed ? Color.FromArgb(160, 63, 224, 255) : Color.FromArgb(160, 255, 138, 61)),
                BorderThickness = new Thickness(1), Padding = new Thickness(8, 3, 9, 3), CornerRadius = new CornerRadius(2),
                Cursor = Cursors.Hand,
                Child = Ui.Row(Ui.Icon(revealed ? "" : "", 10, revealed ? Ui.R("Neon") : Ui.R("Accent")).M(0, 0, 6, 0),
                               Ui.Text(name.ToUpper(Loc.Cur), 11, Ui.R("Text"), FontWeights.SemiBold)),
                ToolTip = (revealed ? Loc.T("Auf der Karte aufgedeckt", "Revealed on the map") : Loc.T("Noch nicht aufgedeckt", "Not revealed yet")) +
                          (ZoneClicked != null ? Loc.T(" – klicken zum Umschalten", " – click to toggle") : ""),
                Tag = z,
            };
            ((TextBlock)((StackPanel)lbl.Child).Children[1]).FontFamily = Ui.Font("DisplayFont");
            lbl.MouseLeftButtonUp += (_, e) => { if (!_dragged && ZoneClicked != null) { ZoneClicked(z); RenderFog(); } e.Handled = true; };
            lbl.MouseLeftButtonDown += (_, e) => { _dragged = false; e.Handled = true; };
            lbl.RenderTransformOrigin = new Point(0.5, 0.5);
            lbl.RenderTransform = new ScaleTransform(1 / _scale.ScaleX, 1 / _scale.ScaleY);
            lbl.Loaded += (_, _) => { Canvas.SetLeft(lbl, c.X * size.Width - lbl.ActualWidth / 2); Canvas.SetTop(lbl, c.Y * size.Height - lbl.ActualHeight / 2); };
            Canvas.SetLeft(lbl, c.X * size.Width - 50); Canvas.SetTop(lbl, c.Y * size.Height - 10);
            _fog.Children.Add(lbl);
        }
    }

    // ------------------------------------------------------------------ pins

    private void RenderPins()
    {
        _pins.Children.Clear();
        _selRing = null;
        foreach (var m in _markers)
        {
            m.Visual = null;
            if (m.Layer != _layer || _hidden.Contains(m.Category)) continue;
            var v = Pin(m);
            var p = MapData.ToPixel(m.Layer, m.X, m.Z);
            Canvas.SetLeft(v, p.X - m.Size / 2); Canvas.SetTop(v, p.Y - m.Size / 2);
            m.Visual = v;
            _pins.Children.Add(v);
        }
        PlaceSelection();
        RescalePins();
    }

    private FrameworkElement Pin(MapMarker m)
    {
        double s = m.Size;
        var c = m.Color;
        var g = new Grid { Width = s, Height = s, Cursor = Cursors.Hand, RenderTransformOrigin = new Point(0.5, 0.5) };
        var glow = new Ellipse { Fill = new RadialGradientBrush(Color.FromArgb(m.Done ? (byte)120 : (byte)50, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B)), Margin = new Thickness(-s * 0.35) };
        var disc = new Ellipse
        {
            Fill = new SolidColorBrush(m.Done ? Color.FromArgb(235, (byte)(c.R / 5), (byte)(c.G / 5), (byte)(c.B / 5)) : Color.FromArgb(220, 10, 14, 22)),
            Stroke = new SolidColorBrush(m.Done ? c : Color.FromArgb(170, c.R, c.G, c.B)),
            StrokeThickness = m.Done ? 2 : 1.5,
            StrokeDashArray = m.Done ? null : new DoubleCollection { 2.2, 1.6 },
        };
        var ic = Ui.Icon(m.Glyph, s * 0.42, new SolidColorBrush(m.Done ? c : Color.FromArgb(190, c.R, c.G, c.B)));
        g.Children.Add(glow); g.Children.Add(disc); g.Children.Add(ic);
        g.ToolTip = m.Title + (string.IsNullOrEmpty(m.Sub) ? "" : "\n" + m.Sub);
        ToolTipService.SetInitialShowDelay(g, 150);
        g.MouseEnter += (_, _) => { if (g.RenderTransform is ScaleTransform st) { st.ScaleX *= 1.25; st.ScaleY *= 1.25; } Panel.SetZIndex(g, 50); };
        g.MouseLeave += (_, _) => { RescalePin(g); Panel.SetZIndex(g, 0); };
        g.MouseLeftButtonDown += (_, e) => e.Handled = true;
        g.MouseLeftButtonUp += (_, e) => { _selected = m; PlaceSelection(); MarkerClicked?.Invoke(m); e.Handled = true; };
        return g;
    }

    private void PlaceSelection()
    {
        if (_selRing != null) _pins.Children.Remove(_selRing);
        _selRing = null;
        if (_selected == null || _selected.Layer != _layer || _selected.Visual == null) return;
        double s = _selected.Size + 18;
        var ring = new Grid { Width = s, Height = s, IsHitTestVisible = false, RenderTransformOrigin = new Point(0.5, 0.5) };
        var e = new Ellipse { Stroke = Ui.R("Accent"), StrokeThickness = 2 };
        var e2 = new Ellipse { Stroke = Ui.R("Accent"), StrokeThickness = 1, Margin = new Thickness(-8), Opacity = 0.6 };
        ring.Children.Add(e); ring.Children.Add(e2);
        var anim = new DoubleAnimation(0.9, 0.15, TimeSpan.FromMilliseconds(900)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever };
        e2.BeginAnimation(OpacityProperty, anim);
        var p = MapData.ToPixel(_selected.Layer, _selected.X, _selected.Z);
        Canvas.SetLeft(ring, p.X - s / 2); Canvas.SetTop(ring, p.Y - s / 2);
        Panel.SetZIndex(ring, 100);
        _pins.Children.Add(ring);
        _selRing = ring;
        RescalePin(ring);
    }

    private void RescalePins()
    {
        foreach (FrameworkElement c in _pins.Children) RescalePin(c);
        foreach (var c in _fog.Children.OfType<Border>()) c.RenderTransform = new ScaleTransform(1 / _scale.ScaleX, 1 / _scale.ScaleY);
    }

    private void RescalePin(FrameworkElement c)
    {
        // pins keep their screen size; grow a bit when zoomed in for readability
        double k = Math.Clamp(Math.Pow(_scale.ScaleX, 0.35), 0.75, 1.4) / _scale.ScaleX;
        c.RenderTransform = new ScaleTransform(k, k);
    }

    // ------------------------------------------------------------------ legend

    private void BuildLegend()
    {
        _legend.Children.Clear();
        foreach (var cat in _cats)
        {
            var all = _markers.Where(m => m.Category == cat.Key).ToList();
            if (all.Count == 0) continue;
            int done = all.Count(m => m.Done);
            bool on = !_hidden.Contains(cat.Key);
            var chip = new Border
            {
                Cursor = Cursors.Hand, CornerRadius = new CornerRadius(2), Padding = new Thickness(8, 4, 10, 4), Margin = new Thickness(0, 0, 6, 0),
                BorderThickness = new Thickness(1),
                Background = new SolidColorBrush(on ? Color.FromArgb(40, cat.Color.R, cat.Color.G, cat.Color.B) : Color.FromArgb(0, 0, 0, 0)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(on ? (byte)140 : (byte)50, cat.Color.R, cat.Color.G, cat.Color.B)),
                Opacity = on ? 1 : 0.55,
                Child = Ui.Row(Ui.Icon(cat.Glyph, 11, Ui.B(cat.Color)).M(0, 0, 6, 0), Ui.Text(cat.Label, 11.5, Ui.R("Text")),
                               Ui.Text($"  {done}/{all.Count}", 11, Ui.B(cat.Color), FontWeights.SemiBold)),
                ToolTip = Loc.T("Ein-/ausblenden", "Show/hide"),
            };
            chip.MouseLeftButtonUp += (_, _) => { if (!_hidden.Remove(cat.Key)) _hidden.Add(cat.Key); BuildLegend(); RenderPins(); };
            _legend.Children.Add(chip);
        }
    }

    // ------------------------------------------------------------------ zoom / pan

    private double FitScale()
    {
        var size = MapData.ImageSize(_layer);
        double vw = Math.Max(10, _viewport.ActualWidth - 2), vh = Math.Max(10, _viewport.ActualHeight - 2);
        return Math.Min(vw / size.Width, vh / size.Height);
    }

    public void Fit()
    {
        if (_viewport.ActualWidth <= 0) return;
        var size = MapData.ImageSize(_layer);
        double s = FitScale();
        _scale.ScaleX = _scale.ScaleY = s;
        _move.X = (_viewport.ActualWidth - size.Width * s) / 2;
        _move.Y = (_viewport.ActualHeight - size.Height * s) / 2;
        _fitted = true;
        RescalePins();
    }

    private void ZoomBy(double f, Point? at)
    {
        double old = _scale.ScaleX;
        double s = Math.Clamp(old * f, FitScale(), 3.0);
        var p = at ?? new Point(_viewport.ActualWidth / 2, _viewport.ActualHeight / 2);
        double wx = (p.X - _move.X) / old, wy = (p.Y - _move.Y) / old;
        _scale.ScaleX = _scale.ScaleY = s;
        _move.X = p.X - wx * s; _move.Y = p.Y - wy * s;
        Clamp();
        RescalePins();
    }

    private void Clamp()
    {
        var size = MapData.ImageSize(_layer);
        double s = _scale.ScaleX, vw = _viewport.ActualWidth, vh = _viewport.ActualHeight;
        double w = size.Width * s, h = size.Height * s;
        _move.X = w <= vw ? (vw - w) / 2 : Math.Clamp(_move.X, vw - w, 0);
        _move.Y = h <= vh ? (vh - h) / 2 : Math.Clamp(_move.Y, vh - h, 0);
    }

    private static Brush ScanLines()
    {
        var d = new GeometryDrawing(new SolidColorBrush(Color.FromArgb(40, 63, 224, 255)), null, new RectangleGeometry(new Rect(0, 0, 4, 1)));
        return new DrawingBrush(new DrawingGroup { Children = { new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 4, 3))), d } })
        { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 4, 3), ViewportUnits = BrushMappingMode.Absolute, Stretch = Stretch.None };
    }
}
