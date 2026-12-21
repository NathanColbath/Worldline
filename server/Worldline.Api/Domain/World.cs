using System.Text.Json;

namespace Worldline.Api.Domain;

/// <summary>Query helpers over a <see cref="GameState"/>.</summary>
public static class World
{
    public static string PairKey(string a, string b) => string.CompareOrdinal(a, b) < 0 ? $"{a}|{b}" : $"{b}|{a}";

    public static int Opinion(this GameState g, string a, string b) =>
        g.Opinions.TryGetValue(PairKey(a, b), out var v) ? v : 0;

    public static void AddOpinion(this GameState g, string a, string b, int delta)
    {
        if (a == b) return;
        var k = PairKey(a, b);
        g.Opinions[k] = Math.Clamp(g.Opinion(a, b) + delta, -100, 100);
    }

    public static bool HasTreaty(this GameState g, string type, string a, string b) =>
        g.Treaties.Any(t => t.Type == type && ((t.A == a && t.B == b) || (t.A == b && t.B == a)));

    public static bool Allied(this GameState g, string a, string b) => a == b || g.HasTreaty("alliance", a, b);

    public static War? WarBetween(this GameState g, string a, string b) =>
        g.Wars.FirstOrDefault(w => (w.Attackers.Contains(a) && w.Defenders.Contains(b)) || (w.Attackers.Contains(b) && w.Defenders.Contains(a)));

    public static bool AtWar(this GameState g, string a, string b) => g.WarBetween(a, b) != null;

    public static IEnumerable<string> Enemies(this GameState g, string a) =>
        g.Wars.SelectMany(w => w.Attackers.Contains(a) ? w.Defenders : w.Defenders.Contains(a) ? w.Attackers : []).Distinct();

    /// <summary>Can armies of <paramref name="mover"/> stand in a province controlled by <paramref name="controller"/>?</summary>
    public static bool CanEnter(this GameState g, string mover, string controller) =>
        mover == controller || g.Allied(mover, controller) || g.AtWar(mover, controller) || g.HasTreaty("military_access", mover, controller) || g.HasBase(mover, controller);

    public static IEnumerable<Province> ProvincesOf(this GameState g, string owner) => g.Provinces.Values.Where(p => p.Owner == owner);

    public static Nation? FindNation(this GameState g, string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;
        key = key.Trim();
        if (g.Nations.TryGetValue(key.ToUpperInvariant(), out var n)) return n;
        return g.Nations.Values.FirstOrDefault(x => string.Equals(x.Name, key, StringComparison.OrdinalIgnoreCase))
            ?? g.Nations.Values.FirstOrDefault(x => x.Name.StartsWith(key, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Resolve a province by id, exact name, or nation name (its capital).</summary>
    public static Province? FindProvince(this GameState g, string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;
        key = key.Trim();
        if (g.Provinces.TryGetValue(key, out var p)) return p;
        if (g.Provinces.TryGetValue(key.ToUpperInvariant(), out p)) return p;
        p = g.Provinces.Values.FirstOrDefault(x => string.Equals(x.Name, key, StringComparison.OrdinalIgnoreCase));
        if (p != null) return p;
        var n = g.FindNation(key);
        if (n?.CapitalProvince != null && g.Provinces.TryGetValue(n.CapitalProvince, out p)) return p;
        return g.Provinces.Values.FirstOrDefault(x => x.Name.Contains(key, StringComparison.OrdinalIgnoreCase));
    }

    public static Army? FindArmy(this GameState g, string owner, string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;
        return g.Armies.FirstOrDefault(a => a.Owner == owner && (a.Id == key || string.Equals(a.Name, key, StringComparison.OrdinalIgnoreCase)));
    }

    public static double ArmyStrength(this GameState g, string owner) => g.Armies.Where(a => a.Owner == owner).Sum(a => a.Strength);

    public static string Ordinal(int n) => n + (n % 100 is >= 11 and <= 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });

    public static GameState Clone(this GameState g) =>
        JsonSerializer.Deserialize<GameState>(JsonSerializer.Serialize(g, Json.Options), Json.Options)!;
}

public static class Json
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = false };
}
