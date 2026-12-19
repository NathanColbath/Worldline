namespace Worldline.Api.Domain;

public sealed class Research
{
    public double Points { get; set; }
    /// <summary>Points gained last month.</summary>
    public double Rate { get; set; }
    public string Current { get; set; } = "";
    public List<string> Done { get; set; } = [];
    /// <summary>Research budget as a share of GDP (0-0.04).</summary>
    public double Spending { get; set; } = 0.01;
}

public static class Tech
{
    public sealed record Def(string Id, string Name, string Branch, double Cost, string[] Requires, Dictionary<string, double> Effects, string Unlocks, string Help);

    /// <summary>Effects use the policy convention: keys ending in * multiply, others add.</summary>
    public static readonly Def[] All =
    [
        new("automation", "Factory automation", "Industry", 60, [], new() { ["growth"] = 0.3 }, "", "Machines on every line: faster growth."),
        new("advanced_manufacturing", "Advanced manufacturing", "Industry", 120, ["automation"], new() { ["prod:manufactured*"] = 1.1 }, "", "Additive and precision manufacturing: +10% factory output."),
        new("robotics", "Robotics", "Industry", 220, ["advanced_manufacturing"], new() { ["growth"] = 0.4, ["prod:manufactured*"] = 1.1 }, "", "Robots everywhere: more growth and output."),
        new("semiconductors", "Next-generation chips", "Computing", 60, [], new() { ["prod:tech*"] = 1.15 }, "", "Smaller nodes: +15% technology output."),
        new("ai_systems", "Artificial intelligence", "Computing", 220, ["semiconductors", "automation"], new() { ["growth"] = 0.5, ["spy*"] = 1.2, ["strike*"] = 1.1 }, "", "Machine intelligence in the economy and the military."),
        new("fracking", "Hydraulic fracturing", "Energy", 60, [], new() { ["prod:energy*"] = 1.12 }, "", "Unlock tight oil and gas: +12% energy output."),
        new("renewables", "Cheap renewables", "Energy", 60, [], new() { ["cons:energy*"] = 0.92 }, "", "Solar and wind at scale: energy needs -8%."),
        new("grid_storage", "Grid-scale storage", "Energy", 120, ["renewables"], new() { ["cons:energy*"] = 0.92 }, "", "Batteries smooth the grid: energy needs -8% more."),
        new("fusion_pilot", "Fusion power", "Energy", 360, ["grid_storage", "ai_systems"], new() { ["prod:energy*"] = 1.3 }, "", "The first fusion plants: +30% energy output."),
        new("precision_farming", "Precision farming", "Agriculture", 60, [], new() { ["prod:food*"] = 1.12 }, "", "Sensors and drones on the farm: +12% food."),
        new("gene_crops", "Engineered crops", "Agriculture", 120, ["precision_farming"], new() { ["prod:food*"] = 1.12, ["stability"] = 1 }, "", "Drought-proof harvests: +12% food."),
        new("precision_munitions", "Precision munitions", "Military", 60, [], new() { ["strike*"] = 1.2 }, "", "Guided weapons: strikes +20%."),
        new("drone_swarms", "Drone swarms", "Military", 120, ["precision_munitions"], new() { ["air*"] = 1.1 }, "drone_bay", "Swarming drones: air power +10%, unlocks the drone bay ship module."),
        new("hypersonics", "Hypersonic missiles", "Military", 220, ["drone_swarms"], new() { ["strike*"] = 1.25 }, "", "Missiles too fast to stop: strikes +25%."),
        new("modern_armour", "Modern armour", "Military", 60, [], new() { ["power*"] = 1.05 }, "", "Better tanks and vehicles: army strength +5%."),
        new("active_protection", "Active protection systems", "Military", 120, ["modern_armour"], new() { ["power*"] = 1.05 }, "", "Vehicles that shoot down missiles: army strength +5%."),
        new("stealth_jets", "Stealth aircraft", "Military", 120, ["precision_munitions"], new() { ["air*"] = 1.2 }, "", "Fifth-generation fighters: air power +20%."),
        new("advanced_sonar", "Towed-array sonar", "Naval", 60, [], new(), "towed_array", "Unlocks the towed-array sonar module."),
        new("nuclear_propulsion", "Naval reactors", "Naval", 120, ["advanced_sonar"], new(), "nuclear_reactor", "Unlocks the nuclear reactor module: fast, tireless ships."),
        new("railguns", "Railguns", "Naval", 220, ["nuclear_propulsion"], new(), "railgun", "Unlocks the railgun module."),
        new("cyber_ops", "Offensive cyber", "Intelligence", 60, [], new() { ["spy*"] = 1.2 }, "", "Spy operations +20% success."),
        new("quantum_crypto", "Quantum encryption", "Intelligence", 220, ["cyber_ops", "semiconductors"], new() { ["ci*"] = 1.5 }, "", "Unbreakable codes: counter-intelligence grows faster."),
        new("digital_government", "Digital government", "Society", 60, [], new() { ["revenue*"] = 1.03 }, "", "Online everything: tax take +3%."),
        new("biotech", "Biotechnology", "Society", 120, ["digital_government"], new() { ["pop_growth"] = 0.002, ["stability"] = 1 }, "", "Longer, healthier lives."),
        new("enrichment", "Uranium enrichment", "Nuclear", 120, [], new() { ["nuclear*"] = 1.5 }, "", "Speeds a nuclear weapons programme by half."),
    ];

    public static Def? Find(string id) => All.FirstOrDefault(t => t.Id == id.Trim().ToLowerInvariant());

    public static double Mult(Nation? n, string key)
    {
        if (n == null || n.Research.Done.Count == 0) return 1;
        double m = 1;
        foreach (var id in n.Research.Done)
            if (Find(id) is { } d && d.Effects.TryGetValue(key + "*", out var v)) m *= v;
        return m;
    }

    public static double Add(Nation? n, string key)
    {
        if (n == null || n.Research.Done.Count == 0) return 0;
        double s = 0;
        foreach (var id in n.Research.Done)
            if (Find(id) is { } d && d.Effects.TryGetValue(key, out var v)) s += v;
        return s;
    }

    public static bool Unlocked(Nation n, string module) =>
        All.All(t => t.Unlocks != module) || All.Any(t => t.Unlocks == module && n.Research.Done.Contains(t.Id));

    public static bool Available(Nation n, Def t) => !n.Research.Done.Contains(t.Id) && t.Requires.All(n.Research.Done.Contains);

    /// <summary>Cost beyond the 1% of GDP already inside normal civil spending (negative = savings).</summary>
    public static double MonthlyCost(Nation n) => n.Gdp / 12 * (n.Research.Spending - 0.01);

    public static string Choose(Nation n, string id)
    {
        var t = Find(id) ?? throw new ActionException($"unknown technology '{id}'");
        if (n.Research.Done.Contains(t.Id)) throw new ActionException($"{t.Name} is already researched");
        if (!Available(n, t)) throw new ActionException($"{t.Name} needs {string.Join(", ", t.Requires.Where(r => !n.Research.Done.Contains(r)).Select(r => Find(r)?.Name ?? r))} first");
        n.Research.Current = t.Id;
        return $"{n.Name} is now researching {t.Name}.";
    }

    public static string SetSpending(Nation n, double share)
    {
        n.Research.Spending = Math.Round(Math.Clamp(share, 0, 0.04), 4);
        return $"{n.Name} set research spending to {n.Research.Spending * 100:0.#}% of GDP.";
    }

    /// <summary>A month of research for every nation; AI nations pick their next project themselves.</summary>
    public static void Run(GameState g, TurnReport report)
    {
        foreach (var n in g.Nations.Values.Where(n => n.Alive))
        {
            var rate = Math.Sqrt(Math.Max(0, n.Gdp)) * n.Research.Spending * 10 * (Policies.Has(n, "research_program") ? 1.3 : 1) * (0.7 + n.Stability / 200);
            n.Research.Rate = Math.Round(rate, 2);
            n.Research.Points += rate;
            if (n.Research.Current == "" || n.Research.Done.Contains(n.Research.Current))
            {
                if (n.Code == g.PlayerNation) n.Research.Current = "";
                n.Research.Current = n.Code == g.PlayerNation ? "" : All.Where(t => Available(n, t)).OrderBy(t => t.Cost).ThenBy(t => n.Code.GetHashCode() ^ t.Id.GetHashCode()).FirstOrDefault()?.Id ?? "";
            }
            if (n.Research.Current == "") { n.Research.Points = Math.Min(n.Research.Points, 400); continue; }
            var def = Find(n.Research.Current)!;
            if (n.Research.Points < def.Cost) continue;
            n.Research.Points -= def.Cost;
            n.Research.Done.Add(def.Id);
            n.Research.Current = "";
            if (n.Code == g.PlayerNation || def.Cost >= 220 && n.Gdp > 1000)
                report.Events.Add(new WorldEvent
                {
                    Title = $"{n.Name} masters {def.Name.ToLowerInvariant()}", Description = def.Help, Kind = "economic", Nations = [n.Code],
                    Location = n.CapitalProvince ?? "", Province = n.CapitalProvince ?? "", Source = "world", Day = 18,
                });
        }
    }

    /// <summary>Rich nations start with some of the tree already done.</summary>
    public static void Seed(GameState g)
    {
        foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Research.Done.Count == 0))
        {
            var perCap = Engine.GdpPerCapita(n);
            var tier = n.Gdp > 3000 && perCap > 30 ? 120 : n.Gdp > 1000 || perCap > 40 ? 60 : 0;
            if (n.Code == "CHN") tier = 120;
            foreach (var t in All.Where(t => t.Cost <= tier && t.Id != "enrichment").OrderBy(t => t.Cost))
                if (t.Requires.All(n.Research.Done.Contains)) n.Research.Done.Add(t.Id);
            if (n.Air.Warheads > 0 && !n.Research.Done.Contains("enrichment")) n.Research.Done.Add("enrichment");
        }
    }
}
