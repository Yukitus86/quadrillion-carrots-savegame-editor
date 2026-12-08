using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using QCEditor.Core;

namespace QCEditor.UI.Pages;

public sealed class BackupsPage : PageBase
{
    public override string Glyph => "";
    public override string Title => Loc.T("Backups & Info", "Backups & info");
    public override string Subtitle => Loc.T("Vor jedem Speichern wird automatisch ein Backup angelegt (die letzten 40 bleiben erhalten).",
                                             "A backup is created automatically before every save (the last 40 are kept).");
    public override int Needs => -1;

    public override UIElement Build(Session s)
    {
        var root = new StackPanel();
        if (s?.Save == null)
        {
            root.Children.Add(Ui.Card(Ui.Dim(Loc.T("Lade zuerst einen Spielstand.", "Load a savegame first."), 13)).M(0, 14, 0, 0));
            root.Children.Add(GameCard()); root.Children.Add(AboutCard());
            return root;
        }
        var save = s.Save;
        var backups = save.Backups().ToList();

        root.Children.Add(Ui.Card(Ui.Split(
            Ui.Row(Ui.IconTile("", Ui.InfoC, 44, 20).M(0, 0, 14, 0),
                   Ui.Stack(Ui.Text(GamePaths.Display(save.BackupRoot), 13.5, null, null, true), Ui.Mute(Loc.T($"{backups.Count} Backups vorhanden", $"{backups.Count} backups available"), 11.5))),
            Ui.Row(Ui.Btn(Loc.T("Jetzt sichern", "Back up now"), () => { save.CreateBackup("_manuell"); s.Toast(Loc.T("Backup erstellt", "Backup created")); s.Refresh(); }, "").M(0, 0, 8, 0),
                   Ui.Ghost(Loc.T("Ordner öffnen", "Open folder"), () => { Directory.CreateDirectory(save.BackupRoot); Process.Start("explorer.exe", save.BackupRoot); }, ""))),
            new Thickness(18), Ui.InfoC).M(0, 14, 0, 0));

        root.Children.Add(Ui.Section(Loc.T("Wiederherstellen", "Restore"), Loc.T("Stellt alle drei Dateien eines Backups wieder her. Der aktuelle Stand wird vorher selbst gesichert.",
                                                                              "Restores all three files of a backup. The current state is backed up first.")));
        if (backups.Count == 0) root.Children.Add(Ui.Card(Ui.Mute(Loc.T("Noch keine Backups – sie entstehen beim ersten Speichern.", "No backups yet – they appear with your first save."), 12)));
        var list = new StackPanel();
        foreach (var b in backups)
        {
            var files = b.GetFiles();
            long size = files.Sum(f => f.Length);
            string label = b.Name;
            if (DateTime.TryParseExact(b.Name.Length >= 19 ? b.Name[..19] : b.Name, "yyyy-MM-dd_HH-mm-ss", null, System.Globalization.DateTimeStyles.None, out var dt))
                label = dt.ToString(Loc.En ? "MMM d, yyyy · HH:mm:ss" : "dd.MM.yyyy · HH:mm:ss", Loc.Cur) + (b.Name.Length > 19 ? "  " + b.Name[19..].Replace("_", " ").Trim() : "");
            var row = Ui.Card(Ui.Split(
                Ui.Row(Ui.Icon("", 16, Ui.R("TextDim")).M(0, 0, 14, 0),
                       Ui.Stack(Ui.Text(label, 13.5), Ui.Mute(string.Join(" · ", files.Select(f => f.Name)) + "  ·  " + Loc.N(size / 1024.0) + " KB", 11))),
                Ui.Row(Ui.Ghost("", () => Process.Start("explorer.exe", b.FullName), "", Loc.T("Im Explorer zeigen", "Show in Explorer")),
                       Ui.Btn(Loc.T("Wiederherstellen", "Restore"), () =>
                       {
                           Ui.Confirm(Loc.T("Backup wiederherstellen?", "Restore backup?"),
                               Loc.T("Der Spielstand wird durch dieses Backup ersetzt. Ungespeicherte Änderungen gehen verloren.", "The savegame will be replaced by this backup. Unsaved changes are lost."),
                               Loc.T("Wiederherstellen", "Restore"), () =>
                               {
                                   try { save.RestoreBackup(b); s.Toast(Loc.T("Backup wiederhergestellt", "Backup restored")); }
                                   catch (Exception ex) { s.Toast(ex.Message, true); }
                                   s.Refresh();
                               });
                       }, ""))), new Thickness(16, 12, 16, 12));
            list.Children.Add(row.M(0, 0, 0, 8));
        }
        root.Children.Add(list);
        root.Children.Add(GameCard());
        root.Children.Add(AboutCard());
        return root;
    }

    /// <summary>Where map, icons and texts come from (the player's own installation).</summary>
    private static UIElement GameCard()
    {
        bool ok = GameAssets.Ready;
        var c = ok ? Ui.LeafC : Ui.AccentC;
        var status = ok
            ? Loc.T("Karte, Icons und Texte werden aus deiner Spielinstallation gelesen:", "Map, icons and texts are read from your game installation:")
            : Loc.T("Spiel nicht gefunden – der Editor nutzt eigene Icons und eine selbst generierte Karte. Alles Bearbeiten funktioniert trotzdem.",
                    "Game not found – the editor uses its own icons and a generated map. All editing still works.");
        var body = Ui.Stack(
            Ui.Split(Ui.Row(Ui.IconTile(ok ? "" : "", c, 44, 20).M(0, 0, 14, 0),
                            Ui.Stack(Ui.Text(Loc.T("Spielgrafiken", "Game graphics"), 15, null, FontWeights.SemiBold), Ui.Dim(status, 12, true))),
                     Ui.Row(Ui.Btn(Loc.T("Spielordner wählen…", "Choose game folder…"), () => Ui.Host?.ChooseGameFolder(), ""))),
            ok ? Ui.Mute(GamePaths.Display(GameAssets.DataDir), 11).M(58, 6, 0, 0) : null,
            Ui.Mute(Loc.T("Der Editor enthält selbst keine Spieldateien – sie bleiben auf deinem PC und werden nur lokal zwischengespeichert.",
                          "The editor ships no game files – they stay on your PC and are only cached locally."), 11, true).M(58, 6, 0, 0));
        return Ui.Card(body, new Thickness(18), c).M(0, 26, 0, 0);
    }

    private static UIElement AboutCard()
    {
        var body = Ui.Stack(
            Ui.Display("QUADRILLION CARROTS SAVEGAME EDITOR", 18),
            Ui.Row(Ui.Chip(Loc.T("Release-Version 1.0", "Release version 1.0"), Ui.AccentC, "").M(0, 0, 8, 0),
                   Ui.Chip(Loc.T("Fan-Tool · Open Source", "Fan tool · open source"), Ui.Hex("#3FE0FF"), "")).M(0, 8, 0, 4),
            Ui.Dim(Loc.T("Fan-Tool, nicht mit OWN IT SOLUTIONS verbunden. Karte, Icons und Texte liest es zur Laufzeit aus deiner eigenen Spielinstallation.",
                          "Fan tool, not affiliated with OWN IT SOLUTIONS. It reads map, icons and texts from your own game installation at runtime."), 12.5, true).M(0, 6, 0, 0),
            Ui.Dim(Loc.T("Liest und schreibt World.bin (.NET BinaryFormatter / MS-NRBF) verlustfrei – unveränderte Bytes bleiben exakt erhalten.",
                          "Reads and writes World.bin (.NET BinaryFormatter / MS-NRBF) losslessly – untouched bytes stay exactly the same."), 12.5, true).M(0, 6, 0, 12),
            Ui.SettingRow(Loc.T("Tastenkürzel", "Shortcuts"), Ui.Mute(Loc.T("Strg+S speichern  ·  F5 neu laden", "Ctrl+S save  ·  F5 reload"), 12)),
            Ui.SettingRow(Loc.T("Tipp", "Tip"), Ui.Mute(Loc.T("Spiel vor dem Speichern schließen – es überschreibt den Stand beim Beenden.", "Close the game before saving – it overwrites the save on exit."), 12, true).W(380)),
            Ui.SettingRow("Steam Cloud", Ui.Mute(Loc.T("Bei Konflikten die lokale Version behalten.", "On conflicts keep the local version."), 12)));
        return Ui.Card(body, new Thickness(22)).M(0, 26, 0, 0);
    }
}
