namespace Worldline.Api.Domain;

// ---------------- state ----------------

/// <summary>The world market: one price per good, chokepoints on the sea lanes, and last month's main trade flows.</summary>
public sealed class Market
{
    public bool Ready { get; set; }
    public Dictionary<string, GoodMarket> Goods { get; set; } = [];
    public List<Chokepoint> Chokepoints { get; set; } = [];
    /// <summary>Largest bilateral flows last month (aggregated over goods), for the map.</summary>
    public List<TradeFlow> Flows { get; set; } = [];
    /// <summary>World GDP when the market was created; raw output grows with the world economy.</summary>
    public double BaseWorldGdp { get; set; }
    /// <summary>1400s: each province's people when the market was made; its harvest grows and shrinks with them.</summary>
    public Dictionary<string, double> BasePopulation { get; set; } = [];
}

public sealed class GoodMarket
{
    /// <summary>Price index: 1 = the starting price.</summary>
    public double Price { get; set; } = 1;
    public double Supply { get; set; }
    public double Demand { get; set; }
    /// <summary>Volume that crossed borders last month.</summary>
    public double Traded { get; set; }
    /// <summary>Import demand nobody could deliver (blocked routes, embargoes, sold out).</summary>
    public double Unmet { get; set; }
    /// <summary>World supply multiplier from events (cartel cuts, gluts); drifts back to 1.</summary>
    public double Shock { get; set; } = 1;
    public double ConsScale { get; set; } = 1;
    public List<double> History { get; set; } = [];
}

public sealed class Chokepoint
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Province { get; set; } = "";
    public double Lat { get; set; }
    public double Lon { get; set; }
    /// <summary>open | contested | closed</summary>
    public string Status { get; set; } = "open";
    /// <summary>Nation that closed it on purpose ("" = not closed by decree).</summary>
    public string ClosedBy { get; set; } = "";
}

public sealed class TradeFlow
{
    public string From { get; set; } = "";
    public string To { get; set; } = "";
    /// <summary>The good worth most in this flow.</summary>
    public string Good { get; set; } = "";
    public double Value { get; set; }
}

/// <summary>A nation's trade position and policy.</summary>
public sealed class NationTrade
{
    /// <summary>Import tariff, 0-0.4.</summary>
    public double Tariff { get; set; } = 0.05;
    public List<string> ExportBans { get; set; } = [];
    /// <summary>Strategic reserves per good, in units (1 unit ≈ $1bn at starting prices).</summary>
    public Dictionary<string, double> Stock { get; set; } = [];
    /// <summary>Reserve the nation is building toward, per good (units).</summary>
    public Dictionary<string, double> Targets { get; set; } = [];
    /// <summary>1400s: how much of its own grain a realm's people eat compared with the world average (set so realms start mostly self-sufficient).</summary>
    public double FoodNeed { get; set; } = 1;
    public Dictionary<string, GoodBalance> Goods { get; set; } = [];
    public double ExportValue { get; set; }
    public double ImportValue { get; set; }
    /// <summary>Monthly government income from export levies and tariffs (USD bn).</summary>
    public double Revenue { get; set; }
    /// <summary>Growth effect of prices this month, in percentage points per year.</summary>
    public double PriceEffect { get; set; }
    public double BaseProductivity { get; set; }
    /// <summary>Sea basins the nation trades through.</summary>
    public List<string> Basins { get; set; } = [];
    public List<PartnerValue> TopExports { get; set; } = [];
    /// <summary>Two-way trade per partner each month (kept for the player only).</summary>
    public Dictionary<string, double> Partners { get; set; } = [];
    public List<PartnerValue> TopImports { get; set; } = [];
}

public sealed class GoodBalance
{
    public double Prod { get; set; }
    public double Cons { get; set; }
    public double Imports { get; set; }
    public double Exports { get; set; }
    /// <summary>Share of needs met (production kept + imports + reserves), 0-1.</summary>
    public double Fulfilment { get; set; } = 1;
    public double StockDraw { get; set; }
}

public sealed class PartnerValue
{
    public string Nation { get; set; } = "";
    public string Good { get; set; } = "";
    public double Value { get; set; }
}

// ---------------- engine ----------------

public static class Trade
{
    public static readonly string[] Ids = ["food", "energy", "metals", "rare_earths", "goods", "tech", "arms"];
    public static readonly Dictionary<string, string> Names = new()
    {
        ["food"] = "Food", ["energy"] = "Energy", ["metals"] = "Metals", ["rare_earths"] = "Rare earths",
        ["goods"] = "Consumer goods", ["tech"] = "Technology", ["arms"] = "Arms",
    };
    /// <summary>World output of each good as a share of world GDP (sets the money involved).</summary>
    private static readonly Dictionary<string, double> GdpShare = new()
    {
        ["food"] = 0.03, ["energy"] = 0.035, ["metals"] = 0.015, ["rare_earths"] = 0.002, ["goods"] = 0.06, ["tech"] = 0.05, ["arms"] = 0.006,
    };
    /// <summary>How sharply price reacts to scarcity (higher = more inelastic demand).</summary>
    private static readonly Dictionary<string, double> Steepness = new()
    {
        ["food"] = 2.2, ["energy"] = 3.0, ["metals"] = 1.6, ["rare_earths"] = 2.6, ["goods"] = 1.2, ["tech"] = 1.5, ["arms"] = 1.8,
    };
    /// <summary>Share of export value the exporting government collects (royalties, state firms, taxes).</summary>
    private static readonly Dictionary<string, double> Levy = new()
    {
        ["food"] = 0.05, ["energy"] = 0.3, ["metals"] = 0.12, ["rare_earths"] = 0.15, ["goods"] = 0.04, ["tech"] = 0.05, ["arms"] = 0.08,
    };
    public static readonly HashSet<string> Manufactured = ["goods", "tech", "arms"];

    // ---- the same seven slots, as the 15th century knew them ----
    public static readonly Dictionary<string, string> MedievalNames = new()
    {
        ["food"] = "Grain", ["energy"] = "Timber and fuel", ["metals"] = "Iron and copper", ["rare_earths"] = "Spices and silk",
        ["goods"] = "Cloth and crafts", ["tech"] = "Books and instruments", ["arms"] = "Arms and armour",
    };
    private static readonly Dictionary<string, double> MedievalGdpShare = new()
    {
        ["food"] = 0.10, ["energy"] = 0.03, ["metals"] = 0.02, ["rare_earths"] = 0.025, ["goods"] = 0.06, ["tech"] = 0.006, ["arms"] = 0.012,
    };
    private static readonly Dictionary<string, double> MedievalSteepness = new()
    {
        ["food"] = 2.6, ["energy"] = 1.6, ["metals"] = 1.6, ["rare_earths"] = 1.4, ["goods"] = 1.2, ["tech"] = 1.2, ["arms"] = 1.8,
    };
    /// <summary>Tolls, staple duties and monopolies: the spice trade enriched whoever held the chokepoints.</summary>
    private static readonly Dictionary<string, double> MedievalLevy = new()
    {
        ["food"] = 0.05, ["energy"] = 0.06, ["metals"] = 0.1, ["rare_earths"] = 0.3, ["goods"] = 0.08, ["tech"] = 0.05, ["arms"] = 0.1,
    };

    public static string NameOf(string era, string good) =>
        (era == Domain.Era.Medieval ? MedievalNames : Names).GetValueOrDefault(good, good);
    private static Dictionary<string, double> GdpShareOf(GameState g) => g.IsMedieval() ? MedievalGdpShare : GdpShare;
    private static Dictionary<string, double> SteepnessOf(GameState g) => g.IsMedieval() ? MedievalSteepness : Steepness;
    private static Dictionary<string, double> LevyOf(GameState g) => g.IsMedieval() ? MedievalLevy : Levy;

    // National endowments (approximate shares of world output) for the raw goods; others come from provinces alone.
    private static readonly Dictionary<string, double> EnergyShare = new()
    {
        ["USA"] = 16, ["RUS"] = 12, ["SAU"] = 10, ["CHN"] = 8, ["CAN"] = 5, ["IRN"] = 4.5, ["IRQ"] = 4.5, ["ARE"] = 3.5, ["QAT"] = 3,
        ["AUS"] = 4, ["NOR"] = 2.5, ["KWT"] = 2.5, ["BRA"] = 3, ["IDN"] = 3, ["IND"] = 3, ["KAZ"] = 2, ["DZA"] = 2, ["MEX"] = 2,
        ["NGA"] = 1.8, ["AGO"] = 1.2, ["OMN"] = 1, ["LBY"] = 1, ["VEN"] = 1, ["TKM"] = 1, ["MYS"] = 1, ["COL"] = 1, ["GBR"] = 1,
        ["AZE"] = 0.8, ["EGY"] = 0.8, ["ZAF"] = 1.2, ["ARG"] = 0.8,
    };
    private static readonly Dictionary<string, double> MetalShare = new()
    {
        ["CHN"] = 20, ["AUS"] = 15, ["BRA"] = 10, ["CHL"] = 7, ["RUS"] = 6, ["IND"] = 5, ["PER"] = 4, ["ZAF"] = 4, ["CAN"] = 4,
        ["USA"] = 4, ["COD"] = 3, ["IDN"] = 3, ["KAZ"] = 2, ["UKR"] = 2, ["MEX"] = 1.5, ["SWE"] = 1, ["ZMB"] = 1.2, ["MNG"] = 1,
    };
    private static readonly Dictionary<string, double> RareShare = new()
    {
        ["CHN"] = 68, ["USA"] = 12, ["AUS"] = 6, ["MMR"] = 4, ["RUS"] = 1.5, ["VNM"] = 1, ["BRA"] = 1, ["IND"] = 1, ["MDG"] = 1,
    };
    private static readonly Dictionary<string, double> FoodBonus = new()
    {
        ["USA"] = 1.6, ["BRA"] = 2.2, ["ARG"] = 2.5, ["CAN"] = 1.8, ["AUS"] = 1.8, ["RUS"] = 1.0, ["UKR"] = 2.2, ["FRA"] = 1.0,
        ["THA"] = 1.0, ["VNM"] = 0.8, ["IDN"] = 0.6, ["KAZ"] = 1.2, ["NZL"] = 2.0, ["NLD"] = 1.0, ["MYS"] = 0.8, ["URY"] = 1.6, ["PRY"] = 1.4,
    };
    private static readonly Dictionary<string, double> GoodsBonus = new()
    {
        ["CHN"] = 2.4, ["VNM"] = 1.6, ["BGD"] = 1.4, ["MEX"] = 1.2, ["DEU"] = 1.6, ["ITA"] = 1.2, ["TUR"] = 1.2, ["IND"] = 1.0, ["THA"] = 1.1,
        ["POL"] = 1.1, ["IDN"] = 1.0, ["MYS"] = 1.1, ["KOR"] = 1.3, ["JPN"] = 1.4,
    };
    private static readonly Dictionary<string, double> TechBonus = new()
    {
        ["TWN"] = 4, ["KOR"] = 2.4, ["JPN"] = 1.9, ["CHN"] = 1.5, ["USA"] = 1.4, ["DEU"] = 1.7, ["NLD"] = 1.6, ["ISR"] = 1.5,
        ["MYS"] = 1.6, ["VNM"] = 1.4, ["SGP"] = 2.2, ["IRL"] = 1.5, ["CHE"] = 1.2, ["SWE"] = 1.2, ["FIN"] = 1.2,
    };
    private static readonly Dictionary<string, double> ArmsBonus = new()
    {
        ["USA"] = 3.5, ["RUS"] = 3.0, ["FRA"] = 2.0, ["CHN"] = 1.6, ["GBR"] = 1.6, ["DEU"] = 1.3, ["ISR"] = 2.5, ["KOR"] = 1.6,
        ["ITA"] = 1.3, ["TUR"] = 1.5, ["SWE"] = 1.5, ["ESP"] = 1.1, ["UKR"] = 1.3, ["IND"] = 0.8, ["NOR"] = 1.2, ["POL"] = 1.1,
    };

    private static readonly Dictionary<string, double> Agri = new()
    {
        ["plains"] = 1.0, ["forest"] = 0.6, ["hills"] = 0.7, ["desert"] = 0.15, ["tundra"] = 0.15, ["jungle"] = 0.6, ["mountains"] = 0.35,
    };

    // ---- sea lanes ----

    public static IEnumerable<(string A, string B, string Cp)> LaneList(GameState g) => LanesFor(g).Select(l => (l.A, l.B, l.Cp));

    /// <summary>
    /// 1400: no canals; Red Sea goods cross Egypt overland (the Alexandria portage), and the open-ocean routes exist only
    /// once someone has sailed them (gated by a discovery of the same id).
    /// </summary>
    private static readonly (string A, string B, double Len, string Cp)[] MedievalLanes =
    [
        ("BALTIC", "ATL", 1, "danish"), ("BLACK", "MED", 1, "bosporus"), ("MED", "ATL", 1.5, "gibraltar"),
        ("MED", "RED", 2.5, "alexandria"), ("RED", "INDIAN", 1, "bab"), ("GULF", "INDIAN", 1, "hormuz"),
        ("INDIAN", "WPAC", 2, "malacca"), ("INDIAN", "WPAC", 3.5, "sunda"),
        ("ATL", "INDIAN", 9, "cape_route"), ("WPAC", "EPAC", 8, "pacific_crossing"), ("ATL", "EPAC", 11, "pacific_crossing"),
    ];

    public static (string A, string B, double Len, string Cp)[] LanesFor(GameState g)
    {
        if (!g.IsMedieval()) return Lanes;
        var found = g.Church.Discoveries.Select(d => d.Id).ToHashSet();
        return MedievalLanes.Where(l => l.Cp is not ("cape_route" or "pacific_crossing" or "atlantic_crossing") || found.Contains(l.Cp)).ToArray();
    }

    private static readonly (string Id, string Name, double Lat, double Lon)[] MedievalChokepointSeeds =
    [
        ("hormuz", "Strait of Hormuz", 26.6, 56.3), ("malacca", "Strait of Malacca", 2.2, 102.2), ("alexandria", "Alexandria and the Egyptian portage", 31.2, 29.9),
        ("bab", "Bab-el-Mandeb", 12.6, 43.4), ("bosporus", "Bosporus", 41.1, 29.05), ("gibraltar", "Strait of Gibraltar", 36.0, -5.6),
        ("danish", "The Øresund", 55.6, 12.7), ("sunda", "Sunda Strait", -6.0, 105.8),
    ];

    private static readonly string[] Basins = ["BALTIC", "ATL", "MED", "BLACK", "RED", "GULF", "INDIAN", "WPAC", "EPAC"];

    /// <summary>Basin graph: (a, b, length, chokepoint id or "").</summary>
    private static readonly (string A, string B, double Len, string Cp)[] Lanes =
    [
        ("BALTIC", "ATL", 1, "danish"), ("BLACK", "MED", 1, "bosporus"), ("MED", "ATL", 1.5, "gibraltar"),
        ("MED", "RED", 1.5, "suez"), ("RED", "INDIAN", 1, "bab"), ("GULF", "INDIAN", 1, "hormuz"),
        ("INDIAN", "WPAC", 2, "malacca"), ("INDIAN", "WPAC", 3.5, "sunda"), ("ATL", "EPAC", 2, "panama"),
        ("ATL", "INDIAN", 9, ""), ("WPAC", "EPAC", 8, ""), ("ATL", "EPAC", 11, ""),
    ];

    private static readonly (string Id, string Name, double Lat, double Lon)[] ChokepointSeeds =
    [
        ("hormuz", "Strait of Hormuz", 26.6, 56.3), ("malacca", "Strait of Malacca", 1.3, 103.8), ("suez", "Suez Canal", 30.5, 32.35),
        ("bab", "Bab-el-Mandeb", 12.6, 43.4), ("bosporus", "Bosporus", 41.1, 29.05), ("gibraltar", "Strait of Gibraltar", 36.0, -5.6),
        ("panama", "Panama Canal", 9.1, -79.7), ("danish", "Danish Straits", 55.6, 12.7), ("sunda", "Sunda and Lombok Straits", -8.4, 115.7),
    ];

    /// <summary>Which sea a coastline faces, from its coordinates (rough boxes, good enough for routing).</summary>
    public static string? BasinAt(double lat, double lon)
    {
        if (lon is >= 46.5 and <= 55 && lat is >= 36.5 and <= 47.5) return null; // Caspian: no ocean access
        if (lon is >= 27.5 and <= 42.5 && lat is >= 40 and <= 47.8 && !(lon < 30 && lat < 40.8)) return "BLACK";
        if (lon is >= 9.5 and <= 30.5 && lat is >= 53.5 and <= 66) return "BALTIC";
        if (lon is >= -5.6 and <= 36.5 && lat is >= 30 and <= 46) return "MED";
        if (lon is >= 32 and <= 44 && lat is >= 12 and <= 30) return "RED";
        if (lon is >= 47 and <= 57.5 && lat is >= 23 and <= 31) return "GULF";
        if (lon is >= 20 and < 103 && lat is >= -50 and < 26) return "INDIAN";
        if (lon >= 103 || lon <= -168) return lat < -50 ? "INDIAN" : "WPAC";
        if (lon < -100) return "EPAC";
        if (lat < -18 && lon is > -82 and < -68) return "EPAC";
        if (lat is >= -18 and < 9 && lon < -76.5) return "EPAC";
        if (lat is >= 9 and < 20 && lon < -84) return "EPAC";
        // Inland label points or odd corners: take the nearest sea.
        if (lon is > 20 and < 100 && lat is > 25 and < 50 || lon is > -20 and < 20 && lat is > 0 and < 30)
            return SeaAnchors.OrderBy(a => Dist(lat, lon, a.Lat, a.Lon)).First().Zone;
        return "ATL";
    }

    private static readonly (string Zone, double Lat, double Lon)[] SeaAnchors =
    [
        ("BLACK", 43.3, 34.5), ("MED", 35.5, 17.5), ("MED", 34, 31), ("RED", 20, 38.5), ("GULF", 27, 51.5), ("INDIAN", 15, 62),
        ("INDIAN", 18, 88), ("ATL", 10, -20), ("ATL", 30, -12), ("WPAC", 30, 125),
    ];

    // ---------------- setup ----------------

    /// <summary>Creates the market if needed and fills in a first month of balances (no news), so panels have data at once.</summary>
    public static void Prepare(GameState g)
    {
        if (g.Market is { Ready: true } && g.Nations.Values.Any(n => n.Trade.Goods.Count > 0)) return;
        Ensure(g);
        Run(g, new TurnReport(), new Random(17));
        foreach (var gm in g.Market!.Goods.Values) { gm.Price = 1; gm.History = [1]; }
        Logistics.Run(g, null, null);
    }

    /// <summary>Creates the market for a new game or an older save: province capacities, consumption scales, chokepoints.</summary>
    public static void Ensure(GameState g)
    {
        g.Market ??= new Market();
        foreach (var n in g.Nations.Values) n.Trade ??= new NationTrade();
        if (g.Market.Ready) return;
        var m = g.Market;
        var worldMonthly = g.Nations.Values.Sum(n => n.Gdp) / 12;
        m.BaseWorldGdp = worldMonthly * 12;

        foreach (var good in Ids)
        {
            var raw = new Dictionary<string, double>();
            foreach (var n in g.Nations.Values)
            {
                var provinces = g.ProvincesOf(n.Code).ToList();
                if (provinces.Count == 0) continue;
                var weights = provinces.Select(p => (p, w: g.IsMedieval() ? MedievalWeight(good, p) : ProvinceWeight(good, p))).ToList();
                var sum = weights.Sum(x => x.w);
                var national = g.IsMedieval() ? sum : good switch
                {
                    "energy" => EnergyShare.TryGetValue(n.Code, out var e) ? e * 40 : sum,
                    "metals" => MetalShare.TryGetValue(n.Code, out var mt) ? mt * 40 : sum,
                    "rare_earths" => RareShare.TryGetValue(n.Code, out var r) ? r * 15 : sum * 0.3,
                    "food" => sum * (1 + FoodBonus.GetValueOrDefault(n.Code)),
                    "goods" => sum * GoodsBonus.GetValueOrDefault(n.Code, 0.8),
                    "tech" => sum * TechBonus.GetValueOrDefault(n.Code, 0.6),
                    "arms" => sum * ArmsBonus.GetValueOrDefault(n.Code, 0.4),
                    _ => sum,
                };
                if (national <= 0) continue;
                if (sum <= 0) { weights = provinces.Select(p => (p, w: Math.Max(0.01, p.Population))).ToList(); sum = weights.Sum(x => x.w); }
                foreach (var (p, w) in weights)
                    if (w > 0) raw[p.Id] = national * w / sum;
            }
            var total = raw.Values.Sum();
            if (total <= 0) continue;
            var scale = GdpShareOf(g)[good] * worldMonthly / total;
            foreach (var (id, v) in raw)
            {
                var p = g.Provinces[id];
                p.Capacity ??= [];
                // 1400s output is in millions of ducats: keep far finer amounts than the modern $bn market needs.
                var cap = g.IsMedieval() ? Math.Round(v * scale, 7) : Math.Round(v * scale, 4);
                if (cap >= (g.IsMedieval() ? 0.0000005 : 0.0005)) p.Capacity[good] = cap;
            }
            m.Goods[good] = new GoodMarket();
        }

        foreach (var n in g.Nations.Values)
        {
            n.Trade.BaseProductivity = n.Productivity;
            n.Trade.Basins = NationBasins(g, n.Code);
        }

        if (g.IsMedieval()) m.BasePopulation = g.Provinces.Values.ToDictionary(p => p.Id, p => Math.Max(0.001, p.Population));
        // Calibrate consumption so the world starts roughly balanced.
        var prod = Production(g);
        foreach (var good in Ids)
        {
            var p = prod.Values.Sum(x => x.GetValueOrDefault(good));
            var c = g.Nations.Values.Where(n => n.Alive).Sum(n => RawConsumption(g, n, good, prod.GetValueOrDefault(n.Code)));
            m.Goods[good].ConsScale = c > 0 ? p / c * 0.985 : 1;
        }
        if (g.IsMedieval())
        {
            // Medieval realms fed themselves: each starts close to its own harvest, leaving a little for the grain trade.
            var cs = m.Goods["food"].ConsScale;
            foreach (var n in g.Nations.Values.Where(n => n.Alive))
            {
                var own = prod.GetValueOrDefault(n.Code)?.GetValueOrDefault("food") ?? 0;
                var need = n.Population * cs;
                n.Trade.FoodNeed = need > 0 ? Math.Clamp(own / need * 0.97, 0.6, 1.4) : 1;
            }
        }

        m.Chokepoints = (g.IsMedieval() ? MedievalChokepointSeeds : ChokepointSeeds).Select(s => new Chokepoint
        {
            Id = s.Id, Name = s.Name, Lat = s.Lat, Lon = s.Lon,
            Province = g.Provinces.Values.Where(p => p.Coastal).OrderBy(p => Dist(p.Lat, p.Lon, s.Lat, s.Lon)).First().Id,
        }).ToList();
        m.Ready = true;
    }

    private static double ProvinceWeight(string good, Province p) => good switch
    {
        "food" => p.Population * Agri.GetValueOrDefault(p.Terrain, 0.6) * (p.Resource == "grain" ? 2.2 : p.Resource == "fish" ? 1.5 : 1),
        "energy" => p.Resource switch { "oil" => 5, "gas" => 4, "coal" => 2.5, "uranium" => 1.5, _ => 0.02 },
        "metals" => p.Resource switch { "iron" => 4, "copper" => 4, "gold" => 2, _ => 0.02 },
        "rare_earths" => p.Resource == "rare_earths" ? 5 : 0,
        "goods" => Math.Max(0, p.Gdp) * (0.4 + p.Industry * 0.12),
        "tech" => Math.Max(0, p.Gdp) * (0.2 + p.Industry * 0.1) * (0.4 + p.Development * 0.08),
        "arms" => Math.Max(0, p.Gdp) * (0.3 + p.Industry * 0.1),
        _ => 0,
    };

    /// <summary>Where 15th-century goods came from: grain from farmland, spices from the Indies, silk from China.</summary>
    private static double MedievalWeight(string good, Province p) => good switch
    {
        "food" => p.Population * Agri.GetValueOrDefault(p.Terrain, 0.6) * (p.Resource == "grain" ? 2.2 : p.Resource == "fish" ? 1.5 : 1),
        "energy" => p.Resource is "timber" ? 4 : p.Terrain switch { "forest" => 2, "jungle" => 1.2, "hills" => 0.6, _ => 0.15 } * (0.5 + p.Population * 0.2),
        "metals" => p.Resource switch { "iron" => 4, "copper" => 4, "gold" => 3, "silver" => 3, _ => p.Terrain is "mountains" or "hills" ? 0.3 : 0.02 },
        "rare_earths" => p.Resource is "spices" or "silk" ? 5 : p.Region switch
        {
            "indies" => 3, "india_south" => 2.5, "southeast_asia" => 1.2, "china" => 1.5, "east_africa" => 0.4, "arabia" => 0.6,
            "persia" or "central_asia" => 0.3, _ => 0,
        } * (0.5 + Math.Min(2, p.Population * 0.3)),
        "goods" => Math.Max(0, p.Gdp) * (0.4 + p.Industry * 0.12),
        "tech" => Math.Max(0, p.Gdp) * (0.2 + p.Industry * 0.1) * (0.4 + p.Development * 0.08),
        "arms" => Math.Max(0, p.Gdp) * (0.3 + p.Industry * 0.1),
        _ => 0,
    };

    private static List<string> NationBasins(GameState g, string code)
    {
        var set = new HashSet<string>();
        foreach (var p in g.ProvincesOf(code).Where(p => p.Coastal))
            if (BasinAt(p.Lat, p.Lon) is { } b) set.Add(b);
        if (set.Count > 0) return [.. set];
        // Landlocked: ship through neighbours' ports.
        foreach (var p in g.ProvincesOf(code))
            foreach (var nid in p.Neighbors)
                if (g.Provinces.TryGetValue(nid, out var q) && q.Owner != code)
                    foreach (var c in g.ProvincesOf(q.Owner).Where(x => x.Coastal))
                        if (BasinAt(c.Lat, c.Lon) is { } b) set.Add(b);
        if (set.Count > 0) return [.. set];
        var cap = g.Nations[code].CapitalProvince is { } id && g.Provinces.TryGetValue(id, out var cp) ? cp : g.ProvincesOf(code).FirstOrDefault();
        if (cap == null) return ["ATL"];
        var nearest = g.Provinces.Values.Where(p => p.Coastal && BasinAt(p.Lat, p.Lon) != null).OrderBy(p => Dist(p.Lat, p.Lon, cap.Lat, cap.Lon)).FirstOrDefault();
        return nearest != null ? [BasinAt(nearest.Lat, nearest.Lon)!] : ["ATL"];
    }

    public static double Dist(double lat1, double lon1, double lat2, double lon2)
    {
        var d2r = Math.PI / 180;
        var dlat = (lat2 - lat1) * d2r;
        var dlon = (lon2 - lon1) * d2r;
        var a = Math.Sin(dlat / 2) * Math.Sin(dlat / 2) + Math.Cos(lat1 * d2r) * Math.Cos(lat2 * d2r) * Math.Sin(dlon / 2) * Math.Sin(dlon / 2);
        return 6371 * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    // ---------------- monthly run ----------------

    private static Dictionary<string, Dictionary<string, double>> Production(GameState g)
    {
        var result = new Dictionary<string, Dictionary<string, double>>();
        var m = g.Market!;
        var worldGdp = g.Nations.Values.Where(n => n.Alive).Sum(n => n.Gdp);
        var rawGrowth = m.BaseWorldGdp > 0 ? Math.Pow(Math.Max(0.2, worldGdp / m.BaseWorldGdp), 0.9) : 1;
        foreach (var p in g.Provinces.Values)
        {
            if (p.Capacity == null || p.Capacity.Count == 0) continue;
            var who = p.Controller;
            if (!g.Nations.TryGetValue(who, out var n) || !n.Alive) continue;
            var occupied = p.Controller != p.Owner;
            var baseFactor = (1 - p.Devastation / 150) * (occupied ? 0.5 : 1) * (1 - Math.Max(0, p.Unrest - 50) / 200);
            if (!result.TryGetValue(who, out var bag)) result[who] = bag = [];
            foreach (var (good, cap) in p.Capacity)
            {
                var f = baseFactor * (m.Goods.TryGetValue(good, out var gm) ? gm.Shock : 1);
                f *= Policies.Mult(n, "prod:" + good);
                if (Manufactured.Contains(good))
                    f *= Math.Clamp(n.Productivity / Math.Max(0.01, n.Trade.BaseProductivity), 0.3, 3) * InputFactor(n, good) * Policies.Mult(n, "prod:manufactured");
                else if (g.IsMedieval() && good == "food")
                    f *= Math.Clamp(p.Population / m.BasePopulation.GetValueOrDefault(p.Id, Math.Max(0.001, p.Population)), 0.1, 3);
                else f *= g.IsMedieval() ? Math.Min(1.3, rawGrowth) : rawGrowth;
                bag[good] = bag.GetValueOrDefault(good) + cap * f;
            }
        }
        return result;
    }

    /// <summary>Factories slow down when inputs ran short last month.</summary>
    private static double InputFactor(Nation n, string good)
    {
        double F(string x) => n.Trade.Goods.TryGetValue(x, out var b) ? b.Fulfilment : 1;
        var energy = 0.7 + 0.3 * F("energy");
        return good switch
        {
            "tech" => energy * (0.6 + 0.4 * F("rare_earths")) * (0.85 + 0.15 * F("metals")),
            "arms" => energy * (0.6 + 0.4 * F("metals")) * (0.9 + 0.1 * F("rare_earths")),
            _ => energy * (0.75 + 0.25 * F("metals")),
        };
    }

    private static double RawConsumption(GameState g, Nation n, string good, Dictionary<string, double>? prod)
    {
        double P(string x) => prod?.GetValueOrDefault(x) ?? 0;
        return good switch
        {
            "food" => g.IsMedieval() ? n.Population * n.Trade.FoodNeed : n.Population,
            "energy" => n.Gdp,
            "metals" => (P("goods") + P("tech") + P("arms")) + n.Gdp * 0.02,
            "rare_earths" => P("tech") + P("arms") * 0.5 + n.Gdp * 0.002,
            "goods" => Math.Pow(Math.Max(0, n.Gdp), 0.95),
            "tech" => n.Gdp,
            "arms" => g.ArmyStrength(n.Code) * (g.Enemies(n.Code).Any() ? 2.2 : 1) + n.Gdp * 0.01,
            _ => 0,
        };
    }

    public static void Run(GameState g, TurnReport report, Random rng)
    {
        Ensure(g);
        var m = g.Market;
        var alive = g.Nations.Values.Where(n => n.Alive).ToList();
        UpdateChokepoints(g, report);
        foreach (var gm in m.Goods.Values) gm.Shock = Math.Round(1 + (gm.Shock - 1) * 0.85, 4);

        var prod = Production(g);
        var routes = new RouteBook(g);
        var flows = new Dictionary<(string, string), (double Value, string Good, double Best)>();
        var priceBefore = m.Goods.ToDictionary(kv => kv.Key, kv => kv.Value.Price);
        var exportsByNation = alive.ToDictionary(n => n.Code, _ => 0.0);
        var importsByNation = alive.ToDictionary(n => n.Code, _ => 0.0);
        var levies = alive.ToDictionary(n => n.Code, _ => 0.0);
        var priceEffect = alive.ToDictionary(n => n.Code, _ => 0.0);
        var partnersOut = alive.ToDictionary(n => n.Code, _ => new Dictionary<string, (double V, string G)>());
        var partnersIn = alive.ToDictionary(n => n.Code, _ => new Dictionary<string, (double V, string G)>());

        var before = alive.ToDictionary(n => n.Code, n => n.Trade.Goods.ToDictionary(kv => kv.Key, kv => kv.Value.Fulfilment));
        foreach (var good in Ids)
        {
            if (!m.Goods.TryGetValue(good, out var gm)) continue;
            var produced = new Dictionary<string, double>();
            var needed = new Dictionary<string, double>();
            foreach (var n in alive)
            {
                var t = n.Trade;
                var p = prod.GetValueOrDefault(n.Code)?.GetValueOrDefault(good) ?? 0;
                var c = RawConsumption(g, n, good, prod.GetValueOrDefault(n.Code)) * gm.ConsScale * Policies.Mult(n, "cons:" + good);
                // Tariffs make imports dearer: people buy a little less of what they import.
                if (c > p) c = p + (c - p) * (1 - t.Tariff * 0.5);
                produced[n.Code] = p;
                needed[n.Code] = c;
            }

            // Stockpiling: nations filling reserves buy a little extra each month.
            var stockBuy = new Dictionary<string, double>();
            foreach (var n in alive)
            {
                var reserveGoal = n.Trade.Targets.GetValueOrDefault(good);
                var have = n.Trade.Stock.GetValueOrDefault(good);
                if (reserveGoal > have) stockBuy[n.Code] = Math.Min(reserveGoal - have, Math.Max(0.05, needed[n.Code] * 0.35));
            }

            var supply = new Dictionary<string, double>();
            var demand = new Dictionary<string, double>();
            foreach (var n in alive)
            {
                var net = produced[n.Code] - needed[n.Code] - stockBuy.GetValueOrDefault(n.Code);
                if (net > 0 && !n.Trade.ExportBans.Contains(good)) supply[n.Code] = net;
                else if (net < 0) demand[n.Code] = -net;
            }

            // Allocate imports: each importer buys from reachable exporters, weighted by route, ties and relations.
            var got = demand.Keys.ToDictionary(k => k, _ => 0.0);
            var sold = supply.Keys.ToDictionary(k => k, _ => 0.0);
            var pair = new Dictionary<(string, string), double>();
            for (var it = 0; it < 3; it++)
            {
                var offers = new Dictionary<(string, string), double>();
                var offered = supply.Keys.ToDictionary(k => k, _ => 0.0);
                foreach (var (j, want) in demand)
                {
                    var rest = want - got[j];
                    if (rest <= 1e-6) continue;
                    double total = 0;
                    var cand = new List<(string I, double W)>();
                    foreach (var (i, s) in supply)
                    {
                        var left = s - sold[i];
                        if (left <= 1e-6) continue;
                        var w = routes.Weight(i, j);
                        if (w <= 0) continue;
                        if (good == "arms" && Assembly.ArmsEmbargoed(g, j)) continue;
                        cand.Add((i, left * w));
                        total += left * w;
                    }
                    if (total <= 0) continue;
                    foreach (var (i, sw) in cand)
                    {
                        var x = rest * sw / total;
                        offers[(i, j)] = x;
                        offered[i] += x;
                    }
                }
                if (offers.Count == 0) break;
                foreach (var ((i, j), x) in offers)
                {
                    var left = supply[i] - sold[i];
                    var scale = offered[i] > left ? left / offered[i] : 1;
                    var q = x * scale;
                    if (q <= 0) continue;
                    pair[(i, j)] = pair.GetValueOrDefault((i, j)) + q;
                    got[j] += q;
                    sold[i] += q;
                }
            }

            // Price: world scarcity plus stranded demand nobody could deliver.
            var worldSupply = produced.Values.Sum();
            var worldDemand = needed.Values.Sum() + stockBuy.Values.Sum();
            var unmet = demand.Sum(kv => kv.Value - got[kv.Key]);
            var wanted = demand.Values.Sum();
            var ratio = worldDemand / Math.Max(1e-6, worldSupply);
            var target = Math.Pow(Math.Max(0.2, ratio), SteepnessOf(g)[good]) * (1 + (wanted > 0 ? unmet / wanted : 0) * 1.2);
            gm.Price = Math.Round(Math.Clamp(gm.Price + (Math.Clamp(target, 0.3, 5) - gm.Price) * 0.5, 0.3, 5), 3);
            gm.Supply = Math.Round(worldSupply, 2);
            gm.Demand = Math.Round(worldDemand, 2);
            gm.Traded = Math.Round(pair.Values.Sum(), 2);
            gm.Unmet = Math.Round(unmet, 2);
            gm.History.Add(gm.Price);
            if (gm.History.Count > 36) gm.History.RemoveAt(0);

            // Balances, reserves and money.
            foreach (var n in alive)
            {
                var t = n.Trade;
                var p = produced[n.Code];
                var c = needed[n.Code];
                var imp = got.GetValueOrDefault(n.Code);
                var exp = sold.GetValueOrDefault(n.Code);
                var buy = stockBuy.GetValueOrDefault(n.Code);
                // Production first fills the reserve order, then needs.
                var toStock = Math.Min(buy, Math.Max(0, p - c) + (demand.ContainsKey(n.Code) ? imp : 0));
                if (toStock > 0) t.Stock[good] = Math.Round(t.Stock.GetValueOrDefault(good) + toStock, 3);
                var available = p - exp + imp - toStock;
                var draw = 0.0;
                if (available < c && t.Stock.GetValueOrDefault(good) > 0)
                {
                    draw = Math.Min(c - available, t.Stock[good]);
                    t.Stock[good] = Math.Round(t.Stock[good] - draw, 3);
                    available += draw;
                }
                var fulfil = c <= 1e-6 ? 1 : Math.Clamp(available / c, 0, 1);
                t.Goods[good] = new GoodBalance
                {
                    Prod = Math.Round(p, 3), Cons = Math.Round(c, 3), Imports = Math.Round(imp, 3), Exports = Math.Round(exp, 3),
                    Fulfilment = Math.Round(fulfil, 3), StockDraw = Math.Round(draw, 3),
                };
                exportsByNation[n.Code] += exp * gm.Price;
                importsByNation[n.Code] += imp * gm.Price;
                levies[n.Code] += exp * gm.Price * LevyOf(g)[good] + imp * gm.Price * t.Tariff;
                // Terms of trade: exporters gain, importers lose, as the price moves away from its starting level.
                priceEffect[n.Code] += (exp - imp) * (gm.Price - 1);
            }
            foreach (var ((i, j), q) in pair)
            {
                var v = q * gm.Price;
                var key = string.CompareOrdinal(i, j) < 0 ? (i, j) : (j, i);
                var f = flows.GetValueOrDefault(key);
                flows[key] = (f.Value + v, v > f.Best ? good : f.Good, Math.Max(v, f.Best));
                var po = partnersOut[i].GetValueOrDefault(j); partnersOut[i][j] = (po.V + v, v > po.V ? good : po.G);
                var pi = partnersIn[j].GetValueOrDefault(i); partnersIn[j][i] = (pi.V + v, v > pi.V ? good : pi.G);
            }

            PriceNews(g, report, good, priceBefore[good], gm.Price);
        }

        foreach (var n in alive)
        {
            var t = n.Trade;
            t.ExportValue = Math.Round(exportsByNation[n.Code], 3);
            t.ImportValue = Math.Round(importsByNation[n.Code], 3);
            t.Revenue = Math.Round(levies[n.Code], 3);
            t.PriceEffect = Math.Round(Math.Clamp(priceEffect[n.Code] * 12 / Math.Max(1, n.Gdp) * 100 * 0.5, -6, 6), 2);
            t.TopExports = partnersOut[n.Code].OrderByDescending(kv => kv.Value.V).Take(5)
                .Select(kv => new PartnerValue { Nation = kv.Key, Good = kv.Value.G, Value = Math.Round(kv.Value.V, 3) }).ToList();
            t.TopImports = partnersIn[n.Code].OrderByDescending(kv => kv.Value.V).Take(5)
                .Select(kv => new PartnerValue { Nation = kv.Key, Good = kv.Value.G, Value = Math.Round(kv.Value.V, 3) }).ToList();
        }
        foreach (var tr in g.Treaties.Where(t => t.Type == "trade"))
        {
            double V(string a, string b) => partnersOut.TryGetValue(a, out var d) && d.TryGetValue(b, out var x) ? x.V : 0;
            tr.Flow = Math.Round(V(tr.A, tr.B) + V(tr.B, tr.A), 6);
        }
        // The player's full two-way trade by partner, so a new agreement can be measured against what came before.
        if (g.Nations.TryGetValue(g.PlayerNation, out var pl) && partnersOut.ContainsKey(pl.Code))
            pl.Trade.Partners = partnersOut[pl.Code].Select(kv => (kv.Key, kv.Value.V))
                .Concat(partnersIn[pl.Code].Select(kv => (kv.Key, kv.Value.V)))
                .GroupBy(x => x.Key).ToDictionary(x => x.Key, x => Math.Round(x.Sum(y => y.V), 6));
        m.Flows = flows.OrderByDescending(kv => kv.Value.Value).Take(120)
            .Select(kv => new TradeFlow { From = kv.Key.Item1, To = kv.Key.Item2, Good = kv.Value.Good, Value = Math.Round(kv.Value.Value, 3) }).ToList();

        ShortageNews(g, report, before);
        AiTradePolicy(g, report);
    }

    // ---------------- routes ----------------

    /// <summary>Route weights between nations for one month, with sea-lane distances cached per set of closed chokepoints.</summary>
    private sealed class RouteBook
    {
        private readonly GameState _g;
        private readonly Dictionary<string, Dictionary<(string, string), double>> _dist = [];
        private readonly Dictionary<string, HashSet<string>> _land = [];
        private readonly Dictionary<string, double> _edgeExtra = [];
        private readonly HashSet<string> _closedAll = [];
        private readonly Dictionary<(string, string), double> _cache = [];
        private readonly Dictionary<string, (HashSet<string> Blocked, HashSet<string> Raided)> _interdicted = [];

        private (HashSet<string> Blocked, HashSet<string> Raided) Interdicted(string nation)
        {
            if (!_interdicted.TryGetValue(nation, out var v)) _interdicted[nation] = v = _g.Fleets.Count == 0 ? ([], []) : Navy.Interdicted(_g, nation);
            return v;
        }

        public RouteBook(GameState g)
        {
            _g = g;
            foreach (var p in g.Provinces.Values)
                foreach (var nid in p.Neighbors)
                    if (g.Provinces.TryGetValue(nid, out var q) && q.Controller != p.Controller)
                    {
                        if (!_land.TryGetValue(p.Controller, out var s)) _land[p.Controller] = s = [];
                        s.Add(q.Controller);
                    }
            foreach (var cp in g.Market.Chokepoints)
            {
                if (cp.Status == "contested") _edgeExtra[cp.Id] = 3;
                if (cp.Status == "closed") _closedAll.Add(cp.Id);
            }
        }

        public double Weight(string i, string j)
        {
            if (_cache.TryGetValue((i, j), out var w)) return w;
            w = Compute(i, j);
            _cache[(i, j)] = w;
            return w;
        }

        private double Compute(string i, string j)
        {
            var g = _g;
            if (g.AtWar(i, j)) return 0;
            if (Sanctions.Blocks(g, i, j, "trade")) return 0;
            double cost;
            if (_land.TryGetValue(i, out var nb) && nb.Contains(j)) cost = 1;
            else
            {
                var blocked = new SortedSet<string>();
                foreach (var cp in g.Market.Chokepoints)
                {
                    var owner = g.Provinces.TryGetValue(cp.Province, out var p) ? p.Controller : "";
                    if (owner == "" || owner == i || owner == j) continue;
                    var closed = _closedAll.Contains(cp.Id) && !(g.Allied(owner, i) && g.Allied(owner, j))
                        || g.AtWar(owner, i) || g.AtWar(owner, j)
                        || g.Treaties.Any(t => t.Type == "sanctions" && t.A == owner && (t.B == i || t.B == j));
                    if (closed) blocked.Add(cp.Id);
                }
                // Enemy navies: blockaded seas are off limits, raided seas are dangerous.
                var (bA, rA) = Interdicted(i);
                var (bB, rB) = Interdicted(j);
                var seas = new SortedSet<string>(bA.Concat(bB));
                var raided = rA.Concat(rB).ToHashSet();
                foreach (var z in seas) blocked.Add("zone:" + z);
                var d = Distances(string.Join(",", blocked), blocked);
                var bi = g.Nations[i].Trade.Basins.Where(z => !seas.Contains(z)).ToList();
                var bj = g.Nations[j].Trade.Basins.Where(z => !seas.Contains(z)).ToList();
                cost = double.PositiveInfinity;
                foreach (var a in bi)
                    foreach (var b in bj)
                        cost = Math.Min(cost, a == b ? 2 : d.GetValueOrDefault((a, b), double.PositiveInfinity) + 2);
                if (double.IsPositiveInfinity(cost)) return 0;
                cost += 1 + (raided.Count > 0 && (bi.Any(raided.Contains) || bj.Any(raided.Contains)) ? 4 : 0); // ports, shipping, U-boat risk
            }
            var weight = 1 / (1 + cost * 0.3) * Policies.Mult(g.Nations[i], "trade_weight") * Policies.Mult(g.Nations[j], "trade_weight");
            // A trade agreement opens markets in proportion to its size (0.1 small … 2 sweeping).
            var deal = g.Treaties.FirstOrDefault(t => t.Type == "trade" && ((t.A == i && t.B == j) || (t.A == j && t.B == i)));
            if (deal != null) weight *= 1.4 + 0.4 * Math.Clamp(deal.Value, 0.1, 2);
            if (Assembly.SameBloc(g, i, j)) weight *= 1.5;
            if (g.Allied(i, j)) weight *= 1.2;
            weight *= 1 + g.Opinion(i, j) / 250.0;
            return Math.Max(0.001, weight);
        }

        private Dictionary<(string, string), double> Distances(string key, SortedSet<string> blocked)
        {
            if (_dist.TryGetValue(key, out var d)) return d;
            d = [];
            foreach (var a in Basins) foreach (var b in Basins) d[(a, b)] = a == b ? 0 : double.PositiveInfinity;
            foreach (var l in LanesFor(_g))
            {
                if (l.Cp != "" && blocked.Contains(l.Cp)) continue;
                if (blocked.Contains("zone:" + l.A) || blocked.Contains("zone:" + l.B)) continue;
                var len = l.Len + (l.Cp != "" ? _edgeExtra.GetValueOrDefault(l.Cp) : 0);
                if (len < d[(l.A, l.B)]) { d[(l.A, l.B)] = len; d[(l.B, l.A)] = len; }
            }
            foreach (var k in Basins) foreach (var a in Basins) foreach (var b in Basins)
                        if (d[(a, k)] + d[(k, b)] < d[(a, b)]) d[(a, b)] = d[(a, k)] + d[(k, b)];
            _dist[key] = d;
            return d;
        }
    }

    // ---------------- chokepoints ----------------

    private static void UpdateChokepoints(GameState g, TurnReport report)
    {
        foreach (var cp in g.Market.Chokepoints)
        {
            if (!g.Provinces.TryGetValue(cp.Province, out var p)) continue;
            var before = cp.Status;
            if (cp.ClosedBy != "" && p.Controller != cp.ClosedBy) cp.ClosedBy = ""; // whoever closed it lost the shore
            var fighting = p.Controller != p.Owner || p.SiegeBy != "" || g.Armies.Any(a => a.Province == p.Id && g.AtWar(a.Owner, p.Controller));
            cp.Status = cp.ClosedBy != "" ? "closed" : fighting || g.Enemies(p.Controller).Any() ? "contested" : "open";
            if (before == cp.Status) continue;
            var who = g.Nations.TryGetValue(p.Controller, out var n) ? n.Name : "?";
            var (title, text) = cp.Status switch
            {
                "closed" => ($"{cp.Name} closed", $"{who} has closed the {cp.Name} to shipping. Traders must reroute or go without."),
                "contested" => ($"Shipping risk in the {cp.Name}", $"Fighting and threats around the {cp.Name} have driven up insurance costs and slowed traffic."),
                _ => ($"{cp.Name} reopens", $"Traffic is flowing normally through the {cp.Name} again."),
            };
            report.Events.Add(new WorldEvent { Title = title, Description = text, Kind = "economic", Nations = [p.Controller], Location = p.Id, Province = p.Id, Source = "world" });
        }
    }

    // ---------------- news and AI ----------------

    private static void PriceNews(GameState g, TurnReport report, string good, double before, double after)
    {
        if (before <= 0) return;
        var change = after / before - 1;
        if (Math.Abs(change) < 0.25 && !(after >= 2 && before < 2) && !(after <= 0.6 && before > 0.6)) return;
        var name = NameOf(g.Era, good).ToLowerInvariant();
        var up = change > 0;
        var movers = g.Nations.Values.Where(n => n.Alive && n.Trade.Goods.TryGetValue(good, out var b) && b.Exports > 0)
            .OrderByDescending(n => n.Trade.Goods[good].Exports).Take(3).Select(n => n.Code).ToList();
        report.Events.Add(new WorldEvent
        {
            Title = up ? $"{NameOf(g.Era, good)} prices jump {change * 100:0}%" : $"{NameOf(g.Era, good)} prices slide {-change * 100:0}%",
            Description = up
                ? $"World {name} prices rose to {after:0.00}× their starting level as supply tightened. Exporters gain; importers pay more."
                : $"World {name} prices fell to {after:0.00}× their starting level on plentiful supply, squeezing exporters.",
            Kind = "economic", Nations = movers, Location = movers.FirstOrDefault() ?? "", Source = "world",
        });
    }

    private static void ShortageNews(GameState g, TurnReport report, Dictionary<string, Dictionary<string, double>> before)
    {
        foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Population > 3))
        {
            var food = n.Trade.Goods.GetValueOrDefault("food")?.Fulfilment ?? 1;
            var energy = n.Trade.Goods.GetValueOrDefault("energy")?.Fulfilment ?? 1;
            var prev = before.GetValueOrDefault(n.Code) ?? [];
            if (prev.GetValueOrDefault("food", 1) < 0.8) food = 1;     // already reported
            if (prev.GetValueOrDefault("energy", 1) < 0.8) energy = 1;
            if (food < 0.8)
                report.Events.Add(new WorldEvent
                {
                    Title = $"Food shortages in {n.Name}", Kind = "disaster", Nations = [n.Code], Location = n.CapitalProvince ?? n.Code, Source = "world",
                    Description = g.IsMedieval()
                        ? $"{n.Name} grows only {food * 100:0}% of the grain it needs. Bread prices have tripled; the poor beg at monastery gates and bodies lie unburied by the roads."
                        : $"{n.Name} can cover only {food * 100:0}% of its food needs. Prices are soaring and queues are forming.",
                });
            if (energy < 0.8 && n.Gdp > 100 && !g.IsMedieval())
                report.Events.Add(new WorldEvent
                {
                    Title = $"Energy crisis in {n.Name}", Kind = "economic", Nations = [n.Code], Location = n.CapitalProvince ?? n.Code, Source = "world",
                    Description = $"{n.Name} is short of fuel and power ({energy * 100:0}% of needs). Factories are cutting shifts.",
                });
        }
    }

    /// <summary>Computer-run nations protect themselves: ban food exports in a shortage, lift bans when it passes.</summary>
    private static void AiTradePolicy(GameState g, TurnReport report)
    {
        foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Code != g.PlayerNation))
        {
            var t = n.Trade;
            var food = t.Goods.GetValueOrDefault("food");
            if (food == null) continue;
            var produced = food.Prod >= food.Cons * 0.9;
            if (food.Fulfilment < 0.92 && produced && food.Exports > 0 && !t.ExportBans.Contains("food"))
            {
                t.ExportBans.Add("food");
                if (n.Gdp > 50)
                    report.Events.Add(new WorldEvent
                    {
                        Title = $"{n.Name} bans food exports", Kind = "economic", Nations = [n.Code], Location = n.CapitalProvince ?? n.Code, Source = "world",
                        Description = $"Worried about prices at home, {n.Name} has halted food exports.",
                    });
            }
            else if (food.Fulfilment >= 0.99 && t.ExportBans.Contains("food") && g.Market.Goods["food"].Price < 1.4)
                t.ExportBans.Remove("food");
        }
    }

    // ---------------- policy actions ----------------

    public static string SetTariff(GameState g, Nation n, double rate)
    {
        Ensure(g);
        var before = n.Trade.Tariff;
        n.Trade.Tariff = Math.Round(Math.Clamp(rate, Policies.Limit(n, "tariff_min") ?? 0, Policies.Limit(n, "tariff_max") ?? 0.4), 3);
        if (n.Trade.Tariff - before > 0.08)
            foreach (var p in n.Trade.TopImports.Take(4)) g.AddOpinion(n.Code, p.Nation, -(int)Math.Round((n.Trade.Tariff - before) * 30));
        return $"{n.Name} set import tariffs to {n.Trade.Tariff * 100:0}%.";
    }

    public static string ExportBan(GameState g, Nation n, string good, bool ban)
    {
        Ensure(g);
        good = NormalizeGood(good) ?? throw new ActionException($"unknown good '{good}' (food, energy, metals, rare_earths, goods, tech, arms)");
        if (ban && !n.Trade.ExportBans.Contains(good))
        {
            n.Trade.ExportBans.Add(good);
            foreach (var p in n.Trade.TopExports.Where(p => p.Good == good)) g.AddOpinion(n.Code, p.Nation, -6);
            return $"{n.Name} banned exports of {NameOf(n.Era, good).ToLowerInvariant()}.";
        }
        if (!ban && n.Trade.ExportBans.Remove(good)) return $"{n.Name} lifted its ban on {NameOf(n.Era, good).ToLowerInvariant()} exports.";
        return ban ? "Already banned." : "No ban to lift.";
    }

    /// <summary>Set a reserve target for a good: amount = months of consumption to hold (0 = stop building).</summary>
    public static string Stockpile(GameState g, Nation n, string good, double months)
    {
        Ensure(g);
        good = NormalizeGood(good) ?? throw new ActionException($"unknown good '{good}'");
        months = Math.Clamp(months, 0, 12);
        var cons = n.Trade.Goods.GetValueOrDefault(good)?.Cons ?? 0;
        n.Trade.Targets[good] = Math.Round(cons * months, 3);
        return months <= 0 ? $"{n.Name} stopped building {NameOf(n.Era, good).ToLowerInvariant()} reserves."
            : $"{n.Name} is building a {months:0.#}-month strategic reserve of {NameOf(n.Era, good).ToLowerInvariant()}.";
    }

    public static string SetStrait(GameState g, Nation n, string key, bool close)
    {
        Ensure(g);
        var cp = FindChokepoint(g, key) ?? throw new ActionException($"unknown chokepoint '{key}'");
        var p = g.Provinces[cp.Province];
        if (p.Controller != n.Code) throw new ActionException($"{n.Name} does not control the {cp.Name}");
        if (close)
        {
            if (cp.ClosedBy == n.Code) return "Already closed.";
            cp.ClosedBy = n.Code;
            cp.Status = "closed";
            foreach (var other in g.Nations.Values.Where(o => o.Alive && o.Code != n.Code && !g.Allied(o.Code, n.Code) && o.Gdp > 200))
                g.AddOpinion(n.Code, other.Code, -8);
            return $"{n.Name} closed the {cp.Name} to shipping.";
        }
        if (cp.ClosedBy != n.Code) return "It is not closed by you.";
        cp.ClosedBy = "";
        cp.Status = "open";
        return $"{n.Name} reopened the {cp.Name}.";
    }

    /// <summary>World supply shock for a good (cartel cuts, disasters, gluts): amount = percent change.</summary>
    public static string Shock(GameState g, string good, double percent)
    {
        Ensure(g);
        good = NormalizeGood(good) ?? throw new ActionException($"unknown good '{good}'");
        var gm = g.Market.Goods[good];
        gm.Shock = Math.Round(Math.Clamp(gm.Shock * (1 + Math.Clamp(percent, -40, 40) / 100), 0.5, 1.5), 4);
        return $"World {NameOf(g.Era, good).ToLowerInvariant()} supply {(percent >= 0 ? "+" : "")}{percent:0}%.";
    }

    public static Chokepoint? FindChokepoint(GameState g, string key)
    {
        key = key.Trim().ToLowerInvariant();
        return g.Market.Chokepoints.FirstOrDefault(c => c.Id == key || c.Name.ToLowerInvariant().Contains(key) || key.Contains(c.Id));
    }

    public static string? NormalizeGood(string s)
    {
        s = s.Trim().ToLowerInvariant().Replace(' ', '_');
        if (Ids.Contains(s)) return s;
        return s switch
        {
            "oil" or "gas" or "fuel" or "coal" or "power" => "energy",
            "grain" or "wheat" or "rice" => "food",
            "rare" or "rare_earth" or "rareearths" => "rare_earths",
            "steel" or "iron" or "copper" or "metal" => "metals",
            "chips" or "semiconductors" or "electronics" or "technology" => "tech",
            "weapons" or "munitions" or "ammunition" => "arms",
            "consumer_goods" or "manufactures" => "goods",
            _ => null,
        };
    }
}
