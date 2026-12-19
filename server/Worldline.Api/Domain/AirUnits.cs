using System.Globalization;

namespace Worldline.Api.Domain;

/// <summary>An aircraft type: an airframe fitted with systems. Owner "" = common.</summary>
public sealed class AircraftDesign
{
    public string Id { get; set; } = "";
    public string Owner { get; set; } = "";
    public string Name { get; set; } = "";
    public string Frame { get; set; } = "";
    public List<string> Modules { get; set; } = [];
    /// <summary>Air-to-air power per aircraft.</summary>
    public double Air { get; set; }
    /// <summary>Ground and sea attack per aircraft.</summary>
    public double Ground { get; set; }
    public double Survival { get; set; }
    public double Stealth { get; set; }
    public double Sensors { get; set; }
    /// <summary>Combat radius, km.</summary>
    public double Range { get; set; }
    /// <summary>USD bn for a squadron.</summary>
    public double Cost { get; set; }
    public int Months { get; set; }
    public int Base { get; set; }
    /// <summary>Aircraft in a full squadron.</summary>
    public int Size { get; set; }
}

public sealed class Squadron
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Owner { get; set; } = "";
    public string DesignId { get; set; } = "";
    public int Aircraft { get; set; }
    /// <summary>0-1 readiness (maintenance, pilots, spares).</summary>
    public double Readiness { get; set; } = 1;
    public double Experience { get; set; }
    public string Base { get; set; } = "";
    /// <summary>air_superiority | strike | support | patrol | reserve</summary>
    public string Mission { get; set; } = "patrol";
    public int Sorties { get; set; }
    public int Kills { get; set; }
    public int Losses { get; set; }
}

public static class AirUnits
{
    public sealed record FrameDef(string Id, string Name, int Slots, double Cost, int Months, double Air, double Ground, double Survival, double Range, double Stealth, int Base, int Size, string[] Allowed);
    public sealed record ModuleDef(string Id, string Name, double Cost, string Help, string Requires, Dictionary<string, double> Stats);

    private static readonly string[] Weapons = ["aam_short", "aam_long", "cannon", "bombs", "guided_bombs", "cruise_missile", "anti_ship", "radar", "ecm", "stealth_coat", "engines", "fuel_tanks", "recon_pod"];
    public static readonly FrameDef[] Frames =
    [
        new("light_fighter", "Light fighter", 3, 0.9, 14, 3, 1, 3, 900, 0, 1, 18, Weapons),
        new("multirole", "Multirole fighter", 4, 1.6, 18, 4, 2, 4, 1200, 0, 1, 18, Weapons),
        new("heavy_fighter", "Air-superiority fighter", 5, 2.4, 22, 6, 1, 5, 1500, 0, 1, 16, Weapons),
        new("stealth_fighter", "Stealth fighter", 4, 3.6, 30, 6, 2, 6, 1100, 6, 2, 14, Weapons),
        new("strike", "Strike aircraft", 4, 1.8, 18, 1, 5, 4, 1100, 0, 1, 16, Weapons),
        new("bomber", "Strategic bomber", 5, 4.2, 36, 0, 9, 6, 4500, 0, 2, 10, ["bombs", "guided_bombs", "cruise_missile", "anti_ship", "ecm", "stealth_coat", "radar", "fuel_tanks"]),
        new("drone", "Combat drone", 2, 0.35, 5, 0, 2, 1, 1000, 1, 1, 24, ["guided_bombs", "anti_ship", "recon_pod", "fuel_tanks", "aam_short"]),
        new("awacs", "Airborne early warning", 2, 1.4, 20, 0, 0, 3, 1500, 0, 2, 4, ["radar", "ecm", "fuel_tanks"]),
    ];
    public static readonly ModuleDef[] Systems =
    [
        new("aam_short", "Short-range air-to-air missiles", 0.1, "Dogfight missiles.", "", new() { ["air"] = 2 }),
        new("aam_long", "Long-range air-to-air missiles", 0.25, "Kill enemy aircraft beyond visual range.", "", new() { ["air"] = 4 }),
        new("cannon", "Gun", 0.03, "A little of everything.", "", new() { ["air"] = 0.5, ["ground"] = 0.5 }),
        new("bombs", "Free-fall bombs", 0.05, "Cheap and heavy.", "", new() { ["ground"] = 3 }),
        new("guided_bombs", "Guided bombs", 0.15, "Precise strikes.", "", new() { ["ground"] = 5 }),
        new("cruise_missile", "Cruise missiles", 0.35, "Strike from far away: hits harder and outranges defences.", "", new() { ["ground"] = 4, ["range"] = 800 }),
        new("anti_ship", "Anti-ship missiles", 0.25, "Sinks ships: adds to strike power against fleets and ports.", "", new() { ["ground"] = 3, ["naval"] = 6 }),
        new("radar", "AESA radar", 0.2, "Sees first, shoots first.", "", new() { ["sensors"] = 3 }),
        new("ecm", "Electronic warfare pod", 0.15, "Jams enemy radar: survives longer.", "", new() { ["survival"] = 3 }),
        new("stealth_coat", "Radar-absorbent coating", 0.3, "Harder to detect.", "", new() { ["stealth"] = 2 }),
        new("engines", "Uprated engines", 0.12, "Faster and higher.", "", new() { ["air"] = 1, ["survival"] = 1 }),
        new("fuel_tanks", "Conformal fuel tanks", 0.05, "More range.", "", new() { ["range"] = 500 }),
        new("recon_pod", "Reconnaissance pod", 0.06, "Finds targets for everyone.", "", new() { ["sensors"] = 2 }),
    ];

    public static AircraftDesign Design(string id, string owner, string name, string frame, IEnumerable<string> modules)
    {
        var f = Frames.FirstOrDefault(x => x.Id == frame) ?? throw new ActionException($"unknown airframe '{frame}'");
        var mods = modules.Select(m => m.Trim().ToLowerInvariant()).Where(m => m != "").ToList();
        if (mods.Count > f.Slots) throw new ActionException($"a {f.Name.ToLowerInvariant()} has {f.Slots} hardpoints");
        foreach (var m in mods)
        {
            if (Systems.All(x => x.Id != m)) throw new ActionException($"unknown system '{m}'");
            if (!f.Allowed.Contains(m)) throw new ActionException($"a {f.Name.ToLowerInvariant()} cannot carry {Systems.First(x => x.Id == m).Name.ToLowerInvariant()}");
        }
        var d = new AircraftDesign
        {
            Id = id, Owner = owner, Name = string.IsNullOrWhiteSpace(name) ? f.Name : name.Trim(), Frame = f.Id, Modules = mods,
            Air = f.Air, Ground = f.Ground, Survival = f.Survival, Range = f.Range, Stealth = f.Stealth, Cost = f.Cost, Months = f.Months, Base = f.Base, Size = f.Size,
        };
        foreach (var m in mods)
        {
            var md = Systems.First(x => x.Id == m);
            d.Cost += md.Cost * (f.Id == "drone" ? 0.4 : 1);
            foreach (var (k, v) in md.Stats)
                switch (k)
                {
                    case "air": d.Air += v; break;
                    case "ground": d.Ground += v; break;
                    case "naval": d.Ground += v * 0.3; break;
                    case "survival": d.Survival += v; break;
                    case "stealth": d.Stealth += v; break;
                    case "sensors": d.Sensors += v; break;
                    case "range": d.Range += v; break;
                }
        }
        d.Cost = Math.Round(d.Cost, 3);
        return d;
    }

    private static readonly (string Id, string Name, string Frame, string[] Mods)[] Common =
    [
        ("A-LIGHT", "Light fighter", "light_fighter", ["aam_short", "cannon", "bombs"]),
        ("A-MULTI", "Multirole fighter", "multirole", ["aam_long", "aam_short", "guided_bombs", "radar"]),
        ("A-HEAVY", "Air-superiority fighter", "heavy_fighter", ["aam_long", "aam_long", "aam_short", "radar", "engines"]),
        ("A-STEALTH", "Stealth fighter", "stealth_fighter", ["aam_long", "guided_bombs", "radar", "stealth_coat"]),
        ("A-STRIKE", "Strike aircraft", "strike", ["guided_bombs", "guided_bombs", "ecm", "fuel_tanks"]),
        ("A-BOMBER", "Strategic bomber", "bomber", ["cruise_missile", "guided_bombs", "ecm", "bombs", "fuel_tanks"]),
        ("A-DRONE", "Combat drone", "drone", ["guided_bombs", "recon_pod"]),
        ("A-AWACS", "Airborne early warning", "awacs", ["radar", "ecm"]),
    ];

    private static readonly string[] Wing = ["Falcons", "Eagles", "Hawks", "Ravens", "Lancers", "Vipers", "Wolves", "Griffins", "Swords", "Arrows", "Thunder", "Storm", "Phantoms", "Kestrels", "Harriers", "Spectres"];

    public static string NextName(GameState g, string owner, AircraftDesign d)
    {
        var count = g.Squadrons.Count(s => s.Owner == owner) + 1;
        var ord = World.Ordinal(count);
        var kind = d.Frame switch { "bomber" => "Bomb", "drone" => "Unmanned", "awacs" => "Airborne Control", "strike" => "Strike", _ => "Fighter" };
        return $"{ord} {kind} Squadron \"{Wing[(count * 7 + owner.Length) % Wing.Length]}\"";
    }

    public static AircraftDesign? DesignOf(GameState g, string id) => g.AircraftDesigns.FirstOrDefault(d => d.Id == id);

    /// <summary>Converts the old aggregate air forces into squadrons at airbases; creates common designs.</summary>
    public static void Ensure(GameState g)
    {
        if (g.AircraftDesigns.Count == 0)
            foreach (var (id, name, frame, mods) in Common) g.AircraftDesigns.Add(Design(id, "", name, frame, mods));
        if (g.Squadrons.Count > 0) return;
        foreach (var n in g.Nations.Values.Where(n => n.Alive))
        {
            var bases = g.ProvincesOf(n.Code).Where(p => p.Controller == n.Code).OrderByDescending(p => p.Id == n.CapitalProvince ? 1e9 : p.Gdp).Take(n.Gdp > 1000 ? 4 : n.Gdp > 150 ? 2 : 1).ToList();
            if (bases.Count == 0) continue;
            for (var i = 0; i < bases.Count; i++) bases[i].Airbase = Math.Max(bases[i].Airbase, i == 0 && n.Gdp > 300 ? 3 : i < 2 ? 2 : 1);
            var a = n.Air;
            var rich = Engine.GdpPerCapita(n) > 25;
            void Add(string design, double wings, string mission)
            {
                var d = DesignOf(g, design)!;
                var squadrons = (int)Math.Round(wings);
                for (var i = 0; i < squadrons; i++)
                    g.Squadrons.Add(new Squadron
                    {
                        Id = $"Q{g.NextSquadronId++}", Owner = n.Code, DesignId = design, Aircraft = d.Size, Base = bases[i % bases.Count].Id, Mission = mission,
                        Name = NextName(g, n.Code, d), Readiness = 0.9, Experience = 10,
                    });
            }
            var stealth = n.Code is "USA" or "CHN" ? a.Fighters * 0.2 : 0;
            Add("A-STEALTH", stealth, "air_superiority");
            Add(rich ? "A-HEAVY" : "A-LIGHT", (a.Fighters - stealth) * 0.4, "air_superiority");
            Add("A-MULTI", (a.Fighters - stealth) * 0.6, "patrol");
            Add(n.Gdp > 3000 ? "A-BOMBER" : "A-STRIKE", n.Gdp > 3000 ? a.Strike * 0.3 : a.Strike, "strike");
            if (n.Gdp > 3000) Add("A-STRIKE", a.Strike * 0.7, "strike");
            Add("A-DRONE", a.Drones, "strike");
            if (n.Gdp > 1000) Add("A-AWACS", Math.Max(1, a.Fighters / 20), "patrol");
        }
        foreach (var n in g.Nations.Values) Sync(g, n);
    }

    /// <summary>Keeps the summary numbers (used by older code and the prompt) in step with the squadrons.</summary>
    public static void Sync(GameState g, Nation n)
    {
        double fighters = 0, strike = 0, drones = 0;
        foreach (var s in g.Squadrons.Where(s => s.Owner == n.Code))
        {
            var d = DesignOf(g, s.DesignId);
            if (d == null) continue;
            var wings = s.Aircraft / (double)Math.Max(1, d.Size);
            if (d.Frame == "drone") drones += wings;
            else if (d.Ground > d.Air) strike += wings;
            else fighters += wings;
        }
        n.Air.Fighters = Math.Round(fighters, 2);
        n.Air.Strike = Math.Round(strike, 2);
        n.Air.Drones = Math.Round(drones, 2);
    }

    /// <summary>Air-to-air strength from squadrons flying superiority or patrol, boosted by early-warning aircraft.</summary>
    public static double AirPower(GameState g, Nation n)
    {
        double power = 0, sensors = 0;
        foreach (var s in g.Squadrons.Where(s => s.Owner == n.Code))
        {
            var d = DesignOf(g, s.DesignId);
            if (d == null) continue;
            sensors += d.Sensors * s.Aircraft * s.Readiness;
            if (s.Mission is "air_superiority" or "patrol") power += (d.Air + d.Stealth * 0.5) * s.Aircraft * s.Readiness * (1 + s.Experience * 0.003);
        }
        return power / 20 * (1 + Math.Min(0.3, sensors / 400)) * n.MilitaryQuality * Tech.Mult(n, "air");
    }

    /// <summary>Ground-attack power available against a target province: strike and support squadrons in range.</summary>
    public static List<(Squadron S, AircraftDesign D)> InRange(GameState g, Nation n, Province target, bool includeSupport) =>
        g.Squadrons.Where(s => s.Owner == n.Code && (s.Mission == "strike" || includeSupport && s.Mission == "support") && s.Readiness > 0.25)
            .Select(s => (S: s, D: DesignOf(g, s.DesignId)!)).Where(x => x.D != null && x.D.Ground > 0)
            .Where(x => g.Provinces.TryGetValue(x.S.Base, out var b) && Trade.Dist(b.Lat, b.Lon, target.Lat, target.Lon) <= x.D.Range).ToList();

    public static double Upkeep(GameState g, Nation n) =>
        g.Squadrons.Where(s => s.Owner == n.Code).Sum(s => (DesignOf(g, s.DesignId)?.Cost ?? 0) * s.Aircraft / Math.Max(1.0, DesignOf(g, s.DesignId)?.Size ?? 1) * 0.004);

    // ---------------- orders ----------------

    public static string Build(GameState g, Nation n, Province p, string designKey)
    {
        Ensure(g);
        if (p.Owner != n.Code || p.Controller != n.Code) throw new ActionException($"{n.Name} does not hold {p.Name}");
        var key = designKey.Trim().ToLowerInvariant();
        var d = g.AircraftDesigns.Where(x => x.Owner == "" || x.Owner == n.Code).FirstOrDefault(x => x.Id.ToLowerInvariant() == key || x.Name.ToLowerInvariant() == key)
                ?? g.AircraftDesigns.Where(x => x.Owner == "" || x.Owner == n.Code).FirstOrDefault(x => x.Frame == key || x.Name.ToLowerInvariant().Contains(key))
                ?? throw new ActionException($"unknown aircraft '{designKey}'");
        if (p.Airbase < d.Base) throw new ActionException($"{d.Name} squadrons need a level {d.Base} airbase ({p.Name} is level {p.Airbase})");
        var cost = d.Cost * Math.Clamp(1.4 - Math.Log10(Math.Max(1, Engine.GdpPerCapita(n))) * 0.2, 0.8, 1.4);
        n.Treasury -= cost;
        if (n.Treasury < 0) { n.Debt -= n.Treasury; n.Treasury = 0; }
        n.LastBudget.Investment += cost;
        g.Projects.Add(new Project
        {
            Id = $"P{g.NextProjectId++}", Nation = n.Code, Province = p.Id, Kind = "squadron", DesignId = d.Id, Count = d.Size,
            Label = $"{d.Name} squadron", Cost = Math.Round(cost, 2), Months = d.Months, Gain = 1, StartTurn = g.Turn, StartDate = g.DateLabel,
        });
        return $"{n.Name} ordered a {d.Name.ToLowerInvariant()} squadron for {p.Name} (${cost.ToString("0.#", CultureInfo.InvariantCulture)}bn, {d.Months} months).";
    }

    public static Squadron Find(GameState g, string owner, string key) =>
        g.Squadrons.FirstOrDefault(s => s.Owner == owner && (s.Id == key || string.Equals(s.Name, key, StringComparison.OrdinalIgnoreCase)))
        ?? g.Squadrons.FirstOrDefault(s => s.Owner == owner && s.Name.Contains(key, StringComparison.OrdinalIgnoreCase))
        ?? throw new ActionException($"no squadron '{key}'");

    public static string Rebase(GameState g, Nation n, string key, Province p)
    {
        var s = Find(g, n.Code, key);
        var d = DesignOf(g, s.DesignId)!;
        var friendly = p.Controller == n.Code || g.Allied(n.Code, p.Controller) || g.HasTreaty("military_access", n.Code, p.Controller);
        if (!friendly) throw new ActionException($"{p.Name} is not a friendly base");
        if (p.Airbase < d.Base) throw new ActionException($"{p.Name} needs a level {d.Base} airbase for {d.Name}s (it is level {p.Airbase})");
        s.Base = p.Id;
        s.Readiness = Math.Max(0.3, s.Readiness - 0.15);
        return $"{s.Name} redeployed to {p.Name}.";
    }

    public static string SetMission(GameState g, Nation n, string key, string mission)
    {
        var s = Find(g, n.Code, key);
        mission = mission.Trim().ToLowerInvariant().Replace(' ', '_');
        if (mission is not ("air_superiority" or "strike" or "support" or "patrol" or "reserve")) throw new ActionException("mission must be air_superiority, strike, support, patrol or reserve");
        s.Mission = mission;
        return $"{s.Name}: mission {mission.Replace('_', ' ')}.";
    }

    public static string Disband(GameState g, Nation n, string key)
    {
        var s = Find(g, n.Code, key);
        g.Squadrons.Remove(s);
        Sync(g, n);
        return $"{s.Name} was stood down.";
    }

    // ---------------- strikes and the monthly air war ----------------

    /// <summary>Squadron strike on a province; returns effect strength, applies losses to the squadrons.</summary>
    public static double Strike(GameState g, Nation n, Nation t, Province p, int squadrons, Random rng, List<string> notes)
    {
        var flying = InRange(g, n, p, includeSupport: true).OrderByDescending(x => x.D.Ground * x.S.Aircraft * x.S.Readiness).ToList();
        if (flying.Count == 0) throw new ActionException($"no strike or support squadrons within range of {p.Name}: rebase them closer or build bombers");
        if (squadrons > 0) flying = flying.Take(squadrons).ToList();
        var defence = t.Air.AirDefense / 100 * 0.6 + AirPower(g, t) / Math.Max(1, AirPower(g, t) + AirPower(g, n)) * 0.4;
        double total = 0;
        foreach (var (s, d) in flying)
        {
            var hit = d.Ground * s.Aircraft * s.Readiness / 20 * (1 + s.Experience * 0.004) * (1 - Math.Clamp(defence - d.Stealth * 0.05 - d.Survival * 0.02, 0, 0.85));
            total += hit;
            var lost = (int)Math.Floor(s.Aircraft * Math.Clamp(defence * 0.12 - d.Survival * 0.01 - d.Stealth * 0.01, 0, 0.3) + rng.NextDouble());
            s.Aircraft = Math.Max(0, s.Aircraft - lost);
            s.Losses += lost;
            s.Sorties++;
            s.Readiness = Math.Max(0.1, Math.Round(s.Readiness - 0.12, 3));
            s.Experience = Math.Min(100, s.Experience + 2);
            notes.Add($"{s.Name}{(lost > 0 ? $" lost {lost} aircraft" : "")}");
        }
        g.Squadrons.RemoveAll(s => s.Aircraft <= 0);
        Sync(g, n);
        return total * Tech.Mult(n, "strike");
    }

    public static void Monthly(GameState g, TurnReport report, Random rng)
    {
        Ensure(g);
        // Air battles between enemies whose fighters are within reach of each other's bases.
        foreach (var n in g.Nations.Values.Where(n => n.Alive))
        {
            foreach (var e in g.Enemies(n.Code).Where(e => string.CompareOrdinal(n.Code, e) < 0).Select(e => g.Nations[e]))
            {
                var mine = g.Squadrons.Where(s => s.Owner == n.Code && s.Mission == "air_superiority").ToList();
                var theirs = g.Squadrons.Where(s => s.Owner == e.Code && s.Mission is "air_superiority" or "patrol").ToList();
                if (mine.Count == 0 && theirs.Count == 0) continue;
                var pa = AirPower(g, n); var pb = AirPower(g, e);
                if (pa + pb < 1) continue;
                Attrit(g, mine, pb / (pa + pb) * 0.06, rng, e, theirs);
                Attrit(g, theirs.Where(s => s.Mission == "air_superiority").ToList(), pa / (pa + pb) * 0.06, rng, n, mine);
            }
        }
        foreach (var s in g.Squadrons)
        {
            var heal = s.Mission == "reserve" ? 0.2 : 0.08;
            s.Readiness = Math.Min(1, Math.Round(s.Readiness + heal, 3));
            if (s.Mission == "reserve" && rng.NextDouble() < 0.3)
            {
                var d = DesignOf(g, s.DesignId);
                if (d != null && s.Aircraft < d.Size) s.Aircraft++;
            }
        }
        foreach (var proj in g.Projects.Where(x => x.Kind == "squadron").ToList())
        {
            if (!g.Nations.TryGetValue(proj.Nation, out var n)) { g.Projects.Remove(proj); continue; }
            proj.Progress = Math.Min(proj.Months, proj.Progress + 1);
            if (proj.Progress < proj.Months) continue;
            g.Projects.Remove(proj);
            var d = DesignOf(g, proj.DesignId);
            if (d == null) continue;
            var s = new Squadron { Id = $"Q{g.NextSquadronId++}", Owner = n.Code, DesignId = d.Id, Aircraft = d.Size, Base = proj.Province, Readiness = 0.7, Mission = d.Ground > d.Air ? "strike" : "patrol", Name = NextName(g, n.Code, d) };
            g.Squadrons.Add(s);
            report.Applied.Add($"{n.Name} formed the {s.Name} ({d.Name}) at {g.Provinces[proj.Province].Name}.");
            if (n.Code == g.PlayerNation)
                report.Events.Add(new WorldEvent { Title = $"New squadron: {s.Name}", Description = $"{d.Size} {d.Name.ToLowerInvariant()}s are ready at {g.Provinces[proj.Province].Name}.", Kind = "military", Nations = [n.Code], Location = proj.Province, Province = proj.Province, Source = "world", Day = 20 });
        }
        foreach (var n in g.Nations.Values) Sync(g, n);
    }

    private static void Attrit(GameState g, List<Squadron> list, double share, Random rng, Nation enemy, List<Squadron> enemySquadrons)
    {
        foreach (var s in list)
        {
            var d = DesignOf(g, s.DesignId);
            var lost = (int)Math.Floor(s.Aircraft * share * (1 - (d?.Stealth ?? 0) * 0.05) + rng.NextDouble() * 0.8);
            if (lost <= 0) continue;
            s.Aircraft = Math.Max(0, s.Aircraft - lost);
            s.Losses += lost;
            var victor = enemySquadrons.Count > 0 ? enemySquadrons[rng.Next(enemySquadrons.Count)] : null;
            if (victor != null) { victor.Kills += lost; victor.Experience = Math.Min(100, victor.Experience + 1.5); }
        }
        g.Squadrons.RemoveAll(s => s.Aircraft <= 0);
    }

    public static void AiBuild(GameState g, Random rng)
    {
        foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Code != g.PlayerNation))
        {
            var atWar = g.Enemies(n.Code).Any();
            if (rng.NextDouble() > (atWar ? 0.12 : 0.015) || n.Treasury < n.Gdp * 0.01) continue;
            var bases = g.ProvincesOf(n.Code).Where(p => p.Airbase > 0 && p.Controller == n.Code).ToList();
            if (bases.Count == 0) continue;
            var design = n.Gdp < 80 ? "A-DRONE" : atWar && rng.NextDouble() < 0.5 ? "A-STRIKE" : "A-MULTI";
            try { Build(g, n, bases[rng.Next(bases.Count)], design); } catch (ActionException) { }
        }
    }
}
