using System.Diagnostics;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using QCEditor.Nrbf;

namespace QCEditor.Core;

/// <summary>The three files of a Quadrillion Carrots profile: World.bin (BinaryFormatter), Settings.u.json, Achievements.u.json.</summary>
public sealed class SaveSet
{
    public static string DefaultFolder => GamePaths.DefaultSaveFolder();

    public string Folder { get; }
    public string WorldPath => Path.Combine(Folder, "Game", "World.bin");
    public string SettingsPath => Path.Combine(Folder, "Game", "Settings.u.json");
    public string AchievementsPath => Path.Combine(Folder, "Platform", "Achievements.u.json");
    public string BackupRoot => Path.Combine(Folder, "EditorBackups");

    public World World { get; private set; }
    public JsonNode Settings { get; private set; }
    public JsonNode Achievements { get; private set; }
    public DateTime LoadedAt { get; private set; }

    public bool Dirty { get; private set; }
    public event Action DirtyChanged;

    public SaveSet(string folder) { Folder = folder; }

    /// <summary>Accepts the profile folder itself, its Game/Platform sub folder or any of the save files.</summary>
    public static string NormalizeFolder(string path)
    {
        if (File.Exists(path)) path = Path.GetDirectoryName(path)!;
        var name = Path.GetFileName(path.TrimEnd('\\', '/'));
        if (name.Equals("Game", StringComparison.OrdinalIgnoreCase) || name.Equals("Platform", StringComparison.OrdinalIgnoreCase))
            path = Path.GetDirectoryName(path.TrimEnd('\\', '/'))!;
        return path;
    }

    public void Load()
    {
        World = File.Exists(WorldPath) ? new World(NrbfReader.Read(File.ReadAllBytes(WorldPath))) : null;
        Settings = File.Exists(SettingsPath) ? JsonNode.Parse(File.ReadAllText(SettingsPath)) : null;
        Achievements = File.Exists(AchievementsPath) ? JsonNode.Parse(File.ReadAllText(AchievementsPath)) : null;
        if (World == null && Settings == null && Achievements == null)
            throw new FileNotFoundException(Loc.T("Kein Spielstand in diesem Ordner gefunden.", "No savegame found in this folder."), WorldPath);
        LoadedAt = DateTime.Now;
        SetDirty(false);
    }

    public void MarkDirty() => SetDirty(true);

    private void SetDirty(bool d)
    {
        if (Dirty == d) return;
        Dirty = d;
        DirtyChanged?.Invoke();
    }

    private static readonly JsonSerializerOptions JsonOut = new()
    {
        WriteIndented = true,
        IndentSize = 4,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public string Save()
    {
        string backup = CreateBackup();
        if (World != null)
        {
            var bytes = NrbfWriter.Write(World.Doc);
            NrbfReader.Read(bytes); // sanity: must parse again before it touches the disk
            WriteAtomic(WorldPath, bytes);
        }
        if (Settings != null) WriteAtomic(SettingsPath, System.Text.Encoding.UTF8.GetBytes(Settings.ToJsonString(JsonOut)));
        if (Achievements != null) WriteAtomic(AchievementsPath, System.Text.Encoding.UTF8.GetBytes(Achievements.ToJsonString(JsonOut)));
        SetDirty(false);
        return backup;
    }

    private static void WriteAtomic(string path, byte[] data)
    {
        var tmp = path + ".qcedit.tmp";
        File.WriteAllBytes(tmp, data);
        File.Move(tmp, path, true);
    }

    // ---------------- backups ----------------

    public string CreateBackup(string tag = "")
    {
        var dir = Path.Combine(BackupRoot, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + tag);
        Directory.CreateDirectory(dir);
        foreach (var f in new[] { WorldPath, SettingsPath, AchievementsPath })
            if (File.Exists(f)) File.Copy(f, Path.Combine(dir, Path.GetFileName(f)), true);
        PruneBackups(40);
        return dir;
    }

    public IEnumerable<DirectoryInfo> Backups()
        => Directory.Exists(BackupRoot)
            ? new DirectoryInfo(BackupRoot).GetDirectories().OrderByDescending(d => d.Name)
            : Enumerable.Empty<DirectoryInfo>();

    private void PruneBackups(int keep)
    {
        foreach (var d in Backups().Skip(keep))
            try { d.Delete(true); } catch { /* locked: keep it */ }
    }

    public void RestoreBackup(DirectoryInfo dir)
    {
        CreateBackup("_vor-Wiederherstellung");
        foreach (var (src, dst) in new[] { ("World.bin", WorldPath), ("Settings.u.json", SettingsPath), ("Achievements.u.json", AchievementsPath) })
        {
            var f = Path.Combine(dir.FullName, src);
            if (File.Exists(f)) File.Copy(f, dst, true);
        }
        Load();
    }

    public static bool GameRunning()
    {
        try { return Process.GetProcesses().Any(p => { try { return p.ProcessName.StartsWith("Quadrillion_Car", StringComparison.OrdinalIgnoreCase); } catch { return false; } }); }
        catch { return false; }
    }
}
