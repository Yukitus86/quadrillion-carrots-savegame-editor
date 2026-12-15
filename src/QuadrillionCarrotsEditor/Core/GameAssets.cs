using System.Text;
using System.Text.RegularExpressions;
using QCEditor.Unity;

namespace QCEditor.Core;

/// <summary>
/// Map, icons and texts are read from the player's own game installation at runtime and cached locally
/// (nothing of the game is shipped with the editor). When the game cannot be found, the UI falls back to
/// its own vector icons, its own texts and a generated map.
/// </summary>
public static class GameAssets
{
    private const int CacheVersion = 3;

    public static string DataDir { get; private set; }
    public static string CacheDir { get; private set; }
    public static bool Ready { get; private set; }
    public static string Error { get; private set; }
    public static event Action Changed;

    /// <summary>Icon sprites the editor uses (names as in the game's atlases).</summary>
    public static readonly string[] IconNames =
    {
        "AirStrike", "Arrival Speed", "Beacon", "Boomerang", "Carrot", "CarrotPrice", "Coin", "DiggingLength", "DiggingWidth", "Drag Power",
        "Fly Speed", "Fountain", "GrenadeLauncher", "Hand", "HarvestRate", "Highlight", "HoldToHarvest", "Inventory", "Jump", "Key", "Lock",
        "Luck", "Mandragora", "MaxDamage", "MaxInteract", "MaxPickup", "Number of Robots", "Pitchfork", "Player", "Propeller", "Radius",
        "Rake Pickup Count", "Rake", "Reach", "Robot Collector", "Robot Hauler", "Robot Plucker", "SellPoints", "ShowCooldown", "Sprint",
        "Strike Length", "Throw Distance", "Throw Rate", "Toss_0", "UltimatePoint", "Vacuum", "Work Speed", "Income icon", "Marker_Player",
        "Field bonus check earned", "Map layer icon", "MapLayer_Normal", "Vector carrot",
    };

    /// <summary>Zone GUID → fog texture name (WorldMapArt_Surface / _Cave in the game files).</summary>
    public static readonly Dictionary<string, string> FogTextures = new()
    {
        ["712e0d2d5e54458fb8961b88a0039343"] = "Zone_TerracedHills",
        ["596bd3d0afef4e71a45b41818db918c5"] = "Zone_TheGreatGate",
        ["de80770ce82f48c19df7b3b296560ced"] = "Zone_SkylightField",
        ["b55b003c0cbd4c90818e22be9f0ef045"] = "Zone_TheClearing",
        ["d98e29eb17be4efc98cec007f8597d00"] = "Zone_TheMaze",
        ["ed87d6daa59f4a8a870d28ae5a067890"] = "Zone_TheMesas",
        ["5636a5e7c3e74b63b5ccec55ccfddb69"] = "Zone_Barn",
        ["c88a857da3344138ab2fafd65379e908"] = "Zone_Bonus",
        ["f5a7c144d8c3478e9d256044c2208c3c"] = "Map_Cave",
        ["51398e3dce9d42acab29a1ca027edefd"] = "Zone_ForgottenIsland",
    };

    public static string IconPath(string name) => !Ready ? null
        : Existing(Path.Combine(CacheDir, "icons", Safe(name) + ".png"))
          ?? (name == "Map layer icon" ? Existing(Path.Combine(CacheDir, "icons", "MapLayer_Normal.png")) : null); // sprite renamed in the Dec 12 2026 update
    public static string MapPath(MapLayer l) => Ready ? Existing(Path.Combine(CacheDir, "map", l switch { MapLayer.Cave => "cave.png", MapLayer.Island => "island.png", _ => "surface.png" })) : null;
    public static string FogPath(string zoneGuid) => Ready ? Existing(Path.Combine(CacheDir, "map", "zone_" + zoneGuid + ".png")) : null;
    public static string TextsPath => Ready ? Existing(Path.Combine(CacheDir, "loc.tsv")) : null;

    private static string Existing(string p) => File.Exists(p) ? p : null;
    private static string Safe(string s) => Regex.Replace(s, @"[^A-Za-z0-9_\-]", "_");

    /// <summary>Finds the game and makes sure the cache exists. Safe to call on a background thread.</summary>
    public static void Load(string preferredGameDir = null)
    {
        Ready = false; Error = null;
        try
        {
            DataDir = GamePaths.FindDataDir(preferredGameDir);
            if (DataDir == null) { Error = "game-not-found"; return; }
            var build = ReadBuildGuid(DataDir);
            CacheDir = GamePaths.AppDataDir(Path.Combine("GameCache", $"v{CacheVersion}-{build}"));
            var marker = Path.Combine(CacheDir, "complete.txt");
            if (!File.Exists(marker))
            {
                if (Directory.Exists(CacheDir)) Directory.Delete(CacheDir, true);
                Extract(DataDir, CacheDir);
                File.WriteAllText(marker, DateTime.Now.ToString("O"));
            }
            Ready = true;
        }
        catch (Exception ex) { Error = ex.Message; Ready = false; }
        finally { Changed?.Invoke(); }
    }

    private static string ReadBuildGuid(string dataDir)
    {
        try
        {
            var m = Regex.Match(File.ReadAllText(Path.Combine(dataDir, "boot.config")), @"build-guid=([0-9a-fA-F]+)");
            if (m.Success) return m.Groups[1].Value;
        }
        catch { }
        return new FileInfo(Path.Combine(dataDir, "sharedassets0.assets")).Length.ToString();
    }

    // ------------------------------------------------------------------ extraction

    private static void Extract(string dataDir, string cache)
    {
        Directory.CreateDirectory(cache);
        ExtractIcons(dataDir, Path.Combine(cache, "icons"));
        ExtractMaps(dataDir, Path.Combine(cache, "map"));
        try { ExtractTexts(dataDir, Path.Combine(cache, "loc.tsv")); } catch { /* texts are optional */ }
    }

    private static void ExtractIcons(string dataDir, string outDir)
    {
        Directory.CreateDirectory(outDir);
        var want = new HashSet<string>(IconNames);
        var files = new[] { "sharedassets0.assets", "sharedassets1.assets" }.Select(f => Path.Combine(dataDir, f)).Where(File.Exists).Select(f => new SerializedFile(f)).ToList();
        var atlases = files.SelectMany(f => f.Objects.Where(o => o.ClassId == 687078895)).Select(o => (o, d: o.Data)).ToList();
        var textures = new Dictionary<(string, long), Rgba>();
        foreach (var sf in files)
            foreach (var o in sf.Objects.Where(o => o.ClassId == 213))
            {
                var d = o.Data; var r = new BinReader(d); string name;
                try { name = r.Str(); } catch { continue; }
                if (!want.Remove(name)) continue;
                int b = r.P;
                if (b + 80 > d.Length) continue;
                var key = d.AsSpan(b + 56, 24).ToArray();
                foreach (var (ao, ad) in atlases)
                {
                    int idx = ad.AsSpan().IndexOf(key);
                    if (idx < 0) continue;
                    int p = idx + 24;
                    int file = BitConverter.ToInt32(ad, p); long pid = BitConverter.ToInt64(ad, p + 4);
                    if (file < 0 || file > ao.F.Externals.Count) continue;
                    float x = BitConverter.ToSingle(ad, p + 24), y = BitConverter.ToSingle(ad, p + 28), w = BitConverter.ToSingle(ad, p + 32), h = BitConverter.ToSingle(ad, p + 36);
                    var tf = file == 0 ? ao.F : files.FirstOrDefault(f => Path.GetFileName(f.Path) == Path.GetFileName(ao.F.Externals[file - 1]));
                    var tobj = tf?.Objects.FirstOrDefault(q => q.PathId == pid);
                    if (tobj == null) continue;
                    var k = (tf.Path, pid);
                    if (!textures.TryGetValue(k, out var img)) textures[k] = img = Textures.Load(tobj, dataDir);
                    int iw = (int)Math.Round(w), ih = (int)Math.Round(h), ix = (int)Math.Round(x), iy = img.H - (int)Math.Round(y) - ih;
                    var crop = img.Crop(ix, iy, iw, ih);
                    if (crop.W > 160) crop = crop.Downscale(2);
                    Png.Save(crop, Path.Combine(outDir, Safe(name) + ".png"));
                    break;
                }
            }
    }

    private static void ExtractMaps(string dataDir, string outDir)
    {
        Directory.CreateDirectory(outDir);
        var path = Path.Combine(dataDir, "sharedassets3.assets");
        if (!File.Exists(path)) return;
        var sf = new SerializedFile(path);
        var fogNames = FogTextures.ToDictionary(kv => kv.Value, kv => kv.Key);
        foreach (var o in sf.Objects.Where(o => o.ClassId == 28))
        {
            var name = SerializedFile.NameOf(o);
            if (name != "Map_0_0" && !fogNames.ContainsKey(name)) continue;
            var t = Textures.Header(o);
            try
            {
                if (name == "Map_0_0")
                {
                    if (t.W == MapData.SurfaceW && t.H == MapData.SurfaceH) Png.Save(Textures.Load(o, dataDir), Path.Combine(outDir, "surface.png"));
                    else if (t.W == MapData.CaveW && t.H == MapData.CaveH) Png.Save(Textures.Load(o, dataDir), Path.Combine(outDir, "cave.png"));
                    else if (t.W == MapData.IslandW && t.H == MapData.IslandH) Png.Save(Textures.Load(o, dataDir), Path.Combine(outDir, "island.png"));
                }
                else if (t.W >= 1024)
                    Png.Save(Textures.Load(o, dataDir).Downscale(2), Path.Combine(outDir, "zone_" + fogNames[name] + ".png"));
            }
            catch { /* single texture failed – the map still works without it */ }
        }
    }

    private static void ExtractTexts(string dataDir, string outFile)
    {
        var aa = Path.Combine(dataDir, "StreamingAssets", "aa");
        var dir = Directory.Exists(aa) ? Directory.GetDirectories(aa).FirstOrDefault(d => Directory.GetFiles(d, "*.bundle").Length > 0) : null;
        if (dir == null) return;
        Dictionary<long, string> Load(string pat)
        {
            var r = new Dictionary<long, string>();
            foreach (var fn in Directory.GetFiles(dir, "*.bundle").Where(f => Path.GetFileName(f).Contains(pat)))
                foreach (var (_, data) in AssetBundle.Open(fn))
                    foreach (var kv in AssetBundle.ScanStrings(data)) r.TryAdd(kv.Key, kv.Value);
            return r;
        }
        var keys = Load("shared_assets"); var de = Load("german"); var en = Load("english");
        var sb = new StringBuilder();
        foreach (var (id, k) in keys.OrderBy(k => k.Value, StringComparer.Ordinal))
            if (de.ContainsKey(id) || en.ContainsKey(id))
                sb.Append(k).Append('\t').Append((en.GetValueOrDefault(id) ?? "").Replace("\n", "\\n")).Append('\t').Append((de.GetValueOrDefault(id) ?? "").Replace("\n", "\\n")).Append('\n');
        File.WriteAllText(outFile, sb.ToString());
    }
}
