using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using QCEditor.Core;
using QCEditor.Nrbf;

namespace QCEditor.UI.Pages;

public sealed class RobotsPage : PageBase
{
    public override string Glyph => "#Robot_Collector";
    public override string Title => Loc.T("Roboter", "Robots");
    public override string Subtitle => Loc.T("Deine Helfer: Typ ändern, aufwecken, auf die Karte holen – oder sie direkt zu dir teleportieren.",
                                             "Your helpers: change their type, wake them, reveal them – or teleport them right next to you.");

    public override UIElement Build(Session s)
    {
        var w = s.W;
        var root = new StackPanel();
        var robots = w.Entries("Robots");
        var purchased = w.Strings("PurchasedRobots").ToHashSet();
        var stats = w.RobotStats();

        // ---- per-type summary
        var sum = new AdaptiveGrid { MinItemWidth = 260, MaxColumns = 3 };
        foreach (var (id, de, en, glyph, accent) in GameData.Robots)
        {
            int count = robots.Count(r => s.Doc.EnumValue(r.Value["Type"]) == id);
            var body = Ui.Stack(
                Ui.Split(Ui.Stack(Ui.Mute(GameData.RobotName(id).ToUpperInvariant(), 10.5), Ui.Display(count.ToString(), 30)), Ui.IconTile(glyph, accent, 44, 20)));
            if (stats.TryGetValue(id, out var st))
            {
                body.Children.Add(Ui.Divider(10, 4));
                foreach (var (m, mde, men) in new[] { ("CarrotsPulled", "Gezogen", "Pulled"), ("CarrotsCollected", "Gesammelt", "Collected"), ("CarrotsSold", "Verkauft", "Sold"), ("BoxesSold", "Kisten verkauft", "Boxes sold") })
                    if (st.Has(m)) body.Children.Add(Ui.SettingRow(Loc.T(mde, men), Ui.Num(st.Num(m), v => { st.Set(m, v); s.Changed(); }, 0, 1e15, 0, 120)));
            }
            else body.Children.Add(Ui.Mute(Loc.T("Noch keine Statistik", "No statistics yet"), 11).M(0, 10, 0, 0));
            sum.Children.Add(Ui.Card(body, null, accent));
        }
        root.Children.Add(sum.M(0, 14, 0, 0));

        root.Children.Add(Ui.Section(Loc.T($"{robots.Count} Roboter in der Welt", $"{robots.Count} robots in the world"),
            Loc.T($"{purchased.Count} davon gekauft. „Zu mir holen“ setzt den Roboter an deine gespeicherte Position.", $"{purchased.Count} of them purchased. “Bring to me” moves the robot to your saved position."),
            Ui.Row(
                Ui.Btn(Loc.T("Alle reparieren", "Repair all"), () => { s.Toast(Actions.RepairRobots(s) + Loc.T(" repariert", " repaired")); s.Refresh(); }, "@robot").M(0, 0, 8, 0),
                Ui.Btn(Loc.T("Alle wecken", "Wake all"), () => { s.Toast(Actions.WakeRobots(s) + Loc.T(" geweckt", " woken")); s.Refresh(); }, "").M(0, 0, 8, 0),
                Ui.Btn(Loc.T("Alle auf Karte", "Reveal all"), () => { s.Toast(Actions.RevealAll(s) + Loc.T(" aufgedeckt", " revealed")); s.Refresh(); }, "").M(0, 0, 8, 0),
                Ui.Btn(Loc.T("Alle zu mir", "All to me"), () => { int n = 0; foreach (var r in robots) if (BringToPlayer(s, r.Value, n)) n++; s.Changed(); s.Toast(n + Loc.T(" Roboter teleportiert", " robots teleported")); }, ""))));

        var grid = new AdaptiveGrid { MinItemWidth = 360, MaxColumns = 3 };
        int i = 0;
        foreach (var (rid, r) in robots.OrderBy(r => s.Doc.EnumValue(r.Value["Type"])))
        {
            var card = RobotCard(s, rid, r, purchased.Contains(rid), i);
            grid.Children.Add(card);
            Ui.FadeIn(card, 8, Math.Min(i++ * 30, 450));
        }
        root.Children.Add(grid);
        return root;
    }

    private static bool BringToPlayer(Session s, ClassNode robot, int index)
    {
        var pp = s.W.Vec(s.W.Player, "Position");
        var rp = s.W.Vec(robot, "Position");
        if (pp == null || rp == null) return false;
        if (s.Doc.Str(robot["ElevatorId"]) != null) return false; // riding an elevator: leave alone
        double ang = index * 0.9;
        rp.Set("X", pp.Num("X") + Math.Cos(ang) * (2.5 + index * 0.3));
        rp.Set("Y", pp.Num("Y") + 0.5);
        rp.Set("Z", pp.Num("Z") + Math.Sin(ang) * (2.5 + index * 0.3));
        return true;
    }

    private static Border RobotCard(Session s, string id, ClassNode r, bool purchased, int index)
    {
        var doc = s.Doc;
        int type = doc.EnumValue(r["Type"]);
        var accent = GameData.RobotColor(type);
        var def = GameData.Robots.FirstOrDefault(x => x.Id == type);

        var chips = new WrapPanel();
        chips.Children.Add(Ui.Chip(r.Bool("IsSleeping") ? Loc.T("Schläft", "Sleeping") : Loc.T("Aktiv", "Active"), r.Bool("IsSleeping") ? Ui.Hex("#7D8BA3") : Ui.LeafC, r.Bool("IsSleeping") ? "" : "").M(0, 0, 6, 4));
        if (purchased) chips.Children.Add(Ui.Chip(Loc.T("Gekauft", "Purchased"), Ui.GoldC, "").M(0, 0, 6, 4));
        if (doc.Str(r["ElevatorId"]) != null) chips.Children.Add(Ui.Chip(Loc.T("Im Aufzug", "In elevator"), Ui.InfoC, "@elevator").M(0, 0, 6, 4));
        if (r.Bool("IsBroken")) chips.Children.Add(Ui.Chip(Loc.T("Kaputt", "Broken"), Ui.DangerC, "@robot").M(0, 0, 6, 4));
        int beacon = r.Has("BeaconAssignment") ? doc.EnumValue(r["BeaconAssignment"]) : 0;
        if (beacon > 0) chips.Children.Add(Ui.Chip(beacon == 1 ? Loc.T("Unterwegs zur Bake", "Travelling to beacon") : Loc.T("An der Bake", "At beacon"), Ui.InfoC, "@beacon").M(0, 0, 6, 4));

        var head = Ui.Split(
            Ui.Row(Ui.IconTile(def.Glyph ?? "", accent, 42, 19).M(0, 0, 12, 0),
                   Ui.Stack(Ui.Text(GameData.RobotName(type) + " #" + (index + 1), 15, null, FontWeights.SemiBold), Ui.Mute(World.ShortId(id), 10.5).Tip(id))),
            null);

        var typeSel = Ui.Segmented(GameData.Robots.Select(x => (x.Id, GameData.RobotName(x.Id))), type, v => { doc.SetEnum(r["Type"], v); s.Changed(); s.Refresh(); });

        var flags = new AdaptiveGrid { MinItemWidth = 150, Gap = 6 };
        foreach (var (m, de, en) in new[] { ("IsSleeping", "Schläft", "Sleeping"), ("IsDiscoveredOnMap", "Auf Karte", "On map"), ("HasPropeller", "Propeller", "Propeller"), ("IsAirborne", "In der Luft", "Airborne"), ("IsBroken", "Kaputt", "Broken") })
            if (r.Has(m)) flags.Children.Add(Ui.Toggle(Loc.T(de, en), r.Bool(m), v => { r.Set(m, v); s.Changed(); }));

        var body = Ui.Stack(head, chips.M(0, 10, 0, 6), Ui.Field(Loc.T("Typ", "Type"), typeSel), flags);
        if (r.Has("CollectedCarrotCount"))
            body.Children.Add(Ui.SettingRow(Loc.T("Karotten an Bord", "Carrots on board"), Ui.Num(r.Num("CollectedCarrotCount"), v => { r.Set("CollectedCarrotCount", v); s.Changed(); }, 0, 1e9, 0, 110)).M(0, 6, 0, 0));
        var pos = s.W.Vec(r, "Position");
        if (pos != null) body.Children.Add(ToolsPage.VecEditor(s, pos, Loc.T("POSITION", "POSITION")));
        body.Children.Add(Ui.Row(
            Ui.Btn(Loc.T("Zu mir holen", "Bring to me"), () => { if (BringToPlayer(s, r, 0)) { s.Changed(); s.Refresh(); s.Toast(Loc.T("Roboter steht jetzt neben dir", "Robot is now next to you")); } }, "").M(0, 0, 8, 0),
            Ui.Ghost(Loc.T("Mich hierhin", "Teleport me"), () =>
            {
                var pp = s.W.Vec(s.W.Player, "Position");
                if (pp == null || pos == null) return;
                pp.Set("X", pos.Num("X") + 2); pp.Set("Y", pos.Num("Y") + 1); pp.Set("Z", pos.Num("Z"));
                s.Changed(); s.Toast(Loc.T("Spielerposition gesetzt", "Player position set"));
            }, "")).M(0, 4, 0, 0));
        var card = Ui.Card(body, new Thickness(16));
        card.BorderBrush = Ui.B(accent, 50);
        return card;
    }
}
