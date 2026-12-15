using System.Globalization;

namespace QCEditor.Core;

public enum MapLayer { Surface, Cave, Island }

public enum MapKind { Field, SellPoint, Chest, CoinPile, Target, Collectable, KeyPillar, Gate, GreatGate, Fountain, TeleportStone, ChainStone, Elevator, Hatch, Safe, EnergyBall, Prop, Robot, Raft, Boss, Other }

public sealed record MapObject(string Guid, string Path, double X, double Y, double Z, MapKind Kind)
{
    public string Name => Path.Split('/').Last();
    public string Area => Path.Contains('/') ? Path.Split('/')[0] : "";
}

public sealed record MapZone(string Guid, MapLayer Layer, string NameKey, string NameEn, string NameDe = null);

/// <summary>UI-neutral geometry (Core is shared by the WPF and the Avalonia build).</summary>
public readonly record struct MRect(double X, double Y, double Width, double Height);
public readonly record struct MPoint(double X, double Y);
public readonly record struct MSize(double Width, double Height);

/// <summary>
/// World ↔ map-image geometry and the static object list, both taken from the game files
/// (WorldMapData_Surface / _Cave / _ForgottenIsland and the transforms of the level3 scene).
/// </summary>
public static class MapData
{
    // world rect (x, z, width, depth) the map textures cover – WorldMapData._worldBounds
    public static readonly MRect SurfaceBounds = new(-19.28, 20.145, 697.774, 426.503);
    public static readonly MRect CaveBounds = new(104.056, 167.949, 215.317, 192.584);
    public const int SurfaceW = 2048, SurfaceH = 1252, CaveW = 2048, CaveH = 1832;
    // Forgotten Island: added with the Dec 12 2026 game update
    public static readonly MRect IslandBounds = new(117.615, 446.791, 516.146, 519.484);
    public const int IslandW = 2035, IslandH = 2048;

    // WorldMapData_Cave._captureVolume: centre (211.714, -13.792, 264.241), extents (107.659, 8.643, 96.292)
    public static MapLayer LayerOf(double x, double y, double z)
        => y < -4.5 && Math.Abs(x - 211.714) <= 108.5 && Math.Abs(z - 264.241) <= 97.5 ? MapLayer.Cave
         : z > IslandBounds.Y ? MapLayer.Island : MapLayer.Surface; // the island map starts where the surface map ends

    public static MRect Bounds(MapLayer l) => l switch { MapLayer.Cave => CaveBounds, MapLayer.Island => IslandBounds, _ => SurfaceBounds };
    public static MSize ImageSize(MapLayer l) => l switch { MapLayer.Cave => new MSize(CaveW, CaveH), MapLayer.Island => new MSize(IslandW, IslandH), _ => new MSize(SurfaceW, SurfaceH) };

    /// <summary>Layers with their display names, in menu order.</summary>
    public static (MapLayer Layer, string Name)[] Layers => new[] { MapLayer.Surface, MapLayer.Cave, MapLayer.Island }.Select(l => (l, LayerName(l))).ToArray();

    public static string LayerName(MapLayer l) => l switch
    {
        MapLayer.Cave => GameText.T("zone.cave.name", "Höhle", "Cave"),
        MapLayer.Island => GameText.T("zone.forgotten-island.name", "Vergessene Insel", "Forgotten Island"),
        _ => Loc.T("Oberfläche", "Surface"),
    };

    /// <summary>World position → pixel on the layer's map image.</summary>
    public static MPoint ToPixel(MapLayer l, double x, double z)
    {
        var b = Bounds(l); var s = ImageSize(l);
        return new MPoint((x - b.X) / b.Width * s.Width, (1 - (z - b.Y) / b.Height) * s.Height);
    }

    /// <summary>Pixel → world X/Z.</summary>
    public static (double X, double Z) ToWorld(MapLayer l, MPoint p)
    {
        var b = Bounds(l); var s = ImageSize(l);
        return (b.X + p.X / s.Width * b.Width, b.Y + (1 - p.Y / s.Height) * b.Height);
    }

    public static readonly MapZone[] Zones =
    {
        new("d98e29eb17be4efc98cec007f8597d00", MapLayer.Surface, "zone.the-maze.name", "The Maze", "Labyrinth"),
        new("596bd3d0afef4e71a45b41818db918c5", MapLayer.Surface, "zone.the-grate-gate.name", "The Great Gate", "Großes Tor"),
        new("b55b003c0cbd4c90818e22be9f0ef045", MapLayer.Surface, "zone.the-clearing.name", "The Clearing", "Lichtung"),
        new("712e0d2d5e54458fb8961b88a0039343", MapLayer.Surface, "zone.terraced-hills.name", "Terraced Hills", "Terrassen"),
        new("de80770ce82f48c19df7b3b296560ced", MapLayer.Surface, "zone.skylight-field.name", "Skylight Field", "Sonnenfeld"),
        new("5636a5e7c3e74b63b5ccec55ccfddb69", MapLayer.Surface, "zone.barn.name", "Barn", "Scheune"),
        new("c88a857da3344138ab2fafd65379e908", MapLayer.Surface, "zone.hidden-pass.name", "Hidden Pass", "Geheimer Durchgang"),
        new("ed87d6daa59f4a8a870d28ae5a067890", MapLayer.Surface, "zone.leaping-heights.name", "The Mesas", "Die Tafelberge"),
        new("f5a7c144d8c3478e9d256044c2208c3c", MapLayer.Cave, "zone.cave.name", "Cave", "Höhle"),
        new("51398e3dce9d42acab29a1ca027edefd", MapLayer.Island, "zone.forgotten-island.name", "Forgotten Island", "Vergessene Insel"),
    };

    /// <summary>Key the game uses in RevealedMapZones.</summary>
    public static string RevealKey(MapZone z) => $"Scene 2/{z.Layer switch { MapLayer.Cave => "Cave", MapLayer.Island => "Forgotten Island", _ => "Surface" }}/{z.Guid}";

    private static List<MapObject> _objects;
    public static IReadOnlyList<MapObject> Objects => _objects ??= Load();

    public static string GuidOf(string saveId) => saveId == null ? "" : saveId.Split('/')[0];

    private static List<MapObject> Load()
    {
        var list = new List<MapObject>();
        try
        {
            using var stream = typeof(MapData).Assembly.GetManifestResourceStream("objects.tsv");
            using var sr = new StreamReader(stream);
            string line;
            var seen = new HashSet<string>();
            while ((line = sr.ReadLine()) != null)
            {
                var c = line.Split('\t');
                if (c.Length < 5 || !seen.Add(c[0])) continue;
                double P(string s) => double.Parse(s, CultureInfo.InvariantCulture);
                var kind = Classify(c[1]);
                if (kind == MapKind.Other) continue;
                list.Add(new MapObject(c[0], c[1], P(c[2]), P(c[3]), P(c[4]), kind));
            }
        }
        catch { }
        return list;
    }

    private static MapKind Classify(string path)
    {
        var name = path.Split('/').Last();
        if (path.StartsWith("Gates/")) return MapKind.Gate;
        if (path == "6 - The Great Gate") return MapKind.GreatGate;
        if (path.Contains("/Fields/") || name.StartsWith("Field_") || name == "Elden Mandrake Field") return MapKind.Field;
        if (name.StartsWith("SellPoint") || name.StartsWith("Boss Sell Point ")) return MapKind.SellPoint;
        if (name.StartsWith("Chest")) return MapKind.Chest;
        if (name.StartsWith("CoinPile")) return MapKind.CoinPile;
        if (name.StartsWith("Target")) return MapKind.Target;
        if (name.StartsWith("Collectable_")) return MapKind.Collectable;
        if (name.StartsWith("FieldKeyPillar")) return MapKind.KeyPillar;
        if (name.StartsWith("Fountain")) return MapKind.Fountain;
        if (name.StartsWith("ChainAnchor")) return MapKind.ChainStone;
        if (name.StartsWith("Stone_")) return MapKind.TeleportStone;
        if (name.StartsWith("Elevator_Platform")) return MapKind.Elevator;
        if (name == "Hatch") return MapKind.Hatch;
        if (name == "Safe") return MapKind.Safe;
        if (name.StartsWith("EnergyBall")) return MapKind.EnergyBall;
        if (name.StartsWith("GiantCarrot")) return MapKind.Prop;
        if (name.StartsWith("Raft_")) return MapKind.Raft;
        if (name == "EldenMandrake") return MapKind.Boss;
        if (name.StartsWith("Robot_")) return MapKind.Robot;
        return MapKind.Other;
    }

    public static MapObject Find(string saveId)
    {
        var g = GuidOf(saveId);
        return Objects.FirstOrDefault(o => o.Guid == g);
    }

    /// <summary>Zone (by scene root folder) an object belongs to, for nicer labels.</summary>
    public static string AreaName(string area)
    {
        var key = AreaKey(area);
        return key == null ? "" : GameText.Has(key) ? GameText.T(key) : AreaFallback(key);
    }

    private static string AreaFallback(string key) { var z = Zones.FirstOrDefault(z => z.NameKey == key); return z == null ? "" : Loc.T(z.NameDe ?? z.NameEn, z.NameEn); }

    /// <summary>Localization key of the zone a scene root folder belongs to.</summary>
    public static string AreaKey(string area)
    {
        // scene roots look like "2 - Terraced Hills", "A - Ambar", "Location BONUS"
        var key = area switch
        {
            var a when a.Contains("Skylight") => "zone.skylight-field.name",
            var a when a.Contains("Clearing") => "zone.the-clearing.name",
            var a when a.Contains("Terraced") => "zone.terraced-hills.name",
            var a when a.Contains("Cave") => "zone.cave.name",
            var a when a.Contains("Maze") => "zone.the-maze.name",
            var a when a.Contains("Mesas") => "zone.leaping-heights.name",
            var a when a.Contains("Great Gate") => "zone.the-grate-gate.name",
            var a when a.Contains("Ambar") => "zone.barn.name",
            var a when a.Contains("BONUS") => "zone.hidden-pass.name",
            "Zone_Boss" or "Islands" => "zone.forgotten-island.name",
            _ => null,
        };
        return key;
    }
}
