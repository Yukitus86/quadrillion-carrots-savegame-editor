using QCEditor.Nrbf;

namespace QCEditor.Core;

/// <summary>Typed view onto QuadrillionCarrots.WorldSave inside the NRBF tree.</summary>
public sealed class World
{
    public NrbfDocument Doc { get; }
    public ClassNode Root { get; }   // GenericFile<WorldSave>.Serialized
    public ClassNode W { get; }      // WorldSave

    public World(NrbfDocument doc)
    {
        Doc = doc;
        Root = (ClassNode)doc.Root;
        W = doc.Obj(Root, "Value") ?? throw new InvalidDataException(Loc.T("WorldSave fehlt", "WorldSave missing"));
        if (!W.TypeName.Contains("WorldSave")) throw new InvalidDataException(Loc.T("Unerwarteter Typ: ", "Unexpected type: ") + W.TypeName);
    }

    public ClassNode Obj(string m) => W.Has(m) ? Doc.Obj(W, m) : null;
    public ClassNode Stats => Obj("Statistics");
    public ClassNode Inventory => Obj("Inventory");
    public ClassNode Player => Obj("Player");
    public ClassNode Tutorial => Obj("Tutorial");

    public ClassNode Vec(ClassNode owner, string m) => owner == null ? null : Doc.Obj(owner, m);

    // ---------------- upgrades ----------------

    public ClassNode UpgradePair(string key) => Doc.DictFind(Obj("UpgradeLevels"), key);

    public int? UpgradeLevel(string key)
    {
        var p = UpgradePair(key);
        return p == null ? null : (int)p.Num("value");
    }

    public void SetUpgradeLevel(string key, int level)
    {
        var p = UpgradePair(key);
        if (p == null) return;
        p.Set("value", level);
    }

    public IEnumerable<(string Key, int Level)> AllUpgradeLevels()
        => Doc.DictPairs(Obj("UpgradeLevels")).Select(p => (Doc.Str(p["key"]), (int)p.Num("value")));

    // ---------------- tools ----------------

    public HashSet<int> UnlockedTools() => Doc.SetItems(Obj("UnlockedTools")).Select(n => Doc.EnumValue(n)).ToHashSet();

    public bool SetToolUnlocked(int tool, bool on)
    {
        var set = Obj("UnlockedTools");
        if (set == null) return false;
        bool ok = on ? Doc.AddEnumToSet(set, tool) : Doc.RemoveEnumFromSet(set, tool);
        if (ok && Stats != null && Stats.Has("ToolsUnlocked")) Stats.Set("ToolsUnlocked", UnlockedTools().Count);
        return ok;
    }

    public int SelectedTool
    {
        get => Doc.EnumValue(W["SelectedTool"]);
        set => Doc.SetEnum(W["SelectedTool"], value);
    }

    public Dictionary<int, ClassNode> ToolStats()
        => Doc.DictPairs(Doc.Obj(Stats, "Tools")).ToDictionary(p => Doc.EnumValue(p["key"]), p => Doc.Obj(p, "value"));

    public Dictionary<int, ClassNode> RobotStats()
        => Doc.DictPairs(Doc.Obj(Stats, "Robots")).ToDictionary(p => Doc.EnumValue(p["key"]), p => Doc.Obj(p, "value"));

    // ---------------- keyed object dictionaries ----------------

    public List<(string Id, ClassNode Value)> Entries(string member)
        => Doc.DictPairs(Obj(member)).Select(p => (Doc.Str(p["key"]), Doc.Obj(p, "value"))).Where(t => t.Item2 != null).ToList();

    public List<string> Strings(string member) => Doc.SetStrings(Obj(member));

    public static string ShortId(string id)
    {
        if (string.IsNullOrEmpty(id)) return "—";
        var parts = id.Split('/');
        var guid = parts.FirstOrDefault(p => p.Length >= 32) ?? parts[0];
        var kind = parts.Length > 1 ? parts[^1] : "";
        return (guid.Length > 6 ? guid[..6].ToUpperInvariant() : guid) + (kind != "" && kind != guid ? " · " + kind : "");
    }
}
