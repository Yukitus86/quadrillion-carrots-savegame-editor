using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using QCEditor.Core;
using QCEditor.Nrbf;

namespace QCEditor.UI.Pages;

public sealed class StatsPage : PageBase
{
    public override string Glyph => "";
    public override string Title => Loc.T("Statistiken", "Statistics");
    public override string Subtitle => Loc.T("Lebenslange Zähler deines Spielstands – alles editierbar.", "Lifetime counters of your save – all editable.");

    private static readonly Dictionary<string, (string De, string En, string Glyph, string Color)> Labels = new()
    {
        ["CarrotsCollected"] = ("Karotten gesammelt", "Carrots collected", "#Vector carrot", "#FF8A3D"),
        ["FieldsCleared"] = ("Felder geräumt", "Fields cleared", "#Field bonus check earned", "#4CD685"),
        ["ZonesUnlocked"] = ("Zonen freigeschaltet", "Zones unlocked", "#Map layer icon", "#5CC8FF"),
        ["ChestsOpened"] = ("Truhen geöffnet", "Chests opened", "@crate", "#FFD84D"),
        ["CollectablesFound"] = ("Sammelobjekte", "Collectables found", "", "#FFD84D"),
        ["ToolsUnlocked"] = ("Werkzeuge freigeschaltet", "Tools unlocked", "#Pitchfork", "#4CD685"),
        ["UpgradesPurchased"] = ("Upgrades gekauft", "Upgrades purchased", "#Inventory", "#FF8A3D"),
        ["RobotsRecruited"] = ("Roboter rekrutiert", "Robots recruited", "#Robot_Hauler", "#5CC8FF"),
        ["CoinsEarned"] = ("Münzen verdient", "Coins earned", "#Coin", "#FFD84D"),
        ["SellPointsUnlocked"] = ("Verkaufsstellen", "Sell points unlocked", "#SellPoints", "#FF7FB0"),
        ["LongestBoxSale"] = ("Längster Kistenverkauf", "Longest box sale", "@crate", "#C38CFF"),
        ["LongestBoxSaleThisRun"] = ("Längster Kistenverkauf (Lauf)", "Longest box sale (run)", "@crate", "#C38CFF"),
        ["TargetsShattered"] = ("Ziele zerstört", "Targets shattered", "@target", "#FF5A6E"),
        ["CoinPilesCollected"] = ("Münzhaufen gesammelt", "Coin piles collected", "#Coin", "#FFD84D"),
        ["TotalPlaySeconds"] = ("Spielzeit (Sekunden)", "Play time (seconds)", "", "#5CC8FF"),
        ["PlaySeconds"] = ("Spielzeit (Sekunden)", "Play time (seconds)", "", "#5CC8FF"),
    };

    public override UIElement Build(Session s)
    {
        var root = new StackPanel();
        var st = s.W.Stats;
        double play = st.Num("TotalPlaySeconds");

        // hero: play time
        var hours = Ui.Num(Math.Round(play / 3600.0, 2), v => { st.Set("TotalPlaySeconds", v * 3600); s.Changed(); }, 0, 1e6, 2, 110, 1);
        var hero = Ui.Card(Ui.Split(
            Ui.Row(Ui.IconTile("", Ui.InfoC, 56, 26).M(0, 0, 18, 0),
                   Ui.Stack(Ui.Mute(Loc.T("GESAMTSPIELZEIT", "TOTAL PLAY TIME"), 10.5), Ui.Display(Loc.Duration(play), 32), Ui.Dim(Loc.N(st.Num("CoinsEarned"), 0) + Loc.T(" Münzen verdient  ·  ", " coins earned  ·  ") + Loc.N(st.Num("CarrotsCollected")) + Loc.T(" Karotten", " carrots"), 12.5))),
            Ui.Field(Loc.T("Stunden", "Hours"), hours)), new Thickness(24, 20, 24, 8), Ui.InfoC);
        root.Children.Add(hero.M(0, 14, 0, 0));

        root.Children.Add(Ui.Section(Loc.T("Lebenslang", "Lifetime"), null));
        root.Children.Add(StatGrid(s, st));

        var run = s.Doc.Obj(s.W.W, "RunStartStatistics");
        if (run != null)
        {
            root.Children.Add(Ui.Section(Loc.T("Stand zu Beginn dieses Durchlaufs", "Snapshot at start of this run"), Loc.T("Wird für New Game+ / Lauf-Vergleiche verwendet.", "Used for New Game+ / run comparisons.")));
            root.Children.Add(StatGrid(s, run));
        }
        return root;
    }

    private static AdaptiveGrid StatGrid(Session s, ClassNode st)
    {
        var grid = new AdaptiveGrid { MinItemWidth = 250, Gap = 12 };
        for (int i = 0; i < st.Meta.Members.Length; i++)
        {
            if (st.Meta.Types?[i] != BinType.Primitive) continue;
            string m = st.Meta.Members[i];
            var pt = (PrimType)st.Meta.Extra![i]!;
            var (de, en, glyph, color) = Labels.TryGetValue(m, out var l) ? l : (m, m, "", "#A0A6B8");
            var c = Ui.Hex(color);
            bool frac = pt is PrimType.Single or PrimType.Double;
            var big = Ui.Display(m.Contains("Seconds") ? Loc.Duration(st.Num(m)) : Loc.Short(st.Num(m)), 22);
            var box = Ui.Num(st.Num(m), v => { st.Set(m, v); big.Text = m.Contains("Seconds") ? Loc.Duration(v) : Loc.Short(v); s.Changed(); }, 0, 1e15, frac ? 3 : 0, 140);
            var body = Ui.Stack(Ui.Split(Ui.Stack(Ui.Mute(Loc.T(de, en).ToUpperInvariant(), 10), big), Ui.IconTile(glyph, c, 36, 16)), box.HA(HorizontalAlignment.Right).M(0, 10, 0, 0));
            grid.Children.Add(Ui.Card(body, new Thickness(16, 14, 16, 14)));
        }
        return grid;
    }
}
