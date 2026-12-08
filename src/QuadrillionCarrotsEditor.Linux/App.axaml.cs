using System.Text.Json;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace QCEditor;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        Core.Loc.Set(Prefs.Current.Language != "de");
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow();
        base.OnFrameworkInitializationCompleted();
    }
}

/// <summary>Editor preferences in ~/.config/QuadrillionCarrotsEditor/prefs.json.</summary>
public sealed class Prefs
{
    public string Language { get; set; } = "en";
    public string LastFolder { get; set; }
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
