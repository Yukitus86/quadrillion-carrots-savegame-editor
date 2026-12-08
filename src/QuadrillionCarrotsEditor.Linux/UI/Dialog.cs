using Avalonia.Threading;
using QCEditor.Core;

namespace QCEditor.UI;

/// <summary>Dark, borderless modal dialog.</summary>
public static class Dialog
{
    public static Window Owner { get; set; }

    public static async Task<bool> Ask(string title, string message, string confirm)
        => await Choice(title, message, confirm, Loc.T("Abbrechen", "Cancel")) == 0;

    /// <summary>Index of the clicked button (0 = primary) or -1 when dismissed.</summary>
    public static async Task<int> Choice(string title, string message, params string[] buttons)
    {
        int result = -1;
        var w = new Window
        {
            SystemDecorations = SystemDecorations.None,
            Background = Brushes.Transparent,
            TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent },
            CanResize = false,
            SizeToContent = SizeToContent.WidthAndHeight,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
        };
        var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 22, 0, 0) };
        for (int i = buttons.Length - 1; i >= 0; i--)
        {
            int idx = i;
            var b = i == 0 ? Ui.Accent(buttons[i], () => { result = idx; w.Close(); }) : Ui.Btn(buttons[i], () => { result = idx; w.Close(); });
            b.Margin = new Thickness(8, 0, 0, 0);
            b.MinWidth = 96;
            btnRow.Children.Add(b);
        }
        var body = Ui.Stack(
            Ui.Row(Ui.IconTile("", Ui.AccentC, 36, 16).M(0, 0, 14, 0), Ui.Display(title, 18)),
            Ui.Text(message, 13.5, Ui.R("TextDim"), null, true).M(50, 10, 0, 0),
            btnRow);
        var card = new Border
        {
            Background = Ui.B(Ui.Hex("#101722")),
            BorderBrush = Ui.B(Ui.Hex("#25344A")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(24, 22, 24, 20),
            Margin = new Thickness(24),
            MaxWidth = 520,
            MinWidth = 400,
            Child = body,
            BoxShadow = BoxShadows.Parse("0 6 30 0 #99000000"),
        };
        card.PointerPressed += (_, e) => { if (e.GetCurrentPoint(card).Properties.IsLeftButtonPressed) w.BeginMoveDrag(e); };
        w.Content = card;
        w.KeyDown += (_, e) => { if (e.Key == Key.Escape) w.Close(); if (e.Key == Key.Enter) { result = 0; w.Close(); } };
        if (Owner != null) await w.ShowDialog(Owner); else { var tcs = new TaskCompletionSource(); w.Closed += (_, _) => tcs.SetResult(); w.Show(); await tcs.Task; }
        return result;
    }
}
