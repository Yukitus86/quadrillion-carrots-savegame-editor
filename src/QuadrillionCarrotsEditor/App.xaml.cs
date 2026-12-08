using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;

namespace QCEditor;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnError;
        Core.Loc.Set(Prefs.Current.Language != "de");
        var w = new MainWindow();
        MainWindow = w;
        w.Show();
    }

    private void OnError(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        if (MainWindow is MainWindow mw) mw.Toast(Core.Loc.T("Fehler: ", "Error: ") + e.Exception.Message, true);
        else MessageBox.Show(e.Exception.ToString(), "Quadrillion Carrots Editor");
    }
}

/// <summary>Editor preferences in %AppData%\QuadrillionCarrotsEditor\prefs.json.</summary>
public sealed class Prefs
{
    /// <summary>"en" (default, main language) or "de". Replaces the old bool "English" so older prefs files start in English.</summary>
    public string Language { get; set; } = "en";
    public string LastFolder { get; set; }
    /// <summary>Game install folder picked by the user (empty = find automatically).</summary>
    public string GameDir { get; set; }
    public bool Maximized { get; set; }

    private static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "QuadrillionCarrotsEditor", "prefs.json");

    private static Prefs _cur;
    public static Prefs Current => _cur ??= LoadPrefs();

    private static Prefs LoadPrefs()
    {
        try { if (File.Exists(FilePath)) return JsonSerializer.Deserialize<Prefs>(File.ReadAllText(FilePath)) ?? new(); }
        catch { }
        return new Prefs();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }
}
