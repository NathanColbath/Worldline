namespace Worldline.Api.Domain;

/// <summary>
/// Army supply. Supply flows out of home territory, the capital and depots, through friendly land (and by sea between
/// friendly ports), and thins with every province crossed: faster through mountains, jungle and poor roads.
/// Armies beyond supply, or crowded into small provinces, lose men and morale; encircled armies can surrender.
/// </summary>
public static class Logistics
{
    private static readonly Dictionary<string, double> TerrainCost = new()
    {
        ["plains"] = 1.0, ["forest"] = 1.3, ["hills"] = 1.4, ["desert"] = 1.5, ["tundra"] = 1.6, ["jungle"] = 1.9, ["mountains"] = 2.0,
    };
    private static readonly Dictionary<string, double> TerrainCap = new()
    {
        ["plains"] = 1.2, ["forest"] = 1.0, ["hills"] = 0.9, ["desert"] = 0.6, ["tundra"] = 0.5, ["jungle"] = 0.6, ["mountains"] = 0.5,
    };
    private const double SeaCost = 2.5;
    /// <summary>Supply level that fully covers an army.</summary>
    private const double Full = 4;

    /// <summary>Cost for supply to cross into a province.</summary>
    public static double HopCost(Province p) => TerrainCost.GetValueOrDefault(p.Terrain, 1.2) * (1.1 - Math.Clamp(p.Development, 0, 10) * 0.05);

    /// <summary>Thousands of troops a province can feed before crowding causes attrition.</summary>
    public static double Capacity(Province p) => (30 + 12 * p.Development) * TerrainCap.GetValueOrDefault(p.Terrain, 1) * (1 + p.Depot * 0.35);

    private static bool Friendly(GameState g, string nation, string controller) =>
        controller == nation || g.Allied(nation, controller) || g.HasTreaty("military_access", nation, controller) || g.HasBase(nation, controller);

    /// <summary>Supply level per province for one nation.</summary>
    public static Dictionary<string, double> SupplyMap(GameState g, string nation)
    {
        var n = g.Nations[nation];
        var arms = n.Trade.Goods.TryGetValue("arms", out var ab) ? ab.Fulfilment : 1;
        var energy = n.Trade.Goods.TryGetValue("energy", out var eb) ? eb.Fulfilment : 1;
        var quality = (0.55 + 0.3 * arms + 0.15 * energy);

        var best = new Dictionary<string, double>();
        var queue = new PriorityQueue<string, double>();
        void Offer(string id, double v)
        {
            if (v <= 0.05 || best.GetValueOrDefault(id, 0) >= v) return;
            best[id] = v;
            queue.Enqueue(id, -v);
        }
        foreach (var p in g.Provinces.Values)
        {
            double v = 0;
            if (p.Controller == nation)
            {
                if (p.Owner == nation) v = 5 + p.Development * 0.3 + (p.Id == n.CapitalProvince ? 5 : 0);
                if (p.Depot > 0) v = Math.Max(v, 4 + 3 * p.Depot);
            }
            else if (p.Owner == p.Controller && Friendly(g, nation, p.Controller)) v = 3; // host-nation support
            if (g.BaseAt(nation, p.Id) is { } b && p.Controller == b.Host) v = Math.Max(v, b.Kind == "land" ? 8 : 6); // a base is a supply hub
            if (v > 0) Offer(p.Id, v * quality);
        }
        while (queue.TryDequeue(out var id, out var pri))
        {
            var v = -pri;
            if (best[id] > v + 1e-9) continue;
            var p = g.Provinces[id];
            foreach (var nid in p.Neighbors)
                if (g.Provinces.TryGetValue(nid, out var q) && Friendly(g, nation, q.Controller))
                    Offer(nid, v - HopCost(q));
            if (p.Coastal)
                foreach (var nid in p.SeaNeighbors)
                    if (g.Provinces.TryGetValue(nid, out var q) && Friendly(g, nation, q.Controller) && !SeaCut(g, nation, q))
                        Offer(nid, v - SeaCost);
        }
        return best;
    }

    private static bool SeaCut(GameState g, string nation, Province q) =>
        g.Fleets.Count > 0 && Trade.BasinAt(q.Lat, q.Lon) is { } zone && Navy.Denied(g, nation, zone);

    /// <summary>Supply at a province the nation does not hold (an army attacking or besieging it): reach in from next door.</summary>
    public static double SupplyAt(GameState g, Dictionary<string, double> map, string provinceId)
    {
        if (map.TryGetValue(provinceId, out var v)) return v;
        var p = g.Provinces[provinceId];
        var reach = p.Neighbors.Select(id => map.GetValueOrDefault(id)).DefaultIfEmpty(0).Max();
        if (p.Coastal) reach = Math.Max(reach, p.SeaNeighbors.Select(id => map.GetValueOrDefault(id) - SeaCost + HopCost(p)).DefaultIfEmpty(0).Max());
        return Math.Max(0, reach - HopCost(p));
    }

    /// <summary>Works out every army's supply; with <paramref name="report"/> also applies a month of attrition.</summary>
    public static void Run(GameState g, TurnReport? report, Random? rng)
    {
        var maps = new Dictionary<string, Dictionary<string, double>>();
        Dictionary<string, double> MapFor(string code)
        {
            if (!maps.TryGetValue(code, out var m)) maps[code] = m = SupplyMap(g, code);
            return m;
        }

        var stacks = g.Armies.GroupBy(a => a.Province).ToDictionary(x => x.Key, x => x.ToList());
        foreach (var a in g.Armies.ToList())
        {
            if (!g.Nations.ContainsKey(a.Owner) || !g.Provinces.TryGetValue(a.Province, out var here)) continue;
            var home = here.Owner == a.Owner && here.Controller == a.Owner;
            double s;
            if (home && !g.Enemies(a.Owner).Any()) s = Full * 1.5; // at home in peacetime: no need to trace lines
            else s = SupplyAt(g, MapFor(a.Owner), a.Province);
            var crowd = stacks[a.Province].Where(x => x.Owner == a.Owner || g.Allied(x.Owner, a.Owner)).Sum(x => x.Strength);
            var cap = Capacity(here) * (home ? 4 : 1); // garrisons at home live in barracks
            var ratio = Math.Clamp(s / Full, 0, 1) * Math.Min(1, Math.Sqrt(cap / Math.Max(1, crowd)));
            a.Supply = Math.Round(ratio, 3);
            a.Encircled = s <= 0.05 && !home;
            a.SupplyState = a.Encircled ? "cut off" : ratio >= 0.8 ? "supplied" : ratio >= 0.5 ? "strained" : ratio > 0 ? "low" : "cut off";

            if (report == null || rng == null) continue;
            if (ratio >= 0.8) { a.Attrition = 0; continue; }
            var lossShare = (1 - ratio) * 0.08 + (a.Encircled ? 0.04 : 0);
            var lost = Math.Round(a.Strength * lossShare, 1);
            a.Strength = Math.Round(Math.Max(0, a.Strength - lost), 1);
            a.Attrition = lost;
            a.Morale = Math.Round(Math.Max(0.1, a.Morale - (1 - ratio) * 0.2), 3);

            var who = $"{g.Nations[a.Owner].Name} {a.Name}";
            if (a.Strength < 1)
            {
                g.Armies.Remove(a);
                report.Battles.Add($"{who} has melted away from hunger and desertion in {here.Name}.");
                continue;
            }
            if (a.Encircled && a.Morale < 0.3 && rng.NextDouble() < 0.5)
            {
                Surrender(g, a, here, report);
                continue;
            }
            if (a.Owner == g.PlayerNation && lost >= 1)
                report.Battles.Add($"{who} lost {lost:0.#}k men to attrition in {here.Name} (supply {a.SupplyState}).");
        }

        if (g.Nations.ContainsKey(g.PlayerNation))
            g.SupplyMap = MapFor(g.PlayerNation).Where(kv => kv.Value > 0.05).ToDictionary(kv => kv.Key, kv => Math.Round(kv.Value, 2));
    }

    private static void Surrender(GameState g, Army a, Province here, TurnReport report)
    {
        g.Armies.Remove(a);
        var owner = g.Nations[a.Owner];
        var captor = g.Nations.TryGetValue(here.Controller, out var c) && here.Controller != a.Owner ? c
            : g.Enemies(a.Owner).Select(e => g.Nations[e]).OrderByDescending(e => g.ArmyStrength(e.Code)).FirstOrDefault();
        var general = a.CommanderId != null ? Characters.Find(g, a.CommanderId) : null;
        if (general != null) Characters.Retire(g, general, $"Surrendered {a.Name} after being encircled at {here.Name}");
        if (captor != null) g.Nations[captor.Code].WarSupport = Math.Min(100, captor.WarSupport + 4);
        owner.WarSupport = Math.Max(0, owner.WarSupport - 8);
        owner.Stability = Math.Max(0, owner.Stability - 3);
        report.Events.Add(new WorldEvent
        {
            Title = $"{owner.Name}'s {a.Name} surrenders at {here.Name}",
            Description = $"Cut off from supply and starving, {a.Strength:0}k troops of {owner.Name}{(general != null ? $" under {general.Name}" : "")} laid down their arms" +
                          (captor != null ? $" to {captor.Name}." : "."),
            Kind = "battle", Nations = captor != null ? [a.Owner, captor.Code] : [a.Owner], Location = here.Id, Province = here.Id, Source = "world", Day = 20,
        });
    }

    /// <summary>Supply an army would have at a target once taken: for the operation planner.</summary>
    public static double Forecast(GameState g, string nation, string provinceId) =>
        Math.Clamp(SupplyAt(g, SupplyMap(g, nation), provinceId) / Full, 0, 1);

    public static string Describe(double ratio) => ratio >= 0.8 ? "supplied" : ratio >= 0.5 ? "strained" : ratio > 0 ? "low" : "cut off";
}
