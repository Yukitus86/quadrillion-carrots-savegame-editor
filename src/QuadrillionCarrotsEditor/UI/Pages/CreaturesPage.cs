using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using QCEditor.Core;
using QCEditor.Nrbf;

namespace QCEditor.UI.Pages;

public sealed class CreaturesPage : PageBase
{
    public override string Glyph => "#Mandragora";
    public override string Title => Loc.T("Kreaturen & Gefahren", "Creatures & hazards");
    public override string Subtitle => Loc.T("Alraunen und explosive Karotten auf der Karte – auswählen, zähmen, entschärfen.",
                                             "Mandrakes and explosive carrots on the map – select, tame, defuse.");

    private static string MandraName => GameText.T("resource.mandragora.name", "Alraune", "Mandrake");
    private static string MandraPlural => Loc.T("Alraunen", "Mandrakes");
    private static string _sel;

    private static Color StateColor(int act, bool removed) => removed ? Ui.Hex("#55657E") : act switch
    {
        0 => Ui.InfoC, 1 => Ui.GoldC, 2 => Ui.AccentC, 3 => Ui.PinkC, 4 => Ui.DangerC, _ => Ui.PurpleC,
    };

    private static string StateName(int act) { var st = GameData.MandragoraStates.FirstOrDefault(x => x.Id == act); return st.De == null ? "?" : Loc.T(st.De, st.En); }

    private sealed record Mandra(int No, string Id, ClassNode Node);
    private sealed record Bomb(int No, string Id, ClassNode Node);

    public override UIElement Build(Session s)
    {
        var w = s.W;
        var root = new StackPanel();
        var mandras = w.Entries("Mandragoras").Select((m, i) => new Mandra(i + 1, m.Id, m.Value)).ToList();
        var bombs = w.Entries("ExplosiveCarrots").Select((b, i) => new Bomb(i + 1, b.Id, b.Value)).ToList();

        // ================= stat strip
        int alive = mandras.Count(m => !m.Node.Bool("Removed"));
        int sleeping = mandras.Count(m => !m.Node.Bool("Removed") && Act(s, m.Node) == 0);
        int armed = bombs.Count(b => !b.Node.Bool("Removed"));
        var strip = new AdaptiveGrid { MinItemWidth = 250, MaxColumns = 4, Gap = 12 };
        strip.Children.Add(Stat("$Mandragora", Ui.PurpleC, MandraPlural.ToUpper(Loc.Cur), $"{alive}", Loc.T($"von {mandras.Count} in der Welt", $"of {mandras.Count} in the world")));
        strip.Children.Add(Stat("", Ui.InfoC, Loc.T("SCHLAFEN", "SLEEPING"), $"{sleeping}", Loc.T("harmlos", "harmless")));
        strip.Children.Add(Stat("@explosion", Ui.DangerC, Loc.T("EXPLOSIVE KAROTTEN", "EXPLOSIVE CARROTS"), $"{armed}", Loc.T($"von {bombs.Count} noch scharf", $"of {bombs.Count} still armed")));
        var actions = Ui.Stack(
            Ui.Mute(Loc.T("SCHNELLAKTIONEN", "QUICK ACTIONS"), 10).M(0, 0, 0, 8),
            Ui.Btn(Loc.T("Alle Alraunen einschläfern", "Put all mandrakes to sleep"), () => { foreach (var m in mandras) SetActivity(s, m.Node, 0); s.Changed(); s.Refresh(); }, "").HA(HorizontalAlignment.Stretch).M(0, 0, 0, 6),
            Ui.Btn(Loc.T("Alle explosiven entschärfen", "Defuse all explosives"), () => { foreach (var b in bombs) b.Node.Set("Removed", true); s.Changed(); s.Refresh(); s.Toast(Loc.T("Alle explosiven Karotten entfernt", "All explosive carrots removed")); }, "@explosion").HA(HorizontalAlignment.Stretch));
        strip.Children.Add(Ui.Card(actions, new Thickness(16, 12, 16, 12)));
        root.Children.Add(strip.M(0, 14, 0, 0));

        // ================= boss encounters (game update Dec 12 2026)
        var bosses = w.Entries("BossEncounters");
        if (bosses.Count > 0)
        {
            root.Children.Add(Ui.Section(Loc.T($"Bosskämpfe ({bosses.Count})", $"Boss fights ({bosses.Count})"),
                Loc.T("Lebenspunkte und Kampfstatus. „1 LP“ lässt dich den Boss mit einem Treffer selbst besiegen.",
                      "Health and fight state. “1 HP” lets you finish the boss yourself with a single hit.")));
            var bgrid = new AdaptiveGrid { MinItemWidth = 420, MaxColumns = 2 };
            foreach (var (bid, b) in bosses) bgrid.Children.Add(BossCard(s, bid, b));
            root.Children.Add(bgrid);
        }

        // ================= map + inspector
        var map = new MapView(880);
        map.AddCategory(new("mandra", MandraPlural, "#Mandragora", Ui.PurpleC));
        map.AddCategory(new("bomb", Loc.T("Explosive Karotten", "Explosive carrots"), "@explosion", Ui.DangerC));
        map.AddCategory(new("player", Loc.T("Du", "You"), "#Player", Ui.PinkC));

        var inspector = new ContentControl { Focusable = false };
        var card = Ui.Card(inspector, new Thickness(18), Ui.PurpleC);
        card.Width = 340; card.Margin = new Thickness(14, 34, 0, 0); card.VerticalAlignment = VerticalAlignment.Top;

        List<MapMarker> markers = null;
        void Rebuild()
        {
            markers = Markers(s, mandras, bombs);
            map.SetMarkers(markers);
            var sel = markers.FirstOrDefault(m => (string)m.Tag == _sel);
            if (sel != null) map.Select(sel);
        }
        void Show(MapMarker m)
        {
            _sel = m?.Tag as string;
            inspector.Content = m == null ? Help() : Inspect(s, m, mandras, bombs, () => { Rebuild(); Show(markers.FirstOrDefault(x => (string)x.Tag == _sel)); });
        }
        map.MarkerClicked = Show;
        Rebuild();
        Show(markers.FirstOrDefault(m => (string)m.Tag == _sel));
        root.Children.Add(Ui.Columns((map, 1), (card, 0)).M(0, 6, 0, 0));

        void Locate(string tag) { var m = markers.FirstOrDefault(x => (string)x.Tag == tag); if (m != null) { map.Select(m, true); Show(m); } }

        // ================= mandrake table
        root.Children.Add(Ui.Section(MandraPlural + $" ({mandras.Count})", Loc.T("Kompakte Liste – Zustand und Lebenspunkte direkt ändern.", "Compact list – change state and health inline.")));
        var list = new StackPanel();
        list.Children.Add(TableRow(Ui.Mute("#", 9.5), Ui.Mute(Loc.T("ZONE", "ZONE"), 9.5), Ui.Mute(Loc.T("ZUSTAND", "STATE"), 9.5), Ui.Mute(Loc.T("LEBENSPUNKTE", "HEALTH"), 9.5), Ui.Mute(Loc.T("AUF KARTE", "ON MAP"), 9.5), null));
        foreach (var m in mandras.OrderBy(m => m.Node.Bool("Removed")).ThenBy(m => m.No))
        {
            var n = m.Node;
            bool removed = n.Bool("Removed");
            int act = Act(s, n);
            var dot = new System.Windows.Shapes.Ellipse { Width = 9, Height = 9, Fill = Ui.B(StateColor(act, removed)), Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            var name = Ui.Row(dot, Ui.Icon("$Mandragora", 12).M(0, 0, 8, 0), Ui.Text($"{MandraName} #{m.No}", 12.5, removed ? Ui.R("TextMute") : null));
            var zone = Ui.Dim(ZoneOf(s, n), 12);
            UIElement state = n.Has("Activity")
                ? Ui.Combo(GameData.MandragoraStates.Select(x => (x.Id, Loc.T(x.De, x.En))), act, v => { SetActivity(s, n, v); s.Changed(); dot.Fill = Ui.B(StateColor(v, n.Bool("Removed"))); Rebuild(); }, 150)
                : Ui.Mute("—");
            UIElement hp = n.Has("Health") ? Ui.Num(n.Num("Health"), v => { n.Set("Health", v); s.Changed(); }, 0, 1000, 1, 90, 1) : Ui.Mute("—");
            UIElement onMap = n.Has("IsDiscoveredOnMap") ? Ui.Toggle(null, n.Bool("IsDiscoveredOnMap"), v => { n.Set("IsDiscoveredOnMap", v); s.Changed(); }) : Ui.Mute("—");
            var tag = "m:" + m.Id;
            var pin = Ui.Ghost("", () => Locate(tag), "", Loc.T("Auf der Karte zeigen", "Show on map"));
            pin.IsEnabled = w.Vec(n, "Position") != null;
            var row = TableRow(name, zone, state, hp, onMap, pin);
            if (removed) row.Opacity = 0.55;
            list.Children.Add(row);
        }
        if (mandras.Count == 0) list.Children.Add(Ui.Mute(Loc.T("Keine Alraunen im Spielstand.", "No mandrakes in this save."), 12).M(0, 8, 0, 0));
        var mcard = Ui.Card(list, new Thickness(16, 12, 16, 12));
        root.Children.Add(mcard);

        // ================= explosive carrots as compact chips
        root.Children.Add(Ui.Section(Loc.T($"Explosive Karotten ({bombs.Count})", $"Explosive carrots ({bombs.Count})"),
            Loc.T("Rot = scharf, Grün = entschärft. Klick schaltet um, Rechtsklick zeigt sie auf der Karte.", "Red = armed, green = defused. Click toggles, right-click shows it on the map."),
            Ui.Ghost(Loc.T("Alle wieder scharf", "Re-arm all"), () => { foreach (var b in bombs) b.Node.Set("Removed", false); s.Changed(); s.Refresh(); }, "")));
        var wrap = new WrapPanel();
        foreach (var b in bombs)
        {
            var host = new Border { Margin = new Thickness(0, 0, 6, 6), Background = Brushes.Transparent }.Hand();
            void Paint()
            {
                bool off = b.Node.Bool("Removed");
                var z = ZoneOfPos(s, b.Node);
                host.Child = Ui.Chip($"#{b.No}" + (z != "" ? "  " + z : ""), off ? Ui.LeafC : Ui.DangerC, off ? "" : "@explosion");
            }
            Paint();
            host.Tip(b.Id);
            Ui.OnClick(host, () => { b.Node.Set("Removed", !b.Node.Bool("Removed")); Paint(); s.Changed(); Rebuild(); });
            Ui.OnRightClick(host, () => Locate("b:" + b.Id));
            wrap.Children.Add(host);
        }
        if (bombs.Count == 0) wrap.Children.Add(Ui.Mute(Loc.T("Keine explosiven Karotten im Spielstand.", "No explosive carrots in this save."), 12));
        root.Children.Add(Ui.Card(wrap, new Thickness(14, 14, 8, 8)));
        return root;
    }

    // ------------------------------------------------------------------ bosses

    /// <summary>Full health of a fresh boss as written by the game (Elden Mandrake, Dec 2026 update).</summary>
    private const int BossFullHealth = 5000;

    private static string BossName(string id)
    {
        // the only boss so far; keys look like "<guid>/BossEncounter"
        var name = GameText.T("boss.elden-mandrake.name", "Uralte Alraune", "Elden Mandrake");
        return name;
    }

    // AwakeningStarted is serialized as a boxed System.Boolean (MemberPrimitiveTyped), not as a plain primitive.
    private static bool? BoxedBool(ClassNode n, string m)
        => !n.Has(m) ? null : n[m] switch { bool b => b, PrimTypedNode p when p.Value is bool b => b, _ => null };

    private static void SetBoxedBool(ClassNode n, string m, bool v)
    {
        if (n[m] is PrimTypedNode p && p.Type == PrimType.Boolean) p.Value = v;
        else if (n[m] is bool) n.Set(m, v);
    }

    private static Border BossCard(Session s, string id, ClassNode b)
    {
        var c = Ui.DangerC;
        int hp = (int)b.Num("Health");
        bool released = b.Bool("RewardReleased");
        bool awake = BoxedBool(b, "AwakeningStarted") == true;
        var chip = released ? Ui.Chip(Loc.T("Besiegt", "Defeated"), Ui.LeafC, "@star")
                 : awake ? Ui.Chip(Loc.T("Erwacht", "Awake"), Ui.DangerC, "@mandragora")
                 : Ui.Chip(Loc.T("Schläft noch", "Still asleep"), Ui.InfoC, "@mandragora");
        var head = Ui.Split(
            Ui.Row(Ui.IconTile("$Mandragora", c, 46, 20).M(0, 0, 12, 0),
                   Ui.Stack(Ui.Text(BossName(id), 15, null, FontWeights.SemiBold), Ui.Mute(World.ShortId(id), 10.5).Tip(id))),
            chip);
        var body = Ui.Stack(head, Ui.Divider(12, 8));
        if (b.Has("Health"))
            body.Children.Add(Ui.SettingRow(Loc.T("Lebenspunkte", "Health"),
                Ui.Num(hp, v => { b.Set("Health", v); s.Changed(); }, 0, 1e9, 0, 120)));
        if (b.Has("PartialDamage"))
            body.Children.Add(Ui.SettingRow(Loc.T("Angesammelter Teilschaden", "Accumulated partial damage"),
                Ui.Num(b.Num("PartialDamage"), v => { b.Set("PartialDamage", v); s.Changed(); }, 0, 1e9, 2, 120, 0.1)));
        if (b.Has("DamageBeforeArenaField"))
            body.Children.Add(Ui.SettingRow(Loc.T("Schaden vor dem Arena-Feld", "Damage before arena field"),
                Ui.Num(b.Num("DamageBeforeArenaField"), v => { b.Set("DamageBeforeArenaField", v); s.Changed(); }, 0, 1e9, 0, 120)));
        var aw = BoxedBool(b, "AwakeningStarted");
        if (aw != null)
            body.Children.Add(Ui.SettingRow(Loc.T("Erwachen begonnen", "Awakening started"), Ui.Toggle(null, aw.Value, v => { SetBoxedBool(b, "AwakeningStarted", v); s.Changed(); })));
        foreach (var (f, de, en) in new[] { ("RewardReleased", "Belohnung freigegeben", "Reward released"), ("HasArenaRewardState", "Arena-Belohnungsstatus vorhanden", "Has arena reward state") })
            if (b.Has(f)) body.Children.Add(Ui.SettingRow(Loc.T(de, en), Ui.Toggle(null, b.Bool(f), v => { b.Set(f, v); s.Changed(); })));
        body.Children.Add(Ui.Row(
            Ui.Btn(Loc.T("1 LP", "1 HP"), () => { b.Set("Health", 1); s.Changed(); s.Refresh(); s.Toast(Loc.T("Boss hat nur noch 1 Lebenspunkt", "Boss is down to 1 HP")); }, "@target").M(0, 0, 8, 0),
            Ui.Ghost(Loc.T("Kampf zurücksetzen", "Reset fight"), () =>
            {
                b.Set("Health", BossFullHealth);
                if (b.Has("PartialDamage")) b.Set("PartialDamage", 0);
                if (b.Has("DamageBeforeArenaField")) b.Set("DamageBeforeArenaField", 0);
                if (BoxedBool(b, "AwakeningStarted") != null) SetBoxedBool(b, "AwakeningStarted", false);
                s.Changed(); s.Refresh(); s.Toast(Loc.T("Bosskampf zurückgesetzt", "Boss fight reset"));
            }, "")).M(0, 8, 0, 0));
        body.Children.Add(Ui.Mute(Loc.T("Besiegen bitte im Spiel – so werden Beute und Erfolge korrekt ausgelöst.",
                                        "Finish the boss in-game so loot and achievements trigger correctly."), 11, true).M(0, 8, 0, 0));
        return Ui.Card(body, new Thickness(16), c);
    }

    // ------------------------------------------------------------------ helpers

    private static int Act(Session s, ClassNode n) => n.Has("Activity") ? s.Doc.EnumValue(n["Activity"]) : 0;

    private static void SetActivity(Session s, ClassNode m, int v)
    {
        if (m.Has("Activity")) s.Doc.SetEnum(m["Activity"], v);
        if (m.Has("TimeInState")) m.Set("TimeInState", 0);
    }

    private static string ZoneOf(Session s, ClassNode n)
    {
        var area = s.Doc.Str(n["AreaId"]);
        var o = area != null ? MapData.Find(area) : null;
        if (o != null) return MapData.AreaName(o.Area);
        return ZoneOfPos(s, n);
    }

    /// <summary>Nearest known object's zone – good enough to tell the player where to look.</summary>
    private static string ZoneOfPos(Session s, ClassNode n)
    {
        var p = s.W.Vec(n, "Position");
        if (p == null) return "";
        double x = p.Num("X"), y = p.Num("Y"), z = p.Num("Z");
        var near = MapData.Objects.Where(o => o.Area != "" && !o.Path.StartsWith("Gates") && !o.Path.StartsWith("Chests") && !o.Path.StartsWith("Targets") && !o.Path.StartsWith("Collectable"))
            .OrderBy(o => (o.X - x) * (o.X - x) + (o.Y - y) * (o.Y - y) + (o.Z - z) * (o.Z - z)).FirstOrDefault();
        return near == null ? "" : MapData.AreaName(near.Area);
    }

    private static Border Stat(string glyph, Color c, string label, string value, string sub)
        => Ui.Card(Ui.Split(Ui.Stack(Ui.Mute(label, 10.5), Ui.Display(value, 30, Ui.B(c)), Ui.Dim(sub, 11.5)), Ui.IconTile(glyph, c, 50, 22)), new Thickness(18, 14, 18, 14), c);

    private static Grid TableRow(UIElement a, UIElement b, UIElement c, UIElement d, UIElement e, UIElement f)
    {
        var g = new Grid { Margin = new Thickness(0, 3, 0, 3) };
        foreach (var wdt in new[] { 1.4, 1.2, 1.2, 0.8, 0.6 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(wdt, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
        var arr = new[] { a, b, c, d, e, f };
        for (int i = 0; i < arr.Length; i++)
        {
            if (arr[i] == null) continue;
            if (arr[i] is FrameworkElement fe) { fe.VerticalAlignment = VerticalAlignment.Center; if (i is 2 or 3) fe.HorizontalAlignment = HorizontalAlignment.Left; }
            Grid.SetColumn(arr[i], i);
            g.Children.Add(arr[i]);
        }
        return g;
    }

    private static List<MapMarker> Markers(Session s, List<Mandra> mandras, List<Bomb> bombs)
    {
        var w = s.W;
        var list = new List<MapMarker>();
        foreach (var m in mandras)
        {
            var p = w.Vec(m.Node, "Position");
            if (p == null) continue;
            bool removed = m.Node.Bool("Removed");
            int act = Act(s, m.Node);
            list.Add(new MapMarker
            {
                Layer = MapData.LayerOf(p.Num("X"), p.Num("Y"), p.Num("Z")), X = p.Num("X"), Z = p.Num("Z"), Category = "mandra", Glyph = "#Mandragora", Color = StateColor(act, removed),
                Title = $"{MandraName} #{m.No}", Sub = removed ? Loc.T("Entfernt", "Removed") : StateName(act), Done = !removed, Size = 30, Tag = "m:" + m.Id,
            });
        }
        foreach (var b in bombs)
        {
            var p = w.Vec(b.Node, "Position");
            if (p == null || (b.Node.Has("HasPosition") && !b.Node.Bool("HasPosition"))) continue;
            bool off = b.Node.Bool("Removed");
            list.Add(new MapMarker
            {
                Layer = MapData.LayerOf(p.Num("X"), p.Num("Y"), p.Num("Z")), X = p.Num("X"), Z = p.Num("Z"), Category = "bomb", Glyph = "@explosion", Color = off ? Ui.LeafC : Ui.DangerC,
                Title = Loc.T("Explosive Karotte #", "Explosive carrot #") + b.No, Sub = off ? Loc.T("Entschärft", "Defused") : Loc.T("Scharf", "Armed"), Done = !off, Size = 24, Tag = "b:" + b.Id,
            });
        }
        var pp = w.Vec(w.Player, "Position");
        if (pp != null)
            list.Add(new MapMarker
            {
                Layer = MapData.LayerOf(pp.Num("X"), pp.Num("Y"), pp.Num("Z")), X = pp.Num("X"), Z = pp.Num("Z"), Category = "player", Glyph = "#Player", Color = Ui.PinkC,
                Title = Loc.T("Du (Spielerposition)", "You (player position)"), Done = true, Size = 34, Tag = "player",
            });
        return list;
    }

    private static UIElement Help()
        => Ui.Stack(Ui.Mute(Loc.T("AUSWAHL", "SELECTION"), 10.5), Ui.Display(Loc.T("Nichts ausgewählt", "Nothing selected"), 20).M(0, 2, 0, 4),
            Ui.Dim(Loc.T("Klicke eine Alraune oder explosive Karotte auf der Karte an. Farben: blau = schläft, gelb = schreit, orange = rennt, pink = flieht, rot = tot.",
                         "Click a mandrake or explosive carrot on the map. Colours: blue = sleeping, yellow = screaming, orange = running, pink = escaping, red = dead."), 12, true));

    private static UIElement Inspect(Session s, MapMarker mk, List<Mandra> mandras, List<Bomb> bombs, Action changed)
    {
        var w = s.W;
        var st = new StackPanel();
        var coords = Ui.Mute(FormattableString.Invariant($"X {mk.X:0.0}  ·  Z {mk.Z:0.0}"), 10.5);
        coords.FontFamily = Ui.Mono;
        st.Children.Add(Ui.Columns((Ui.IconTile(mk.Glyph, mk.Color, 46, 20).M(0, 0, 14, 0), 0), (Ui.Stack(Ui.Text(mk.Title, 15, null, FontWeights.SemiBold, true), coords), 1)));
        if (!string.IsNullOrEmpty(mk.Sub)) st.Children.Add(Ui.Chip(mk.Sub, mk.Color).M(0, 12, 0, 0));
        st.Children.Add(Ui.Divider(14, 12));
        var tag = (string)mk.Tag;
        ClassNode pos = null;
        if (tag.StartsWith("m:"))
        {
            var n = mandras.First(x => "m:" + x.Id == tag).Node;
            pos = w.Vec(n, "Position");
            st.Children.Add(Ui.Mute(Loc.T("ZONE: ", "ZONE: ") + ZoneOf(s, n), 10.5).M(0, 0, 0, 10));
            if (n.Has("Activity"))
                st.Children.Add(Ui.Field(Loc.T("Zustand", "State"), Ui.Combo(GameData.MandragoraStates.Select(x => (x.Id, Loc.T(x.De, x.En))), Act(s, n), v => { SetActivity(s, n, v); s.Changed(); changed(); }, 300)));
            if (n.Has("Health"))
                st.Children.Add(Ui.SettingRow(Loc.T("Lebenspunkte", "Health"), Ui.Num(n.Num("Health"), v => { n.Set("Health", v); s.Changed(); }, 0, 1000, 1, 100, 1)));
            foreach (var (f, de, en) in new[] { ("IsDiscoveredOnMap", "Auf Karte sichtbar", "Visible on map"), ("Removed", "Entfernt", "Removed"), ("UsesHitPoints", "Nutzt Lebenspunkte", "Uses hit points") })
                if (n.Has(f)) st.Children.Add(Ui.SettingRow(Loc.T(de, en), Ui.Toggle(null, n.Bool(f), v => { n.Set(f, v); s.Changed(); changed(); })));
        }
        else if (tag.StartsWith("b:"))
        {
            var n = bombs.First(x => "b:" + x.Id == tag).Node;
            pos = w.Vec(n, "Position");
            bool off = n.Bool("Removed");
            st.Children.Add(Ui.Accent(off ? Loc.T("Wieder scharf machen", "Re-arm") : Loc.T("Entschärfen", "Defuse"), () => { n.Set("Removed", !n.Bool("Removed")); s.Changed(); changed(); }, off ? "" : "").HA(HorizontalAlignment.Left));
            st.Children.Add(Ui.Mute(Loc.T("Entschärft = die Karotte wird beim Laden nicht mehr erzeugt.", "Defused = the carrot is no longer spawned on load."), 11, true).M(0, 8, 0, 0));
        }
        else if (tag == "player")
        {
            var pp = w.Vec(w.Player, "Position");
            if (pp != null) st.Children.Add(ToolsPage.VecEditor(s, pp, "POSITION"));
            return st;
        }
        if (pos != null)
        {
            st.Children.Add(ToolsPage.VecEditor(s, pos, "POSITION"));
            var ppos = w.Vec(w.Player, "Position");
            if (ppos != null)
            {
                var p = pos;
                st.Children.Add(Ui.Btn(Loc.T("Hierhin teleportieren", "Teleport here"), () =>
                {
                    ppos.Set("X", p.Num("X") + 1.5); ppos.Set("Y", p.Num("Y") + 1.5); ppos.Set("Z", p.Num("Z") + 1.5);
                    s.Changed(); changed(); s.Toast(Loc.T("Spielerposition gesetzt", "Player position set"));
                }, "").HA(HorizontalAlignment.Left).M(0, 4, 0, 0));
            }
        }
        return st;
    }
}
