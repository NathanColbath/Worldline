namespace Worldline.Api.Domain;

/// <summary>A private military company for hire.</summary>
public sealed class Pmc
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Home { get; set; } = "";
    /// <summary>Thousands of contractors available.</summary>
    public double Available { get; set; }
    /// <summary>USD bn a month per thousand contractors.</summary>
    public double Price { get; set; }
    /// <summary>0-100: fighting quality.</summary>
    public double Quality { get; set; }
    /// <summary>0-100: how likely they are to commit atrocities.</summary>
    public double Brutality { get; set; }
}

/// <summary>A government secretly arming one side of someone else's conflict.</summary>
public sealed class Proxy
{
    public string Id { get; set; } = "";
    public string Sponsor { get; set; } = "";
    public string Target { get; set; } = "";
    /// <summary>rebels | government</summary>
    public string Side { get; set; } = "rebels";
    /// <summary>USD bn a month.</summary>
    public double Budget { get; set; }
    public int Since { get; set; }
    public bool Exposed { get; set; }
    public bool Active { get; set; } = true;
}

/// <summary>
/// The industrial and technological side of war: ammunition and fuel stockpiles with production lines, military
/// railways, cyber warfare, combat drones, satellites and anti-satellite weapons, private military companies, and
/// proxy wars.
/// </summary>
public static class ModernWar
{
    private static readonly (string Name, string Home, double Quality, double Brutality)[] Companies =
    [
        ("Blackthorn Security", "USA", 75, 25), ("Wagram Group", "RUS", 65, 70), ("Sable Ridge", "GBR", 80, 15),
        ("Iron Lotus Services", "CHN", 60, 35), ("Desert Hawk Logistics", "ARE", 55, 45), ("Condor Risk", "ZAF", 60, 55),
    ];

    public static void Ensure(GameState g)
    {
        if (g.IsMedieval()) return;
        foreach (var n in g.Nations.Values.Where(n => !n.Forces.Ready))
        {
            var f = n.Forces;
            f.Ready = true;
            var big = Math.Log10(n.Gdp + 1);
            f.AmmoLines = Math.Max(1, (int)Math.Round(big * 1.2 * n.MilitaryQuality));
            f.FuelLines = Math.Max(1, (int)Math.Round(big * 1.1));
            f.Rail = n.Gdp > 2000 ? 2 : n.Gdp > 300 ? 1 : 0;
            f.CyberOffense = Math.Round(Math.Min(90, big * 12 * n.MilitaryQuality + (n.Code is "USA" or "CHN" or "RUS" or "ISR" or "PRK" or "IRN" ? 25 : 0)), 1);
            f.CyberDefense = Math.Round(Math.Min(90, big * 13 * n.MilitaryQuality), 1);
            f.Drones = Math.Round(n.Gdp > 1000 ? big * n.MilitaryQuality * 3 : n.Gdp > 100 ? big : 0, 1);
            f.Satellites = n.Code switch { "USA" => 60, "CHN" => 40, "RUS" => 25, "IND" or "FRA" or "GBR" or "JPN" => 8, "DEU" or "ISR" or "ITA" or "KOR" => 4, _ => 0 };
            f.Asat = n.Code is "USA" or "CHN" or "RUS" or "IND" ? 3 : 0;
        }
        if (g.Pmcs.Count == 0)
            foreach (var (name, home, q, b) in Companies)
                g.Pmcs.Add(new Pmc { Id = $"PMC{g.Pmcs.Count + 1}", Name = name, Home = home, Available = 20, Price = 0.012 * (0.7 + q / 100), Quality = q, Brutality = b });
    }

    /// <summary>Combat multiplier from stockpiles, drones and satellites (applied to an army's power).</summary>
    public static double Factor(GameState g, Nation n, Army a)
    {
        if (g.IsMedieval() || !n.Forces.Ready) return 1;
        var f = n.Forces;
        var ammo = f.Ammo >= 1 ? 1 : 0.6 + 0.4 * Math.Max(0, f.Ammo);
        var fuel = f.Fuel >= 1 ? 1 : 0.8 + 0.2 * Math.Max(0, f.Fuel);
        var total = Math.Max(1, g.ArmyStrength(n.Code));
        var drones = 1 + Math.Min(0.2, f.Drones * 0.1 / Math.Max(1, total / 100));
        var sats = 1 + Math.Min(0.06, f.Satellites / 1000);
        return ammo * fuel * drones * sats;
    }

    public static void Run(GameState g, TurnReport report, Random rng)
    {
        if (g.IsMedieval()) return;
        Ensure(g);
        foreach (var n in g.Nations.Values.Where(n => n.Alive))
        {
            var f = n.Forces;
            var war = WarAftermath.AtWar(g, n.Code);
            // Stockpiles: war eats them, production lines refill them; in peace they fill to six months.
            var fought = report.BattleRecords.Any(b => b.Attacker == n.Code || b.Defenders.Contains(n.Code));
            var moving = g.Armies.Count(a => a.Owner == n.Code && a.Target != null);
            f.Ammo = Math.Round(Math.Clamp(f.Ammo - (war ? (fought ? 1.0 : 0.4) : 0) + f.AmmoLines * 0.25, 0, war ? 12 : Math.Max(6, f.Ammo)), 2);
            f.Fuel = Math.Round(Math.Clamp(f.Fuel - (war ? 0.3 + Math.Min(0.7, moving * 0.1) : 0) + f.FuelLines * 0.25 * (n.Trade.Goods.TryGetValue("energy", out var en) && en.Prod + en.Imports < en.Cons * 0.85 ? 0.5 : 1), 0, war ? 12 : Math.Max(6, f.Fuel)), 2);
            if (war && (f.Ammo < 1 || f.Fuel < 1) && n.Code == g.PlayerNation && g.Turn % 2 == 0)
                g.PendingNotes.Add($"Shortages: {(f.Ammo < 1 ? $"ammunition {f.Ammo:0.0} months" : "")}{(f.Ammo < 1 && f.Fuel < 1 ? ", " : "")}{(f.Fuel < 1 ? $"fuel {f.Fuel:0.0} months" : "")} left; armies fight weaker.");
            // Upkeep of lines and drones.
            n.Treasury -= (f.AmmoLines + f.FuelLines) * Math.Max(0.005, n.Gdp * 0.00002) + f.Drones * 0.002;
            // Rail speeds resupply of armies at home.
            if (f.Rail > 0)
                foreach (var a in g.Armies.Where(a => a.Owner == n.Code && g.Provinces.TryGetValue(a.Province, out var p) && p.Owner == n.Code))
                    a.Supply = Math.Min(1, a.Supply + 0.05 * f.Rail);
            if (n.Treasury < 0) { n.Debt -= n.Treasury; n.Treasury = 0; }
        }
        // Contractors: paid monthly; unpaid ones walk off.
        foreach (var a in g.Armies.Where(a => a.Contractor != null).ToList())
        {
            var pmc = g.Pmcs.FirstOrDefault(p => p.Id == a.Contractor);
            var n = g.Nations.GetValueOrDefault(a.Owner);
            if (pmc == null || n == null) continue;
            var bill = a.Strength * pmc.Price;
            n.Treasury -= bill;
            if (n.Treasury < 0 && n.Debt > n.Gdp * 1.5)
            {
                g.Armies.Remove(a); pmc.Available += a.Strength;
                report.Events.Add(new WorldEvent { Kind = "military", Title = $"{pmc.Name} walks off the job", Description = $"Unpaid, {pmc.Name}'s contractors abandoned their posts for {n.Name}.", Nations = [n.Code], Source = "world", Day = rng.Next(3, 27) });
                continue;
            }
            if (n.Treasury < 0) { n.Debt -= n.Treasury; n.Treasury = 0; }
            if (WarAftermath.AtWar(g, n.Code) && rng.NextDouble() < pmc.Brutality / 900)
            {
                n.Forces.WarCrimes = Math.Min(100, n.Forces.WarCrimes + 4);
                report.Events.Add(new WorldEvent { Kind = "military", Title = $"{pmc.Name} accused of massacre", Description = $"Reports say {pmc.Name} contractors working for {n.Name} killed civilians near {g.Provinces.GetValueOrDefault(a.Province)?.Name}.", Nations = [n.Code], Province = a.Province, Location = a.Province, Source = "world", Day = rng.Next(3, 27) });
            }
        }
        foreach (var p in g.Pmcs) p.Available = Math.Min(40, p.Available + 0.5);

        // Proxy wars: money and weapons flow; exposure is always a risk.
        foreach (var px in g.Proxies.Where(p => p.Active).ToList())
        {
            if (!g.Nations.TryGetValue(px.Sponsor, out var s) || !g.Nations.TryGetValue(px.Target, out var t) || !s.Alive || !t.Alive) { px.Active = false; continue; }
            s.Treasury -= px.Budget; if (s.Treasury < 0) { s.Debt -= s.Treasury; s.Treasury = 0; }
            var punch = px.Budget / Math.Max(0.05, t.Gdp * 0.0005);
            if (px.Side == "rebels")
            {
                t.Strife.Level = Math.Min(100, t.Strife.Level + Math.Min(6, punch * 1.5));
                t.Stability = Math.Max(0, t.Stability - Math.Min(1.5, punch * 0.3));
                if (t.Strife.Stage == "civil_war" && g.Nations.TryGetValue(t.Strife.Rebels, out var reb))
                    foreach (var a in g.Armies.Where(a => a.Owner == reb.Code)) a.Strength = Math.Round(a.Strength * (1 + Math.Min(0.04, punch * 0.01)), 1);
            }
            else
            {
                t.Strife.Level = Math.Max(0, t.Strife.Level - Math.Min(5, punch));
                t.MilitaryQuality = Math.Min(2.5, t.MilitaryQuality * (1 + Math.Min(0.003, punch * 0.001)));
                g.AddOpinion(t.Code, s.Code, 1);
            }
            if (!px.Exposed && rng.NextDouble() < 0.04 + t.Intel.CounterIntel / 800)
            {
                px.Exposed = true;
                if (px.Side == "rebels") { g.AddOpinion(t.Code, s.Code, -40); foreach (var o in g.Nations.Values.Where(o => o.Alive && g.Allied(o.Code, t.Code) && o.Code != t.Code)) g.AddOpinion(o.Code, s.Code, -10); }
                report.Events.Add(new WorldEvent { Kind = "diplomatic", Title = $"{s.Name} caught arming {(px.Side == "rebels" ? "rebels in" : "the government of")} {t.Name}", Description = px.Side == "rebels" ? $"Captured weapons and intercepted payments prove that {s.Name} has been arming {t.Name}'s rebels." : $"{s.Name}'s secret military aid to {t.Name} is now public.", Nations = [s.Code, t.Code], Source = "world", Day = rng.Next(3, 27), Location = t.CapitalProvince ?? "" });
            }
        }
        // Computer-run powers wage proxy wars on rivals now and then.
        if (rng.NextDouble() < 0.05 * Realism.Wildness(g))
        {
            var sponsor = g.Nations.Values.Where(n => n.Alive && n.Code != g.PlayerNation && n.Gdp > 800).OrderBy(_ => rng.Next()).FirstOrDefault();
            var target = sponsor == null ? null : g.Nations.Values.Where(n => n.Alive && n.Code != sponsor.Code && g.Opinion(sponsor.Code, n.Code) < -45 && n.Stability < 60 && !g.AtWar(sponsor.Code, n.Code)).OrderBy(_ => rng.Next()).FirstOrDefault();
            if (sponsor != null && target != null && !g.Proxies.Any(p => p.Active && p.Sponsor == sponsor.Code && p.Target == target.Code))
                g.Proxies.Add(new Proxy { Id = $"PX{g.Proxies.Count + 1}", Sponsor = sponsor.Code, Target = target.Code, Side = "rebels", Budget = Math.Round(Math.Max(0.05, sponsor.Gdp * 0.0002), 2), Since = g.Turn });
        }
        // Computer-run cyberattacks between enemies.
        if (rng.NextDouble() < 0.08)
        {
            var att = g.Nations.Values.Where(n => n.Alive && n.Code != g.PlayerNation && n.Forces.CyberOffense > 40).OrderBy(_ => rng.Next()).FirstOrDefault();
            var vic = att == null ? null : g.Nations.Values.Where(n => n.Alive && n.Code != att.Code && g.Opinion(att.Code, n.Code) < -40).OrderBy(_ => rng.Next()).FirstOrDefault();
            if (att != null && vic != null) Cyber(g, att, vic, new[] { "grid", "banks", "military" }[rng.Next(3)], rng, report);
        }
    }

    private static string Cyber(GameState g, Nation att, Nation vic, string kind, Random rng, TurnReport? report)
    {
        var odds = Math.Clamp(0.5 + (att.Forces.CyberOffense - vic.Forces.CyberDefense) / 100, 0.05, 0.95);
        var caught = rng.NextDouble() < 0.25 + vic.Forces.CyberDefense / 300;
        string result;
        if (rng.NextDouble() < odds)
        {
            switch (kind)
            {
                case "grid": vic.Productivity *= 0.995; vic.Stability = Math.Max(0, vic.Stability - 1.5); result = $"Blackouts roll across {vic.Name} as its power grid is hacked."; break;
                case "banks": vic.Finance.Confidence = Math.Max(-1, vic.Finance.Confidence - 0.15); vic.Finance.Index = Math.Round(vic.Finance.Index * 0.96, 1); result = $"{vic.Name}'s banks freeze for two days after a cyberattack."; break;
                case "military": foreach (var a in g.Armies.Where(a => a.Owner == vic.Code)) a.Supply = Math.Max(0, a.Supply - 0.2); result = $"{vic.Name}'s military logistics network is crippled by malware."; break;
                case "elections": vic.Politics.Approval = Math.Max(3, vic.Politics.Approval - 5); vic.Strife.Level = Math.Min(100, vic.Strife.Level + 5); result = $"A flood of leaked emails and fake stories hits {vic.Name}'s government."; break;
                default: vic.Trade.ExportValue *= 0.98; result = $"{vic.Name}'s ports grind to a halt after a cyberattack."; break;
            }
        }
        else result = $"A cyberattack on {vic.Name}'s {kind} was detected and stopped.";
        if (caught) { g.AddOpinion(vic.Code, att.Code, -25); result += $" Investigators blame {att.Name}."; }
        report?.Events.Add(new WorldEvent { Kind = "military", Title = $"Cyberattack on {vic.Name}", Description = result, Nations = caught ? [vic.Code, att.Code] : [vic.Code], Source = "world", Day = rng.Next(3, 27), Location = vic.CapitalProvince ?? "" });
        return result;
    }

    /// <summary>Player and game-master commands for the modern war machine.</summary>
    public static string Command(GameState g, Nation n, WorldAction a, Random rng)
    {
        Ensure(g);
        var f = n.Forces;
        void Pay(double v) { n.Treasury -= v; if (n.Treasury < 0) { n.Debt -= n.Treasury; n.Treasury = 0; } }
        switch (a.Type)
        {
            case "build_production":
            {
                var lines = Math.Clamp((int)Math.Round(a.Amount <= 0 ? 1 : a.Amount), 1, 10);
                var kind = a.Text.Trim().ToLowerInvariant();
                if (kind is not ("ammo" or "ammunition" or "fuel")) throw new ActionException("text = ammo or fuel");
                Pay(lines * Math.Max(0.05, n.Gdp * 0.0006));
                if (kind == "fuel") f.FuelLines += lines; else f.AmmoLines += lines;
                return $"{n.Name} opens {lines} new {(kind == "fuel" ? "fuel" : "ammunition")} production line{(lines == 1 ? "" : "s")}.";
            }
            case "build_rail":
                if (f.Rail >= 3) throw new ActionException("Your military rail network is already complete.");
                Pay(Math.Max(0.2, n.Gdp * 0.003));
                f.Rail++;
                return $"{n.Name} extends its military railways and depots (level {f.Rail}/3): armies on home soil resupply faster.";
            case "cyber_invest":
            {
                var off = a.Text.Trim().ToLowerInvariant() is "offense" or "offence" or "attack";
                Pay(Math.Max(0.05, n.Gdp * 0.0008));
                if (off) f.CyberOffense = Math.Min(100, f.CyberOffense + 8); else f.CyberDefense = Math.Min(100, f.CyberDefense + 8);
                return $"Cyber {(off ? "offence" : "defence")} now {(off ? f.CyberOffense : f.CyberDefense):0}/100.";
            }
            case "cyber_attack":
            {
                var t = g.FindNation(a.Target) ?? throw new ActionException("Name the target country.");
                var kind = string.IsNullOrWhiteSpace(a.Text) ? "grid" : a.Text.Trim().ToLowerInvariant();
                if (kind is not ("grid" or "banks" or "military" or "elections" or "ports")) throw new ActionException("text = grid, banks, military, elections or ports");
                if (f.LastCyber == g.Turn) throw new ActionException("Your hackers have already run an operation this month.");
                f.LastCyber = g.Turn;
                return Cyber(g, n, t, kind, rng, null);
            }
            case "buy_drones":
            {
                var amt = Math.Clamp(a.Amount <= 0 ? 1 : a.Amount, 0.5, 50);
                Pay(amt * 0.15);
                f.Drones = Math.Round(f.Drones + amt, 1);
                return $"{n.Name} buys {amt * 100:0} combat drones (fleet now {f.Drones * 100:0}). They strengthen every army in battle.";
            }
            case "drone_strike":
            {
                if (f.Drones < 0.5) throw new ActionException("You need at least 50 drones.");
                var army = g.Armies.FirstOrDefault(x => x.Id == a.Army || x.Name.Equals(a.Army, StringComparison.OrdinalIgnoreCase)) ?? throw new ActionException("Name the enemy army to strike.");
                if (!g.AtWar(n.Code, army.Owner)) throw new ActionException("You are not at war with that army's owner.");
                if (f.LastDrone == g.Turn) throw new ActionException("Your drone fleet has already flown its strike this month.");
                f.LastDrone = g.Turn;
                var loss = Math.Round(Math.Min(army.Strength * (0.004 + Math.Min(0.012, f.Drones / 400)), 3 + f.Drones * 0.15), 1);
                army.Strength = Math.Round(army.Strength - loss, 1); army.Morale = Math.Max(0.1, army.Morale - 0.05);
                f.Drones = Math.Round(Math.Max(0, f.Drones - 0.2), 1);
                if (rng.NextDouble() < 0.15) { f.WarCrimes = Math.Min(100, f.WarCrimes + 2); return $"Drone swarms hit the {army.Name}: {loss:0.#}k casualties. Some strikes hit civilians, and the footage is everywhere."; }
                return $"Drone swarms hit the {army.Name}: {loss:0.#}k casualties and shaken morale.";
            }
            case "launch_satellites":
            {
                var amt = Math.Clamp(a.Amount <= 0 ? 2 : a.Amount, 1, 20);
                Pay(amt * 0.4);
                f.Satellites = Math.Round(f.Satellites + amt, 1);
                return $"{n.Name} launches {amt:0} satellites (now {f.Satellites:0}): better intelligence on everyone, and sharper targeting.";
            }
            case "build_asat":
                Pay(1.5); f.Asat += 1;
                return $"{n.Name} builds an anti-satellite missile ({f.Asat:0} ready).";
            case "asat_strike":
            {
                if (f.Asat < 1) throw new ActionException("You have no anti-satellite weapons.");
                var t = g.FindNation(a.Target) ?? throw new ActionException("Name the target country.");
                if (t.Forces.Satellites < 1) throw new ActionException($"{t.Name} has no satellites to shoot down.");
                f.Asat -= 1;
                var kill = Math.Min(t.Forces.Satellites, Math.Round(2 + rng.NextDouble() * 4));
                t.Forces.Satellites -= kill;
                g.AddOpinion(t.Code, n.Code, -40);
                foreach (var o in g.Nations.Values.Where(o => o.Alive && o.Forces.Satellites > 0 && o.Code != t.Code && o.Code != n.Code)) { g.AddOpinion(o.Code, n.Code, -10); o.Forces.Satellites = Math.Max(0, o.Forces.Satellites - (rng.NextDouble() < 0.2 ? 1 : 0)); }
                return $"{n.Name} destroys {kill:0} of {t.Name}'s satellites. The debris cloud threatens everyone's spacecraft; the world is alarmed.";
            }
            case "hire_pmc":
            {
                var pmc = g.Pmcs.FirstOrDefault(p => p.Id == a.Target || p.Name.Equals(a.Target, StringComparison.OrdinalIgnoreCase) || p.Name.StartsWith(a.Target, StringComparison.OrdinalIgnoreCase)) ?? throw new ActionException($"No such company. Companies: {string.Join(", ", g.Pmcs.Select(p => p.Name))}");
                var k = Math.Clamp(a.Amount <= 0 ? 5 : a.Amount, 1, pmc.Available);
                if (k < 1) throw new ActionException($"{pmc.Name} has no contractors free.");
                var prov = g.FindProvince(a.Province) ?? (n.CapitalProvince != null ? g.Provinces.GetValueOrDefault(n.CapitalProvince) : null) ?? throw new ActionException("Name a province to deploy them.");
                if (!(prov.Controller == n.Code || prov.Owner == n.Code || g.Allied(prov.Controller != "" ? prov.Controller : prov.Owner, n.Code) || g.Proxies.Any(p => p.Active && p.Sponsor == n.Code && p.Target == prov.Owner)))
                    throw new ActionException("Contractors can deploy to your land, an ally's, or a country where you back one side.");
                pmc.Available -= k;
                var army = new Army
                {
                    Id = $"A{g.NextArmyId++}", Name = $"{pmc.Name} contractors", Owner = n.Code, Province = prov.Id, Strength = Math.Round(k, 1), Morale = 0.75 + pmc.Quality / 400,
                    Experience = pmc.Quality * 0.6, Contractor = pmc.Id,
                };
                army.Formations = [new Formation { Name = $"{pmc.Name} assault group", Type = "infantry", Share = 0.7 }, new Formation { Name = $"{pmc.Name} support", Type = "mechanized", Share = 0.3 }];
                g.Armies.Add(army);
                return $"{n.Name} hires {k:0.#}k contractors from {pmc.Name} ({Era.Money(g, k * pmc.Price)} a month), deployed to {prov.Name}. Deniable, expensive, and not always disciplined.";
            }
            case "proxy_war":
            {
                var t = g.FindNation(a.Target) ?? throw new ActionException("Name the country.");
                if (t.Code == n.Code) throw new ActionException("Not your own country.");
                var side = a.Text.Trim().ToLowerInvariant() is "government" or "regime" or "state" ? "government" : "rebels";
                var budget = Math.Round(Math.Clamp(a.Amount <= 0 ? n.Gdp * 0.0002 : a.Amount, 0.01, Math.Max(0.05, n.Gdp * 0.01)), 3);
                var px = g.Proxies.FirstOrDefault(p => p.Active && p.Sponsor == n.Code && p.Target == t.Code);
                if (px == null) g.Proxies.Add(px = new Proxy { Id = $"PX{g.Proxies.Count + 1}", Sponsor = n.Code, Target = t.Code, Since = g.Turn });
                px.Side = side; px.Budget = budget;
                return side == "rebels"
                    ? $"{n.Name} secretly arms {t.Name}'s opposition: {Era.Money(g, budget)} a month in weapons and cash. If it comes out, {t.Name} will not forgive it."
                    : $"{n.Name} backs {t.Name}'s government with {Era.Money(g, budget)} a month in weapons and advisers.";
            }
            case "end_proxy":
            {
                var t = g.FindNation(a.Target) ?? throw new ActionException("Name the country.");
                var px = g.Proxies.FirstOrDefault(p => p.Active && p.Sponsor == n.Code && p.Target == t.Code) ?? throw new ActionException($"You are not backing anyone in {t.Name}.");
                px.Active = false;
                return $"{n.Name} stops its support in {t.Name}.";
            }
        }
        throw new ActionException("Unknown modern-war action.");
    }

    public static string Digest(GameState g, Nation me)
    {
        var f = me.Forces;
        var px = g.Proxies.Where(p => p.Active && (p.Sponsor == me.Code || p.Target == me.Code) && (p.Sponsor == me.Code || p.Exposed)).ToList();
        return $"War machine: ammunition {f.Ammo:0.#} months ({f.AmmoLines} lines), fuel {f.Fuel:0.#} months ({f.FuelLines} lines), rail {f.Rail}/3, cyber {f.CyberOffense:0}/{f.CyberDefense:0}, drones {f.Drones * 100:0}, satellites {f.Satellites:0}, ASAT {f.Asat:0}." +
               (px.Count > 0 ? " Proxy wars: " + string.Join("; ", px.Select(p => $"{p.Sponsor} arms the {p.Side} in {p.Target}{(p.Exposed ? " (exposed)" : "")}")) : "");
    }
}
