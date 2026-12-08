using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using QCEditor.Core;
using QCEditor.Nrbf;

namespace QCEditor.UI.Pages;

public sealed class OverviewPage : PageBase
{
    public override string Glyph => "";
    public override string Title => Loc.T("Übersicht", "Overview");
    public override string Subtitle => Loc.T("Dein Karotten-Imperium auf einen Blick – Geld, Inventar und Schnellaktionen.", "Your carrot empire at a glance – money, inventory and quick actions.");

    public override UIElement Build(Session s)
    {
        var w = s.W;
        var inv = w.Inventory;
        var st = w.Stats;
        var root = new StackPanel();

        // ------------------------------------------------ hero
        double money = inv.Num("Money");
        var moneyBig = Ui.CountUp(money, v => v.ToString("N0", Loc.Cur), 52, Ui.R("AccentGrad"));
        moneyBig.Margin = new Thickness(0, -4, 0, 0);
        TextBox moneyBox = null;
        void SetMoney(double v)
        {
            inv.Set("Money", v);
            moneyBig.Text = v.ToString("N0", Loc.Cur);
            if (moneyBox != null) moneyBox.Text = v.ToString("#,0.##", Loc.Cur);
            s.Changed();
        }
        moneyBox = Ui.Num(money, SetMoney, 0, 1_000_000_000_000, 2, 180, 100);
        var quick = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) };
        foreach (var (lbl, add) in new[] { ("+1.000", 1_000d), ("+100.000", 100_000d), ("+1 Mio.", 1_000_000d), ("+1 Mrd.", 1_000_000_000d) })
            quick.Children.Add(Ui.Btn(Loc.En ? lbl.Replace(".", ",").Replace(" Mio,", "M").Replace(" Mrd,", "B") : lbl, () => SetMoney(inv.Num("Money") + add)).M(0, 0, 6, 6));
        quick.Children.Add(Ui.Ghost(Loc.T("Auf 0", "Zero"), () => SetMoney(0)).M(0, 0, 6, 6));

        double collected = st.Num("CarrotsCollected");
        double frac = collected <= 1 ? 0 : Math.Log10(collected) / 15.0; // 10^15 = one quadrillion
        var ringCenter = Ui.Stack(Ui.Display((frac * 100).ToString("0.0", Loc.Cur) + " %", 22).HA(HorizontalAlignment.Center),
                                  Ui.Mute(Loc.T("zur Billiarde", "to a quadrillion"), 10.5).HA(HorizontalAlignment.Center));
        ringCenter.VerticalAlignment = VerticalAlignment.Center;
        var ring = Ui.Ring(frac, 150, Ui.AccentC, ringCenter);

        var heroLeft = Ui.Stack(
            Ui.Row(Ui.Icon("$Coin", 13).M(0, 0, 8, 0), Ui.Mute(Loc.T("KONTOSTAND (MÜNZEN)", "BALANCE (COINS)"), 11)),
            moneyBig,
            Ui.Row(moneyBox, Ui.Mute(Loc.T("  exakter Wert – Enter zum Übernehmen", "  exact value – press Enter"), 11.5)).M(0, 6, 0, 0),
            quick);
        var heroRight = Ui.Stack(ring,
            Ui.Dim(Loc.N(collected) + Loc.T(" Karotten geerntet", " carrots harvested"), 12).HA(HorizontalAlignment.Center).M(0, 10, 0, 0),
            Ui.Mute(Loc.T("logarithmisch · 10¹⁵ = 1 Billiarde", "logarithmic · 10¹⁵ = 1 quadrillion"), 10.5).HA(HorizontalAlignment.Center));
        var hero = Ui.Card(Ui.Split(heroLeft, heroRight, 30), new Thickness(28, 24, 28, 22), Ui.AccentC);
        hero.Background = Ui.Grad(Ui.Hex("#2A1C14"), Ui.Hex("#0C121B"), 45);
        root.Children.Add(hero.M(0, 14, 0, 0));

        // ------------------------------------------------ tiles
        root.Children.Add(Ui.Section(Loc.T("Inventar", "Inventory"), Loc.T("Was du gerade bei dir trägst.", "What you are carrying right now.")));
        var tiles = new AdaptiveGrid { MinItemWidth = 230 };
        tiles.Children.Add(Tile(s, "$Carrot", Ui.AccentC, GameText.T("resource.carrot.name", "Karotten", "Carrots") + Loc.T(" im Rucksack", " in backpack"), inv, "Carrots", 0, 10_000_000,
            Loc.T("Kapazität hängt vom Inventar-Upgrade ab", "Capacity depends on the Inventory upgrade")));
        tiles.Children.Add(Tile(s, "$Mandragora", Ui.PurpleC, GameText.T("resource.mandragora.name", "Alraunen", "Mandrakes"), inv, "Mandragoras", 0, 100_000, Loc.T("Getragene Alraunen", "Carried mandrakes")));
        tiles.Children.Add(Tile(s, "$UltimatePoint", Ui.GoldC, GameText.T("resource.ultimate-point.name", "Karottenseelen", "Carrot Souls"), inv, "UltimatePoints", 0, 100_000, Loc.T("Für die Ultimate-Upgrades der Werkzeuge", "Spent on tool ultimates")));
        tiles.Children.Add(Tile(s, "$Key", Ui.InfoC, GameText.T("resource.key.name", "Schlüssel", "Keys"), inv, "Keys", 0, 10_000, Loc.T("Öffnen Tore und Truhen", "Open gates and chests")));
        root.Children.Add(tiles);

        // ------------------------------------------------ quick actions
        root.Children.Add(Ui.Section(Loc.T("Schnellaktionen", "Quick actions"), Loc.T("Ein Klick – große Wirkung. Alles lässt sich vor dem Speichern per „Neu laden“ verwerfen.", "One click, big effect. Use “Reload” to discard before saving.")));
        var acts = new AdaptiveGrid { MinItemWidth = 260 };
        acts.Children.Add(ActionCard("", Ui.AccentC, Loc.T("Alle Upgrades maximieren", "Max all upgrades"), Loc.T("Setzt jedes der 59 Upgrades auf die Höchststufe.", "Sets all 59 upgrades to their maximum level."),
            () => s.Toast(Actions.MaxAllUpgrades(s) + Loc.T(" Upgrades maximiert", " upgrades maxed"))));
        acts.Children.Add(ActionCard("", Ui.LeafC, Loc.T("Alle Werkzeuge", "All tools"), Loc.T("Schaltet Mistgabel, Sauger, Granatwerfer, Rechen, Bumerang & Co. frei.", "Unlocks pitchfork, vacuum, grenade launcher, rake, boomerang & more."),
            () => s.Toast(Actions.UnlockAllTools(s) + Loc.T(" Werkzeuge freigeschaltet", " tools unlocked"))));
        if (s.Save.Achievements != null)
            acts.Children.Add(ActionCard("", Ui.GoldC, Loc.T("Alle Erfolge", "All achievements"), Loc.T("Markiert alle lokalen Erfolge als erreicht.", "Marks every local achievement as done."),
                () => s.Toast(Actions.SetAllAchievements(s, true) + Loc.T(" Erfolge freigeschaltet", " achievements unlocked"))));
        acts.Children.Add(ActionCard("", Ui.InfoC, Loc.T("Roboter aufwecken", "Wake robots"), Loc.T("Weckt alle schlafenden Roboter auf.", "Wakes up every sleeping robot."),
            () => s.Toast(Actions.WakeRobots(s) + Loc.T(" Roboter geweckt", " robots woken"))));
        acts.Children.Add(ActionCard("", Ui.PurpleC, Loc.T("Alles auf der Karte", "Reveal on map"), Loc.T("Zeigt alle Roboter und Alraunen auf der Ingame-Karte.", "Shows all robots and mandrakes on the in-game map."),
            () => s.Toast(Actions.RevealAll(s) + Loc.T(" Einträge aufgedeckt", " entries revealed"))));
        acts.Children.Add(ActionCard("#Coin", Ui.GoldC, Loc.T("Reich werden", "Get rich"), Loc.T("10 Millionen Münzen und 100 Karottenseelen.", "10 million coins and 100 carrot souls."),
            () => { inv.Set("Money", Math.Max(inv.Num("Money"), 10_000_000)); inv.Set("UltimatePoints", Math.Max(inv.Num("UltimatePoints"), 100)); s.Changed(); s.Refresh(); s.Toast(Loc.T("Ka-ching!", "Ka-ching!")); }));
        root.Children.Add(acts);

        // ------------------------------------------------ run info
        root.Children.Add(Ui.Section(Loc.T("Spielstand", "Savegame"), null));
        var info = new AdaptiveGrid { MinItemWidth = 260 };
        long size = File.Exists(s.Save.WorldPath) ? new FileInfo(s.Save.WorldPath).Length : 0;
        var tut = w.Tutorial;
        info.Children.Add(InfoCard("", Loc.T("Durchlauf-ID", "Run ID"), Actions.RunGuid(s)));
        info.Children.Add(InfoCard("", Loc.T("Spielzeit", "Play time"), Loc.Duration(st.Num("TotalPlaySeconds"))));
        info.Children.Add(InfoCard("", "World.bin", Loc.N(size / 1024.0) + " KB · " + Loc.N(s.Doc.Objects.Count) + " " + Loc.T("Objekte", "objects")));
        info.Children.Add(InfoCard("", Loc.T("Tutorial", "Tutorial"), tut?.Bool("IntroCompleted") == true ? Loc.T("Intro abgeschlossen", "Intro completed") : Loc.T("Intro läuft", "Intro in progress")));
        root.Children.Add(info);
        return root;
    }

    private static Border Tile(Session s, string glyph, Color c, string label, ClassNode owner, string member, double min, double max, string hint)
    {
        double v = owner.Num(member);
        var big = Ui.Display(Loc.Short(v), 26);
        var box = Ui.Num(v, nv => { owner.Set(member, nv); big.Text = Loc.Short(nv); s.Changed(); }, min, max, 0, 120);
        var top = Ui.Split(Ui.Stack(Ui.Mute(label.ToUpperInvariant(), 10.5), big.M(0, 2, 0, 0)), Ui.IconTile(glyph, c, 42, 18));
        return Ui.Card(Ui.Stack(top, Ui.Split(Ui.Mute(hint, 11, true), box).M(0, 12, 0, 0)), null, c);
    }

    private static Border ActionCard(string glyph, Color c, string title, string desc, Action act)
    {
        var btn = Ui.Btn(Loc.T("Ausführen", "Run"), act, "");
        var body = Ui.Stack(
            Ui.Columns((Ui.IconTile(glyph, c, 38, 16).M(0, 0, 12, 0), 0), (Ui.Text(title, 14.5, null, FontWeights.SemiBold, true), 1)),
            Ui.Dim(desc, 12, true).M(0, 10, 0, 12),
            btn.HA(HorizontalAlignment.Left));
        return Ui.Card(body);
    }

    private static Border InfoCard(string glyph, string label, string value)
        => Ui.Card(Ui.Row(Ui.Icon(glyph, 18, Ui.R("TextMute")).M(0, 0, 14, 0), Ui.Stack(Ui.Mute(label.ToUpperInvariant(), 10.5), Ui.Text(value, 13.5).Tip(value))), new Thickness(16, 14, 16, 14));
}
