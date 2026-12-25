namespace Worldline.Api.Domain;

/// <summary>One division (or air wing) inside an army. Share is its fraction of the army's troops.</summary>
public sealed class Formation
{
    public string Name { get; set; } = "";
    /// <summary>infantry | mechanized | armour | artillery | airborne | marines | air</summary>
    public string Type { get; set; } = "infantry";
    public double Share { get; set; }
    /// <summary>The officer commanding this formation (player nations only).</summary>
    public string? CommanderId { get; set; }
}

public static class Military
{
    public static readonly string[] Types = ["infantry", "mechanized", "armour", "artillery", "airborne", "marines", "air"];
    public static readonly string[] MedievalTypes = ["levy", "men_at_arms", "knights", "archers", "crossbowmen", "horse_archers", "bombards"];

    public static string[] TypesFor(string era) => era == Domain.Era.Medieval ? MedievalTypes : Types;

    /// <summary>Reads a unit type for the era, mapping the other era's words across (armour = knights, infantry = levy…).</summary>
    public static string ParseType(string era, string text)
    {
        var t = text.Trim().ToLowerInvariant().Replace(' ', '_').Replace('-', '_');
        if (era != Domain.Era.Medieval) return Types.Contains(t) ? t : "infantry";
        if (MedievalTypes.Contains(t)) return t;
        if (t.StartsWith("knight") || t.Contains("cavalry") || t.Contains("armour") || t.Contains("horse") && !t.Contains("archer")) return "knights";
        if (t.Contains("horse_archer") || t.Contains("mounted_archer")) return "horse_archers";
        if (t.Contains("crossbow")) return "crossbowmen";
        if (t.Contains("archer") || t.Contains("bow")) return "archers";
        if (t.Contains("bombard") || t.Contains("cannon") || t.Contains("artillery") || t.Contains("gun")) return "bombards";
        if (t.Contains("men_at_arms") || t.Contains("mercen") || t.Contains("professional") || t.Contains("mechan")) return "men_at_arms";
        return "levy";
    }

    /// <summary>Relative cost of raising a thousand troops of each type.</summary>
    public static double CostFactor(string type) => type switch
    {
        "armour" => 2.2, "mechanized" => 1.6, "artillery" => 1.5, "air" => 3.0, "marines" => 1.4, "airborne" => 1.5,
        "levy" => 0.5, "men_at_arms" => 1.6, "knights" => 3.0, "archers" => 1.0, "crossbowmen" => 1.2, "horse_archers" => 1.4, "bombards" => 2.5,
        _ => 1.0,
    };

    private static readonly HashSet<string> Open = ["plains", "desert", "tundra"];
    private static readonly HashSet<string> Rough = ["hills", "mountains", "forest", "jungle"];

    private static string Label(string type) => type switch
    {
        "levy" => "Levy", "men_at_arms" => "Company of Men-at-Arms", "knights" => "Banner of Knights", "archers" => "Company of Archers",
        "crossbowmen" => "Company of Crossbowmen", "horse_archers" => "Horde of Horse Archers", "bombards" => "Train of Bombards",
        "armour" => "Armoured Division", "mechanized" => "Mechanised Division", "artillery" => "Artillery Brigade",
        "airborne" => "Airborne Brigade", "marines" => "Marine Brigade", "air" => "Air Wing", _ => "Infantry Division",
    };

    public static string NextFormationName(Nation n, string type) => $"{World.Ordinal(++n.DivisionCounter)} {Label(type)}";

    /// <summary>A plausible order of battle for a starting army, richer for better-equipped militaries.</summary>
    public static void SeedFormations(Army a, Nation n, Random rng)
    {
        if (n.IsMedieval()) { SeedMedieval(a, n, rng); return; }
        var q = n.MilitaryQuality;
        var mix = new Dictionary<string, double>
        {
            ["infantry"] = Math.Max(0.25, 0.62 - 0.25 * (q - 0.5)),
            ["mechanized"] = 0.08 + 0.12 * Math.Max(0, q - 0.6),
            ["armour"] = 0.07 + 0.1 * Math.Max(0, q - 0.6),
            ["artillery"] = 0.12,
            ["air"] = q >= 0.9 ? 0.04 + 0.06 * (q - 0.9) : 0,
            ["airborne"] = q >= 1.1 ? 0.04 : 0,
            ["marines"] = q >= 1.0 ? 0.03 : 0,
        };
        var total = mix.Values.Sum();
        var divisions = (int)Math.Clamp(Math.Round(a.Strength / 15), 2, 10);
        foreach (var (type, w) in mix.Where(kv => kv.Value > 0).OrderByDescending(kv => kv.Value))
        {
            var share = w / total;
            var count = type is "air" or "airborne" or "marines" ? 1 : Math.Max(1, (int)Math.Round(share * divisions));
            for (var i = 0; i < count; i++)
                a.Formations.Add(new Formation { Name = NextFormationName(n, type), Type = type, Share = share / count });
        }
        a.Experience = Math.Round(15 + rng.NextDouble() * 25 * q, 1);
        Normalize(a);
    }

    /// <summary>A 1400 host: mostly levies, a core of men-at-arms and knights, and what the realm is known for.</summary>
    private static void SeedMedieval(Army a, Nation n, Random rng)
    {
        var q = n.MilitaryQuality;
        var group = n.Realm.TechGroup;
        var mix = new Dictionary<string, double>
        {
            ["levy"] = Math.Max(0.3, 0.6 - 0.3 * (q - 0.5)),
            ["men_at_arms"] = 0.12 + 0.12 * Math.Max(0, q - 0.5),
            ["knights"] = group is "western" or "eastern" ? 0.08 + 0.06 * q : group is "muslim" or "indian" ? 0.08 : 0.02,
            ["archers"] = group is "western" or "indian" or "chinese" or "sub_saharan" ? 0.1 : 0.04,
            ["crossbowmen"] = group is "western" or "chinese" ? 0.06 : 0,
            ["horse_archers"] = group is "nomad" ? 0.45 : group is "muslim" or "chinese" ? 0.12 : 0,
            ["bombards"] = n.Research.Done.Contains("bombards") ? 0.03 : 0,
        };
        if (group is "mesoamerican" or "andean" or "north_american" or "oceanic") { mix["knights"] = 0; mix["crossbowmen"] = 0; mix["horse_archers"] = 0; mix["bombards"] = 0; }
        var total = mix.Values.Sum();
        var companies = (int)Math.Clamp(Math.Round(a.Strength / 4), 2, 8);
        foreach (var (type, w) in mix.Where(kv => kv.Value > 0).OrderByDescending(kv => kv.Value))
        {
            var share = w / total;
            var count = type == "bombards" ? 1 : Math.Max(1, (int)Math.Round(share * companies));
            for (var i = 0; i < count; i++)
                a.Formations.Add(new Formation { Name = NextFormationName(n, type), Type = type, Share = share / count });
        }
        a.Experience = Math.Round(10 + rng.NextDouble() * 25 * q, 1);
        Normalize(a);
    }

    public static void Normalize(Army a)
    {
        var sum = a.Formations.Sum(f => f.Share);
        if (sum <= 0) return;
        foreach (var f in a.Formations) f.Share = Math.Round(f.Share / sum, 4);
    }

    /// <summary>Adds newly raised troops as a formation, rebalancing shares.</summary>
    public static void AddTroops(Army a, Nation n, string type, double amount)
    {
        var before = Math.Max(0, a.Strength);
        var after = before + amount;
        foreach (var f in a.Formations) f.Share = f.Share * before / after;
        a.Formations.Add(new Formation { Name = NextFormationName(n, type), Type = type, Share = amount / after });
        a.Strength = Math.Round(after, 1);
        Normalize(a);
    }

    public static double Share(Army a, string type) => a.Formations.Where(f => f.Type == type).Sum(f => f.Share);

    /// <summary>Combat power: troops x quality x morale x the mix of formation types for this terrain x commander x experience.</summary>
    public static double Power(GameState g, Army a, string terrain, bool attacking, bool amphibious)
    {
        var n = g.Nations[a.Owner];
        var open = Open.Contains(terrain);
        var rough = Rough.Contains(terrain);
        double TypeMult(string t) => t switch
        {
            "infantry" => !attacking && rough ? 1.15 : 1.0,
            "mechanized" => open ? 1.15 : 1.0,
            "armour" => open ? (attacking ? 1.45 : 1.2) : rough ? 0.8 : 1.1,
            "artillery" => attacking ? 1.25 : 1.3,
            "airborne" => 1.1,
            "marines" => amphibious ? 1.6 : 1.05,
            "air" => attacking ? 1.5 : 1.3,
            // 15th century: knights win the open field, archers and pikes hold, horse archers rule the steppe.
            "levy" => !attacking && rough ? 0.85 : 0.7,
            "men_at_arms" => 1.25,
            "knights" => open ? (attacking ? 1.9 : 1.4) : rough ? 0.9 : 1.4,
            "archers" => attacking ? 1.0 : 1.4,
            "crossbowmen" => attacking ? 1.05 : 1.35,
            "horse_archers" => open ? 1.7 : rough ? 0.8 : 1.2,
            "bombards" => attacking ? 1.1 : 0.9,
            _ => 1.0,
        };
        var mix = a.Formations.Count == 0 ? 1.0 : a.Formations.Sum(f => f.Share * TypeMult(f.Type));

        var cmd = 1.0;
        var c = a.CommanderId != null ? g.Characters.FirstOrDefault(x => x.Id == a.CommanderId && x.Alive) : null;
        var amphibPenalty = amphibious ? 0.6 + Math.Min(0.4, Share(a, "marines") * 2) : 1.0;
        if (c != null)
        {
            cmd += (c.Skill - 5) * 0.04;
            foreach (var t in c.Traits)
            {
                cmd += t switch
                {
                    "Aggressive" => attacking ? 0.08 : 0,
                    "Defensive expert" => attacking ? 0 : 0.10,
                    "Armour specialist" => Share(a, "armour") * 0.3,
                    "Artillery expert" => Share(a, "artillery") * 0.3,
                    "Brilliant strategist" => 0.10,
                    "Reckless" => attacking ? 0.06 : -0.05,
                    "Cautious" => attacking ? -0.03 : 0.05,
                    "Inspiring" => 0.05,
                    "Veteran" => 0.04,
                    _ => 0,
                };
                if (t == "Amphibious specialist" && amphibious) amphibPenalty = Math.Min(1, amphibPenalty + 0.2);
            }
        }
        cmd *= OrderOfBattle.Bonus(g, a);
        var exp = 1 + Math.Clamp(a.Experience, 0, 100) * 0.002;
        var supply = (0.55 + 0.45 * Math.Clamp(a.Supply, 0, 1)) * Policies.Mult(n, "power") * (n.Air.Edge <= 0 ? 1 : n.Air.Edge);
        if (amphibious) amphibPenalty = Math.Min(1, amphibPenalty + 0.3 * a.LandingSupport);
        // Dug-in garrisons and troops fighting from their own base hold harder.
        var dug = attacking ? 1.0 : (a.Stance == "hold" ? 1.2 : 1.0) * (g.BaseAt(a.LentBy ?? a.Owner, a.Province) != null ? 1.1 : 1.0);
        return a.Strength * n.MilitaryQuality * (0.4 + 0.6 * a.Morale) * mix * cmd * exp * amphibPenalty * supply * dug * ModernWar.Factor(g, n, a);
    }

    /// <summary>After a battle: experience, commander records and memories, and the occasional fallen general.</summary>
    public static void AfterBattle(GameState g, TurnReport report, BattleRecord rec, Army attacker, List<Army> defenders, Random rng)
    {
        var place = g.Provinces[rec.Province].Name;
        void Update(Army a, bool won, string foe)
        {
            a.Experience = Math.Min(100, a.Experience + (won ? 5 : 3));
            var c = a.CommanderId != null ? g.Characters.FirstOrDefault(x => x.Id == a.CommanderId) : null;
            if (c == null) return;
            c.Battles++;
            if (won) c.Victories++;
            Characters.Remember(g, c, won ? $"Won the Battle of {place} against {foe} with the {a.Name}." : $"Lost the Battle of {place} to {foe}.");
            var fell = rng.NextDouble() < (won ? 0.005 : 0.025);
            if (fell)
            {
                Characters.Retire(g, c, $"Killed in action at {place}.", dies: true);
                rec.Notes.Add($"{c.Name} was killed in action.");
                report.Events.Add(new WorldEvent
                {
                    Kind = "military", Title = $"{c.Title} {c.Name} killed at {place}", Source = "world", Province = rec.Province, Day = rec.Day,
                    Description = $"{g.Nations[c.Nation].Name} lost the commander of its {a.Name} in the fighting at {place}.", Nations = [c.Nation],
                });
            }
            else if (!won && c.Nation != g.PlayerNation && rng.NextDouble() < 0.12)
            {
                Characters.Retire(g, c, $"Relieved of command after the defeat at {place}.");
                rec.Notes.Add($"{c.Name} was relieved of command.");
            }
        }
        var defNames = string.Join(" & ", rec.Defenders.Select(d => g.Nations[d].Name));
        if (g.Armies.Contains(attacker)) Update(attacker, rec.AttackerWon, defNames);
        foreach (var d in defenders.Where(g.Armies.Contains)) Update(d, !rec.AttackerWon, g.Nations[rec.Attacker].Name);
        var ac = attacker.CommanderId != null ? g.Characters.FirstOrDefault(x => x.Id == attacker.CommanderId) : null;
        if (ac != null) rec.Notes.Insert(0, $"Attacker commanded by {ac.Title} {ac.Name} (skill {ac.Skill}).");
        foreach (var d in defenders)
        {
            var dc = d.CommanderId != null ? g.Characters.FirstOrDefault(x => x.Id == d.CommanderId) : null;
            if (dc != null) { rec.Notes.Insert(ac != null ? 1 : 0, $"Defender commanded by {dc.Title} {dc.Name} (skill {dc.Skill})."); break; }
        }
    }
}
