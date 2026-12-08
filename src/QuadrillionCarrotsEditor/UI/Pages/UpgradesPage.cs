using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using QCEditor.Core;

namespace QCEditor.UI.Pages;

public sealed class UpgradesPage : PageBase
{
    public override string Glyph => "";
    public override string Title => "Upgrades";
    public override string Subtitle => Loc.T("Alle 59 Upgrades in 14 Gruppen – mit den Original-Icons und -Texten des Spiels. Auf ein Segment klicken setzt die Stufe.",
                                             "All 59 upgrades in 14 groups – with the game's own icons and texts. Click a segment to set the level.");

    private static int _filter; // 0 all, 1 tools, 2 player & world, 3 robots

    public override UIElement Build(Session s)
    {
        var root = new StackPanel();
        var w = s.W;
        int total = 0, have = 0;
        foreach (var u in GameData.UpgradeGroups.SelectMany(g => g.Upgrades))
            if (w.UpgradeLevel(u.Key) is int lv) { total += u.Max; have += Math.Min(lv, u.Max); }

        // summary bar
        var ring = Ui.Ring(total == 0 ? 0 : (double)have / total, 92, Ui.AccentC,
            Ui.Display((total == 0 ? 0 : have * 100 / total) + "%", 18).HA(HorizontalAlignment.Center));
        ((FrameworkElement)((Grid)ring).Children[^1]).VerticalAlignment = VerticalAlignment.Center;
        var bar = Ui.Stack(
            Ui.Display(Loc.T($"{have} von {total} Stufen gekauft", $"{have} of {total} levels purchased"), 18),
            Ui.Dim(Loc.T("„Upgrades gekauft“ in der Statistik wird automatisch mitgezogen.", "The “upgrades purchased” statistic is kept in sync."), 12).M(0, 2, 0, 12),
            Ui.Row(
                Ui.Accent(Loc.T("Alles maximieren", "Max everything"), () => { Actions.MaxAllUpgrades(s); s.Refresh(); s.Toast(Loc.T("Alle Upgrades maximiert", "All upgrades maxed")); }, "").M(0, 0, 8, 0),
                Ui.Btn(Loc.T("Alles auf 0", "Reset all"), () =>
                {
                    Ui.Confirm(Loc.T("Alle Upgrades zurücksetzen?", "Reset all upgrades?"), Loc.T("Alle Stufen werden auf 0 gesetzt. Geld wird nicht erstattet.", "All levels go back to 0. Money is not refunded."), Loc.T("Zurücksetzen", "Reset"), () =>
                    {
                        foreach (var g in GameData.UpgradeGroups) Actions.ResetUpgrades(s, g.Key);
                        s.Refresh();
                    });
                }, "").M(0, 0, 16, 0),
                Ui.Segmented(new[] { (0, Loc.T("Alle", "All")), (1, Loc.T("Werkzeuge", "Tools")), (2, Loc.T("Spieler & Welt", "Player & world")), (3, Loc.T("Roboter", "Robots")) },
                    _filter, f => { _filter = f; s.Refresh(); })));
        root.Children.Add(Ui.Card(Ui.Split(bar, ring, 20), new Thickness(24, 20, 24, 20)).M(0, 14, 0, 8));

        var grid = new AdaptiveGrid { MinItemWidth = 400, MaxColumns = 3 };
        int i = 0;
        foreach (var g in GameData.UpgradeGroups)
        {
            bool robot = g.Key is "CollectorUpgrades" or "PluckerUpgrades" or "HaulerUpgrades";
            bool tool = g.Tool != null && g.Key != "HandsUpgrades" || g.Key == "HandsUpgrades";
            bool player = g.Key is "PlayerUpgrades" or "SellPointUpgrades" or "FountainUpgrades";
            if (_filter == 1 && (!tool || robot || player)) continue;
            if (_filter == 2 && !player) continue;
            if (_filter == 3 && !robot) continue;
            var card = GroupCard(s, g);
            grid.Children.Add(card);
            Ui.FadeIn(card, 10, Math.Min(i++ * 35, 400));
        }
        root.Children.Add(grid.M(0, 14, 0, 0));
        return root;
    }

    private static Border GroupCard(Session s, UpgradeGroup g)
    {
        var w = s.W;
        var rows = new StackPanel();
        int gTotal = g.Upgrades.Sum(u => u.Max), gHave = g.Upgrades.Sum(u => Math.Min(w.UpgradeLevel(u.Key) ?? 0, u.Max));
        var gBar = Ui.Bar(gHave, gTotal, Ui.Grad(Color.FromArgb(255, g.Accent.R, g.Accent.G, g.Accent.B), Ui.B(g.Accent, 160).Color), 4);
        var gCount = Ui.Mute($"{gHave}/{gTotal}", 11);

        void Recount()
        {
            gHave = g.Upgrades.Sum(u => Math.Min(w.UpgradeLevel(u.Key) ?? 0, u.Max));
            gBar.Value = gHave;
            gCount.Text = $"{gHave}/{gTotal}";
        }

        foreach (var u in g.Upgrades)
        {
            int? lvl = w.UpgradeLevel(u.Key);
            if (lvl == null) continue;
            rows.Children.Add(UpgradeRow(s, g, u, lvl.Value, Recount));
        }

        var head = Ui.Split(
            Ui.Row(Ui.IconTile(g.Glyph, g.Accent, 40, 18).M(0, 0, 12, 0), Ui.Stack(Ui.Text(g.Name, 16, null, FontWeights.SemiBold), gCount)),
            Ui.Row(
                Ui.Ghost("", () => { Actions.ResetUpgrades(s, g.Key); s.Refresh(); }, "", Loc.T("Gruppe auf 0", "Group to 0")),
                Ui.Btn("Max", () => { Actions.MaxAllUpgrades(s, g.Key); s.Refresh(); }, "")));
        var body = Ui.Stack(head, gBar.M(0, 12, 0, 6), rows);
        var card = Ui.Card(body, new Thickness(18, 16, 18, 10));
        card.BorderBrush = Ui.B(g.Accent, 45);
        return card;
    }

    private static UIElement UpgradeRow(Session s, UpgradeGroup g, UpgradeDef u, int level, Action recount)
    {
        var w = s.W;
        var lvText = Ui.Text("", 12, Ui.B(g.Accent), FontWeights.SemiBold);
        lvText.FontFamily = Ui.Mono;
        var detail = Ui.Mute("", 11);

        void Describe(int lv)
        {
            lvText.Text = u.IsUltimate ? (lv >= 1 ? "✓" : "–") : $"{lv}/{u.Max}";
            if (u.IsUltimate) { detail.Text = lv >= 1 ? Loc.T("Freigeschaltet", "Unlocked") : Loc.T("Gesperrt · kostet ", "Locked · costs ") + GameText.T("resource.ultimate-point.name", "Karottenseelen", "Carrot Souls"); return; }
            if (u.Levels.Length == 0) { detail.Text = lv >= u.Max ? Loc.T("Maximal", "Maxed") : ""; return; }
            string Val(int i) => i < u.Levels.Length && !double.IsNaN(u.Levels[i].Value) ? Fmt(u.Levels[i].Value) : "?";
            if (lv >= u.Max) detail.Text = Loc.T("Wert ", "Value ") + Val(Math.Min(lv, u.Levels.Length - 1)) + Loc.T("  ·  Maximum erreicht", "  ·  maxed out");
            else detail.Text = Loc.T("Wert ", "Value ") + Val(lv) + " → " + Val(lv + 1) + (lv + 1 < u.Levels.Length ? "  ·  " + Loc.T("nächste Stufe ", "next ") + Loc.N(u.Levels[lv + 1].Cost) + " " + GameText.T("resource.coins.name", "Münzen", "Coins") : "");
        }
        Describe(level);

        var pips = Ui.Pips(Math.Min(level, u.Max), u.Max, g.Accent, nv =>
        {
            w.SetUpgradeLevel(u.Key, nv);
            Describe(nv);
            Actions.SyncUpgradeStat(s);
            recount();
            s.Changed();
        });
        if (level > u.Max) detail.Text = Loc.T($"Stufe {level} liegt über dem bekannten Maximum {u.Max}", $"Level {level} exceeds the known maximum {u.Max}");

        var name = Ui.Text(u.Name, 13.5, null, u.IsUltimate ? FontWeights.SemiBold : FontWeights.Normal);
        if (u.IsUltimate) name.Foreground = Ui.B(g.Accent);
        var desc = Ui.Dim(u.Desc, 11.5, true);
        var left = Ui.Stack(name, desc.M(0, 1, 0, 2), detail);
        var right = Ui.Row(pips.M(0, 0, 10, 0), lvText.W(34));
        right.VerticalAlignment = VerticalAlignment.Top;
        lvText.TextAlignment = TextAlignment.Right;
        var icon = Ui.IconTile(u.Icon ?? g.Glyph, g.Accent, 34, 15);
        icon.VerticalAlignment = VerticalAlignment.Top;
        var row = Ui.Columns((icon.M(0, 0, 12, 0), 0), (left, 1), (right.M(12, 4, 0, 0), 0));
        row.Margin = new Thickness(0, 8, 0, 8);
        return row;
    }

    private static string Fmt(double v) => v.ToString(Math.Abs(v - Math.Round(v)) < 0.0001 ? "N0" : "0.##", Loc.Cur);
}
