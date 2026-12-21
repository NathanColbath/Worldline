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
        new("cathedral", "", "Cathedral", 30, "A great church: the clergy, the faithful and your prestige all rise; unrest falls in the province."),
    ];

    /// <summary>Medieval names for the same works.</summary>
    private static readonly Dictionary<(string, string), (string Name, string Help)> MedievalNames = new()
    {
        [("development", "")] = ("Roads, markets and mills", "Raises development: output, trade and the reach of supply."),
        [("industry", "")] = ("Guild workshops", "Raises crafts in the province: output and every workshop's base."),
        [("factory", "goods")] = ("Cloth and craft workshops", "Adds cloth and crafts capacity."),
        [("factory", "tech")] = ("University", "A college of scholars: adds books, instruments and learning (speeds research)."),
        [("factory", "arms")] = ("Armoury", "Adds arms and armour capacity."),
        [("mine", "metals")] = ("Iron and copper mines", "Adds metals; far better on iron, copper or gold deposits."),
        [("mine", "rare_earths")] = ("Spice and silk plantations", "Adds spices, silk and luxuries; needs the right climate or deposit."),
        [("field", "energy")] = ("Timber and charcoal", "Adds timber and fuel; best in forests."),
        [("farm", "food")] = ("New fields and drainage", "Clears and drains land for grain; best on plains."),
        [("fort", "")] = ("Castle walls", "One level of fortification: defence and siege time."),
        [("depot", "")] = ("Granary and arsenal", "Stores for armies: extends supply range; works in occupied land."),
        [("shipyard", "")] = ("Shipyard", "One shipyard level (coastal): bigger ships and more at once."),
        [("cathedral", "")] = ("Cathedral", "A great church: the clergy, the faithful and your prestige all rise; unrest falls in the province."),
    };

    public static string LabelFor(string era, string kind, string good) =>
        era == Domain.Era.Medieval && MedievalNames.TryGetValue((kind, good), out var m) ? m.Name
        : Kinds.FirstOrDefault(k => k.Id == kind && k.Good == good)?.Name ?? kind;

    /// <summary>The works an era can build, with names and help in its own words.</summary>
    public static IEnumerable<Kind> For(string era) => era == Domain.Era.Medieval
        ? Kinds.Where(k => k.Id != "airbase").Select(k => MedievalNames.TryGetValue((k.Id, k.Good), out var m) ? k with { Name = m.Name, Help = m.Help, Months = k.Months * 2 } : k)
        : Kinds.Where(k => k.Id != "cathedral");

    /// <summary>Fixed prices are set in USD billions; medieval sums are millions of ducats.</summary>
    private static double Scale(Nation n) => n.IsMedieval() ? 0.02 : 1;

    /// <summary>Capacity (units a month) added per $1bn, before location bonuses.</summary>
    private static readonly Dictionary<string, double> Yield = new()
    {
        ["goods"] = 0.035, ["tech"] = 0.03, ["arms"] = 0.03, ["metals"] = 0.04, ["rare_earths"] = 0.035, ["energy"] = 0.045, ["food"] = 0.05,
    };

    /// <summary>Reads "factory tech", "chip fab", "mine:metals", "oil field", "farm" and the like.</summary>
    public static (string Kind, string Good)? Parse(string text)
    {
        var t = text.Trim().ToLowerInvariant().Replace(':', ' ').Replace('_', ' ');
        if (t is "development" or "infrastructure" || t.Contains("road") || t.Contains("market") || t.Contains("mill")) return ("development", "");
        if (t is "industry" || t.Contains("guild")) return ("industry", "");
        if (t is "fort" or "fortifications" or "fortification" || t.Contains("castle") || t.Contains("wall")) return ("fort", "");
        if (t is "depot" or "supply depot" || t.Contains("granary") || t.Contains("arsenal")) return ("depot", "");
        if (t.Contains("cathedral") || t.Contains("church") || t.Contains("abbey") || t.Contains("mosque") || t.Contains("temple")) return ("cathedral", "");
        if (t.Contains("universit") || t.Contains("scriptorium") || t.Contains("school") || t.Contains("college")) return ("factory", "tech");
        if (t.Contains("armour") || t.Contains("armor")) return ("factory", "arms");
        if (t.Contains("cloth") || t.Contains("workshop") || t.Contains("craft")) return ("factory", "goods");
        if (t.Contains("spice") || t.Contains("silk") || t.Contains("plantation") || t.Contains("luxur")) return ("mine", "rare_earths");
        if (t.Contains("timber") || t.Contains("charcoal") || t.Contains("wood")) return ("field", "energy");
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
        "rare_earths" => p.Resource is "rare_earths" or "spices" or "silk" ? 2.5 : 0.2,
        "energy" => p.Resource is "oil" or "gas" ? 2.4 : p.Resource is "coal" or "uranium" ? 1.6 : p.Resource is "timber" || p.Terrain is "forest" or "jungle" ? 1.6 : 0.35,
        "food" => p.Terrain switch { "plains" => 1.3, "forest" or "hills" or "jungle" => 0.8, _ => 0.35 } * (p.Resource == "grain" ? 1.4 : 1),
        "tech" => 0.6 + p.Development * 0.08,
        "goods" or "arms" => 0.7 + p.Industry * 0.06,
        _ => 1,
    };

    /// <summary>Starts a project (money is paid up front). Returns a description of what began.</summary>
    public static string Start(GameState g, Nation n, Province p, string kindText, double amount)
    {
        var parsed = Parse(kindText) ?? throw new ActionException("invest text must be development, industry, fort, depot, shipyard, factory goods|tech|arms, mine metals|rare_earths, field energy, farm" + (n.IsMedieval() ? ", or cathedral" : ", or airbase"));
        var (kind, good) = parsed;
        var def = For(n.Era).FirstOrDefault(k => k.Id == kind && k.Good == good) ?? throw new ActionException($"{kindText} cannot be built in this age");
        var k0 = Scale(n);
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
                cost = 1.5 * (level + 1) * k0 * Policies.Mult(n, "fort_time"); gain = 1;
                break;
            }
            case "cathedral":
            {
                if (g.Projects.Any(x => x.Province == p.Id && x.Kind == "cathedral")) throw new ActionException($"a cathedral is already rising in {p.Name}");
                cost = Math.Max(0.05, Math.Min(amount, n.Gdp * 0.08)); gain = 1;
                break;
            }
            case "depot":
            {
                var level = p.Depot + Pending(g, p, "depot");
                if (level >= 3) throw new ActionException($"{p.Name} already has the largest depot");
                cost = 2.0 * (level + 1) * k0; gain = 1;
                break;
            }
            case "shipyard":
            {
                if (!p.Coastal) throw new ActionException($"{p.Name} has no coast");
                var level = p.Shipyard + Pending(g, p, "shipyard");
                if (level >= 3) throw new ActionException($"{p.Name} already has the largest shipyard");
                cost = 4.0 * (level + 1) * k0; gain = 1;
                break;
            }
            case "airbase":
            {
                var level = p.Airbase + Pending(g, p, "airbase");
                if (level >= 3) throw new ActionException($"{p.Name} already has the largest airbase");
                cost = 3.0 * (level + 1) * k0; gain = 1;
                break;
            }
            case "development":
                cost = Math.Clamp(amount, 0.1 * k0, Math.Max(0.1 * k0, n.Gdp * 0.05));
                gain = Math.Round(Math.Min(2, cost / Math.Max(0.5 * k0, p.Gdp * 0.15)), 2);
                break;
            case "industry":
                cost = Math.Clamp(amount, 0.1 * k0, Math.Max(0.1 * k0, n.Gdp * 0.05));
                gain = Math.Round(Math.Min(2, cost / Math.Max(0.5 * k0, p.Gdp * 0.12)), 2);
                break;
            default:
                cost = Math.Clamp(amount, 0.5 * k0, Math.Max(0.5 * k0, n.Gdp * 0.05));
                gain = Math.Round(cost * Yield[good] * LocationBonus(p, good), 3);
                break;
        }
        n.Treasury -= cost;
        if (n.Treasury < 0) { n.Debt -= n.Treasury; n.Treasury = 0; }
        n.LastBudget.Investment += cost;
        var months = (int)Math.Max(1, Math.Round(def.Months * (cost > 20 * k0 ? 1.3 : 1) * (kind == "fort" ? Policies.Mult(n, "fort_time") : 1)));
        var proj = new Project
        {
            Id = $"P{g.NextProjectId++}", Nation = n.Code, Province = p.Id, Kind = kind, Good = good, Label = def.Name,
            Cost = Math.Round(cost, 2), Months = months, Gain = gain, StartTurn = g.Turn, StartDate = g.DateLabel,
        };
        g.Projects.Add(proj);
        return $"{n.Name} began {(n.IsMedieval() ? "work on" : "a")} {def.Name.ToLowerInvariant()} in {p.Name} ({Era.Money(n.Era, cost)}, {months} months).";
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
            case "cathedral":
                p.Unrest = Math.Max(0, p.Unrest - 15);
                p.Development = Math.Round(Math.Min(10, p.Development + 0.3), 2);
                MedievalRules.CathedralBuilt(g, n, p);
                what = "a great church consecrated";
                break;
            default:
                p.Capacity ??= [];
                p.Capacity[proj.Good] = Math.Round(p.Capacity.GetValueOrDefault(proj.Good) + proj.Gain, 4);
                what = n.IsMedieval()
                    ? $"more {Trade.NameOf(n.Era, proj.Good).ToLowerInvariant()} each month"
                    : $"+{proj.Gain:0.###} {Trade.NameOf(n.Era, proj.Good).ToLowerInvariant()} a month";
                break;
        }
        var line = $"{proj.Label} completed in {p.Name} ({n.Name}): {what}.";
        report.Applied.Add(line);
        if (proj.Nation == g.PlayerNation || proj.Cost >= 15 * Scale(n) || proj.Kind is "shipyard" or "cathedral" || proj.Good == "tech" && proj.Cost >= 5 * Scale(n))
            report.Events.Add(new WorldEvent
            {
                Title = $"{proj.Label} opens in {p.Name}", Description = line, Kind = "economic", Nations = [n.Code],
                Location = p.Id, Province = p.Id, Source = "world", Day = 15,
            });
    }

    /// <summary>Computer-run nations with money to spare build what they lack.</summary>
    public static void AiBuild(GameState g, Random rng)
    {
        foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Code != g.PlayerNation && n.Gdp > 40 * Scale(n)))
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
                "tech" when worst.Value.Fulfilment < 0.9 && n.Gdp > 300 * Scale(n) => "factory tech",
                "arms" when g.Enemies(n.Code).Any() => "factory arms",
                _ when n.IsMedieval() && g.Enemies(n.Code).Any() is false && rng.NextDouble() < 0.15 => "fort",
                _ when n.IsMedieval() && n.Realm.Rank <= 2 && rng.NextDouble() < 0.05 => "cathedral",
                _ => rng.NextDouble() < 0.5 ? "industry" : "development",
            };
            var parsed = Parse(kind)!.Value;
            var good = parsed.Good;
            var candidates = g.ProvincesOf(n.Code).Where(p => p.Controller == n.Code).ToList();
            if (candidates.Count == 0) continue;
            var site = good == "" ? (parsed.Kind == "fort"
                    ? candidates.OrderByDescending(p => p.Neighbors.Count(id => g.Provinces.TryGetValue(id, out var q) && q.Owner != n.Code && q.Owner != "")).ThenBy(p => p.Fort).First()
                    : candidates.OrderByDescending(p => p.Gdp).First())
                : candidates.OrderByDescending(p => LocationBonus(p, good) * (1 + p.Development * 0.05)).First();
            try { Start(g, n, site, kind, Math.Round(n.Gdp * 0.004, 1)); } catch (ActionException) { }
        }
    }
}
