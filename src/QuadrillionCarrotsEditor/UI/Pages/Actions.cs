using System.Text.Json.Nodes;
using QCEditor.Core;
using QCEditor.Nrbf;

namespace QCEditor.UI.Pages;

/// <summary>Bulk operations shared by several pages.</summary>
public static class Actions
{
    public static int MaxAllUpgrades(Session s, string groupKey = null)
    {
        int n = 0;
        foreach (var g in GameData.UpgradeGroups.Where(g => groupKey == null || g.Key == groupKey))
            foreach (var u in g.Upgrades)
                if (s.W.UpgradeLevel(u.Key) is int lv && lv < u.Max) { s.W.SetUpgradeLevel(u.Key, u.Max); n++; } // never lowers a higher level
        SyncUpgradeStat(s);
        s.Changed();
        return n;
    }

    public static void ResetUpgrades(Session s, string groupKey)
    {
        foreach (var u in GameData.UpgradeGroups.First(g => g.Key == groupKey).Upgrades)
            if (s.W.UpgradeLevel(u.Key) != null) s.W.SetUpgradeLevel(u.Key, 0);
        SyncUpgradeStat(s);
        s.Changed();
    }

    /// <summary>Keeps "UpgradesPurchased" plausible: never lower than the sum of all levels.</summary>
    public static void SyncUpgradeStat(Session s)
    {
        var st = s.W.Stats;
        if (st == null || !st.Has("UpgradesPurchased")) return;
        int sum = s.W.AllUpgradeLevels().Sum(x => x.Level);
        if (st.Num("UpgradesPurchased") < sum) st.Set("UpgradesPurchased", sum);
    }

    public static int UnlockAllTools(Session s, bool includeExperimental = false)
    {
        int n = 0;
        var have = s.W.UnlockedTools();
        foreach (var t in GameData.Tools)
        {
            if (t.Id == 5 && !includeExperimental) continue;
            if (!have.Contains(t.Id) && s.W.SetToolUnlocked(t.Id, true)) n++;
        }
        s.Changed();
        return n;
    }

    public static IEnumerable<JsonObject> AchievementEntries(Session s)
        => (s.Save.Achievements?["Value"]?["Progress"] as JsonArray)?.OfType<JsonObject>() ?? Enumerable.Empty<JsonObject>();

    public static int SetAllAchievements(Session s, bool on)
    {
        int n = 0;
        foreach (var a in AchievementEntries(s))
        {
            int cur = a["Progress"]?.GetValue<int>() ?? 0;
            int want = on ? Math.Max(1, cur) : 0;
            if (cur != want) { a["Progress"] = want; n++; }
        }
        s.Changed();
        return n;
    }

    /// <summary>Clears RobotSave.IsBroken (added with the Dec 12 2026 game update).</summary>
    public static int RepairRobots(Session s)
    {
        int n = 0;
        foreach (var (_, r) in s.W.Entries("Robots"))
            if (r.Has("IsBroken") && r.Bool("IsBroken")) { r.Set("IsBroken", false); n++; }
        s.Changed();
        return n;
    }

    public static int WakeRobots(Session s)
    {
        int n = 0;
        foreach (var (_, r) in s.W.Entries("Robots"))
            if (r.Bool("IsSleeping")) { r.Set("IsSleeping", false); n++; }
        s.Changed();
        return n;
    }

    public static int RevealAll(Session s)
    {
        int n = 0;
        foreach (var m in new[] { "Robots", "Mandragoras" })
            foreach (var (_, r) in s.W.Entries(m))
                if (r.Has("IsDiscoveredOnMap") && !r.Bool("IsDiscoveredOnMap")) { r.Set("IsDiscoveredOnMap", true); n++; }
        s.Changed();
        return n;
    }

    public static string RunGuid(Session s)
    {
        var g = s.Doc.Obj(s.W.W, "RunId");
        if (g == null) return "—";
        try
        {
            var bytes = new List<byte>();
            bytes.AddRange(BitConverter.GetBytes(Convert.ToInt32(g["_a"])));
            bytes.AddRange(BitConverter.GetBytes(Convert.ToInt16(g["_b"])));
            bytes.AddRange(BitConverter.GetBytes(Convert.ToInt16(g["_c"])));
            foreach (var f in new[] { "_d", "_e", "_f", "_g", "_h", "_i", "_j", "_k" }) bytes.Add(Convert.ToByte(g[f]));
            return new Guid(bytes.ToArray()).ToString();
        }
        catch { return "—"; }
    }
}
