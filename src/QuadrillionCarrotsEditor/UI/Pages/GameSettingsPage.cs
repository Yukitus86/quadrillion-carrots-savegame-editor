using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using QCEditor.Core;

namespace QCEditor.UI.Pages;

public sealed class GameSettingsPage : PageBase
{
    public override string Glyph => "";
    public override string Title => Loc.T("Spiel-Einstellungen", "Game settings");
    public override string Subtitle => Loc.T("Audio, Anzeige, Steuerung und Grafik aus Settings.u.json – auch Werte, die das Spielmenü nicht anbietet.",
                                             "Audio, display, controls and graphics from Settings.u.json – including values the in-game menu does not offer.");
    public override int Needs => 1;

    private sealed record Meta(string De, string En, string Glyph, string HintDe = null, string HintEn = null, double Min = double.NaN, double Max = double.NaN, int Dec = 0, string Suffix = "", (int, string, string)[] Options = null, string[] Suggest = null);

    private static readonly (int, string, string)[] Quality = { (0, "0 · Aus/Niedrig", "0 · Off/Low"), (1, "1", "1"), (2, "2", "2"), (3, "3 · Hoch", "3 · High") };

    private static readonly Dictionary<string, Meta> Known = new()
    {
        ["MasterVolume"] = new("Gesamtlautstärke", "Master volume", "", Min: 0, Max: 100, Suffix: " %"),
        ["MusicVolume"] = new("Musik", "Music", "", Min: 0, Max: 100, Suffix: " %"),
        ["EffectsVolume"] = new("Effekte", "Effects", "", Min: 0, Max: 100, Suffix: " %"),
        ["AmbientVolume"] = new("Umgebung", "Ambience", "", Min: 0, Max: 100, Suffix: " %"),
        ["WindowMode"] = new("Fenstermodus", "Window mode", "", Options: new[] { (0, "Exklusiv Vollbild", "Exclusive fullscreen"), (1, "Randloses Vollbild", "Borderless fullscreen"), (2, "Maximiertes Fenster", "Maximized window"), (3, "Fenster", "Windowed") }),
        ["VSync"] = new("V-Sync", "V-Sync", ""),
        ["Brightness"] = new("Helligkeit", "Brightness", "", "Standard 0", "Default 0", Dec: 2),
        ["TargetFramerate"] = new("Ziel-Framerate", "Target framerate", "", Suggest: new[] { "30", "60", "70", "90", "120", "144", "165", "240", "-1" }),
        ["Resolution"] = new("Auflösung", "Resolution", "", Suggest: new[] { "1280x720", "1600x900", "1920x1080", "2560x1080", "2560x1440", "3440x1440", "3840x2160" }),
        ["ToggleTools"] = new("Werkzeugwechsel umschalten", "Toggle tools", "", Options: new[] { (0, "Halten", "Hold"), (1, "Umschalten", "Toggle") }),
        ["Crosshair"] = new("Fadenkreuz-Stil", "Crosshair style", "@crosshair"),
        ["InvertX"] = new("Maus X invertieren", "Invert mouse X", ""),
        ["InvertY"] = new("Maus Y invertieren", "Invert mouse Y", ""),
        ["ViewBobbing"] = new("Kopfwippen", "View bobbing", ""),
        ["FOV"] = new("Sichtfeld (FOV)", "Field of view", "", Min: 50, Max: 120, Suffix: "°"),
        ["LookSensitivity"] = new("Maus-Empfindlichkeit", "Look sensitivity", "", Min: 1, Max: 100),
        ["LookSmoothing"] = new("Maus-Glättung", "Look smoothing", "", "Standard 0", "Default 0", Dec: 2),
        ["UIScale"] = new("UI-Skalierung", "UI scale", "", Min: 0.5, Max: 1.5, Dec: 2, Suffix: "×"),
        ["Language"] = new("Spielsprache", "Game language", "", Suggest: new[] { "de", "en", "fr", "es", "it", "pt", "pl", "ru", "tr", "uk", "ja", "ko", "zh" }),
        ["AAQuality"] = new("Kantenglättung – Qualität", "Anti-aliasing quality", "", Options: Quality),
        ["AntiAliasingType"] = new("Kantenglättung – Typ", "Anti-aliasing type", "", Options: new[] { (0, "Aus", "Off"), (1, "FXAA", "FXAA"), (2, "SMAA", "SMAA"), (3, "TAA", "TAA") }),
        ["AOQuality"] = new("Umgebungsverdeckung", "Ambient occlusion", "", Options: Quality),
        ["BloomQuality"] = new("Bloom", "Bloom", "", Options: Quality),
        ["CarrotLOD"] = new("Karotten-Detail", "Carrot detail", "", Options: Quality),
        ["LodBias"] = new("Detailstufen-Bias", "LOD bias", "", Options: Quality),
        ["MipmapLimit"] = new("Textur-Reduktion", "Texture reduction", "", "0 = volle Auflösung", "0 = full resolution", Options: Quality),
        ["RenderDistance"] = new("Sichtweite", "Render distance", "", Options: Quality),
        ["ShadowQuality"] = new("Schatten", "Shadows", "", Options: Quality),
        ["TerrainQuality"] = new("Gelände", "Terrain", "", Options: Quality),
        ["UIBlurQuality"] = new("UI-Unschärfe", "UI blur", "", Options: Quality),
        ["RenderScale"] = new("Renderskalierung", "Render scale", "", "10 = 100 %", "10 = 100 %", Min: 1, Max: 20, Suffix: " ×10%"),
    };

    private static readonly Dictionary<string, (string De, string En, string Glyph, string Color)> Containers = new()
    {
        ["Audio"] = ("Audio", "Audio", "", "#5CC8FF"),
        ["Display"] = ("Anzeige", "Display", "", "#C38CFF"),
        ["Game"] = ("Spiel & Steuerung", "Game & controls", "", "#4CD685"),
        ["Graphics"] = ("Grafik", "Graphics", "", "#FF8A3D"),
    };

    public override UIElement Build(Session s)
    {
        var root = new StackPanel();
        var containers = s.Save.Settings?["Value"]?["Containers"] as JsonArray;
        if (containers == null) return Ui.Mute(Loc.T("Unbekanntes Format.", "Unknown format."));

        var grid = new AdaptiveGrid { MinItemWidth = 470, MaxColumns = 2 };
        foreach (var c in containers.OfType<JsonObject>())
        {
            string id = c["Id"]?.GetValue<string>() ?? "?";
            var (de, en, glyph, color) = Containers.TryGetValue(id, out var m) ? m : (id, id, "", "#A0A6B8");
            var accent = Ui.Hex(color);
            var body = Ui.Stack(Ui.Row(Ui.IconTile(glyph, accent, 40, 18).M(0, 0, 12, 0), Ui.Text(Loc.T(de, en), 16, null, FontWeights.SemiBold)).M(0, 0, 0, 8));
            var props = c["Properties"] as JsonObject;
            foreach (var kind in new[] { "Floats", "Ints", "Bools", "Strings" })
                foreach (var p in (props?[kind] as JsonArray)?.OfType<JsonObject>() ?? Enumerable.Empty<JsonObject>())
                    body.Children.Add(Editor(s, kind, p));
            if (c.ContainsKey("Preset"))
                body.Children.Add(Ui.Mute(Loc.T("Preset: ", "Preset: ") + c["Preset"] + Loc.T("  ·  zuletzt angewendet: ", "  ·  last applied: ") + c["LastAppliedPresetNumber"], 11).M(0, 10, 0, 0));
            grid.Children.Add(Ui.Card(body, null, accent));
        }
        root.Children.Add(grid.M(0, 14, 0, 0));
        return root;
    }

    private static UIElement Editor(Session s, string kind, JsonObject p)
    {
        string id = p["Id"]?.GetValue<string>() ?? "?";
        Known.TryGetValue(id, out var m);
        string label = m != null ? Loc.T(m.De, m.En) : id;
        string hint = m?.HintDe != null ? Loc.T(m.HintDe, m.HintEn) : null;
        UIElement ed;
        switch (kind)
        {
            case "Bools":
                ed = Ui.Toggle(null, p["Value"]?.GetValue<bool>() ?? false, v => { p["Value"] = v; s.Changed(); });
                break;
            case "Ints":
            {
                int v0 = p["Value"]?.GetValue<int>() ?? 0;
                if (m?.Options != null && m.Options.Any(o => o.Item1 == v0))
                    ed = m.Options.Length <= 4 && m.Options.All(o => Loc.T(o.Item2, o.Item3).Length <= 14)
                        ? Ui.Segmented(m.Options.Select(o => (o.Item1, Loc.T(o.Item2, o.Item3))), v0, v => { p["Value"] = v; s.Changed(); })
                        : Ui.Combo(m.Options.Select(o => (o.Item1, Loc.T(o.Item2, o.Item3))), v0, v => { p["Value"] = v; s.Changed(); }, 210);
                else if (m != null && !double.IsNaN(m.Min))
                    ed = Ui.SliderRow(v0, m.Min, m.Max, v => { p["Value"] = (int)v; s.Changed(); }, 0, m.Suffix, 1).W(240);
                else ed = Ui.Num(v0, v => { p["Value"] = (int)v; s.Changed(); }, int.MinValue, int.MaxValue, 0, 100);
                break;
            }
            case "Floats":
            {
                double v0 = p["Value"]?.GetValue<double>() ?? 0;
                if (m != null && !double.IsNaN(m.Min))
                    ed = Ui.SliderRow(v0, Math.Min(m.Min, v0), Math.Max(m.Max, v0), v => { p["Value"] = v; s.Changed(); }, m.Dec, m.Suffix).W(240);
                else ed = Ui.Num(v0, v => { p["Value"] = v; s.Changed(); }, -1e6, 1e6, 4, 110, 0.05);
                break;
            }
            default:
            {
                string v0 = p["Value"]?.GetValue<string>() ?? "";
                if (m?.Suggest != null)
                {
                    ed = Ui.EditableCombo(m.Suggest, v0, v => { if (v != (p["Value"]?.GetValue<string>() ?? "")) { p["Value"] = v; s.Changed(); } }, 170);
                }
                else ed = Ui.TextField(v0, v => { p["Value"] = v; s.Changed(); }, 170);
                break;
            }
        }
        return Ui.SettingRow(label, ed, hint ?? (m == null ? null : id), m?.Glyph ?? "");
    }
}
