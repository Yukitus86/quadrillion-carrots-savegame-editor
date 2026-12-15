using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using QCEditor.Core;
using QCEditor.Nrbf;

namespace QCEditor.UI.Pages;

public sealed class WorldPage : PageBase
{
    public override string Glyph => "#Map layer icon";
    public override string Title => Loc.T("Welt & Karte", "World & map");
    public override string Subtitle => Loc.T("Die Ingame-Karte mit allen Feldern, Verkaufsstellen, Truhen, Toren und Robotern – klicken, ansehen, ändern.",
                                             "The in-game map with every field, sell point, chest, gate and robot – click, inspect, change.");

    private static readonly Dictionary<string, (string De, string En)> FlagNames = new()
    {
        ["HasDrunkFromFountain"] = ("Schon aus dem Brunnen getrunken", "Has drunk from a fountain"),
        ["HasBeacon"] = ("Signalbake platziert", "Beacon placed"),
        ["GoldenGrenadeLauncherUnlocked"] = ("Goldener Granatwerfer", "Golden grenade launcher"),
        ["GoldenGrenadeLauncherRevealPending"] = ("Goldener Granatwerfer – Enthüllung ausstehend", "Golden launcher – reveal pending"),
        ["IsolatedGateKeysReconciled"] = ("Torschlüssel abgeglichen (intern)", "Gate keys reconciled (internal)"),
        ["HasPurchasedSellPoint"] = ("Schon eine Verkaufsstelle gekauft", "Has bought a sell point"),
        ["UpgradeLevelsAreZeroBased"] = ("Upgrade-Stufen nullbasiert (intern)", "Upgrade levels zero-based (internal)"),
        ["HasPurchasedUpgrade"] = ("Schon ein Upgrade gekauft", "Has bought an upgrade"),
        ["RetiredPluckerRefunded"] = ("Alter Pflücker erstattet", "Retired plucker refunded"),
        ["HasCreaturePopulation"] = ("Kreaturen erzeugt", "Creature population spawned"),
    };

    /// <summary>How a scene object kind is stored in the save. Suffix = the game's class name (id format "guid/Class").</summary>
    private sealed record KindDef(MapKind Kind, string Cat, string Set, string Dict, string Suffix, string Glyph, Color Color,
                                  string De, string En, string DoneDe, string DoneEn, string OpenDe, string OpenEn);

    private static readonly KindDef[] Kinds =
    {
        new(MapKind.SellPoint, "sell", "UnlockedSellPoints", null, "SellPoint", "#SellPoints", Ui.GoldC, "Verkaufsstelle", "Sell point", "Freigeschaltet", "Unlocked", "Gesperrt", "Locked"),
        new(MapKind.Chest, "chest", "OpenedChests", null, "Chest", "@crate", Ui.AccentC, "Truhe", "Chest", "Geöffnet", "Opened", "Verschlossen", "Closed"),
        new(MapKind.CoinPile, "coins", "CollectedCoinPiles", null, "CoinPile", "#Coin", Ui.Hex("#FFE066"), "Münzhaufen", "Coin pile", "Eingesammelt", "Collected", "Liegt noch da", "Still there"),
        new(MapKind.Target, "target", "ShatteredTargets", null, "ShatterableTarget", "@target", Ui.DangerC, "Zielscheibe", "Target", "Zerstört", "Shattered", "Intakt", "Intact"),
        new(MapKind.Collectable, "collect", "Collectables", null, "Collectable", "", Ui.PinkC, "Sammelfigur", "Collectable", "Gefunden", "Found", "Nicht gefunden", "Not found"),
        new(MapKind.KeyPillar, "key", "ClaimedFieldKeys", null, "FieldKeyPillar", "#Key", Ui.InfoC, "Schlüsselsäule", "Key pillar", "Eingelöst", "Claimed", "Offen", "Open"),
        new(MapKind.Gate, "gate", "UnlockedGates", null, "Gate", "@gate", Ui.Hex("#FFB86B"), "Tor", "Gate", "Aufgeschlossen", "Unlocked", "Verschlossen", "Locked"),
        new(MapKind.GreatGate, "gate", "OpenGreatGates", null, "GreatGate", "@gate", Ui.GoldC, "Großes Tor", "Great gate", "Offen", "Open", "Geschlossen", "Closed"),
        new(MapKind.Hatch, "travel", "OpenElevatorHatches", null, "ElevatorHatch", "@elevator", Ui.InfoC, "Aufzugsluke", "Elevator hatch", "Offen", "Open", "Zu", "Closed"),
        new(MapKind.Elevator, "travel", null, "Elevators", null, "@elevator", Ui.InfoC, "Aufzug", "Elevator", "Bekannt", "Known", "Unbekannt", "Unknown"),
        new(MapKind.TeleportStone, "travel", null, "Teleports", null, "@portal", Ui.PurpleC, "Teleportstein", "Teleport stone", "Aktiv", "Active", "Inaktiv", "Inactive"),
        new(MapKind.ChainStone, "travel", null, "Teleports", null, "@portal", Ui.PurpleC, "Kettenstein", "Chain stone", "Aktiv", "Active", "Inaktiv", "Inactive"),
        new(MapKind.Fountain, "misc", null, null, null, "#Fountain", Ui.InfoC, "Brunnen", "Fountain", "", "", "", ""),
        new(MapKind.EnergyBall, "misc", null, "EnergyBallDeliveries", null, "", Ui.Hex("#7EE0C0"), "Energiekugel", "Energy ball", "Geliefert", "Delivered", "Offen", "Open"),
        new(MapKind.Prop, "misc", null, "PullableProps", null, "#Vector carrot", Ui.AccentC, "Riesenkarotte", "Giant carrot", "Bekannt", "Known", "Unberührt", "Untouched"),
        new(MapKind.Safe, "misc", null, null, null, "", Ui.GoldC, "Tresor", "Safe", "", "", "", ""),
        new(MapKind.Raft, "misc", null, null, null, "@portal", Ui.InfoC, "Schwebendes Floß", "Floating raft", "", "", "", ""),
        new(MapKind.Boss, "boss", null, null, null, "#Mandragora", Ui.DangerC, "Uralte Alraune (Boss)", "Elden Mandrake (boss)", "", "", "", ""),
    };

    // remembered between refreshes
    private static string _selGuid;

    public override UIElement Build(Session s)
    {
        var w = s.W;
        var root = new StackPanel();

        // ================= map + inspector
        var map = new MapView(920);
        map.AddCategory(new("field", Loc.T("Felder", "Fields"), "#Vector carrot", Ui.LeafC));
        map.AddCategory(new("sell", Loc.T("Verkaufsstellen", "Sell points"), "#SellPoints", Ui.GoldC));
        map.AddCategory(new("chest", Loc.T("Truhen", "Chests"), "@crate", Ui.AccentC));
        map.AddCategory(new("coins", Loc.T("Münzhaufen", "Coin piles"), "#Coin", Ui.Hex("#FFE066"), false));
        map.AddCategory(new("target", Loc.T("Zielscheiben", "Targets"), "@target", Ui.DangerC, false));
        map.AddCategory(new("collect", Loc.T("Sammelfiguren", "Collectables"), "", Ui.PinkC));
        map.AddCategory(new("key", Loc.T("Schlüssel", "Keys"), "#Key", Ui.InfoC));
        map.AddCategory(new("gate", Loc.T("Tore", "Gates"), "@gate", Ui.Hex("#FFB86B")));
        map.AddCategory(new("travel", Loc.T("Reisen", "Travel"), "@portal", Ui.PurpleC, false));
        map.AddCategory(new("boss", Loc.T("Boss", "Boss"), "#Mandragora", Ui.DangerC));
        map.AddCategory(new("robot", Loc.T("Roboter", "Robots"), "#Robot_Collector", Ui.Hex("#7BE07B")));
        map.AddCategory(new("misc", Loc.T("Sonstiges", "Other"), "#Fountain", Ui.Hex("#7EE0C0"), false));
        map.AddCategory(new("player", Loc.T("Du", "You"), "#Player", Ui.PinkC));

        var revealed = w.Obj("RevealedMapZones");
        map.ZoneRevealed = z => w.Strings("RevealedMapZones").Contains(MapData.RevealKey(z));
        map.ZoneClicked = z =>
        {
            var key = MapData.RevealKey(z);
            bool has = w.Strings("RevealedMapZones").Contains(key);
            bool ok = has ? s.Doc.RemoveStringFromSet(revealed, key) : s.Doc.AddStringToSet(revealed, key);
            if (!ok) { s.Toast(Loc.T("Diese Liste ist im Spielstand noch leer und kann hier nicht erweitert werden.", "This list is still empty in the save and cannot be extended here."), true); return; }
            s.Changed();
            s.Toast((has ? Loc.T("Verdeckt: ", "Hidden: ") : Loc.T("Aufgedeckt: ", "Revealed: ")) + GameText.T(z.NameKey, z.NameDe ?? z.NameEn, z.NameEn));
        };

        var inspector = new ContentControl { Focusable = false };
        var inspectorCard = Ui.Card(inspector, new Thickness(18), Ui.AccentC);
        inspectorCard.Width = 340;
        inspectorCard.Margin = new Thickness(14, 34, 0, 0);
        inspectorCard.VerticalAlignment = VerticalAlignment.Top;

        List<MapMarker> markers = null;
        void Rebuild()
        {
            markers = BuildMarkers(s);
            map.SetMarkers(markers);
            var sel = markers.FirstOrDefault(m => Key(m) == _selGuid);
            if (sel != null) map.Select(sel);
        }
        void Show(MapMarker m)
        {
            _selGuid = m == null ? null : Key(m);
            inspector.Content = m == null ? Overview(s) : Inspect(s, m, () => { Rebuild(); Show(markers.FirstOrDefault(x => Key(x) == _selGuid)); });
        }
        map.MarkerClicked = m => Show(m);
        Rebuild();
        Show(markers.FirstOrDefault(m => Key(m) == _selGuid));

        root.Children.Add(Ui.Columns((map, 1), (inspectorCard, 0)).M(0, 14, 0, 0));

        // ================= fields table
        root.Children.Add(FieldsSection(s, guid => { var m = markers.FirstOrDefault(x => x.Tag is FieldRef f && f.Guid == guid); if (m != null) { map.Select(m, true); Show(m); } }, Rebuild));

        // ================= player / safe
        var top = new AdaptiveGrid { MinItemWidth = 400, MaxColumns = 2 };
        top.Children.Add(PlayerCard(s));
        top.Children.Add(SafeCard(s));
        root.Children.Add(Ui.Section(Loc.T("Spieler & Tresor", "Player & safe"), null));
        root.Children.Add(top);

        // ================= other progress (things that are not on the map)
        root.Children.Add(Ui.Section(Loc.T("Weiterer Fortschritt", "More progress"), Loc.T("Listen ohne Kartenposition. Fahre über eine Kachel für die IDs.", "Lists without a map position. Hover a tile for the IDs.")));
        var sgrid = new AdaptiveGrid { MinItemWidth = 200, Gap = 10 };
        foreach (var (m, de, en, glyph, c) in new[] {
            ("UnlockedZones", "Freigeschaltete Zonen", "Unlocked zones", "#Map layer icon", Ui.LeafC),
            ("RevealedMapZones", "Aufgedeckte Kartenzonen", "Revealed map zones", "", Ui.InfoC),
            ("UnlockedTeleports", "Teleporter", "Teleports", "@portal", Ui.PurpleC),
            ("UnlockedPurchases", "Käufe", "Purchases", "#Coin", Ui.PinkC),
            ("BefriendedCats", "Befreundete Katzen", "Befriended cats", "", Ui.PinkC),
            ("PurchasedRobots", "Gekaufte Roboter", "Purchased robots", "#Robot_Hauler", Ui.LeafC),
            ("ReversedGates", "Umgekehrte Tore", "Reversed gates", "@gate", Ui.Hex("#7D8BA3")),
            ("NewUpgrades", "Neue Upgrades (Markierung)", "New upgrades (badge)", "", Ui.AccentC) })
        {
            if (!w.W.Has(m)) continue;
            var items = w.Strings(m);
            var tile = Ui.Card(Ui.Row(Ui.IconTile(glyph, c, 36, 15).M(0, 0, 12, 0), Ui.Stack(Ui.Display(items.Count.ToString(), 21), Ui.Mute(Loc.T(de, en), 11))), new Thickness(14, 10, 14, 10));
            tile.Tip(items.Count == 0 ? Loc.T("leer", "empty") : string.Join("\n", items.Take(25)) + (items.Count > 25 ? "\n…" : ""));
            sgrid.Children.Add(tile);
        }
        root.Children.Add(sgrid);

        // ================= tutorial + flags (collapsed by default)
        var bottom = new AdaptiveGrid { MinItemWidth = 400, MaxColumns = 2 };
        bottom.Children.Add(TutorialCard(s));
        bottom.Children.Add(FlagsCard(s));
        root.Children.Add(Collapsible(Loc.T("Tutorial & interne Schalter", "Tutorial & internal flags"), Loc.T("Selten nötig – zum Aufklappen klicken.", "Rarely needed – click to expand."), bottom));
        return root;
    }

    private static string Key(MapMarker m) => m.Tag switch { FieldRef f => f.Guid, MapObject o => o.Guid, string str => str, _ => m.Title };

    private sealed record FieldRef(string Guid, string Id, ClassNode Node, MapObject Obj, string Label);

    // ------------------------------------------------------------------ markers

    private static List<FieldRef> Fields(Session s)
    {
        var list = new List<FieldRef>();
        foreach (var (id, f) in s.W.Entries("Fields"))
            list.Add(new FieldRef(MapData.GuidOf(id), id, f, MapData.Find(id), null));
        // label: letter from the scene (Terraced Hills A–H) or a running number by position inside the zone
        var res = new List<FieldRef>();
        foreach (var g in list.GroupBy(f => f.Obj == null ? "" : MapData.AreaName(f.Obj.Area)))
        {
            int i = 1;
            foreach (var f in g.OrderByDescending(f => f.Obj?.Z ?? 0).ThenBy(f => f.Obj?.X ?? 0))
            {
                var nm = f.Obj?.Name ?? "";
                string label = nm.Length == 1 ? Loc.T("Feld ", "Field ") + nm : Loc.T("Feld ", "Field ") + i;
                i++;
                res.Add(f with { Label = label });
            }
        }
        return res;
    }

    private static List<MapMarker> BuildMarkers(Session s)
    {
        var w = s.W;
        var list = new List<MapMarker>();

        foreach (var f in Fields(s))
        {
            if (f.Obj == null) continue;
            double total = f.Node.Num("HarvestTotal"), pulled = f.Node.Num("Pulled");
            double pct = total > 0 ? pulled / total : 0;
            var c = pct >= 0.999 ? Ui.LeafC : pct > 0 ? Ui.AccentC : Ui.Hex("#7D8BA3");
            var zone = MapData.AreaName(f.Obj.Area);
            list.Add(new MapMarker
            {
                Layer = MapData.LayerOf(f.Obj.X, f.Obj.Y, f.Obj.Z), X = f.Obj.X, Z = f.Obj.Z, Category = "field", Glyph = "#Vector carrot", Color = c,
                Title = f.Label + (zone != "" ? " · " + zone : ""), Sub = $"{Loc.N(pulled)} / {Loc.N(total)}  ({(pct * 100).ToString("0", Loc.Cur)} %)",
                Done = pct >= 0.999, Size = 30, Tag = f,
            });
        }

        var sets = new Dictionary<string, HashSet<string>>();
        HashSet<string> Guids(string member)
        {
            if (sets.TryGetValue(member, out var h)) return h;
            if (!w.W.Has(member)) h = new HashSet<string>();
            else if (s.Doc.Resolve(w.W[member]) is ClassNode cn && cn.Has("KeyValuePairs")) h = w.Entries(member).Select(e => MapData.GuidOf(e.Id)).ToHashSet();
            else h = w.Strings(member).Select(MapData.GuidOf).ToHashSet();
            return sets[member] = h;
        }

        foreach (var o in MapData.Objects)
        {
            var k = Kinds.FirstOrDefault(x => x.Kind == o.Kind);
            if (k == null) continue;
            bool done = k.Set != null ? Guids(k.Set).Contains(o.Guid)
                      : k.Dict != null ? Guids(k.Dict).Contains(o.Guid)
                      : o.Kind == MapKind.Safe ? s.Doc.Resolve(w.W["OpenSafes"]) is ClassNode : true;
            string name = Loc.T(k.De, k.En);
            if (o.Kind == MapKind.Collectable) name += " · " + o.Name.Replace("Collectable_", "");
            var zone = MapData.AreaName(o.Area);
            list.Add(new MapMarker
            {
                Layer = MapData.LayerOf(o.X, o.Y, o.Z), X = o.X, Z = o.Z, Category = k.Cat, Glyph = k.Glyph, Color = k.Color,
                Title = name + (zone != "" ? " · " + zone : ""), Sub = k.DoneDe == "" ? null : (done ? Loc.T(k.DoneDe, k.DoneEn) : Loc.T(k.OpenDe, k.OpenEn)),
                Done = done, Size = o.Kind is MapKind.CoinPile or MapKind.Target ? 22 : 26, Tag = o,
            });
        }

        int ri = 1;
        foreach (var (rid, r) in w.Entries("Robots"))
        {
            var p = w.Vec(r, "Position");
            if (p == null) continue;
            int type = s.Doc.EnumValue(r["Type"]);
            var def = GameData.Robots.FirstOrDefault(x => x.Id == type);
            bool sleeping = r.Bool("IsSleeping");
            list.Add(new MapMarker
            {
                Layer = MapData.LayerOf(p.Num("X"), p.Num("Y"), p.Num("Z")), X = p.Num("X"), Z = p.Num("Z"), Category = "robot", Glyph = def.Glyph ?? "#Robot_Collector", Color = def.Accent,
                Title = GameData.RobotName(type) + " #" + ri++, Sub = sleeping ? Loc.T("Schläft", "Sleeping") : Loc.T("Aktiv", "Active"), Done = !sleeping, Size = 28, Tag = "robot:" + rid,
            });
        }

        var pp = w.Vec(w.Player, "Position");
        if (pp != null)
            list.Add(new MapMarker
            {
                Layer = MapData.LayerOf(pp.Num("X"), pp.Num("Y"), pp.Num("Z")), X = pp.Num("X"), Z = pp.Num("Z"), Category = "player", Glyph = "#Player", Color = Ui.PinkC,
                Title = Loc.T("Du (Spielerposition)", "You (player position)"), Sub = Loc.T("Position beim Laden", "Position on load"), Done = true, Size = 34, Tag = "player",
            });
        if (w.W.Bool("HasBeacon") && w.Vec(w.W, "BeaconPosition") is ClassNode bp)
            list.Add(new MapMarker
            {
                Layer = MapData.LayerOf(bp.Num("X"), bp.Num("Y"), bp.Num("Z")), X = bp.Num("X"), Z = bp.Num("Z"), Category = "player", Glyph = "#Beacon", Color = Ui.InfoC,
                Title = GameText.T("beacon.name", "Signalbake", "Beacon"), Done = true, Size = 28, Tag = "beacon",
            });
        return list;
    }

    // ------------------------------------------------------------------ inspector

    private static UIElement Overview(Session s)
    {
        var w = s.W;
        var st = Ui.Stack(Ui.Mute(Loc.T("WELT-STATUS", "WORLD STATUS"), 10.5), Ui.Display(Loc.T("Nichts ausgewählt", "Nothing selected"), 20).M(0, 2, 0, 4),
            Ui.Dim(Loc.T("Klicke einen Punkt auf der Karte an, um Details zu sehen und ihn zu bearbeiten. Zonennamen schalten das Aufdecken der Karte um.",
                         "Click a pin on the map to see and edit it. Zone names toggle whether that part of the map is revealed."), 12, true).M(0, 0, 0, 14));
        var fields = w.Entries("Fields");
        double tot = fields.Sum(f => f.Value.Num("HarvestTotal")), pul = fields.Sum(f => f.Value.Num("Pulled"));
        int cleared = fields.Count(f => f.Value.Num("HarvestTotal") > 0 && f.Value.Num("Pulled") >= f.Value.Num("HarvestTotal"));
        st.Children.Add(Ui.Split(Ui.Text(Loc.T("Felder abgeerntet", "Fields cleared"), 12.5), Ui.Text($"{cleared} / {fields.Count}", 12.5, Ui.R("Leaf"), FontWeights.SemiBold)));
        st.Children.Add(Ui.Bar(cleared, Math.Max(1, fields.Count), Ui.R("Leaf"), 4).M(0, 6, 0, 12));
        st.Children.Add(Ui.Split(Ui.Text(Loc.T("Karotten gezogen", "Carrots pulled"), 12.5), Ui.Text(tot > 0 ? (pul / tot * 100).ToString("0.0", Loc.Cur) + " %" : "–", 12.5, Ui.R("Accent"), FontWeights.SemiBold)));
        st.Children.Add(Ui.Bar(pul, Math.Max(1, tot), null, 4).M(0, 6, 0, 12));
        foreach (var (m, de, en, glyph, c) in new[] { ("UnlockedSellPoints", "Verkaufsstellen", "Sell points", "#SellPoints", Ui.GoldC), ("OpenedChests", "Truhen geöffnet", "Chests opened", "@crate", Ui.AccentC),
                                                      ("UnlockedGates", "Tore offen", "Gates open", "@gate", Ui.Hex("#FFB86B")), ("Collectables", "Sammelfiguren", "Collectables", "", Ui.PinkC) })
            st.Children.Add(Ui.Split(Ui.Row(Ui.Icon(glyph, 13, Ui.B(c)).M(0, 0, 10, 0), Ui.Text(Loc.T(de, en), 12.5)), Ui.Text(w.Strings(m).Count.ToString(), 12.5, Ui.B(c), FontWeights.SemiBold)).M(0, 3, 0, 3));
        return st;
    }

    private static UIElement Inspect(Session s, MapMarker m, Action changed)
    {
        var w = s.W;
        var st = new StackPanel();
        var zoneLbl = Ui.Mute(FormattableString.Invariant($"X {m.X:0.0}  ·  Z {m.Z:0.0}") + (m.Layer != MapLayer.Surface ? "  ·  " + MapData.LayerName(m.Layer) : ""), 10.5);
        zoneLbl.FontFamily = Ui.Mono;
        st.Children.Add(Ui.Columns((Ui.IconTile(m.Glyph, m.Color, 46, 20).M(0, 0, 14, 0), 0), (Ui.Stack(Ui.Text(m.Title, 15, null, FontWeights.SemiBold, true), zoneLbl), 1)));
        if (!string.IsNullOrEmpty(m.Sub)) st.Children.Add(Ui.Chip(m.Sub, m.Done ? m.Color : Ui.Hex("#7D8BA3"), m.Done ? "" : null).M(0, 12, 0, 0));
        st.Children.Add(Ui.Divider(14, 12));

        double ty = 0;
        switch (m.Tag)
        {
            case FieldRef f:
                {
                    var n = f.Node;
                    var bar = Ui.Bar(n.Num("Pulled"), Math.Max(1, n.Num("HarvestTotal")), Ui.R("Leaf"), 5);
                    st.Children.Add(bar.M(0, 0, 0, 12));
                    foreach (var (mm, de, en) in new[] { ("Pulled", "Gezogen", "Pulled"), ("HarvestTotal", "Gesamt", "Total"), ("Sold", "Verkauft", "Sold") })
                        if (n.Has(mm)) st.Children.Add(Ui.SettingRow(Loc.T(de, en), Ui.Num(n.Num(mm), v => { n.Set(mm, v); s.Changed(); changed(); }, 0, 1e9, 0, 120)));
                    if (n.Has("HasCollectionStarted")) st.Children.Add(Ui.SettingRow(Loc.T("Ernte begonnen", "Collection started"), Ui.Toggle(null, n.Bool("HasCollectionStarted"), v => { n.Set("HasCollectionStarted", v); s.Changed(); })));
                    st.Children.Add(Ui.Row(
                        Ui.Accent(Loc.T("Komplett abernten", "Harvest fully"), () => { n.Set("Pulled", n.Num("HarvestTotal")); if (n.Num("Sold") < n.Num("Pulled")) n.Set("Sold", n.Num("Pulled")); s.Changed(); changed(); s.Toast(f.Label + Loc.T(" abgeerntet", " harvested")); }, "").M(0, 0, 8, 0),
                        Ui.Ghost(Loc.T("Zurücksetzen", "Reset"), () => { n.Set("Pulled", 0); n.Set("Sold", 0); s.Changed(); changed(); }, "")).M(0, 10, 0, 0));
                    ty = f.Obj?.Y ?? 0;
                    break;
                }
            case MapObject o:
                {
                    var k = Kinds.First(x => x.Kind == o.Kind);
                    ty = o.Y;
                    if (k.Set != null)
                    {
                        var set = w.Obj(k.Set);
                        var id = $"{o.Guid}/{k.Suffix}";
                        var existing = w.Strings(k.Set).FirstOrDefault(x => MapData.GuidOf(x) == o.Guid);
                        bool has = existing != null;
                        bool editable = s.Doc.CanEditStringSet(set);
                        var btn = Ui.Accent(has ? Loc.T(k.OpenDe, k.OpenEn) + Loc.T(" setzen", "") : Loc.T(k.DoneDe, k.DoneEn) + Loc.T(" setzen", ""), () =>
                        {
                            bool ok = has ? s.Doc.RemoveStringFromSet(set, existing) : s.Doc.AddStringToSet(set, id);
                            if (!ok) { s.Toast(Loc.T("Konnte nicht geändert werden.", "Could not be changed."), true); return; }
                            s.Changed(); changed();
                        }, has ? "" : "");
                        btn.IsEnabled = has || editable;
                        st.Children.Add(btn.HA(HorizontalAlignment.Left));
                        if (!has && !editable)
                            st.Children.Add(Ui.Mute(Loc.T("Diese Liste ist im Spielstand noch komplett leer – sobald das Spiel einen Eintrag angelegt hat, kannst du hier weitere hinzufügen.",
                                                          "This list is still completely empty in the save – once the game has created one entry, you can add more here."), 11, true).M(0, 8, 0, 0));
                        st.Children.Add(Ui.Mute(Loc.T("Spiel-ID: ", "Game ID: ") + (existing ?? id), 10, true).M(0, 10, 0, 0));
                    }
                    else st.Children.Add(Ui.Mute(Loc.T("Nur zur Orientierung – dieser Typ hat im Spielstand keinen einfachen Schalter.", "For orientation only – this type has no simple switch in the save."), 11.5, true));
                    break;
                }
            case string tag when tag.StartsWith("robot:"):
                {
                    var r = w.Entries("Robots").FirstOrDefault(x => x.Id == tag[6..]).Value;
                    if (r == null) break;
                    st.Children.Add(Ui.Field(Loc.T("Typ", "Type"), Ui.Segmented(GameData.Robots.Select(x => (x.Id, GameData.RobotName(x.Id))), s.Doc.EnumValue(r["Type"]), v => { s.Doc.SetEnum(r["Type"], v); s.Changed(); changed(); })));
                    foreach (var (mm, de, en) in new[] { ("IsSleeping", "Schläft", "Sleeping"), ("IsDiscoveredOnMap", "Auf Karte", "On map"), ("HasPropeller", "Propeller", "Propeller") })
                        if (r.Has(mm)) st.Children.Add(Ui.SettingRow(Loc.T(de, en), Ui.Toggle(null, r.Bool(mm), v => { r.Set(mm, v); s.Changed(); changed(); })));
                    var pos = w.Vec(r, "Position");
                    st.Children.Add(Ui.Btn(Loc.T("Zu mir holen", "Bring to me"), () =>
                    {
                        var pp = w.Vec(w.Player, "Position"); if (pp == null || pos == null) return;
                        if (s.Doc.Str(r["ElevatorId"]) != null) { s.Toast(Loc.T("Roboter fährt gerade Aufzug – bleibt, wo er ist.", "Robot is riding an elevator – left where it is."), true); return; }
                        pos.Set("X", pp.Num("X") + 2); pos.Set("Y", pp.Num("Y") + 0.5); pos.Set("Z", pp.Num("Z") + 1);
                        s.Changed(); changed(); s.Toast(Loc.T("Roboter steht jetzt neben dir", "Robot is now next to you"));
                    }, "").HA(HorizontalAlignment.Left).M(0, 8, 0, 0));
                    ty = pos?.Num("Y") ?? 0;
                    break;
                }
            case "player":
                {
                    var pos = w.Vec(w.Player, "Position");
                    if (pos != null) st.Children.Add(ToolsPage.VecEditor(s, pos, Loc.T("POSITION", "POSITION")));
                    st.Children.Add(Ui.Mute(Loc.T("Tipp: Wähle ein Ziel auf der Karte und nutze „Hierhin teleportieren“.", "Tip: pick a target on the map and use “Teleport here”."), 11, true).M(0, 6, 0, 0));
                    return st;
                }
            case "beacon":
                {
                    var bp = w.Vec(w.W, "BeaconPosition");
                    if (bp != null) st.Children.Add(ToolsPage.VecEditor(s, bp, Loc.T("POSITION", "POSITION")));
                    ty = bp?.Num("Y") ?? 0;
                    break;
                }
        }

        // teleport the player next to the selected thing (uses the object's own height, so you land on solid ground)
        var ppos = w.Vec(w.Player, "Position");
        if (ppos != null)
        {
            double x = m.X, z = m.Z, y = ty;
            st.Children.Add(Ui.Divider(14, 10));
            st.Children.Add(Ui.Btn(Loc.T("Hierhin teleportieren", "Teleport here"), () =>
            {
                ppos.Set("X", x + 1.5); ppos.Set("Y", y + 1.5); ppos.Set("Z", z + 1.5);
                s.Changed(); changed(); s.Toast(Loc.T("Spielerposition gesetzt – gilt beim nächsten Laden im Spiel", "Player position set – applies next time the game loads"));
            }, "", null, Loc.T("Setzt deine Spielerposition direkt neben dieses Objekt", "Moves your player position right next to this object")).HA(HorizontalAlignment.Left));
        }
        return st;
    }

    // ------------------------------------------------------------------ fields table

    private static UIElement FieldsSection(Session s, Action<string> locate, Action changed)
    {
        var fields = Fields(s);
        var host = new StackPanel();
        host.Children.Add(Ui.Section(Loc.T($"Felder ({fields.Count})", $"Fields ({fields.Count})"),
            Loc.T("Nach Zone gruppiert. Zahlen direkt ändern, das Pin-Symbol zeigt das Feld auf der Karte.", "Grouped by zone. Edit numbers inline, the pin shows the field on the map."),
            Ui.Row(
                Ui.Btn(Loc.T("Alle abernten", "Harvest all"), () =>
                {
                    foreach (var f in fields) { f.Node.Set("Pulled", f.Node.Num("HarvestTotal")); if (f.Node.Num("Sold") < f.Node.Num("Pulled")) f.Node.Set("Sold", f.Node.Num("Pulled")); }
                    s.Changed(); s.Refresh(); s.Toast(Loc.T("Alle Felder abgeerntet", "All fields harvested"));
                }, "").M(0, 0, 8, 0),
                Ui.Ghost(Loc.T("Verkauft = Gezogen", "Sold = pulled"), () =>
                {
                    foreach (var f in fields) if (f.Node.Num("Sold") < f.Node.Num("Pulled")) f.Node.Set("Sold", f.Node.Num("Pulled"));
                    s.Changed(); s.Refresh();
                }, ""))));

        var grid = new AdaptiveGrid { MinItemWidth = 460, MaxColumns = 3, Gap = 12 };
        foreach (var g in fields.GroupBy(f => f.Obj == null ? Loc.T("Ohne Kartenposition", "Without map position") : MapData.AreaName(f.Obj.Area)).OrderBy(g => g.Key))
        {
            var body = new StackPanel();
            double gt = g.Sum(f => f.Node.Num("HarvestTotal")), gp = g.Sum(f => f.Node.Num("Pulled"));
            body.Children.Add(Ui.Split(Ui.Display(g.Key.ToUpper(Loc.Cur), 15), Ui.Text(gt > 0 ? (gp / gt * 100).ToString("0", Loc.Cur) + " %" : "–", 13, Ui.R("Leaf"), FontWeights.SemiBold)));
            body.Children.Add(Ui.Bar(gp, Math.Max(1, gt), Ui.R("Leaf"), 3).M(0, 6, 0, 8));
            body.Children.Add(Row5(Ui.Mute(Loc.T("FELD", "FIELD"), 9.5), Ui.Mute(Loc.T("GEZOGEN", "PULLED"), 9.5), Ui.Mute(Loc.T("GESAMT", "TOTAL"), 9.5), Ui.Mute(Loc.T("VERKAUFT", "SOLD"), 9.5), null));
            foreach (var f in g.OrderBy(f => f.Label.Length).ThenBy(f => f.Label, StringComparer.Ordinal))
            {
                var n = f.Node;
                var dot = new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
                void Paint() { double t = n.Num("HarvestTotal"), p = n.Num("Pulled"); dot.Fill = Ui.B(t > 0 && p >= t ? Ui.LeafC : p > 0 ? Ui.AccentC : Ui.Hex("#55657E")); }
                Paint();
                FrameworkElement Box(string mm) => Ui.Num(n.Num(mm), v => { n.Set(mm, v); Paint(); s.Changed(); changed(); }, 0, 1e9, 0, double.NaN);
                var pin = Ui.Ghost("", () => locate(f.Guid), "", Loc.T("Auf der Karte zeigen", "Show on map"));
                pin.IsEnabled = f.Obj != null;
                var row = Row5(Ui.Row(dot, Ui.Text(f.Label, 12.5)).Tip(f.Id), Box("Pulled"), Box("HarvestTotal"), Box("Sold"), pin);
                row.Margin = new Thickness(0, 3, 0, 3);
                body.Children.Add(row);
            }
            grid.Children.Add(Ui.Card(body, new Thickness(16, 14, 16, 12)));
        }
        host.Children.Add(grid);
        return host;
    }

    private static Grid Row5(UIElement a, UIElement b, UIElement c, UIElement d, UIElement e)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) });
        for (int i = 0; i < 3; i++) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });
        var arr = new[] { a, b, c, d, e };
        for (int i = 0; i < 5; i++)
        {
            if (arr[i] == null) continue;
            if (arr[i] is FrameworkElement fe && i is > 0 and < 4) fe.Margin = new Thickness(4, 0, 4, 0);
            Grid.SetColumn(arr[i], i);
            g.Children.Add(arr[i]);
        }
        return g;
    }

    /// <summary>Section header that shows/hides its content on click (starts collapsed).</summary>
    public static UIElement Collapsible(string title, string sub, UIElement content)
    {
        var host = new StackPanel();
        Ui.Show(content, false);
        var chevron = Ui.Icon("", 12, Ui.R("TextDim"));
        var header = new Border { Background = Brushes.Transparent, Child = Ui.Split(Ui.Section(title, sub), chevron.M(0, 26, 6, 0)) }.Hand();
        Ui.OnClick(header, () =>
        {
            bool open = !Ui.IsShown(content);
            Ui.Show(content, open);
            Ui.Rotate(chevron, open ? 180 : 0);
        });
        host.Children.Add(header);
        host.Children.Add(content);
        return host;
    }

    // ------------------------------------------------------------------ cards

    private static Border PlayerCard(Session s)
    {
        var w = s.W;
        var p = w.Player;
        var body = Ui.Stack(Ui.Row(Ui.IconTile("", Ui.PinkC, 40, 18).M(0, 0, 12, 0),
            Ui.Stack(Ui.Text(Loc.T("Spieler", "Player"), 16, null, FontWeights.SemiBold), Ui.Mute(Loc.T("Position beim Laden des Spielstands", "Position when the save loads"), 11)))).M(0, 0, 0, 4);
        var pos = w.Vec(p, "Position");
        if (pos != null) body.Children.Add(ToolsPage.VecEditor(s, pos));
        if (p.Has("Pitch")) body.Children.Add(Ui.SettingRow(Loc.T("Blickneigung", "Pitch"), Ui.SliderRow(p.Num("Pitch"), -89, 89, v => { p.Set("Pitch", v); s.Changed(); }, 1, "°").W(220)));
        if (p.Has("IsCrouched")) body.Children.Add(Ui.SettingRow(Loc.T("Geduckt", "Crouched"), Ui.Toggle(null, p.Bool("IsCrouched"), v => { p.Set("IsCrouched", v); s.Changed(); })));

        // teleport targets
        var targets = new List<(string Label, ClassNode Vec)>();
        int ri = 1;
        foreach (var (_, r) in w.Entries("Robots")) targets.Add(("🤖 " + GameData.RobotName(s.Doc.EnumValue(r["Type"])) + " #" + ri++, w.Vec(r, "Position")));
        int ei = 1;
        foreach (var (_, e) in w.Entries("Elevators")) targets.Add((Loc.T("Aufzug #", "Elevator #") + ei++, w.Vec(e, "Position")));
        int mi = 1;
        foreach (var (_, m) in w.Entries("Mandragoras")) if (!m.Bool("Removed")) targets.Add(("Mandragora #" + mi++, w.Vec(m, "Position")));
        if (w.W.Bool("HasBeacon")) targets.Add((Loc.T("Signalbake", "Beacon"), w.Vec(w.W, "BeaconPosition")));
        targets = targets.Where(t => t.Vec != null).Select(t => (t.Label.Replace("🤖 ", ""), t.Vec)).ToList();

        if (targets.Count > 0 && pos != null)
        {
            int sel = 0;
            var combo = Ui.Combo(targets.Select((t, i) => (i, t.Label)), 0, i => sel = i, 220);
            body.Children.Add(Ui.Divider(10, 10));
            body.Children.Add(Ui.Split(Ui.Stack(Ui.Text(Loc.T("Schnell-Teleport", "Quick teleport"), 13.5), Ui.Mute(Loc.T("Setzt deine Position neben das Ziel", "Places you next to the target"), 11)),
                Ui.Row(combo.M(0, 0, 8, 0), Ui.Btn(Loc.T("Los", "Go"), () =>
                {
                    var t = targets[sel].Vec;
                    pos.Set("X", t.Num("X") + 1.5); pos.Set("Y", t.Num("Y") + 1.0); pos.Set("Z", t.Num("Z") + 1.5);
                    s.Changed(); s.Refresh(); s.Toast(Loc.T("Teleport gesetzt: ", "Teleport set: ") + targets[sel].Label);
                }, ""))));
        }
        return Ui.Card(body, null, Ui.PinkC);
    }

    private static Border SafeCard(Session s)
    {
        var w = s.W;
        var body = Ui.Stack(Ui.Row(Ui.IconTile("", Ui.GoldC, 40, 18).M(0, 0, 12, 0),
            Ui.Stack(Ui.Text(Loc.T("Tresor", "Safe"), 16, null, FontWeights.SemiBold), Ui.Mute(Loc.T("Der geheime Code dieses Durchlaufs", "This run's secret combination"), 11))));
        if (s.Doc.Resolve(w.W["SafeCode"]) is PrimArrayNode code && code.Items.Length > 0)
        {
            var dials = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 18, 0, 10) };
            for (int i = 0; i < code.Items.Length; i++)
            {
                int k = i;
                var digit = Ui.Display(Convert.ToInt32(code.Items[k]).ToString(), 38, Ui.R("AccentGrad"));
                digit.HorizontalAlignment = HorizontalAlignment.Center;
                void Step(int d)
                {
                    int v = (Convert.ToInt32(code.Items[k]) + d + 10) % 10;
                    code.Items[k] = NrbfExt.ConvertPrim(code.Type, v);
                    digit.Text = v.ToString();
                    s.Changed();
                }
                var up = Ui.Ghost("", () => Step(1), "");
                var down = Ui.Ghost("", () => Step(-1), "");
                var dial = new Border
                {
                    Width = 66,
                    CornerRadius = new CornerRadius(12),
                    Background = Ui.Grad(Ui.Hex("#152030"), Ui.Hex("#0A0F17"), 90),
                    BorderBrush = Ui.B(Ui.GoldC, 60),
                    BorderThickness = new Thickness(1),
                    Margin = new Thickness(5, 0, 5, 0),
                    Child = Ui.Stack(up, digit, down),
                };
                Ui.OnWheel(dial, Step);
                dials.Children.Add(dial);
            }
            body.Children.Add(dials);
            body.Children.Add(Ui.Mute(Loc.T("Pfeile oder Mausrad drehen die Ziffern.", "Arrows or the mouse wheel turn the digits."), 11).HA(HorizontalAlignment.Center));
        }
        else body.Children.Add(Ui.Mute(Loc.T("Kein Tresor-Code im Spielstand.", "No safe code in this save."), 12).M(0, 12, 0, 0));
        int clues = s.Doc.Resolve(w.W["SafeClueSellPointIds"]) is ObjArrayNode oa ? oa.Length : 0;
        bool open = s.Doc.Resolve(w.W["OpenSafes"]) is ClassNode;
        body.Children.Add(Ui.Row(Ui.Chip(Loc.T($"{clues} Hinweis-Verkaufsstellen", $"{clues} clue sell points"), Ui.GoldC, "").M(0, 0, 8, 0),
                                 Ui.Chip(open ? Loc.T("Tresor geöffnet", "Safe opened") : Loc.T("Tresor zu", "Safe closed"), open ? Ui.LeafC : Ui.Hex("#7D8BA3"), open ? "" : "")).HA(HorizontalAlignment.Center).M(0, 14, 0, 0));
        return Ui.Card(body, null, Ui.GoldC);
    }

    private static Border TutorialCard(Session s)
    {
        var t = s.W.Tutorial;
        var body = Ui.Stack(Ui.Row(Ui.IconTile("", Ui.LeafC, 40, 18).M(0, 0, 12, 0), Ui.Text("Tutorial", 16, null, FontWeights.SemiBold)));
        if (t == null) { body.Children.Add(Ui.Mute("—")); return Ui.Card(body); }
        body.Children.Add(Ui.SettingRow(Loc.T("Intro abgeschlossen", "Intro completed"), Ui.Toggle(null, t.Bool("IntroCompleted"), v => { t.Set("IntroCompleted", v); s.Changed(); })).M(0, 10, 0, 0));
        body.Children.Add(Ui.SettingRow(Loc.T("Tutorial übersprungen", "Tutorial skipped"), Ui.Toggle(null, t.Bool("Skipped"), v => { t.Set("Skipped", v); s.Changed(); })));
        if (t.Has("Step"))
            body.Children.Add(Ui.SettingRow(Loc.T("Aktueller Schritt", "Current step"),
                Ui.Combo(GameData.TutorialSteps.Select(x => (x.Id, $"{x.Id + 1}. " + Loc.T(x.De, x.En))), s.Doc.EnumValue(t["Step"]), v => { s.Doc.SetEnum(t["Step"], v); s.Changed(); }, 230)));
        foreach (var (m, de, en) in new[] { ("CompletedObjectives", "Erledigte Ziele", "Completed objectives"), ("CarrotsCollected", "Tutorial-Karotten", "Tutorial carrots") })
            if (t.Has(m)) body.Children.Add(Ui.SettingRow(Loc.T(de, en), Ui.Num(t.Num(m), v => { t.Set(m, v); s.Changed(); }, 0, 1e9, 0, 110)));
        body.Children.Add(Ui.Btn(Loc.T("Tutorial komplett abschließen", "Finish tutorial completely"), () =>
        {
            t.Set("IntroCompleted", true); t.Set("Skipped", true);
            if (t.Has("Step")) s.Doc.SetEnum(t["Step"], 9);
            s.Changed(); s.Refresh(); s.Toast(Loc.T("Tutorial abgeschlossen", "Tutorial finished"));
        }, "").HA(HorizontalAlignment.Left).M(0, 8, 0, 0));
        return Ui.Card(body, null, Ui.LeafC);
    }

    private static Border FlagsCard(Session s)
    {
        var w = s.W.W;
        var body = Ui.Stack(Ui.Row(Ui.IconTile("", Ui.InfoC, 40, 18).M(0, 0, 12, 0), Ui.Text(Loc.T("Schalter", "Flags"), 16, null, FontWeights.SemiBold)).M(0, 0, 0, 6));
        for (int i = 0; i < w.Meta.Members.Length; i++)
        {
            if (w.Meta.Types?[i] != BinType.Primitive || (PrimType)w.Meta.Extra![i]! != PrimType.Boolean) continue;
            string m = w.Meta.Members[i];
            string label = FlagNames.TryGetValue(m, out var n) ? Loc.T(n.De, n.En) : m;
            body.Children.Add(Ui.SettingRow(label, Ui.Toggle(null, w.Bool(m), v => { w.Set(m, v); s.Changed(); }), m));
        }
        return Ui.Card(body, null, Ui.InfoC);
    }
}
