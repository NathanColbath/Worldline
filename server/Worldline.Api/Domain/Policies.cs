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
    public static readonly Def[] Modern =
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

    /// <summary>Policies of a medieval realm: how it raises troops, taxes, trades and keeps its lords in line.</summary>
    public static readonly Def[] Medieval =
    [
        new("feudal_levy", "Feudal levy", "Military", "Every vassal owes knights and peasants in time of war: many men, poorly trained, and lords who expect a say.", 0.0,
            new() { ["manpower*"] = 1.5, ["power*"] = 0.92 }, ["standing_companies"]),
        new("standing_companies", "Standing companies", "Military", "Paid companies of men-at-arms kept under arms all year, like France's compagnies d'ordonnance: fewer men, far better soldiers, heavy cost.", 0.006,
            new() { ["power*"] = 1.15, ["upkeep_army*"] = 1.3, ["manpower*"] = 0.75, ["authority"] = 1 }, ["feudal_levy"]),
        new("condottieri", "Condottieri contracts", "Military", "Hire mercenary captains instead of raising your own men: soldiers on demand, loyal only to their pay.", 0.002,
            new() { ["manpower*"] = 1.2, ["upkeep_army*"] = 1.15, ["stability"] = -1 }, []),
        new("castle_building", "Castle-building programme", "Military", "Raise and modernise castles along the frontier: works go faster and every siege takes longer.", 0.003,
            new() { ["fort_time*"] = 0.7, ["siege*"] = 0.8 }, []),
        new("royal_navy", "Royal fleet", "Military", "Keep the king's own ships rather than hiring merchantmen in wartime: ships are built a quarter faster.", 0.002,
            new() { ["ship_time*"] = 0.75 }, []),
        new("royal_demesne", "Royal demesne", "Economy", "Take back crown lands from the great lords and run them through royal officers: more revenue, resentful nobles.", 0.0,
            new() { ["revenue*"] = 1.08, ["authority"] = 2, ["estate:nobility"] = -2 }, ["feudal_grants"]),
        new("feudal_grants", "Generous fiefs", "Economy", "Reward loyal lords with land: the nobility is content, the crown poorer and weaker.", 0.0,
            new() { ["revenue*"] = 0.93, ["authority"] = -2, ["estate:nobility"] = 3, ["stability"] = 2 }, ["royal_demesne"]),
        new("debase_coinage", "Debase the coinage", "Economy", "Mint lighter coins and pay debts with them: quick money now, dearer goods and angry merchants later.", -0.01,
            new() { ["growth"] = -0.5, ["stability"] = -3, ["estate:burghers"] = -3 }, ["sound_money"]),
        new("sound_money", "Sound money", "Economy", "Keep the coinage pure: merchants trust it, trade grows, and the treasury cannot cheat.", 0.0,
            new() { ["growth"] = 0.3, ["trade_weight*"] = 1.1, ["estate:burghers"] = 1 }, ["debase_coinage"]),
        new("town_charters", "Town charters", "Economy", "Grant towns their liberties, markets and fairs: trade and crafts flourish, burghers grow bold.", 0.0,
            new() { ["growth"] = 0.4, ["prod:manufactured*"] = 1.08, ["estate:burghers"] = 3, ["authority"] = -1 }, []),
        new("tax_farming", "Tax farming", "Economy", "Sell the right to collect taxes to financiers: steady cash, cruel collectors, unrest in the provinces.", 0.0,
            new() { ["revenue*"] = 1.06, ["stability"] = -2 }, []),
        new("staple_rights", "Staple rights", "Trade", "Force foreign merchants to unload and sell in your staple towns: tolls and trade, grumbling partners.", 0.0,
            new() { ["tariff_min"] = 0.1, ["trade_weight*"] = 1.1 }, ["open_ports"]),
        new("open_ports", "Open ports", "Trade", "Welcome foreign merchants on equal terms, as the Hansa and the Venetians want: more trade, less toll income.", 0.0,
            new() { ["tariff_max"] = 0.03, ["trade_weight*"] = 1.2, ["growth"] = 0.2 }, ["staple_rights"]),
        new("granaries", "Public granaries", "Trade", "Store grain against famine: hunger bites less in bad years.", 0.001,
            new() { ["cons:food*"] = 0.92, ["stability"] = 1 }, []),
        new("patronage", "Patronage of learning", "Society", "Fund scholars, artists and universities: faster progress and prestige.", 0.003,
            new() { ["growth"] = 0.2, ["prod:tech*"] = 1.15, ["prestige"] = 1 }, []),
        new("church_alliance", "Alliance with the Church", "Society", "Endow churches and defer to the bishops: the clergy and the faithful rally to the crown.", 0.002,
            new() { ["stability"] = 3, ["estate:clergy"] = 3, ["legitimacy"] = 1 }, ["royal_supremacy"]),
        new("royal_supremacy", "Royal supremacy", "Society", "The crown, not Rome or the bishops, appoints to church offices and taxes church lands: revenue and authority, priests and Pope affronted.", 0.0,
            new() { ["revenue*"] = 1.05, ["authority"] = 2, ["estate:clergy"] = -4 }, ["church_alliance"]),
        new("religious_tolerance", "Religious tolerance", "Society", "Let Jews, heretics and infidels live and trade in peace: more trade and calm, fury from zealots.", 0.0,
            new() { ["growth"] = 0.2, ["stability"] = 1, ["estate:clergy"] = -2 }, ["inquisition"]),
        new("inquisition", "Inquisition", "Society", "Hunt heresy and false converts: the faith is purified, the realm fearful, trade and learning suffer.", 0.001,
            new() { ["estate:clergy"] = 3, ["growth"] = -0.3, ["stability"] = -1, ["convert*"] = 1.5 }, ["religious_tolerance"]),
        new("colonial_charters", "Colonial charters", "Society", "Grant settlers land and liberties overseas: more colonists every year.", 0.002,
            new() { ["colonists*"] = 1.5 }, []),
    ];

    /// <summary>Every policy of every era (ids are unique), for lookups.</summary>
    public static readonly Def[] All = [.. Modern, .. Medieval];

    public static Def[] For(string era) => era == Domain.Era.Medieval ? Medieval : Modern;

    public static Def? Find(string id) => Find(id, null);

    /// <summary>Exact id first, then a name match within the era's own list.</summary>
    public static Def? Find(string id, string? era)
    {
        id = id.Trim().ToLowerInvariant().Replace(' ', '_').Replace('-', '_');
        var pool = era == null ? All : For(era);
        return All.FirstOrDefault(p => p.Id == id) ?? pool.FirstOrDefault(p => p.Name.ToLowerInvariant().Replace(' ', '_').Replace('-', '_').Contains(id));
    }

    public static bool Has(Nation n, string id) => n.Policies.Contains(id);

    /// <summary>Product of every active policy's multiplier for this key (1 if none).</summary>
    public static double Mult(Nation? n, string key)
    {
        if (n == null) return 1;
        double m = Tech.Mult(n, key) * MedievalRules.Mult(n, key);
        if (n.Policies.Count == 0) return m;
        foreach (var id in n.Policies)
            if (Find(id) is { } d && d.Effects.TryGetValue(key + "*", out var v)) m *= v;
        return m;
    }

    /// <summary>Sum of every active policy's additive effect for this key (0 if none).</summary>
    public static double Add(Nation? n, string key)
    {
        if (n == null) return 0;
        double s = Tech.Add(n, key) + MedievalRules.Add(n, key);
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
        var d = Find(id, n.Era) ?? throw new ActionException($"unknown policy '{id}'. Policies: {string.Join(", ", For(n.Era).Select(p => p.Id))}");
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
        if (g.IsMedieval()) { AiAdoptMedieval(g, report, rng); return; }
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

    private static void AiAdoptMedieval(GameState g, TurnReport report, Random rng)
    {
        foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Code != g.PlayerNation && n.Gdp > 0.3))
        {
            if (rng.NextDouble() > 0.06) continue;
            var atWar = g.Enemies(n.Code).Any();
            var debt = n.Debt / Math.Max(0.01, n.Gdp);
            var food = n.Trade.Goods.GetValueOrDefault("food")?.Fulfilment ?? 1;
            var nobles = n.Realm.Estates.GetValueOrDefault("nobility")?.Loyalty ?? 50;
            var merchant = n.Government.Contains("republic") || n.Government.Contains("city");
            string? enact = null, repeal = null;
            if (atWar && !Has(n, "feudal_levy") && !Has(n, "standing_companies") && n.Manpower < n.ManpowerCap * 0.4) enact = merchant ? "condottieri" : "feudal_levy";
            else if (food < 0.85 && !Has(n, "granaries")) enact = "granaries";
            else if (debt > 1.5 && !Has(n, "debase_coinage") && rng.NextDouble() < 0.4) enact = "debase_coinage";
            else if (debt < 0.5 && Has(n, "debase_coinage")) enact = "sound_money";
            else if (nobles < 30 && !Has(n, "feudal_grants")) enact = "feudal_grants";
            else if (nobles > 70 && n.Realm.Authority < 40 && !Has(n, "royal_demesne") && rng.NextDouble() < 0.3) enact = "royal_demesne";
            else if (merchant && !Has(n, "open_ports") && !Has(n, "staple_rights")) enact = rng.NextDouble() < 0.5 ? "open_ports" : "staple_rights";
            else if (!merchant && n.Realm.Rank <= 2 && !Has(n, "town_charters") && rng.NextDouble() < 0.3) enact = "town_charters";
            else if (n.Realm.Religion == "catholic" && n.Stability < 45 && !Has(n, "church_alliance") && !Has(n, "royal_supremacy")) enact = "church_alliance";
            else if (n.Gdp > 20 && !Has(n, "patronage") && n.Treasury > n.Gdp * 0.05 && rng.NextDouble() < 0.2) enact = "patronage";
            else if (n.Realm.Colonists > 0 && n.Realm.Known.Count > 25 && !Has(n, "colonial_charters")) enact = "colonial_charters";
            else if (!atWar && Has(n, "feudal_levy") && rng.NextDouble() < 0.2) repeal = "feudal_levy";
            if (enact != null)
            {
                var text = Enact(g, n, enact, "royal decision");
                if (n.Realm.Rank <= 1 && enact is "debase_coinage" or "royal_supremacy" or "standing_companies" or "inquisition")
                    report.Events.Add(new WorldEvent
                    {
                        Title = text.TrimEnd('.'), Description = Find(enact)!.Description, Kind = "political", Nations = [n.Code],
                        Location = n.CapitalProvince ?? n.Code, Province = n.CapitalProvince ?? "", Source = "world", Day = rng.Next(1, 29),
                    });
            }
            else if (repeal != null) Repeal(g, n, repeal, "royal decision");
        }
    }
}
