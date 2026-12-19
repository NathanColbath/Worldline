namespace Worldline.Api.Domain;

/// <summary>A nation's air force, missile stocks, air defence and nuclear arsenal.</summary>
public sealed class AirForce
{
    /// <summary>Wings of about 20 fighters.</summary>
    public double Fighters { get; set; }
    /// <summary>Wings of strike aircraft and bombers.</summary>
    public double Strike { get; set; }
    /// <summary>Wings of about 30 combat drones.</summary>
    public double Drones { get; set; }
    /// <summary>Salvos of cruise and ballistic missiles.</summary>
    public double Missiles { get; set; }
    /// <summary>National air-defence level 0-100.</summary>
    public double AirDefense { get; set; }
    /// <summary>Combat bonus from the air war this month (1 = even, at peace).</summary>
    public double Edge { get; set; } = 1;
    public double SortiesUsed { get; set; }
    public int Warheads { get; set; }
    /// <summary>0-100 towards a first nuclear test.</summary>
    public double NuclearProgress { get; set; }
    /// <summary>0 normal … 3 maximum readiness.</summary>
    public int Alert { get; set; }
}

public static class Strategic
{
    public sealed record AirKind(string Id, string Name, double Cost, int Months, string Help);
    public static readonly AirKind[] Kinds =
    [
        new("fighters", "Fighter wing", 2.0, 18, "About 20 fighters: wins the air war and protects your skies."),
        new("strike", "Strike wing", 2.5, 18, "Bombers and strike jets: hit factories, depots and armies."),
        new("drones", "Drone wing", 0.3, 4, "About 30 armed drones: cheap strikes and scouting."),
        new("missiles", "Missile salvo", 0.5, 3, "Cruise and ballistic missiles: hard to stop, one use."),
        new("air_defense", "Air-defence batteries", 1.5, 6, "Raises national air defence by 5 (max 100)."),
    ];

    // Starting air forces: fighter wings, strike wings, drone wings, missile salvos, air defence.
    private static readonly Dictionary<string, double[]> Table = new()
    {
        ["USA"] = [90, 40, 20, 60, 70], ["CHN"] = [70, 20, 25, 50, 65], ["RUS"] = [45, 25, 10, 45, 75], ["IND"] = [30, 8, 4, 10, 50],
        ["JPN"] = [18, 2, 2, 6, 60], ["KOR"] = [20, 4, 2, 8, 60], ["FRA"] = [12, 6, 2, 8, 50], ["GBR"] = [10, 4, 2, 6, 50],
        ["DEU"] = [9, 4, 1, 4, 45], ["ITA"] = [9, 3, 1, 3, 40], ["TUR"] = [14, 4, 8, 5, 40], ["ISR"] = [12, 6, 8, 12, 80],
        ["IRN"] = [10, 4, 10, 25, 55], ["PAK"] = [15, 4, 3, 10, 40], ["EGY"] = [15, 3, 2, 3, 35], ["SAU"] = [14, 6, 2, 6, 50],
        ["UKR"] = [3, 1, 12, 4, 45], ["TWN"] = [15, 2, 2, 8, 55], ["AUS"] = [6, 2, 1, 2, 35], ["BRA"] = [6, 1, 0, 1, 25],
        ["PRK"] = [12, 4, 1, 20, 50], ["POL"] = [5, 2, 2, 2, 40], ["GRC"] = [8, 1, 0, 1, 40], ["SWE"] = [5, 1, 0, 1, 40],
    };
    private static readonly Dictionary<string, int> Arsenal = new()
    {
        ["USA"] = 3700, ["RUS"] = 4300, ["CHN"] = 500, ["FRA"] = 290, ["GBR"] = 225, ["IND"] = 170, ["PAK"] = 170, ["ISR"] = 90, ["PRK"] = 50,
    };

    public static void Seed(GameState g)
    {
        foreach (var n in g.Nations.Values.Where(n => n.Alive))
        {
            if (n.Air.Fighters > 0 || n.Air.AirDefense > 0) continue;
            if (Table.TryGetValue(n.Code, out var t)) { n.Air.Fighters = t[0]; n.Air.Strike = t[1]; n.Air.Drones = t[2]; n.Air.Missiles = t[3]; n.Air.AirDefense = t[4]; }
            else
            {
                n.Air.Fighters = Math.Round(Math.Clamp(n.Gdp / 150, 0, 8), 1);
                n.Air.Strike = Math.Round(Math.Clamp(n.Gdp / 600, 0, 3), 1);
                n.Air.Drones = Math.Round(Math.Clamp(n.Gdp / 400, 0, 3), 1);
                n.Air.Missiles = Math.Round(Math.Clamp(n.Gdp / 500, 0, 3), 1);
                n.Air.AirDefense = Math.Round(Math.Clamp(Math.Log10(Math.Max(1, n.Gdp)) * 12, 5, 40), 1);
            }
            n.Air.Warheads = Arsenal.GetValueOrDefault(n.Code);
        }
    }

    public static double Upkeep(GameState g, Nation n) => AirUnits.Upkeep(g, n) + n.Air.AirDefense * 0.004 + n.Air.Warheads * 0.0002;

    public static bool SecondStrike(GameState g, Nation n) =>
        n.Air.Warheads >= 50 && (n.Air.Warheads > 200 || g.Fleets.Any(f => f.Owner == n.Code && f.Groups.Any(x => Navy.DesignOf(g, x.DesignId)?.Submarine == true)));

    private static double AirPower(Nation n) => (n.Air.Fighters * 1.0 + n.Air.Drones * 0.15) * n.MilitaryQuality * Tech.Mult(n, "air");

    public static string Order(GameState g, Nation n, string kind, double count)
    {
        var key = kind.Trim().ToLowerInvariant().Replace(' ', '_');
        if (key is "fighters" or "strike" or "drones")
        {
            // Aircraft now come as squadrons at an airbase.
            var basep = g.ProvincesOf(n.Code).Where(p => p.Controller == n.Code && p.Airbase > 0).OrderByDescending(p => p.Airbase).FirstOrDefault()
                        ?? throw new ActionException($"{n.Name} has no airbase");
            var lines = new List<string>();
            for (var i = 0; i < Math.Clamp((int)Math.Round(count), 1, 6); i++)
                lines.Add(AirUnits.Build(g, n, basep, key == "fighters" ? "A-MULTI" : key == "strike" ? "A-STRIKE" : "A-DRONE"));
            return string.Join(" ", lines);
        }
        var k = Kinds.FirstOrDefault(x => x.Id == key) ?? throw new ActionException($"buy fighters, strike, drones, missiles or air_defense");
        count = Math.Clamp(Math.Round(count), 1, 20);
        var cost = k.Cost * count * Math.Clamp(1.4 - Math.Log10(Math.Max(1, Engine.GdpPerCapita(n))) * 0.2, 0.8, 1.4);
        if (k.Id == "air_defense" && n.Air.AirDefense + Pending(g, n, "air_defense") * 5 >= 100) throw new ActionException("air defence is already at its maximum");
        n.Treasury -= cost;
        if (n.Treasury < 0) { n.Debt -= n.Treasury; n.Treasury = 0; }
        n.LastBudget.Investment += cost;
        var site = n.CapitalProvince ?? g.ProvincesOf(n.Code).First().Id;
        g.Projects.Add(new Project
        {
            Id = $"P{g.NextProjectId++}", Nation = n.Code, Province = site, Kind = "air", Good = k.Id, Count = (int)count,
            Label = count == 1 ? k.Name : $"{count:0} × {k.Name}", Cost = Math.Round(cost, 2), Months = k.Months, Gain = count, StartTurn = g.Turn, StartDate = g.DateLabel,
        });
        return $"{n.Name} ordered {count:0} {k.Name.ToLowerInvariant()}{(count > 1 ? "s" : "")} (${cost:0.#}bn, {k.Months} months).";
    }

    private static double Pending(GameState g, Nation n, string kind) => g.Projects.Where(p => p.Nation == n.Code && p.Kind == "air" && p.Good == kind).Sum(p => p.Count);

    /// <summary>An air or missile strike on an enemy province: factories, an army, a depot or infrastructure.</summary>
    public static string Strike(GameState g, Nation n, Province p, string target, double amount, bool missile, Random rng)
    {
        var t = g.Nations[p.Controller];
        if (!g.AtWar(n.Code, t.Code)) throw new ActionException($"you are not at war with {t.Name}");
        target = target.Trim().ToLowerInvariant();
        if (target is not ("industry" or "army" or "depot" or "infrastructure")) throw new ActionException("strike target must be industry, army, depot or infrastructure");
        double eff;
        var notes = new List<string>();
        if (missile)
        {
            var force = Math.Clamp(Math.Round(amount), 1, 10);
            if (n.Air.Missiles < force) throw new ActionException($"only {n.Air.Missiles:0} missile salvos left");
            n.Air.Missiles -= force;
            eff = force * Math.Clamp(1 - t.Air.AirDefense / 260, 0.1, 1) * 1.3 * Tech.Mult(n, "strike") * (0.8 + rng.NextDouble() * 0.4);
        }
        else eff = AirUnits.Strike(g, n, t, p, (int)Math.Max(0, amount), rng, notes) * (0.8 + rng.NextDouble() * 0.4);
        string what;
        switch (target)
        {
            case "industry":
                p.Devastation = Math.Min(100, p.Devastation + 4 * eff);
                p.Industry = Math.Max(0, Math.Round(p.Industry - 0.12 * eff, 2));
                if (p.Capacity != null) foreach (var k in p.Capacity.Keys.ToList()) p.Capacity[k] = Math.Round(p.Capacity[k] * Math.Max(0.5, 1 - 0.03 * eff), 4);
                what = "factories and power plants";
                break;
            case "army":
                var armies = g.Armies.Where(a => a.Province == p.Id && g.AtWar(a.Owner, n.Code)).ToList();
                foreach (var a in armies) { a.Strength = Math.Round(a.Strength * Math.Max(0.7, 1 - 0.02 * eff), 1); a.Morale = Math.Max(0.1, a.Morale - 0.03 * eff); }
                what = armies.Count > 0 ? $"{armies.Count} enemy army group{(armies.Count > 1 ? "s" : "")}" : "empty positions";
                break;
            case "depot":
                if (p.Depot > 0 && eff > 1.5) p.Depot--;
                p.Devastation = Math.Min(100, p.Devastation + 2 * eff);
                what = "supply depots and rail yards";
                break;
            default:
                p.Development = Math.Max(0, Math.Round(p.Development - 0.1 * eff, 2));
                p.Devastation = Math.Min(100, p.Devastation + 3 * eff);
                what = "bridges, roads and power lines";
                break;
        }
        g.AddOpinion(n.Code, t.Code, -3);
        return $"{n.Name} {(missile ? "missile" : "air")} strike on {p.Name}: hit {what} (effect {eff:0.0}){(notes.Count > 0 ? ". Flown by " + string.Join("; ", notes) : "")}.";
    }

    // ---------------- nuclear ----------------

    public static string SetAlert(GameState g, Nation n, int level)
    {
        if (n.Air.Warheads <= 0) throw new ActionException($"{n.Name} has no nuclear weapons");
        level = Math.Clamp(level, 0, 3);
        var raised = level > n.Air.Alert;
        n.Air.Alert = level;
        if (raised) foreach (var o in g.Nations.Values.Where(o => o.Alive && o.Code != n.Code && o.Gdp > 200)) g.AddOpinion(n.Code, o.Code, -4);
        return level == 0 ? $"{n.Name} stood its nuclear forces down." : $"{n.Name} raised its nuclear alert to level {level}.";
    }

    /// <summary>Nuclear coercion: demand that a target back down.</summary>
    public static string Threaten(GameState g, Nation n, Nation t, Random rng)
    {
        if (n.Air.Warheads <= 0) throw new ActionException($"{n.Name} has no nuclear weapons");
        foreach (var o in g.Nations.Values.Where(o => o.Alive && o.Code != n.Code)) g.AddOpinion(n.Code, o.Code, -6);
        g.AddOpinion(n.Code, t.Code, -25);
        if (t.Air.Warheads > 0 && SecondStrike(g, t)) return $"{t.Name}, a nuclear power, dismissed {n.Name}'s threat and put its own forces on alert.";
        var odds = 0.25 + (n.Air.Alert * 0.1) + (t.Stability < 40 ? 0.15 : 0) - (g.Treaties.Any(x => x.Type == "alliance" && (x.A == t.Code || x.B == t.Code) && g.Nations.TryGetValue(x.A == t.Code ? x.B : x.A, out var ally) && ally.Air.Warheads > 100) ? 0.25 : 0);
        if (rng.NextDouble() < odds)
        {
            if (g.AtWar(n.Code, t.Code))
            {
                try { ActionApplier.Apply(g, new WorldAction { Type = "make_peace", Actor = t.Code, Target = n.Code }, rng); } catch (ActionException) { }
                return $"Under nuclear threat, {t.Name} agreed to end the war.";
            }
            g.Treaties.RemoveAll(x => x.Type == "sanctions" && x.A == t.Code && x.B == n.Code);
            return $"{t.Name} backed down and lifted its measures against {n.Name}.";
        }
        t.WarSupport = Math.Min(100, t.WarSupport + 10);
        return $"{t.Name} refused to bow to {n.Name}'s nuclear threat; its people rally to the flag.";
    }

    /// <summary>A nuclear strike. Catastrophic, and answered in kind by anyone who can.</summary>
    public static string NuclearStrike(GameState g, Nation n, Province p, TurnReport? report, Random rng)
    {
        var t = g.Nations[p.Controller];
        if (n.Air.Warheads <= 0) throw new ActionException($"{n.Name} has no nuclear weapons");
        if (!g.AtWar(n.Code, t.Code)) throw new ActionException($"you are not at war with {t.Name}");
        n.Air.Warheads -= 1;
        Devastate(g, p);
        t.Stability = Math.Max(0, t.Stability - 30);
        foreach (var o in g.Nations.Values.Where(o => o.Alive && o.Code != n.Code)) g.AddOpinion(n.Code, o.Code, -80);
        n.Stability = Math.Max(0, n.Stability - 10);
        var line = $"{n.Name} used a nuclear weapon on {p.Name}.";
        // Retaliation from the target or a nuclear ally.
        var avenger = new[] { t }.Concat(g.Treaties.Where(x => x.Type == "alliance" && (x.A == t.Code || x.B == t.Code)).Select(x => g.Nations[x.A == t.Code ? x.B : x.A]))
            .FirstOrDefault(x => x.Alive && x.Air.Warheads > 0 && SecondStrike(g, x));
        if (avenger != null)
        {
            var targets = g.ProvincesOf(n.Code).Where(x => x.Controller == n.Code).OrderByDescending(x => x.Gdp).Take(3).ToList();
            foreach (var q in targets) Devastate(g, q);
            avenger.Air.Warheads = Math.Max(0, avenger.Air.Warheads - targets.Count);
            n.Stability = Math.Max(0, n.Stability - 35);
            line += $" {avenger.Name} retaliated against {string.Join(", ", targets.Select(x => x.Name))}.";
        }
        report?.Events.Add(new WorldEvent { Title = "Nuclear attack", Description = line, Kind = "disaster", Nations = [n.Code, t.Code], Location = p.Id, Province = p.Id, Source = "world", Day = 15 });
        return line;
    }

    private static void Devastate(GameState g, Province p)
    {
        p.Population = Math.Round(p.Population * 0.4, 4);
        p.Devastation = 100;
        p.Unrest = 100;
        p.Development = Math.Max(0, p.Development - 4);
        p.Industry = Math.Max(0, p.Industry - 5);
        if (p.Capacity != null) foreach (var k in p.Capacity.Keys.ToList()) p.Capacity[k] = Math.Round(p.Capacity[k] * 0.1, 4);
        foreach (var a in g.Armies.Where(a => a.Province == p.Id).ToList()) a.Strength = Math.Round(a.Strength * 0.2, 1);
        foreach (var nid in p.Neighbors)
            if (g.Provinces.TryGetValue(nid, out var q)) { q.Devastation = Math.Min(100, q.Devastation + 35); q.Population = Math.Round(q.Population * 0.92, 4); }
    }

    // ---------------- monthly ----------------

    public static void Run(GameState g, TurnReport report, Random rng)
    {
        foreach (var n in g.Nations.Values.Where(n => n.Alive))
        {
            n.Air.SortiesUsed = 0;
            var enemies = g.Enemies(n.Code).Select(e => g.Nations[e]).ToList();
            if (enemies.Count == 0) n.Air.Edge = 1;
            else
            {
                var support = g.Squadrons.Where(s => s.Owner == n.Code && s.Mission == "support").Sum(s => (AirUnits.DesignOf(g, s.DesignId)?.Ground ?? 0) * s.Aircraft * s.Readiness) / 400;
                var mine = AirUnits.AirPower(g, n) + n.Air.AirDefense * 0.1;
                var theirs = enemies.Sum(e => AirUnits.AirPower(g, e) + e.Air.AirDefense * 0.1);
                n.Air.Edge = Math.Round(Math.Clamp(1 + 0.2 * Math.Tanh((mine - theirs) / Math.Max(1, mine + theirs) * 2) + Math.Min(0.08, support), 0.85, 1.25), 3);
            }
            // Nuclear programme.
            if (Policies.Has(n, "nuclear_program"))
            {
                if (n.Air.Warheads == 0)
                {
                    n.Air.NuclearProgress = Math.Min(100, n.Air.NuclearProgress + 2.5 * Tech.Mult(n, "nuclear"));
                    if (n.Air.NuclearProgress >= 100)
                    {
                        n.Air.Warheads = 3;
                        foreach (var o in g.Nations.Values.Where(o => o.Alive && o.Code != n.Code)) g.AddOpinion(n.Code, o.Code, -15);
                        report.Events.Add(new WorldEvent { Title = $"{n.Name} tests a nuclear weapon", Description = $"Seismic stations detected an underground nuclear test in {n.Name}. The world now counts one more nuclear power.", Kind = "military", Nations = [n.Code], Location = n.CapitalProvince ?? "", Province = n.CapitalProvince ?? "", Source = "world", Day = 12 });
                    }
                }
                else if (n.Air.Warheads < 300) n.Air.Warheads += 1;
            }
            // Deterrence: an alert lowers enemies' appetite for war.
            if (n.Air.Alert > 0) foreach (var e in enemies) e.WarSupport = Math.Max(0, e.WarSupport - n.Air.Alert * 1.5);
        }
        AirUnits.Monthly(g, report, rng);
        AirUnits.AiBuild(g, rng);
        foreach (var proj in g.Projects.Where(x => x.Kind == "air").ToList())
        {
            if (!g.Nations.TryGetValue(proj.Nation, out var n)) { g.Projects.Remove(proj); continue; }
            proj.Progress = Math.Min(proj.Months, proj.Progress + 1);
            if (proj.Progress < proj.Months) continue;
            g.Projects.Remove(proj);
            switch (proj.Good)
            {
                case "fighters": n.Air.Fighters += proj.Count; break;
                case "strike": n.Air.Strike += proj.Count; break;
                case "drones": n.Air.Drones += proj.Count; break;
                case "missiles": n.Air.Missiles += proj.Count; break;
                case "air_defense": n.Air.AirDefense = Math.Min(100, n.Air.AirDefense + 5 * proj.Count); break;
            }
            report.Applied.Add($"{n.Name} took delivery of {proj.Label}.");
        }
        AiAir(g, report, rng);
    }

    private static void AiAir(GameState g, TurnReport report, Random rng)
    {
        foreach (var n in g.Nations.Values.Where(n => n.Alive && HighCommand.Controls(g, n.Code, "air")))
        {
            var enemies = g.Enemies(n.Code).ToList();
            if (enemies.Count == 0) continue;
            var player = n.Code == g.PlayerNation;
            var target = g.Provinces.Values.Where(p => enemies.Contains(p.Controller) && (g.Armies.Any(a => a.Province == p.Id && a.Owner == p.Controller) || p.Industry > 4))
                .Where(p => p.Neighbors.Any(id => g.Provinces.TryGetValue(id, out var q) && q.Controller == n.Code))
                .OrderByDescending(p => g.Armies.Where(a => a.Province == p.Id).Sum(a => a.Strength) + p.Industry * 10).FirstOrDefault();
            if (target == null) continue;
            try
            {
                if (AirUnits.InRange(g, n, target, true).Count > 0)
                {
                    var line = Strike(g, n, target, g.Armies.Any(a => a.Province == target.Id) ? "army" : "industry", 2, false, rng);
                    report.Applied.Add(line);
                    if (player) HighCommand.Log(g, n, "air", line);
                }
                if (n.Air.Missiles >= 2 && rng.NextDouble() < 0.25 && !(player && n.Command.Posture == "defensive"))
                {
                    var line = Strike(g, n, target, "industry", 2, true, rng);
                    report.Applied.Add(line);
                    if (target.Owner == g.PlayerNation)
                        report.Events.Add(new WorldEvent { Title = $"Missiles strike {target.Name}", Description = line, Kind = "battle", Nations = [n.Code, g.PlayerNation], Location = target.Id, Province = target.Id, Source = "world", Day = rng.Next(2, 27) });
                }
            }
            catch (ActionException) { }
            if (!player && rng.NextDouble() < 0.1 && n.Treasury > n.Gdp * 0.01)
                try { Order(g, n, "missiles", Math.Max(1, Math.Round(n.Gdp / 800))); } catch (ActionException) { }
        }
    }
}
