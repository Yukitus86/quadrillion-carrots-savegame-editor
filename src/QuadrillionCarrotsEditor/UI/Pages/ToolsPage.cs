using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using QCEditor.Core;
using QCEditor.Nrbf;

namespace QCEditor.UI.Pages;

public sealed class ToolsPage : PageBase
{
    public override string Glyph => "#Pitchfork";
    public override string Title => Loc.T("Werkzeuge", "Tools");
    public override string Subtitle => Loc.T("Werkzeuge freischalten, das ausgerüstete Werkzeug wählen und Werkzeug-Statistiken anpassen.",
                                             "Unlock tools, choose the equipped tool and tweak per-tool statistics.");

    public override UIElement Build(Session s)
    {
        var w = s.W;
        var root = new StackPanel();
        var unlocked = w.UnlockedTools();
        var stats = w.ToolStats();
        int selected = w.SelectedTool;

        root.Children.Add(Ui.Split(
            Ui.Dim(Loc.T($"{unlocked.Count} von {GameData.Tools.Length} Werkzeugen freigeschaltet", $"{unlocked.Count} of {GameData.Tools.Length} tools unlocked"), 13),
            Ui.Row(Ui.Accent(Loc.T("Alle freischalten", "Unlock all"), () => { Actions.UnlockAllTools(s); s.Refresh(); }, "").M(0, 0, 8, 0),
                   Ui.Ghost(Loc.T("inkl. Drohnenschwarm", "incl. Drone Swarm"), () => { Actions.UnlockAllTools(s, true); s.Refresh(); }, "",
                            Loc.T("Der Drohnenschwarm steckt in den Spieldateien, ist aber evtl. nicht fertig.", "The drone swarm is in the game files but may be unfinished.")))).M(0, 12, 0, 14));

        var grid = new AdaptiveGrid { MinItemWidth = 300, MaxColumns = 4 };
        int i = 0;
        foreach (var t in GameData.Tools)
        {
            bool on = unlocked.Contains(t.Id);
            var c = ToolCard(s, t, on, t.Id == selected, stats.TryGetValue(t.Id, out var ts) ? ts : null);
            grid.Children.Add(c);
            Ui.FadeIn(c, 10, i++ * 40);
        }
        root.Children.Add(grid);

        // ---- extras
        root.Children.Add(Ui.Section(Loc.T("Besonderes", "Specials"), Loc.T("Versteckte Freischaltungen und die Signalbake.", "Hidden unlocks and the beacon.")));
        var extras = new AdaptiveGrid { MinItemWidth = 340, MaxColumns = 2 };
        var gold = Ui.Stack(
            Ui.Row(Ui.IconTile("#GrenadeLauncher", Ui.GoldC, 40, 18).M(0, 0, 12, 0), Ui.Stack(Ui.Text(GameText.T("golden-grenade-launcher-unlocked", "Goldener Granatwerfer", "Golden Grenade Launcher").Replace(" freigeschaltet", "").Replace(" Unlocked", ""), 15, null, FontWeights.SemiBold), Ui.Mute(Loc.T("Geheime Variante", "Secret variant"), 11))),
            Ui.SettingRow(Loc.T("Freigeschaltet", "Unlocked"), Ui.Toggle(null, w.W.Bool("GoldenGrenadeLauncherUnlocked"), v => { w.W.Set("GoldenGrenadeLauncherUnlocked", v); s.Changed(); })).M(0, 10, 0, 0),
            Ui.SettingRow(Loc.T("Enthüllung ausstehend", "Reveal pending"), Ui.Toggle(null, w.W.Bool("GoldenGrenadeLauncherRevealPending"), v => { w.W.Set("GoldenGrenadeLauncherRevealPending", v); s.Changed(); }),
                Loc.T("Spielt die Enthüllungs-Animation beim nächsten Laden ab", "Plays the reveal animation on next load")));
        extras.Children.Add(Ui.Card(gold, null, Ui.GoldC));

        var bp = w.Vec(w.W, "BeaconPosition");
        var beacon = Ui.Stack(
            Ui.Row(Ui.IconTile("#Beacon", Ui.InfoC, 40, 18).M(0, 0, 12, 0), Ui.Stack(Ui.Text(Loc.T("Signalbake", "Beacon"), 15, null, FontWeights.SemiBold), Ui.Mute(Loc.T("Platzierte Bake in der Welt", "Placed beacon in the world"), 11))),
            Ui.SettingRow(Loc.T("Bake platziert", "Beacon placed"), Ui.Toggle(null, w.W.Bool("HasBeacon"), v => { w.W.Set("HasBeacon", v); s.Changed(); })).M(0, 10, 0, 0),
            bp != null ? VecEditor(s, bp) : null);
        extras.Children.Add(Ui.Card(beacon, null, Ui.InfoC));
        root.Children.Add(extras);
        return root;
    }

    public static UIElement VecEditor(Session s, ClassNode v, string label = null)
    {
        var row = new Grid();
        string[] axes = { "X", "Y", "Z" };
        for (int i = 0; i < 3; i++)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition());
            string ax = axes[i];
            var box = Ui.Num(v.Num(ax), nv => { v.Set(ax, nv); s.Changed(); }, -100000, 100000, 3, double.NaN, 1);
            box.HorizontalAlignment = HorizontalAlignment.Stretch;
            var f = Ui.Field(ax, box);
            f.Margin = new Thickness(i == 0 ? 0 : 6, 0, i == 2 ? 0 : 6, 0);
            Grid.SetColumn(f, i);
            row.Children.Add(f);
        }
        return label == null ? row.M(0, 8, 0, 0) : Ui.Stack(Ui.Mute(label, 11).M(0, 8, 0, 6), row);
    }

    private static Border ToolCard(Session s, ToolDef t, bool unlocked, bool selected, ClassNode stats)
    {
        var w = s.W;
        var head = new Grid { Height = 96 };
        head.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(12),
            Background = Ui.Grad(Color.FromArgb(unlocked ? (byte)90 : (byte)30, t.Accent.R, t.Accent.G, t.Accent.B), Color.FromArgb(10, t.Accent.R, t.Accent.G, t.Accent.B), 30),
        });
        var bigIcon = Ui.Icon(t.Glyph, 44, Ui.B(t.Accent, unlocked ? (byte)255 : (byte)90));
        head.Children.Add(bigIcon);
        if (selected)
        {
            var chip = Ui.Chip(Loc.T("AUSGERÜSTET", "EQUIPPED"), t.Accent, "").M(10).HA(HorizontalAlignment.Left);
            chip.VerticalAlignment = VerticalAlignment.Top;
            head.Children.Add(chip);
        }
        if (!unlocked)
        {
            var lockIcon = Ui.Icon("", 14, Ui.R("TextMute")).M(12).HA(HorizontalAlignment.Right);
            lockIcon.VerticalAlignment = VerticalAlignment.Top;
            head.Children.Add(lockIcon);
        }

        var toggle = Ui.Toggle(Loc.T("Freigeschaltet", "Unlocked"), unlocked, v =>
        {
            if (!w.SetToolUnlocked(t.Id, v)) { s.Toast(Loc.T("Konnte die Werkzeugliste nicht ändern", "Could not change the tool list"), true); return; }
            s.Changed();
            s.Refresh();
        });

        var body = Ui.Stack(head,
            Ui.Text(t.Name, 16, null, FontWeights.SemiBold).M(0, 12, 0, 0),
            Ui.Dim(t.Desc, 12, true).M(0, 2, 0, 12),
            Ui.Split(toggle, selected ? null : Ui.Ghost(Loc.T("Ausrüsten", "Equip"), () => { w.SelectedTool = t.Id; s.Changed(); s.Refresh(); }, "")));

        if (stats != null)
        {
            body.Children.Add(Ui.Divider(12, 6));
            foreach (var (m, de, en) in new[] { ("CarrotsPulled", "Gezogen", "Pulled"), ("CarrotsCollected", "Gesammelt", "Collected"), ("Placements", "Platziert", "Placements") })
                if (stats.Has(m))
                    body.Children.Add(Ui.SettingRow(Loc.T(de, en), Ui.Num(stats.Num(m), v => { stats.Set(m, v); s.Changed(); }, 0, 1e15, 0, 130)));
        }
        else body.Children.Add(Ui.Mute(Loc.T("Noch keine Statistik für dieses Werkzeug.", "No statistics for this tool yet."), 11, true).M(0, 12, 0, 0));

        var card = Ui.Card(body, new Thickness(14, 14, 14, 14));
        if (selected) card.BorderBrush = Ui.B(t.Accent, 140);
        if (!unlocked) card.Opacity = 0.85;
        return card;
    }
}
