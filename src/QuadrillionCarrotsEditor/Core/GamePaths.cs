using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace QCEditor.Core;

/// <summary>Finds the Steam installation of Quadrillion Carrots and its save folder on Windows and Linux (Proton / Steam Deck).</summary>
public static class GamePaths
{
    public const string AppId = "5152560";
    public const string InstallDirName = "Quadrillion Carrots";
    public const string DataDirName = "Quadrillion_Carrots_Data";
    private static readonly string[] SaveTail = { "AppData", "LocalLow", "OWN IT SOLUTIONS", "Quadrillion Carrots" };

    public static bool IsWindows => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

    /// <summary>Steam root folders that may exist on this machine.</summary>
    public static IEnumerable<string> SteamRoots()
    {
        var list = new List<string>();
        var env = Environment.GetEnvironmentVariable("STEAM_DIR");
        if (!string.IsNullOrEmpty(env)) list.Add(env);
        if (IsWindows)
        {
            try
            {
#pragma warning disable CA1416
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
                if (key?.GetValue("SteamPath") is string sp) list.Add(sp.Replace('/', '\\'));
#pragma warning restore CA1416
            }
            catch { }
            var pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            if (!string.IsNullOrEmpty(pf86)) list.Add(Path.Combine(pf86, "Steam"));
            list.Add(@"C:\Program Files (x86)\Steam");
            list.Add(@"C:\Program Files\Steam");
        }
        else
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            list.Add(Path.Combine(home, ".steam", "steam"));
            list.Add(Path.Combine(home, ".steam", "root"));
            list.Add(Path.Combine(home, ".local", "share", "Steam"));
            list.Add(Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", ".local", "share", "Steam"));
            list.Add(Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", "data", "Steam"));
            list.Add(Path.Combine(home, "snap", "steam", "common", ".local", "share", "Steam"));
        }
        return list.Where(Directory.Exists).Select(p => Path.GetFullPath(p)).Distinct(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>All steamapps folders (main library plus the ones listed in libraryfolders.vdf).</summary>
    public static IEnumerable<string> SteamAppsFolders()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in SteamRoots())
        {
            var main = Path.Combine(root, "steamapps");
            if (Directory.Exists(main) && seen.Add(main)) yield return main;
            var vdf = Path.Combine(main, "libraryfolders.vdf");
            if (!File.Exists(vdf)) continue;
            string text; try { text = File.ReadAllText(vdf); } catch { continue; }
            foreach (Match m in Regex.Matches(text, "\"path\"\\s*\"([^\"]+)\""))
            {
                var lib = Path.Combine(m.Groups[1].Value.Replace(@"\\", @"\"), "steamapps");
                if (Directory.Exists(lib) && seen.Add(lib)) yield return lib;
            }
        }
    }

    private static bool IsDataDir(string d) => d != null && File.Exists(Path.Combine(d, "sharedassets0.assets"));

    /// <summary>The game's "Quadrillion_Carrots_Data" folder, or null. Accepts the install folder or the data folder as override.</summary>
    public static string FindDataDir(string preferred = null)
    {
        foreach (var cand in new[] { preferred, Environment.GetEnvironmentVariable("QC_GAME_DIR") })
        {
            if (string.IsNullOrWhiteSpace(cand)) continue;
            if (IsDataDir(cand)) return cand;
            var d = Path.Combine(cand, DataDirName);
            if (IsDataDir(d)) return d;
        }
        foreach (var apps in SteamAppsFolders())
        {
            var d = Path.Combine(apps, "common", InstallDirName, DataDirName);
            if (IsDataDir(d)) return d;
        }
        return null;
    }

    /// <summary>Default save folder: Windows LocalLow, or inside the Proton prefix on Linux.</summary>
    public static string DefaultSaveFolder()
    {
        var env = Environment.GetEnvironmentVariable("QC_SAVE_DIR");
        if (!string.IsNullOrEmpty(env)) return env;
        if (IsWindows)
            return Path.Combine(new[] { Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) }.Concat(SaveTail).ToArray());
        foreach (var apps in SteamAppsFolders())
        {
            var p = Path.Combine(new[] { apps, "compatdata", AppId, "pfx", "drive_c", "users", "steamuser" }.Concat(SaveTail).ToArray());
            if (Directory.Exists(p)) return p;
        }
        // best guess for the message shown when nothing was found
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(new[] { home, ".local", "share", "Steam", "steamapps", "compatdata", AppId, "pfx", "drive_c", "users", "steamuser" }.Concat(SaveTail).ToArray());
    }

    /// <summary>Folder for the editor's own data (cache, prefs).</summary>
    public static string AppDataDir(string sub)
    {
        var baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrEmpty(baseDir)) baseDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share");
        return Path.Combine(baseDir, "QuadrillionCarrotsEditor", sub);
    }

    /// <summary>Path for display only: hides the user name (home folder → %USERPROFILE% / ~).</summary>
    public static string Display(string path)
    {
        if (string.IsNullOrEmpty(path)) return path;
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrEmpty(home)) return path;
        bool win = Path.DirectorySeparatorChar == '\\';
        var cmp = win ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (path.Equals(home, cmp)) return win ? "%USERPROFILE%" : "~";
        if (path.StartsWith(home + Path.DirectorySeparatorChar, cmp))
            return (win ? "%USERPROFILE%" : "~") + path[home.Length..];
        return path;
    }
}
