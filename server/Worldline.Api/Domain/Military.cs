namespace Worldline.Api.Domain;

/// <summary>One division (or air wing) inside an army. Share is its fraction of the army's troops.</summary>
public sealed class Formation
{
    public string Name { get; set; } = "";
    /// <summary>infantry | mechanized | armour | artillery | airborne | marines | air</summary>
    public string Type { get; set; } = "infantry";
    public double Share { get; set; }
}

public static class Military
{
    public static readonly string[] Types = ["infantry", "mechanized", "armour", "artillery", "airborne", "marines", "air"];

    /// <summary>Relative cost of raising a thousand troops of each type.</summary>
    public static double CostFactor(string type) => type switch
    {
        "armour" => 2.2, "mechanized" => 1.6, "artillery" => 1.5, "air" => 3.0, "marines" => 1.4, "airborne" => 1.5, _ => 1.0,
    };

    private static readonly HashSet<string> Open = ["plains", "desert", "tundra"];
    private static readonly HashSet<string> Rough = ["hills", "mountains", "forest", "jungle"];

    private static string Label(string type) => type switch
    {
        "armour" => "Armoured Division", "mechanized" => "Mechanised Division", "artillery" => "Artillery Brigade",
        "airborne" => "Airborne Brigade", "marines" => "Marine Brigade", "air" => "Air Wing", _ => "Infantry Division",
    };

    public static string NextFormationName(Nation n, string type) => $"{World.Ordinal(++n.DivisionCounter)} {Label(type)}";

    /// <summary>A plausible order of battle for a starting army, richer for better-equipped militaries.</summary>
    public static void SeedFormations(Army a, Nation n, Random rng)
    {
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
        var exp = 1 + Math.Clamp(a.Experience, 0, 100) * 0.002;
        var supply = (0.55 + 0.45 * Math.Clamp(a.Supply, 0, 1)) * Policies.Mult(n, "power") * (n.Air.Edge <= 0 ? 1 : n.Air.Edge);
        if (amphibious) amphibPenalty = Math.Min(1, amphibPenalty + 0.3 * a.LandingSupport);
        return a.Strength * n.MilitaryQuality * (0.4 + 0.6 * a.Morale) * mix * cmd * exp * amphibPenalty * supply;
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
