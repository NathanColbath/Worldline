using System.Globalization;

namespace Worldline.Api.Domain;

/// <summary>Something being built in a province: it takes months, can be paused by occupation, and is visible to all.</summary>
public sealed class Project
{
    public string Id { get; set; } = "";
    public string Nation { get; set; } = "";
    public string Province { get; set; } = "";
    /// <summary>development | industry | fort | depot | shipyard | factory | mine | field | farm | ship</summary>
    public string Kind { get; set; } = "";
    /// <summary>Good a factory, mine, field or farm adds capacity for.</summary>
    public string Good { get; set; } = "";
    public string Label { get; set; } = "";
    public double Cost { get; set; }
    public int Months { get; set; }
    public double Progress { get; set; }
    /// <summary>What completion adds (capacity units a month, levels, or ships).</summary>
    public double Gain { get; set; }
    public int StartTurn { get; set; }
    public string StartDate { get; set; } = "";
    /// <summary>Ship projects: the design and how many hulls.</summary>
    public string DesignId { get; set; } = "";
    public int Count { get; set; }
    public bool Paused { get; set; }
}

public static class Construction
{
    public sealed record Kind(string Id, string Good, string Name, int Months, string Help);

    public static readonly Kind[] Kinds =
    [
        new("development", "", "Infrastructure", 6, "Roads, power and housing: raises development (output, supply range)."),
        new("industry", "", "Industrial park", 5, "Raises industry (output and every factory's base)."),
        new("factory", "goods", "Consumer goods factory", 6, "Adds consumer goods capacity."),
        new("factory", "tech", "Chip fab", 12, "Adds technology capacity. Needs rare earths and energy to run."),
        new("factory", "arms", "Arms plant", 8, "Adds arms capacity: munitions, vehicles, missiles."),
        new("mine", "metals", "Metal mine", 9, "Adds metals capacity; far better on iron, copper or gold deposits."),
        new("mine", "rare_earths", "Rare-earth mine", 10, "Adds rare earths; needs a rare-earth deposit to be worthwhile."),
        new("field", "energy", "Energy field", 10, "Wells, gas or a power complex; far better on oil, gas, coal or uranium."),
        new("farm", "food", "Agricultural project", 4, "Irrigation and modern farming; best on plains."),
        new("fort", "", "Fortifications", 3, "One fort level: defence and siege time."),
        new("depot", "", "Supply depot", 2, "Extends army supply range; works in occupied land."),
        new("shipyard", "", "Shipyard", 8, "One shipyard level (coastal): bigger ships and more at once."),
        new("airbase", "", "Airbase", 6, "One airbase level: bigger aircraft (bombers, stealth, AWACS need level 2)."),
    ];

    /// <summary>Capacity (units a month) added per $1bn, before location bonuses.</summary>
    private static readonly Dictionary<string, double> Yield = new()
    {
        ["goods"] = 0.035, ["tech"] = 0.03, ["arms"] = 0.03, ["metals"] = 0.04, ["rare_earths"] = 0.035, ["energy"] = 0.045, ["food"] = 0.05,
    };

    /// <summary>Reads "factory tech", "chip fab", "mine:metals", "oil field", "farm" and the like.</summary>
    public static (string Kind, string Good)? Parse(string text)
    {
        var t = text.Trim().ToLowerInvariant().Replace(':', ' ').Replace('_', ' ');
        if (t is "development" or "infrastructure") return ("development", "");
        if (t is "industry") return ("industry", "");
        if (t is "fort" or "fortifications" or "fortification") return ("fort", "");
        if (t is "depot" or "supply depot") return ("depot", "");
        if (t.Contains("shipyard") || t.Contains("dock")) return ("shipyard", "");
        if (t.Contains("airbase") || t.Contains("airfield") || t.Contains("air base")) return ("airbase", "");
        if (t.Contains("fab") || t.Contains("chip") || t.Contains("semiconductor") || (t.Contains("factory") && t.Contains("tech"))) return ("factory", "tech");
        if (t.Contains("arms") || t.Contains("munition") || t.Contains("weapon")) return ("factory", "arms");
        if (t.Contains("factory") || t.Contains("plant") || t.Contains("goods")) return ("factory", "goods");
        if (t.Contains("rare")) return ("mine", "rare_earths");
        if (t.Contains("mine") || t.Contains("metal")) return ("mine", "metals");
        if (t.Contains("field") || t.Contains("energy") || t.Contains("oil") || t.Contains("gas") || t.Contains("refinery") || t.Contains("power")) return ("field", "energy");
        if (t.Contains("farm") || t.Contains("food") || t.Contains("agri")) return ("farm", "food");
        return null;
    }

    private static double LocationBonus(Province p, string good) => good switch
    {
        "metals" => p.Resource is "iron" or "copper" or "gold" ? 2.2 : 0.5,
        "rare_earths" => p.Resource == "rare_earths" ? 2.5 : 0.2,
        "energy" => p.Resource is "oil" or "gas" ? 2.4 : p.Resource is "coal" or "uranium" ? 1.6 : 0.35,
        "food" => p.Terrain switch { "plains" => 1.3, "forest" or "hills" or "jungle" => 0.8, _ => 0.35 } * (p.Resource == "grain" ? 1.4 : 1),
        "tech" => 0.6 + p.Development * 0.08,
        "goods" or "arms" => 0.7 + p.Industry * 0.06,
        _ => 1,
    };

    /// <summary>Starts a project (money is paid up front). Returns a description of what began.</summary>
    public static string Start(GameState g, Nation n, Province p, string kindText, double amount)
    {
        var parsed = Parse(kindText) ?? throw new ActionException("invest text must be development, industry, fort, depot, shipyard, factory goods|tech|arms, mine metals|rare_earths, field energy, or farm");
        var (kind, good) = parsed;
        var def = Kinds.First(k => k.Id == kind && k.Good == good);
        var occupiedOk = kind == "depot";
        if (p.Owner != n.Code && !(occupiedOk && p.Controller == n.Code)) throw new ActionException($"{p.Name} is not owned by {n.Name}");
        if (p.Controller != n.Code) throw new ActionException($"{p.Name} is occupied; nothing can be built there");
        if (g.Projects.Count(x => x.Province == p.Id && x.Kind != "ship") >= 3) throw new ActionException($"{p.Name} already has three projects under way");

        double cost, gain;
        switch (kind)
        {
            case "fort":
            {
                var level = p.Fort + Pending(g, p, "fort");
                if (level >= 5) throw new ActionException($"{p.Name} is fully fortified");
                cost = 1.5 * (level + 1); gain = 1;
                break;
            }
            case "depot":
            {
                var level = p.Depot + Pending(g, p, "depot");
                if (level >= 3) throw new ActionException($"{p.Name} already has the largest depot");
                cost = 2.0 * (level + 1); gain = 1;
                break;
            }
            case "shipyard":
            {
                if (!p.Coastal) throw new ActionException($"{p.Name} has no coast");
                var level = p.Shipyard + Pending(g, p, "shipyard");
                if (level >= 3) throw new ActionException($"{p.Name} already has the largest shipyard");
                cost = 4.0 * (level + 1); gain = 1;
                break;
            }
            case "airbase":
            {
                var level = p.Airbase + Pending(g, p, "airbase");
                if (level >= 3) throw new ActionException($"{p.Name} already has the largest airbase");
                cost = 3.0 * (level + 1); gain = 1;
                break;
            }
            case "development":
                cost = Math.Clamp(amount, 0.1, Math.Max(0.1, n.Gdp * 0.05));
                gain = Math.Round(Math.Min(2, cost / Math.Max(0.5, p.Gdp * 0.15)), 2);
                break;
            case "industry":
                cost = Math.Clamp(amount, 0.1, Math.Max(0.1, n.Gdp * 0.05));
                gain = Math.Round(Math.Min(2, cost / Math.Max(0.5, p.Gdp * 0.12)), 2);
                break;
            default:
                cost = Math.Clamp(amount, 0.5, Math.Max(0.5, n.Gdp * 0.05));
                gain = Math.Round(cost * Yield[good] * LocationBonus(p, good), 3);
                break;
        }
        n.Treasury -= cost;
        if (n.Treasury < 0) { n.Debt -= n.Treasury; n.Treasury = 0; }
        n.LastBudget.Investment += cost;
        var months = (int)Math.Max(1, Math.Round(def.Months * (cost > 20 ? 1.3 : 1)));
        var proj = new Project
        {
            Id = $"P{g.NextProjectId++}", Nation = n.Code, Province = p.Id, Kind = kind, Good = good, Label = def.Name,
            Cost = Math.Round(cost, 2), Months = months, Gain = gain, StartTurn = g.Turn, StartDate = g.DateLabel,
        };
        g.Projects.Add(proj);
        return $"{n.Name} began a {def.Name.ToLowerInvariant()} in {p.Name} (${cost.ToString("0.#", CultureInfo.InvariantCulture)}bn, {months} months).";
    }

    private static int Pending(GameState g, Province p, string kind) => g.Projects.Count(x => x.Province == p.Id && x.Kind == kind);

    /// <summary>A month of work on every project; finished ones take effect.</summary>
    public static void Tick(GameState g, TurnReport report)
    {
        foreach (var proj in g.Projects.ToList())
        {
            if (proj.Kind is "ship" or "air" or "squadron") continue; // the navy and air force advance their own builds
            if (!g.Provinces.TryGetValue(proj.Province, out var p) || !g.Nations.TryGetValue(proj.Nation, out var n)) { g.Projects.Remove(proj); continue; }
            proj.Paused = p.Controller != proj.Nation;
            if (proj.Paused) continue;
            proj.Progress = Math.Min(proj.Months, proj.Progress + 1 * (1 - p.Devastation / 120));
            if (proj.Progress < proj.Months - 1e-6) continue;
            g.Projects.Remove(proj);
            Complete(g, n, p, proj, report);
        }
    }

    private static void Complete(GameState g, Nation n, Province p, Project proj, TurnReport report)
    {
        string what;
        switch (proj.Kind)
        {
            case "development": p.Development = Math.Round(Math.Min(10, p.Development + proj.Gain), 2); what = $"development +{proj.Gain:0.##}"; break;
            case "industry": p.Industry = Math.Round(Math.Min(10, p.Industry + proj.Gain), 2); what = $"industry +{proj.Gain:0.##}"; break;
            case "fort": p.Fort = Math.Min(5, p.Fort + 1); what = $"fort level {p.Fort}"; break;
            case "depot": p.Depot = Math.Min(3, p.Depot + 1); what = $"depot level {p.Depot}"; break;
            case "shipyard": p.Shipyard = Math.Min(3, p.Shipyard + 1); what = $"shipyard level {p.Shipyard}"; break;
            case "airbase": p.Airbase = Math.Min(3, p.Airbase + 1); what = $"airbase level {p.Airbase}"; break;
            default:
                p.Capacity ??= [];
                p.Capacity[proj.Good] = Math.Round(p.Capacity.GetValueOrDefault(proj.Good) + proj.Gain, 4);
                what = $"+{proj.Gain:0.###} {Trade.Names.GetValueOrDefault(proj.Good, proj.Good).ToLowerInvariant()} a month";
                break;
        }
        var line = $"{proj.Label} completed in {p.Name} ({n.Name}): {what}.";
        report.Applied.Add(line);
        if (proj.Nation == g.PlayerNation || proj.Cost >= 15 || proj.Kind == "shipyard" || proj.Good == "tech" && proj.Cost >= 5)
            report.Events.Add(new WorldEvent
            {
                Title = $"{proj.Label} opens in {p.Name}", Description = line, Kind = "economic", Nations = [n.Code],
                Location = p.Id, Province = p.Id, Source = "world", Day = 15,
            });
    }

    /// <summary>Computer-run nations with money to spare build what they lack.</summary>
    public static void AiBuild(GameState g, Random rng)
    {
        foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Code != g.PlayerNation && n.Gdp > 40))
        {
            if (n.Treasury < n.Gdp * 0.03 || rng.NextDouble() > 0.06) continue;
            if (g.Projects.Count(x => x.Nation == n.Code) >= 3) continue;
            var t = n.Trade;
            var worst = t.Goods.Where(kv => kv.Key != "goods").OrderBy(kv => kv.Value.Fulfilment).FirstOrDefault();
            string kind = worst.Key switch
            {
                "food" when worst.Value.Fulfilment < 0.95 => "farm",
                "energy" when worst.Value.Fulfilment < 0.95 => "field energy",
                "metals" when worst.Value.Fulfilment < 0.95 => "mine metals",
                "tech" when worst.Value.Fulfilment < 0.9 && n.Gdp > 300 => "factory tech",
                "arms" when g.Enemies(n.Code).Any() => "factory arms",
                _ => rng.NextDouble() < 0.5 ? "industry" : "development",
            };
            var parsed = Parse(kind)!.Value;
            var good = parsed.Good;
            var candidates = g.ProvincesOf(n.Code).Where(p => p.Controller == n.Code).ToList();
            if (candidates.Count == 0) continue;
            var site = good == "" ? candidates.OrderByDescending(p => p.Gdp).First() : candidates.OrderByDescending(p => LocationBonus(p, good) * (1 + p.Development * 0.05)).First();
            try { Start(g, n, site, kind, Math.Round(n.Gdp * 0.004, 1)); } catch (ActionException) { }
        }
    }
}
