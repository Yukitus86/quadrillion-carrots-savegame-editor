using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using QCEditor.Core;

namespace QCEditor.UI.Pages;

public sealed class AchievementsPage : PageBase
{
    public override string Glyph => "";
    public override string Title => Loc.T("Erfolge", "Achievements");
    public override string Subtitle => Loc.T("Lokaler Erfolgsfortschritt (Achievements.u.json). Klick auf eine Plakette schaltet sie um.",
                                             "Local achievement progress (Achievements.u.json). Click a badge to toggle it.");
    public override int Needs => 2;

    public override UIElement Build(Session s)
    {
        var root = new StackPanel();
        var list = Actions.AchievementEntries(s).ToList();
        int done = list.Count(a => (a["Progress"]?.GetValue<int>() ?? 0) > 0);

        var ringCenter = Ui.Stack(Ui.Display($"{done}", 26).HA(HorizontalAlignment.Center), Ui.Mute(Loc.T($"von {list.Count}", $"of {list.Count}"), 11).HA(HorizontalAlignment.Center));
        ringCenter.VerticalAlignment = VerticalAlignment.Center;
        var head = Ui.Card(Ui.Split(
            Ui.Stack(Ui.Display(Loc.T("Trophäenschrank", "Trophy cabinet"), 22),
                     Ui.Dim(Loc.T("Hinweis: Steam-Erfolge werden vom Spiel selbst gemeldet – ob sie aus dieser Datei übernommen werden, entscheidet das Spiel.",
                                  "Note: Steam achievements are reported by the game itself – whether it picks them up from this file is up to the game."), 12, true).M(0, 4, 0, 14),
                     Ui.Row(Ui.Accent(Loc.T("Alle freischalten", "Unlock all"), () => { Actions.SetAllAchievements(s, true); s.Refresh(); }, "").M(0, 0, 8, 0),
                            Ui.Btn(Loc.T("Alle sperren", "Lock all"), () => { Actions.SetAllAchievements(s, false); s.Refresh(); }, ""))),
            Ui.Ring(list.Count == 0 ? 0 : (double)done / list.Count, 120, Ui.GoldC, ringCenter), 24), new Thickness(24, 20, 24, 20), Ui.GoldC);
        root.Children.Add(head.M(0, 14, 0, 18));

        var grid = new AdaptiveGrid { MinItemWidth = 250, Gap = 12 };
        int i = 0;
        foreach (var a in list)
        {
            var b = Badge(s, a);
            grid.Children.Add(b);
            Ui.FadeIn(b, 8, Math.Min(i++ * 20, 500));
        }
        root.Children.Add(grid);
        return root;
    }

    private static Border Badge(Session s, JsonObject a)
    {
        string uid = a["UID"]?.GetValue<string>() ?? "?";
        var host = new Border().Hand();
        void Paint()
        {
            int p = a["Progress"]?.GetValue<int>() ?? 0;
            bool on = p > 0;
            var c = on ? Ui.GoldC : Ui.Hex("#45618A");
            var medal = new Grid { Width = 48, Height = 48 };
            medal.Children.Add(new System.Windows.Shapes.Ellipse
            {
                Fill = on ? Ui.Radial(Ui.Hex("#FFE58A"), Ui.Hex("#E0A020")) : Ui.B(Ui.Hex("#1A2333")),
                Stroke = Ui.B(c, 160),
                StrokeThickness = 2,
            });
            medal.Children.Add(Ui.Icon(on ? "" : "", 20, on ? Ui.B(Ui.Hex("#5A3A00")) : Ui.R("TextMute")));
            var body = Ui.Row(medal.M(0, 0, 14, 0),
                Ui.Stack(Ui.Text(GameData.AchievementTitle(uid), 13.5, on ? Ui.R("Text") : Ui.R("TextDim"), FontWeights.SemiBold, true),
                         Ui.Mute(on ? Loc.T("Freigeschaltet", "Unlocked") + (p > 1 ? $" · {p}" : "") : Loc.T("Gesperrt", "Locked"), 11)));
            ((StackPanel)body.Children[1]).MaxWidth = 170;
            var card = Ui.Card(body, new Thickness(14, 12, 14, 12));
            if (on)
            {
                card.BorderBrush = Ui.B(Ui.GoldC, 90);
                card.Background = Ui.Grad(Ui.Hex("#2A2414"), Ui.Hex("#0E131C"), 0);
            }
            card.Tip(uid);
            host.Child = card;
        }
        Paint();
        Ui.OnClick(host, () =>
        {
            int p = a["Progress"]?.GetValue<int>() ?? 0;
            a["Progress"] = p > 0 ? 0 : 1;
            Paint();
            s.Changed();
        });
        return host;
    }
}
