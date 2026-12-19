namespace Worldline.Api.Domain;

/// <summary>One entry in the world's policy record: something a government enacted, repealed or changed.</summary>
public sealed class PolicyEvent
{
    public int Turn { get; set; }
    public string Date { get; set; } = "";
    public string Nation { get; set; } = "";
    /// <summary>Policy id, or a lever: tax | spending | tariff | export_ban | reserve.</summary>
    public string Policy { get; set; } = "";
    /// <summary>enacted | repealed | changed</summary>
    public string Action { get; set; } = "";
    public string Detail { get; set; } = "";
}

public static class Policies
{
    public sealed record Def(string Id, string Name, string Category, string Description, double Upkeep, Dictionary<string, double> Effects, string[] Conflicts);

    /// <summary>Effects: keys ending in * multiply, others add. stability/growth/warsupport in points; upkeep in share of GDP a year.</summary>
    public static readonly Def[] All =
    [
        new("conscription", "Conscription", "Military", "Every young adult serves. Far more reserves, at some cost to the economy and public mood.", 0.002,
            new() { ["manpower*"] = 1.7, ["stability"] = -3, ["growth"] = -0.2 }, ["professional_army"]),
        new("professional_army", "Professional army", "Military", "Volunteers trained to a high standard: stronger units, dearer upkeep, fewer reserves.", 0.003,
            new() { ["power*"] = 1.12, ["upkeep_army*"] = 1.25, ["manpower*"] = 0.8 }, ["conscription"]),
        new("war_economy", "War economy", "Military", "Factories switch to munitions. Arms output soars, consumer goods suffer. Unpopular in peacetime.", 0.0,
            new() { ["prod:arms*"] = 1.6, ["prod:goods*"] = 0.8, ["growth"] = -0.4, ["peace_stability"] = -5, ["warsupport"] = 3 }, []),
        new("naval_expansion", "Naval expansion programme", "Military", "Shipyards on double shifts: ships are built a quarter faster.", 0.002,
            new() { ["ship_time*"] = 0.75 }, []),
        new("industrial_subsidies", "Industrial subsidies", "Economy", "State support for manufacturers: more goods, tech and arms from the same plants.", 0.006,
            new() { ["prod:manufactured*"] = 1.1, ["growth"] = 0.2 }, []),
        new("research_program", "National research programme", "Economy", "Universities and labs funded generously: faster productivity growth and better chips.", 0.005,
            new() { ["growth"] = 0.4, ["prod:tech*"] = 1.1 }, []),
        new("stimulus", "Economic stimulus", "Economy", "Borrow and spend to lift growth. Popular now, paid for later.", 0.015,
            new() { ["growth"] = 0.9, ["stability"] = 2 }, ["austerity"]),
        new("austerity", "Austerity", "Economy", "Cut spending to calm lenders: cheaper borrowing, slower growth, angry voters.", -0.008,
            new() { ["interest*"] = 0.75, ["growth"] = -0.6, ["stability"] = -5 }, ["stimulus"]),
        new("anti_corruption", "Anti-corruption drive", "Economy", "Root out graft: tax collection improves; some elites resist.", 0.001,
            new() { ["revenue*"] = 1.05, ["stability"] = -1 }, []),
        new("free_trade", "Free-trade agenda", "Trade", "Tariffs scrapped and markets opened: more trade and goodwill, pain for some industries.", 0.0,
            new() { ["tariff_max"] = 0.0, ["trade_weight*"] = 1.2, ["growth"] = 0.3 }, ["protectionism"]),
        new("protectionism", "Protectionism", "Trade", "High tariffs shield home industry: more domestic manufacturing, slower growth.", 0.0,
            new() { ["tariff_min"] = 0.2, ["prod:manufactured*"] = 1.05, ["growth"] = -0.3, ["trade_weight*"] = 0.85 }, ["free_trade"]),
        new("rationing", "Rationing", "Trade", "Food, fuel and goods rationed: needs fall sharply; people resent it.", 0.0,
            new() { ["cons:food*"] = 0.85, ["cons:energy*"] = 0.85, ["cons:goods*"] = 0.85, ["stability"] = -6 }, []),
        new("green_transition", "Green transition", "Trade", "Renewables and efficiency: lower energy needs, a modest drag on growth.", 0.004,
            new() { ["cons:energy*"] = 0.88, ["growth"] = -0.1 }, []),
        new("reserve_mandate", "Strategic reserve mandate", "Trade", "By law, keep three months of food and energy in reserve.", 0.0005,
            new(), []),
        new("state_media", "State media control", "Society", "Control the message: steadier public mood and war support; free nations disapprove.", 0.0005,
            new() { ["stability"] = 4, ["warsupport"] = 5 }, []),
        new("open_immigration", "Open immigration", "Society", "Welcome workers from abroad: more people and recruits, some friction at home.", 0.0,
            new() { ["pop_growth"] = 0.006, ["manpower*"] = 1.1, ["stability"] = -2, ["growth"] = 0.2 }, []),
        new("nuclear_program", "Nuclear weapons programme", "Society", "Seek the bomb. Rivals are alarmed, and would-be attackers think twice.", 0.003,
            new() { ["deterrence"] = 1 }, []),
    ];

    public static Def? Find(string id)
    {
        id = id.Trim().ToLowerInvariant().Replace(' ', '_').Replace('-', '_');
        return All.FirstOrDefault(p => p.Id == id) ?? All.FirstOrDefault(p => p.Name.ToLowerInvariant().Replace(' ', '_').Replace('-', '_').Contains(id));
    }

    public static bool Has(Nation n, string id) => n.Policies.Contains(id);

    /// <summary>Product of every active policy's multiplier for this key (1 if none).</summary>
    public static double Mult(Nation? n, string key)
    {
        if (n == null) return 1;
        double m = Tech.Mult(n, key);
        if (n.Policies.Count == 0) return m;
        foreach (var id in n.Policies)
            if (Find(id) is { } d && d.Effects.TryGetValue(key + "*", out var v)) m *= v;
        return m;
    }

    /// <summary>Sum of every active policy's additive effect for this key (0 if none).</summary>
    public static double Add(Nation? n, string key)
    {
        if (n == null) return 0;
        double s = Tech.Add(n, key);
        if (n.Policies.Count == 0) return s;
        foreach (var id in n.Policies)
            if (Find(id) is { } d && d.Effects.TryGetValue(key, out var v)) s += v;
        return s;
    }

    /// <summary>Yearly cost of the active policies as a share of GDP.</summary>
    public static double UpkeepShare(Nation n) => n.Policies.Sum(id => Find(id)?.Upkeep ?? 0);

    public static double? Limit(Nation n, string key)
    {
        foreach (var id in n.Policies)
            if (Find(id) is { } d && d.Effects.TryGetValue(key, out var v)) return v;
        return null;
    }

    public static string Enact(GameState g, Nation n, string id, string by)
    {
        var d = Find(id) ?? throw new ActionException($"unknown policy '{id}'. Policies: {string.Join(", ", All.Select(p => p.Id))}");
        if (n.Policies.Contains(d.Id)) return $"{n.Name} already has {d.Name}.";
        foreach (var c in d.Conflicts.Where(n.Policies.Contains).ToList())
        {
            n.Policies.Remove(c);
            Log(g, n, c, "repealed", $"replaced by {d.Name}");
        }
        n.Policies.Add(d.Id);
        n.PolicySince[d.Id] = g.Turn;
        if (d.Effects.TryGetValue("tariff_max", out var max)) n.Trade.Tariff = Math.Min(n.Trade.Tariff, max);
        if (d.Effects.TryGetValue("tariff_min", out var min)) n.Trade.Tariff = Math.Max(n.Trade.Tariff, min);
        if (d.Id == "reserve_mandate")
        {
            Trade.Stockpile(g, n, "food", 3);
            Trade.Stockpile(g, n, "energy", 3);
        }
        if (d.Id == "austerity") n.CivilSpending = Math.Max(0.05, Math.Round(n.CivilSpending - 0.02, 4));
        if (d.Id == "nuclear_program")
            foreach (var o in g.Nations.Values.Where(o => o.Alive && o.Code != n.Code && g.Opinion(n.Code, o.Code) < 20))
                g.AddOpinion(n.Code, o.Code, -12);
        if (d.Id == "state_media")
            foreach (var o in g.Nations.Values.Where(o => o.Alive && o.Code != n.Code && o.Government.Contains("democra", StringComparison.OrdinalIgnoreCase) && o.Gdp > 300))
                g.AddOpinion(n.Code, o.Code, -3);
        Log(g, n, d.Id, "enacted", by);
        return $"{n.Name} enacted {d.Name}.";
    }

    public static string Repeal(GameState g, Nation n, string id, string by)
    {
        var d = Find(id) ?? throw new ActionException($"unknown policy '{id}'");
        if (!n.Policies.Remove(d.Id)) return $"{n.Name} does not have {d.Name}.";
        n.PolicySince.Remove(d.Id);
        if (d.Id == "reserve_mandate") { Trade.Stockpile(g, n, "food", 0); Trade.Stockpile(g, n, "energy", 0); }
        Log(g, n, d.Id, "repealed", by);
        return $"{n.Name} repealed {d.Name}.";
    }

    public static void Log(GameState g, Nation n, string policy, string action, string detail)
    {
        g.PolicyLog.Add(new PolicyEvent { Turn = g.Turn, Date = g.DateLabel, Nation = n.Code, Policy = policy, Action = action, Detail = detail });
        if (g.PolicyLog.Count > 400) g.PolicyLog.RemoveRange(0, g.PolicyLog.Count - 400);
    }

    /// <summary>Computer-run governments adopt and drop policies as their situation changes.</summary>
    public static void AiAdopt(GameState g, TurnReport report, Random rng)
    {
        foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Code != g.PlayerNation && n.Gdp > 15))
        {
            if (rng.NextDouble() > 0.08) continue;
            var atWar = g.Enemies(n.Code).Any();
            var debt = n.Debt / Math.Max(1, n.Gdp);
            var food = n.Trade.Goods.GetValueOrDefault("food")?.Fulfilment ?? 1;
            var autocratic = !n.Government.Contains("democra", StringComparison.OrdinalIgnoreCase) && !n.Government.Contains("republic", StringComparison.OrdinalIgnoreCase)
                             || n.Government.Contains("authoritarian", StringComparison.OrdinalIgnoreCase);
            string? enact = null, repeal = null;
            if (atWar && !Has(n, "war_economy")) enact = "war_economy";
            else if (atWar && !Has(n, "conscription") && !Has(n, "professional_army") && n.Manpower < n.ManpowerCap * 0.4) enact = "conscription";
            else if (!atWar && Has(n, "war_economy")) repeal = "war_economy";
            else if (food < 0.85 && !Has(n, "rationing")) enact = "rationing";
            else if (food >= 0.99 && Has(n, "rationing")) repeal = "rationing";
            else if (debt > 1.1 && !Has(n, "austerity")) enact = "austerity";
            else if (debt < 0.6 && Has(n, "austerity")) repeal = "austerity";
            else if (n.Stability < 40 && autocratic && !Has(n, "state_media")) enact = "state_media";
            else if (n.Gdp > 500 && !Has(n, "research_program") && n.Treasury > n.Gdp * 0.02 && rng.NextDouble() < 0.25) enact = "research_program";
            else if (n.AnnualGrowth < 0.5 && debt < 0.8 && !Has(n, "stimulus")) enact = "stimulus";
            else if (n.AnnualGrowth > 3 && Has(n, "stimulus")) repeal = "stimulus";
            if (enact != null)
            {
                var text = Enact(g, n, enact, "government decision");
                var notable = enact is "war_economy" or "conscription" or "rationing" or "austerity" or "state_media" or "nuclear_program";
                if (notable && (n.Gdp > 150 || enact is "nuclear_program" or "war_economy"))
                    report.Events.Add(new WorldEvent
                    {
                        Title = text.TrimEnd('.'), Description = $"{Find(enact)!.Description}", Kind = "political", Nations = [n.Code],
                        Location = n.CapitalProvince ?? n.Code, Province = n.CapitalProvince ?? "", Source = "world", Day = rng.Next(1, 29),
                    });
            }
            else if (repeal != null) Repeal(g, n, repeal, "government decision");
        }
    }
}
