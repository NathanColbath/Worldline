using System.Globalization;
using System.Text;

namespace Worldline.Api.Domain;

/// <summary>
/// The 15th-century rule set, run once a month after the shared engine: fealty and vassals, dynasties and succession,
/// faith and the Church, the estates, levies, plague, exploration, colonies and the native peoples.
/// </summary>
public static partial class MedievalRules
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // ------------------------------------------------------------------ setup

    /// <summary>Starting realm state for a new game, and repairs for older saves. Safe to call repeatedly.</summary>
    public static void Seed(GameState g)
    {
        foreach (var n in g.Nations.Values)
        {
            var r = n.Realm;
            if (r.Estates.Count == 0) SeedEstates(n);
            if (r.Known.Count == 0)
            {
                var home = g.ProvincesOf(n.Code).Select(p => p.Region).Where(x => x != "").Distinct().ToList();
                r.Known = [.. Geography.StartingKnowledge(r.TechGroup, home).OrderBy(x => x)];
            }
        }
        if (g.Church.Papacy == "")
        {
            var rome = g.Provinces.Values.FirstOrDefault(p => p.Owner != "" && (p.Name.Contains("Rome", StringComparison.OrdinalIgnoreCase) || p.Name.Contains("Lazio", StringComparison.OrdinalIgnoreCase) || p.Name.Contains("Latium", StringComparison.OrdinalIgnoreCase)));
            g.Church.Papacy = g.Nations.ContainsKey("PAP") ? "PAP" : rome?.Owner ?? "";
        }
        if (g.Church.Emperor == "")
            g.Church.Emperor = g.Nations.Values.FirstOrDefault(n => n.Realm.Hre && n.Realm.Rank == 1)?.Code ?? "";
        // The Western Schism (1378-1417): a rival pope at Avignon until a council ends it.
        if (g.Turn <= 1 && g.Year < 1417 && g.Church.SchismEndsTurn == 0)
        {
            g.Church.Antipope = g.Nations.ContainsKey("AVI") ? "AVI" : g.Nations.ContainsKey("FRA") ? "FRA" : "";
            g.Church.SchismEndsTurn = (1417 - g.Year) * 12 + 11 - g.Month + 1;
        }
    }

    /// <summary>Crowns that owe more than two years' wealth repudiate their debts: lenders are ruined, the realm's credit and peace go with them.</summary>
    private static void Bankruptcy(GameState g, TurnReport report, Random rng)
    {
        foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Debt > Math.Max(0.002, n.Gdp * 2)))
        {
            var mine = n.Code == g.PlayerNation;
            if (mine && n.Debt < n.Gdp * 3) continue; // the player gets a longer rope, and a warning from the treasurer
            var lenders = n.Realm.Estates.GetValueOrDefault("burghers");
            n.Debt = Math.Round(n.Gdp * 0.25, 5);
            n.Stability = Math.Max(0, n.Stability - 12);
            n.Realm.Legitimacy = Math.Max(0, n.Realm.Legitimacy - 8);
            n.Realm.Prestige = Math.Max(-100, n.Realm.Prestige - 15);
            if (lenders != null) lenders.Loyalty = Math.Max(0, lenders.Loyalty - 25);
            var who = n.Realm.Religion == "catholic" ? "the Florentine and Genoese bankers" : n.Realm.Religion == "sunni" || n.Realm.Religion == "shia" ? "the merchant houses of the bazaar" : "the moneylenders";
            report.Events.Add(Event(g, "economic", $"{n.Name} repudiates its debts",
                $"The treasury of {n.Name} could not meet its obligations. The crown has defaulted, ruining {who}; several were arrested and their goods seized. No one will lend to {n.Name} on good terms for years.",
                Cap(n), rng, n.Code));
        }
    }

    /// <summary>Estates and authority for a realm created mid-game.</summary>
    public static void SeedRealm(Nation n) { if (n.Realm.Estates.Count == 0) SeedEstates(n); }

    private static void SeedEstates(Nation n)
    {
        var gov = n.Government;
        var (nob, cler, burg) = gov switch
        {
            "merchant_republic" or "city_state" => (25.0, 20.0, 55.0),
            "noble_republic" or "elective_monarchy" => (60.0, 20.0, 20.0),
            "theocracy" or "monastic_order" => (25.0, 60.0, 15.0),
            "khanate" or "tribal_chiefdom" or "native_confederation" => (70.0, 20.0, 10.0),
            "empire" or "absolute_monarchy" => (40.0, 30.0, 30.0),
            _ => (50.0, 30.0, 20.0),
        };
        n.Realm.Estates["nobility"] = new Estate { Id = "nobility", Influence = nob, Loyalty = 50 };
        n.Realm.Estates["clergy"] = new Estate { Id = "clergy", Influence = cler, Loyalty = 60 };
        n.Realm.Estates["burghers"] = new Estate { Id = "burghers", Influence = burg, Loyalty = 55 };
        n.Realm.Authority = gov switch { "empire" or "absolute_monarchy" => 60, "merchant_republic" or "city_state" => 55, "khanate" or "tribal_chiefdom" => 35, "elective_monarchy" or "noble_republic" => 30, _ => 45 };
    }

    // ------------------------------------------------------------------ monthly

    public static void Run(GameState g, TurnReport report, Random rng)
    {
        Engine.Phase = "Bankruptcy"; Bankruptcy(g, report, rng);
        // Garrisons left behind after a peace march home.
        foreach (var p in g.Provinces.Values.Where(p => p.Owner != "" && p.Controller != p.Owner && !g.AtWar(p.Owner, p.Controller)))
        { p.Controller = p.Owner; p.SiegeBy = ""; p.SiegeProgress = 0; }
        Engine.Phase = "Feudal"; Feudal(g, report, rng);
        Engine.Phase = "Estates"; Estates(g, report, rng);
        Engine.Phase = "Faith"; Faith(g, report, rng);
        Engine.Phase = "Levies"; Levies(g, report, rng);
        Engine.Phase = "Plague"; Plague(g, report, rng);
        Engine.Phase = "Expeditions"; Expeditions(g, report, rng);
        Engine.Phase = "AiExplore"; AiExplore(g, report, rng);
        Engine.Phase = "Colonies"; Colonies(g, report, rng);
        Engine.Phase = "AiColonize"; AiColonize(g, rng);
        Engine.Phase = "Natives"; Natives(g, report, rng);
        Engine.Phase = "ShareMaps"; ShareMaps(g, rng);
        foreach (var n in g.Nations.Values.Where(n => n.Alive))
        {
            var r = n.Realm;
            r.Prestige = Math.Clamp(r.Prestige * 0.995 + Policies.Add(n, "prestige") * 0.2, -100, 100);
            r.Legitimacy = Math.Clamp(r.Legitimacy + (70 - r.Legitimacy) * 0.01 + Policies.Add(n, "legitimacy") * 0.2 - (r.Excommunicated ? 1.5 : 0) - (r.Regency > 0 ? 0.3 : 0), 0, 100);
            r.Authority = Math.Clamp(r.Authority + Policies.Add(n, "authority") * 0.15, 0, 100);
            if (r.Regency > 0) r.Regency--;
            // Colonists: a trickle from home, more with charters and seafaring.
            if (r.Known.Any(k => Geography.Find(k)?.World != "old") || r.Colonists > 0)
                r.Colonists = Math.Min(20, r.Colonists + Math.Min(0.6, n.Population * 0.004) * Policies.Mult(n, "colonists") * (Tech.Ocean(n) >= 2 ? 1 : 0.4));
        }
    }

    /// <summary>Hooks used by Policies.Mult: how estates, authority and levies change the shared engine.</summary>
    public static double Mult(Nation n, string key)
    {
        if (!n.IsMedieval()) return 1;
        var r = n.Realm;
        return key switch
        {
            // A strong crown collects what it is owed; a weak one sees the lords keep it.
            "revenue" => 0.55 + r.Authority / 100 * 0.6 + (Loyalty(n, "burghers") < 25 ? -0.08 : 0),
            "manpower" => (r.LeviesRaised ? 2.2 : 1) * (0.7 + Loyalty(n, "nobility") / 200) * (0.8 + r.Authority / 250),
            "power" => 1 + (r.Prestige / 1000) - (Loyalty(n, "nobility") < 25 ? 0.08 : 0),
            "prod:food" => r.LeviesRaised ? 0.9 : 1,
            _ => 1,
        };
    }

    /// <summary>Hooks used by Policies.Add.</summary>
    public static double Add(Nation n, string key)
    {
        if (!n.IsMedieval()) return 0;
        var r = n.Realm;
        return key switch
        {
            "stability" => (r.Legitimacy - 60) / 12 + r.Estates.Values.Sum(e => e.Loyalty < 30 ? -(30 - e.Loyalty) / 10 * e.Influence / 40 : 0) - (r.Regency > 0 ? 2 : 0),
            "growth" => r.LeviesRaised ? -0.6 : 0,
            _ => 0,
        };
    }

    public static double Loyalty(Nation n, string estate) => n.Realm.Estates.GetValueOrDefault(estate)?.Loyalty ?? 50;

    /// <summary>How fast a realm learns: the Latin West and the Islamic world lead in 1400, the isolated lag.</summary>
    public static double LearningFactor(Nation n) => n.Realm.TechGroup switch
    {
        "western" => 1.0, "muslim" => 0.9, "chinese" => 0.9, "eastern" => 0.8, "indian" => 0.8, "nomad" => 0.5,
        "sub_saharan" => 0.5, "mesoamerican" or "andean" => 0.45, _ => 0.3,
    };

    public static string HostName(GameState g, Nation n, Province p)
    {
        var count = g.Armies.Count(a => a.Owner == n.Code);
        return n.Realm.TechGroup == "nomad" ? $"Tumen of {p.Name}" : count == 0 ? "Royal Host" : $"Host of {p.Name}";
    }

    public static void CathedralBuilt(GameState g, Nation n, Province p)
    {
        if (n.Realm.Estates.TryGetValue("clergy", out var c)) c.Loyalty = Math.Min(100, c.Loyalty + 8);
        n.Realm.Prestige = Math.Min(100, n.Realm.Prestige + 4);
        n.Realm.Legitimacy = Math.Min(100, n.Realm.Legitimacy + 2);
    }

    private static WorldEvent Event(GameState g, string kind, string title, string description, string province, Random rng, params string[] nations) => new()
    {
        Kind = kind, Title = title, Description = description, Nations = [.. nations.Where(x => x != "")], Location = province, Province = province,
        Source = "world", Day = rng.Next(1, 29),
    };

    private static string Cap(Nation n) => n.CapitalProvince ?? "";
    private static string F(double v) => v.ToString(v < 10 ? "0.##" : "0.#", Inv);
}
