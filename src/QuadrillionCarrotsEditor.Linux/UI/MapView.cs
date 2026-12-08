using System.Runtime.InteropServices;
using Avalonia.Controls.Shapes;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using QCEditor.Core;

namespace QCEditor.UI;

/// <summary>One pin on the map.</summary>
public sealed class MapMarker
{
    public MapLayer Layer;
    public double X, Z;
    public string Category;
    public string Glyph;
    public Color Color;
    public string Title;
    public string Sub;
    public bool Done;
    public double Size = 26;
    public object Tag;
    internal Control Visual;
}

/// <summary>A category entry in the legend / filter bar.</summary>
public sealed record MapCategory(string Key, string Label, string Glyph, Color Color, bool VisibleByDefault = true);

/// <summary>Avalonia twin of the WPF map: in-game render (or generated map), fog, zoom, pan, layers, filters, markers.</summary>
public sealed class MapView : Grid
{
    private readonly Border _viewport;
    private readonly Grid _inner;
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
    private Control _selRing;
    private Point? _dragStart; private Point _dragOrigin; private bool _dragged;
    private bool _fitted;

    public Func<MapZone, bool> ZoneRevealed { get; set; } = _ => true;
    public Action<MapZone> ZoneClicked { get; set; }
    public Action<MapMarker> MarkerClicked { get; set; }
    public event Action<MapLayer> LayerChanged;
    public MapLayer Layer => _layer;

    private static readonly Dictionary<MapLayer, IImage> Maps = new();
    private static readonly Dictionary<string, Bitmap> Fog = new();

    private double VW => _inner.Bounds.Width;
    private double VH => _inner.Bounds.Height;

    public MapView(double maxHeight = 900)
    {
        Height = 600;
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        _legend = new StackPanel { Orientation = Orientation.Horizontal };
        var layerSel = Ui.Segmented(new[] { (MapLayer.Surface, Loc.T("Oberfläche", "Surface")), (MapLayer.Cave, GameText.T("zone.cave.name", "Höhle", "Cave")) }, _layer, l => SetLayer(l));
        var zoomIn = Ui.Ghost("", () => ZoomBy(1.35, null), "", Loc.T("Hineinzoomen", "Zoom in"));
        var zoomOut = Ui.Ghost("", () => ZoomBy(1 / 1.35, null), "", Loc.T("Herauszoomen", "Zoom out"));
        var fit = Ui.Ghost("", Fit, "", Loc.T("Ganze Karte", "Fit map"));
        var legendScroll = new ScrollViewer { Content = _legend, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, Margin = new Thickness(12, 0, 12, 0) };
        var bar = Ui.Columns((layerSel, 0), (legendScroll, 1), (Ui.Row(zoomOut, zoomIn, fit), 0));
        bar.Margin = new Thickness(0, 0, 0, 10);
        Children.Add(bar);

        _image = new Image { Stretch = Stretch.Fill };
        RenderOptions.SetBitmapInterpolationMode(_image, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);
        _fog = new Canvas();
        _pins = new Canvas();
        _host = new Canvas { RenderTransformOrigin = new RelativePoint(0, 0, RelativeUnit.Relative), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        _host.RenderTransform = new TransformGroup { Children = { _scale, _move } };
        _host.Children.Add(_image);
        _host.Children.Add(_fog);
        _host.Children.Add(_pins);

        var scan = new Rectangle { IsHitTestVisible = false, Opacity = 0.35, Fill = ScanLines() };
        var vignette = new Rectangle { IsHitTestVisible = false, Fill = new RadialGradientBrush { GradientStops = { new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.55), new GradientStop(Color.FromArgb(150, 3, 6, 12), 1) } } };
        _coords = Ui.Text("", 10.5, Ui.R("Neon"));
        _coords.FontFamily = Ui.Mono;
        _coords.HorizontalAlignment = HorizontalAlignment.Left; _coords.VerticalAlignment = VerticalAlignment.Bottom; _coords.Margin = new Thickness(12, 0, 0, 10);
        _coords.IsHitTestVisible = false;
        var hint = Ui.Mute(Loc.T("Mausrad: Zoom  ·  Ziehen: Verschieben  ·  Klick: Details", "Wheel: zoom  ·  Drag: pan  ·  Click: details"), 10.5);
        hint.HorizontalAlignment = HorizontalAlignment.Right; hint.VerticalAlignment = VerticalAlignment.Bottom; hint.Margin = new Thickness(0, 0, 12, 10);
        hint.IsHitTestVisible = false;

        _inner = new Grid { ClipToBounds = true, Background = new SolidColorBrush(Color.FromRgb(6, 10, 16)) };
        _inner.Children.Add(_host);
        _inner.Children.Add(vignette);
        _inner.Children.Add(scan);
        _inner.Children.Add(_coords);
        _inner.Children.Add(hint);

        _viewport = new HudBorder
        {
            Accent = Color.FromRgb(63, 224, 255), Strong = true,
            BorderBrush = new SolidColorBrush(Color.FromArgb(90, 63, 224, 255)), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4), Cursor = new Cursor(StandardCursorType.SizeAll), ClipToBounds = true,
        }.With(_inner);
        SetRow(_viewport, 1);
        Children.Add(_viewport);

        _inner.PointerWheelChanged += (_, e) => { ZoomBy(e.Delta.Y > 0 ? 1.2 : 1 / 1.2, e.GetPosition(_inner)); e.Handled = true; };
        _inner.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(_inner).Properties.IsLeftButtonPressed) return;
            _dragStart = e.GetPosition(_inner); _dragOrigin = new Point(_move.X, _move.Y); _dragged = false; e.Pointer.Capture(_inner);
        };
        _inner.PointerMoved += (_, e) =>
        {
            var p = e.GetPosition(_inner);
            var (wx, wz) = MapData.ToWorld(_layer, new MPoint((p.X - _move.X) / _scale.ScaleX, (p.Y - _move.Y) / _scale.ScaleY));
            _coords.Text = FormattableString.Invariant($"X {wx,7:0.0}   Z {wz,7:0.0}   ·   {_scale.ScaleX * 100:0}%");
            if (_dragStart is Point s && e.GetCurrentPoint(_inner).Properties.IsLeftButtonPressed)
            {
                var d = p - s;
                if (Math.Sqrt(d.X * d.X + d.Y * d.Y) > 3) _dragged = true;
                _move.X = _dragOrigin.X + d.X; _move.Y = _dragOrigin.Y + d.Y;
                Clamp();
            }
        };
        _inner.PointerReleased += (_, e) => { _dragStart = null; e.Pointer.Capture(null); };
        _inner.SizeChanged += (_, _) => { if (!_fitted || _scale.ScaleX < FitScale()) Fit(); else Clamp(); };

        SetLayer(MapLayer.Surface, true);
        SizeChanged += (_, e) => { if (e.WidthChanged) Height = Math.Clamp(e.NewSize.Width / 1.5 + 46, 540, Math.Max(540, maxHeight)); };
    }

    // ------------------------------------------------------------------ public API

    public void AddCategory(MapCategory c) { _cats.Add(c); if (!c.VisibleByDefault) _hidden.Add(c.Key); }

    public void SetMarkers(IEnumerable<MapMarker> markers)
    {
        _markers.Clear();
        _markers.AddRange(markers);
        BuildLegend();
        RenderFog();
        RenderPins();
    }

    public void Select(MapMarker m, bool center = false)
    {
        _selected = m;
        if (m != null && m.Layer != _layer) SetLayer(m.Layer);
        PlaceSelection();
        if (center && m != null && VW > 0)
        {
            var px = MapData.ToPixel(m.Layer, m.X, m.Z);
            if (_scale.ScaleX < 1.0) { _scale.ScaleX = _scale.ScaleY = Math.Max(FitScale(), 1.0); RescalePins(); }
            _move.X = VW / 2 - px.X * _scale.ScaleX; _move.Y = VH / 2 - px.Y * _scale.ScaleY; Clamp();
        }
    }

    public void Refresh() { RenderFog(); RenderPins(); }

    public static void ResetCache() { Maps.Clear(); Fog.Clear(); }

    public static bool UsingGameMap(MapLayer l) => GameAssets.MapPath(l) != null;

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
        _pins.Width = size.Width; _pins.Height = size.Height;
        RenderFog();
        RenderPins();
        _fitted = false;
        if (VW > 0) Fit();
        LayerChanged?.Invoke(l);
    }

    private static IImage MapImage(MapLayer l)
    {
        if (Maps.TryGetValue(l, out var img)) return img;
        var path = GameAssets.MapPath(l);
        if (path != null) { try { return Maps[l] = new Bitmap(path); } catch { } }
        var gen = FallbackMap.Get(l);
        var wb = new WriteableBitmap(new PixelSize(gen.W, gen.H), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        using (var fb = wb.Lock())
            for (int y = 0; y < gen.H; y++) Marshal.Copy(gen.Px, y * gen.W * 4, fb.Address + y * fb.RowBytes, gen.W * 4);
        return Maps[l] = wb;
    }

    private static Bitmap FogImage(MapZone z)
    {
        if (Fog.TryGetValue(z.Guid, out var f)) return f;
        var p = GameAssets.FogPath(z.Guid);
        try { return Fog[z.Guid] = p == null ? null : new Bitmap(p); } catch { return Fog[z.Guid] = null; }
    }

    /// <summary>Label position: centre of the zone's known objects (relative 0..1), or (-1,-1).</summary>
    private static Point ZoneCenter(MapZone z)
    {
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
            var img = FogImage(z);
            var c = ZoneCenter(z);
            if (!revealed && img != null)
            {
                _fog.Children.Add(new Image { Source = img, Width = size.Width, Height = size.Height, Stretch = Stretch.Fill, Opacity = 0.93, IsHitTestVisible = false });
                _fog.Children.Add(new Rectangle { Width = size.Width, Height = size.Height, Fill = new SolidColorBrush(Color.FromArgb(120, 8, 14, 24)), IsHitTestVisible = false, OpacityMask = new ImageBrush(img) { Stretch = Stretch.Fill } });
            }
            if (c.X < 0) continue;
            var name = GameText.T(z.NameKey, z.NameDe ?? z.NameEn, z.NameEn);
            var title = Ui.Text(name.ToUpper(Loc.Cur), 11, Ui.R("Text"), FontWeight.SemiBold);
            title.FontFamily = Ui.Font("DisplayFont");
            var lbl = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(200, 6, 10, 16)),
                BorderBrush = new SolidColorBrush(revealed ? Color.FromArgb(160, 63, 224, 255) : Color.FromArgb(160, 255, 138, 61)),
                BorderThickness = new Thickness(1), Padding = new Thickness(8, 3, 9, 3), CornerRadius = new CornerRadius(2),
                Cursor = new Cursor(StandardCursorType.Hand),
                Child = Ui.Row(Ui.Icon(revealed ? "" : "", 10, revealed ? Ui.R("Neon") : Ui.R("Accent")).M(0, 0, 6, 0), title),
                RenderTransformOrigin = RelativePoint.Center,
            };
            ToolTip.SetTip(lbl, (revealed ? Loc.T("Auf der Karte aufgedeckt", "Revealed on the map") : Loc.T("Noch nicht aufgedeckt", "Not revealed yet")) +
                                (ZoneClicked != null ? Loc.T(" – klicken zum Umschalten", " – click to toggle") : ""));
            lbl.PointerPressed += (_, e) => { _dragged = false; e.Handled = true; };
            lbl.PointerReleased += (_, e) => { if (!_dragged && ZoneClicked != null) { ZoneClicked(z); RenderFog(); } e.Handled = true; };
            lbl.RenderTransform = new ScaleTransform(1 / _scale.ScaleX, 1 / _scale.ScaleY);
            lbl.SizeChanged += (_, _) => { Canvas.SetLeft(lbl, c.X * size.Width - lbl.Bounds.Width / 2); Canvas.SetTop(lbl, c.Y * size.Height - lbl.Bounds.Height / 2); };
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

    private Control Pin(MapMarker m)
    {
        double s = m.Size;
        var c = m.Color;
        var g = new Grid { Width = s, Height = s, Cursor = new Cursor(StandardCursorType.Hand), RenderTransformOrigin = RelativePoint.Center };
        var glow = new Ellipse { Fill = new RadialGradientBrush { GradientStops = { new GradientStop(Color.FromArgb(m.Done ? (byte)120 : (byte)50, c.R, c.G, c.B), 0), new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1) } }, Margin = new Thickness(-s * 0.35) };
        var disc = new Ellipse
        {
            Fill = new SolidColorBrush(m.Done ? Color.FromArgb(235, (byte)(c.R / 5), (byte)(c.G / 5), (byte)(c.B / 5)) : Color.FromArgb(220, 10, 14, 22)),
            Stroke = new SolidColorBrush(m.Done ? c : Color.FromArgb(170, c.R, c.G, c.B)),
            StrokeThickness = m.Done ? 2 : 1.5,
        };
        if (!m.Done) disc.StrokeDashArray = new Avalonia.Collections.AvaloniaList<double> { 2.2, 1.6 };
        var ic = Ui.Icon(m.Glyph, s * 0.42, new SolidColorBrush(m.Done ? c : Color.FromArgb(190, c.R, c.G, c.B)));
        g.Children.Add(glow); g.Children.Add(disc); g.Children.Add(ic);
        ToolTip.SetTip(g, m.Title + (string.IsNullOrEmpty(m.Sub) ? "" : "\n" + m.Sub));
        ToolTip.SetShowDelay(g, 150);
        g.PointerEntered += (_, _) => { if (g.RenderTransform is ScaleTransform st) g.RenderTransform = new ScaleTransform(st.ScaleX * 1.25, st.ScaleY * 1.25); g.ZIndex = 50; };
        g.PointerExited += (_, _) => { RescalePin(g); g.ZIndex = 0; };
        g.PointerPressed += (_, e) => e.Handled = true;
        g.PointerReleased += (_, e) => { _selected = m; PlaceSelection(); MarkerClicked?.Invoke(m); e.Handled = true; };
        return g;
    }

    private void PlaceSelection()
    {
        if (_selRing != null) _pins.Children.Remove(_selRing);
        _selRing = null;
        if (_selected == null || _selected.Layer != _layer || _selected.Visual == null) return;
        double s = _selected.Size + 18;
        var ring = new Grid { Width = s, Height = s, IsHitTestVisible = false, RenderTransformOrigin = RelativePoint.Center, ZIndex = 100 };
        ring.Children.Add(new Ellipse { Stroke = Ui.R("Accent"), StrokeThickness = 2 });
        ring.Children.Add(new Ellipse { Stroke = Ui.R("Accent"), StrokeThickness = 1, Margin = new Thickness(-8), Opacity = 0.5 });
        var p = MapData.ToPixel(_selected.Layer, _selected.X, _selected.Z);
        Canvas.SetLeft(ring, p.X - s / 2); Canvas.SetTop(ring, p.Y - s / 2);
        _pins.Children.Add(ring);
        _selRing = ring;
        RescalePin(ring);
    }

    private void RescalePins()
    {
        foreach (var c in _pins.Children) RescalePin(c);
        foreach (var c in _fog.Children.OfType<Border>()) c.RenderTransform = new ScaleTransform(1 / _scale.ScaleX, 1 / _scale.ScaleY);
    }

    private void RescalePin(Control c)
    {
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
                Cursor = new Cursor(StandardCursorType.Hand), CornerRadius = new CornerRadius(2), Padding = new Thickness(8, 4, 10, 4), Margin = new Thickness(0, 0, 6, 0),
                BorderThickness = new Thickness(1),
                Background = new SolidColorBrush(on ? Color.FromArgb(40, cat.Color.R, cat.Color.G, cat.Color.B) : Color.FromArgb(0, 0, 0, 0)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(on ? (byte)140 : (byte)50, cat.Color.R, cat.Color.G, cat.Color.B)),
                Opacity = on ? 1 : 0.55,
                Child = Ui.Row(Ui.Icon(cat.Glyph, 11, Ui.B(cat.Color)).M(0, 0, 6, 0), Ui.Text(cat.Label, 11.5, Ui.R("Text")),
                               Ui.Text($"  {done}/{all.Count}", 11, Ui.B(cat.Color), FontWeight.SemiBold)),
            };
            ToolTip.SetTip(chip, Loc.T("Ein-/ausblenden", "Show/hide"));
            chip.PointerReleased += (_, _) => { if (!_hidden.Remove(cat.Key)) _hidden.Add(cat.Key); BuildLegend(); RenderPins(); };
            _legend.Children.Add(chip);
        }
    }

    // ------------------------------------------------------------------ zoom / pan

    private double FitScale()
    {
        var size = MapData.ImageSize(_layer);
        return Math.Min(Math.Max(10, VW - 2) / size.Width, Math.Max(10, VH - 2) / size.Height);
    }

    public void Fit()
    {
        if (VW <= 0) return;
        var size = MapData.ImageSize(_layer);
        double s = FitScale();
        _scale.ScaleX = _scale.ScaleY = s;
        _move.X = (VW - size.Width * s) / 2;
        _move.Y = (VH - size.Height * s) / 2;
        _fitted = true;
        RescalePins();
    }

    private void ZoomBy(double f, Point? at)
    {
        double old = _scale.ScaleX, s = Math.Clamp(old * f, FitScale(), 3.0);
        var p = at ?? new Point(VW / 2, VH / 2);
        double wx = (p.X - _move.X) / old, wy = (p.Y - _move.Y) / old;
        _scale.ScaleX = _scale.ScaleY = s;
        _move.X = p.X - wx * s; _move.Y = p.Y - wy * s;
        Clamp();
        RescalePins();
    }

    private void Clamp()
    {
        var size = MapData.ImageSize(_layer);
        double s = _scale.ScaleX, w = size.Width * s, h = size.Height * s;
        _move.X = w <= VW ? (VW - w) / 2 : Math.Clamp(_move.X, VW - w, 0);
        _move.Y = h <= VH ? (VH - h) / 2 : Math.Clamp(_move.Y, VH - h, 0);
    }

    private static IBrush ScanLines()
    {
        var wb = new WriteableBitmap(new PixelSize(4, 3), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        using (var fb = wb.Lock())
        {
            var px = new byte[4 * 3 * 4];
            for (int x = 0; x < 4; x++) { int q = x * 4; px[q] = (byte)(255 * 40 / 255); px[q + 1] = (byte)(224 * 40 / 255); px[q + 2] = (byte)(63 * 40 / 255); px[q + 3] = 40; }
            for (int y = 0; y < 3; y++) Marshal.Copy(px, y * 16, fb.Address + y * fb.RowBytes, 16);
        }
        return new ImageBrush(wb) { TileMode = TileMode.Tile, DestinationRect = new RelativeRect(0, 0, 4, 3, RelativeUnit.Absolute), Stretch = Stretch.None };
    }
}
