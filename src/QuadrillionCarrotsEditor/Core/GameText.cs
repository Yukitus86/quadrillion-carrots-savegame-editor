using System.Text.RegularExpressions;

namespace QCEditor.Core;

/// <summary>The game's own German/English texts, read from the player's installation (see GameAssets). Empty when the game is not found.</summary>
public static class GameText
{
    private static Dictionary<string, (string En, string De)> _map;

    private static Dictionary<string, (string En, string De)> Map
    {
        get
        {
            if (_map != null) return _map;
            _map = new();
            try
            {
                var path = GameAssets.TextsPath;
                if (path == null) return _map;
                using var sr = new StreamReader(path);
                string line;
                while ((line = sr.ReadLine()) != null)
                {
                    var p = line.Split('\t');
                    if (p.Length < 3) continue;
                    _map[p[0]] = (Clean(p[1]), Clean(p[2]));
                }
            }
            catch { /* texts are optional – callers have fallbacks */ }
            return _map;
        }
    }

    private static readonly Dictionary<string, (string En, string De)> Controls = new()
    {
        ["player/jump"] = ("Jump", "Springen"), ["player/sprint"] = ("Sprint", "Sprinten"), ["player/carrotvision"] = ("Carrot Vision", "Karottensicht"),
    };

    private static string Clean(string s)
    {
        s = s.Replace("\\n", "\n");
        s = Regex.Replace(s, "<[^>]+>", "");
        return s.Trim();
    }

    /// <summary>Drop the cached table (after the game assets were (re)loaded).</summary>
    public static void Reset() => _map = null;

    public static bool Has(string key) => Map.ContainsKey(key);

    /// <summary>Text in the editor language, or the fallback when the game has no such key.</summary>
    public static string T(string key, string fallbackDe = null, string fallbackEn = null)
    {
        if (Map.TryGetValue(key, out var v))
        {
            var s = Loc.En ? v.En : v.De;
            return Regex.Replace(s, @"\[([a-z\-]+/[a-z\-]+)\]", m =>
                Controls.TryGetValue(m.Groups[1].Value, out var c) ? (Loc.En ? "“" + c.En + "”" : "„" + c.De + "“") : Loc.T("die Taste", "the key"));
        }
        return Loc.T(fallbackDe ?? key, fallbackEn ?? fallbackDe ?? key);
    }
}
