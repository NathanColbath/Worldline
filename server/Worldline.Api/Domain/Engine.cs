namespace Worldline.Api.Domain;

/// <summary>
/// The deterministic half of a turn: economy, unrest, armies, battles and occupation.
/// The AI decides *what* nations try to do; the engine decides what physically happens.
/// </summary>
public static class Engine
{
    public static readonly Dictionary<string, double> TerrainDefense = new()
    {
        ["plains"] = 1.0, ["desert"] = 1.05, ["forest"] = 1.15, ["tundra"] = 1.1,
        ["hills"] = 1.25, ["jungle"] = 1.3, ["mountains"] = 1.55,
    };

    private static readonly Dictionary<string, double> ResourceValue = new()
    {
        ["oil"] = 1.25, ["gas"] = 1.15, ["rare_earths"] = 1.2, ["uranium"] = 1.1, ["gold"] = 1.1, ["iron"] = 1.08,
        ["coal"] = 1.05, ["copper"] = 1.08, ["grain"] = 1.04, ["timber"] = 1.02, ["fish"] = 1.02, ["none"] = 1.0,
        ["silver"] = 1.12, ["spices"] = 1.15, ["silk"] = 1.12,
    };

    public static double GdpPerCapita(Nation n) => n.Gdp / Math.Max(n.Population, 0.01); // thousands USD

    public static double RawOutput(Province p, Nation owner) =>
        p.Population * (0.55 + 0.05 * p.Development + 0.04 * p.Industry)
        * ResourceValue.GetValueOrDefault(p.Resource, 1.0) * (1 + Concessions.Boost(p))
        * (1 - p.Devastation / 200)
        * (1 - Math.Max(0, p.Unrest - 40) / 250);

    /// <summary>Monthly upkeep, in USD billions, for one thousand troops.</summary>
    public static double UpkeepPerThousand(Nation n) => n.IsMedieval() ? 0.0008 * (0.6 + 0.4 * n.MilitaryQuality) * (n.Realm.LeviesRaised ? 2.5 : 1) : Math.Max(0.004, 0.00065 * GdpPerCapita(n)) * (0.6 + 0.4 * n.MilitaryQuality);

    /// <summary>Which system the turn is in, for diagnosing a stalled turn.</summary>
    private static volatile string phase = "";
    private static readonly bool Trace = Environment.GetEnvironmentVariable("WL_TRACE") is { Length: > 0 };
    public static string Phase { get => phase; set { phase = value; if (Trace) { Console.Error.WriteLine("PHASE " + value); Console.Error.Flush(); } } }

    public static void RecalculateEconomy(GameState g)
    {
        foreach (var n in g.Nations.Values)
        {
            double gdp = 0, pop = 0;
            foreach (var p in g.ProvincesOf(n.Code))
            {
                p.Gdp = RawOutput(p, n) * n.Productivity * (p.Controller == p.Owner ? 1 : 0.35);
                gdp += p.Gdp; pop += p.Population;
            }
            n.Gdp = Math.Round(gdp, 2);
            n.Population = Math.Round(pop, 3);
            n.Alive = pop > 0 || g.ProvincesOf(n.Code).Any();
            var inv = n.LastBudget.Investment;
            n.LastBudget = ProjectBudget(g, n);
            n.LastBudget.Investment = inv;
        }
    }

    /// <summary>Gives a game (new or old) every system's starting data. Safe to call repeatedly.</summary>
    public static void EnsureSystems(GameState g)
    {
        g.Attach();
        Institutions.Settle(g);
        Markets.Ensure(g);
        Navy.Ensure(g);
        Espionage.Seed(g);
        Tech.Seed(g);
        Population.Seed(g);
        if (g.IsMedieval())
        {
            MedievalRules.Seed(g);
            return;
        }
        Strategic.Seed(g);
        AirUnits.Ensure(g);
        Politics.Seed(g, new Random(7));
        Assembly.Seed(g);
        Terrorism.Seed(g);
        foreach (var n in g.Nations.Values.Where(n => n.CounterTerror == 0)) n.CounterTerror = Math.Round(Math.Clamp(Math.Log10(Math.Max(1, n.Gdp)) * 9, 3, 40), 1);
    }

    /// <summary>Runs the simulation for one month after AI actions have been applied.</summary>
    public static void Simulate(GameState g, TurnReport report, Random rng)
    {
        var medieval = g.IsMedieval();
        if (!medieval) { Engine.Phase = "Strategic.Run"; Strategic.Run(g, report, rng); }
        Engine.Phase = "Warfare.RunOperations"; Warfare.RunOperations(g, report, rng);
        Engine.Phase = "Warfare.RunStances"; Warfare.RunStances(g, report);
        Engine.Phase = "ContactBattles"; ContactBattles(g, report, rng);
        Engine.Phase = "Navy.Run"; Navy.Run(g, report, rng);
        Engine.Phase = "MoveArmies"; MoveArmies(g, report, rng);
        Engine.Phase = "Logistics.Run"; Logistics.Run(g, report, rng);
        Engine.Phase = "UpdateWars"; UpdateWars(g, report);
        Engine.Phase = "Construction.Tick"; Construction.Tick(g, report);
        Engine.Phase = "Construction.AiBuild"; Construction.AiBuild(g, rng);
        Engine.Phase = "Navy.AiBuild"; Navy.AiBuild(g, rng);
        Engine.Phase = "Policies.AiAdopt"; Policies.AiAdopt(g, report, rng);
        Engine.Phase = "Trade.Run"; Trade.Run(g, report, rng);
        Engine.Phase = "Espionage.Run"; Espionage.Run(g, report, rng);
        Engine.Phase = "Tech.Run"; Tech.Run(g, report);
        if (!medieval) { Engine.Phase = "Assembly.Run"; Assembly.Run(g, report, rng); }
        Engine.Phase = "Population.Run"; Population.Run(g, report, rng);
        if (!medieval) { Engine.Phase = "Terrorism.Run"; Terrorism.Run(g, report, rng); }
        Engine.Phase = "Markets.Run"; Markets.Run(g, report, rng);
        Engine.Phase = "UpdateEconomy"; UpdateEconomy(g, report);
        Engine.Phase = "UpdateSociety"; UpdateSociety(g, report, rng);
        if (medieval) { Engine.Phase = "MedievalRules.Run"; MedievalRules.Run(g, report, rng); }
        else { Engine.Phase = "Politics.Run"; Politics.Run(g, report, rng); }
        Engine.Phase = "RecalculateEconomy"; RecalculateEconomy(g);
        Engine.Phase = "CleanupDeadNations"; CleanupDeadNations(g, report);

        g.Month++;
        if (g.Month > 12) { g.Month = 1; g.Year++; }
        g.Turn++;
        g.UpdatedUtc = DateTime.UtcNow;
    }

    // ---------------- military ----------------

    public static void PlanAiArmies(GameState g)
    {
        foreach (var nation in g.Nations.Values.Where(n => n.Alive && HighCommand.Controls(g, n.Code, "army")))
        {
            var player = nation.Code == g.PlayerNation;
            var posture = player ? nation.Command.Posture : "balanced";
            var before = player ? g.Armies.Where(a => a.Owner == nation.Code).ToDictionary(a => a.Id, a => a.Target) : null;
            var enemies = g.Enemies(nation.Code).ToHashSet();
            var armies = g.Armies.Where(a => a.Owner == nation.Code && !Warfare.Committed(a)).ToList();
            if (armies.Count == 0) continue;

            if (enemies.Count == 0)
            {
                // At peace: return armies standing in foreign territory to the capital.
                foreach (var a in armies.Where(a => g.Provinces[a.Province].Controller != nation.Code && a.Target == null && a.LentBy == null && g.BaseAt(nation.Code, a.Province) == null))
                    a.Target = nation.CapitalProvince;
                continue;
            }

            // Recapture own occupied provinces first, then push into weakly held enemy land.
            var objectives = g.Provinces.Values
                .Where(p => (p.Owner == nation.Code && p.Controller != nation.Code) || enemies.Contains(p.Controller))
                // A defensive posture only liberates our land and takes the provinces right on the border.
                .Where(p => posture != "defensive" || p.Owner == nation.Code || p.Neighbors.Any(id => g.Provinces.TryGetValue(id, out var q) && q.Owner == nation.Code && q.Controller == nation.Code))
                .ToList();
            if (objectives.Count == 0) continue;

            var keepHome = armies.Count > 2 && posture != "aggressive" ? armies.OrderBy(a => a.Strength).First() : null;
            foreach (var a in armies)
            {
                if (a == keepHome) { a.Target = nation.CapitalProvince; continue; }
                // Stay put to finish a siege we started.
                var here = g.Provinces[a.Province];
                if (here.SiegeBy != "" && (here.SiegeBy == a.Owner || g.Allied(here.SiegeBy, a.Owner)) && enemies.Contains(here.Controller))
                { a.Target = null; continue; }
                // Out of supply: fall back to our own lines instead of pushing deeper.
                if (a.Supply < 0.45 && !a.Encircled && here.Controller != nation.Code)
                {
                    var back = Distances(g, a.Province, a.Owner, 6);
                    a.Target = back.Keys.Where(id => g.Provinces[id].Controller == nation.Code).OrderBy(id => back[id]).FirstOrDefault() ?? nation.CapitalProvince;
                    continue;
                }
                if (a.Target != null && g.Provinces.TryGetValue(a.Target, out var t) && (enemies.Contains(t.Controller) || (t.Owner == nation.Code && t.Controller != nation.Code)))
                    continue; // keep pursuing a valid objective
                var dist = Distances(g, a.Province, a.Owner, 12);
                var best = (a.Stance == "defend" ? objectives.Where(p => p.Owner == nation.Code) : objectives)
                    .Where(p => dist.ContainsKey(p.Id))
                    .OrderBy(p => dist[p.Id] * 3 + DefenderStrength(g, p.Id, a.Owner) / Math.Max(a.Strength, 1) * 4 - (p.Owner == nation.Code ? 4 : 0) - (p.IsCapital ? (posture == "aggressive" ? 6 : 2) : 0))
                    .FirstOrDefault();
                a.Target = best?.Id;
            }
            if (before != null)
                foreach (var a in armies.Where(a => before.GetValueOrDefault(a.Id) != a.Target && a.Target != null))
                    HighCommand.Log(g, nation, "army", $"{a.Name} ordered to {g.Provinces[a.Target!].Name}.");
        }
    }

    private static double DefenderStrength(GameState g, string provinceId, string attacker) =>
        g.Armies.Where(x => x.Province == provinceId && g.AtWar(x.Owner, attacker)).Sum(x => x.Strength);

    /// <summary>BFS step distances from a province, through territory the owner may enter.</summary>
    public static Dictionary<string, int> Distances(GameState g, string from, string owner, int max)
    {
        var dist = new Dictionary<string, int> { [from] = 0 };
        var q = new Queue<string>();
        q.Enqueue(from);
        while (q.Count > 0)
        {
            var cur = q.Dequeue();
            if (dist[cur] >= max) continue;
            var p = g.Provinces[cur];
            foreach (var nb in p.Neighbors.Concat(p.SeaNeighbors))
            {
                if (dist.ContainsKey(nb) || !g.Provinces.TryGetValue(nb, out var np)) continue;
                if (!g.CanEnter(owner, np.Controller)) continue;
                dist[nb] = dist[cur] + 1;
                q.Enqueue(nb);
            }
        }
        return dist;
    }

    public static List<string> FindPath(GameState g, string from, string to, string owner)
    {
        if (from == to) return [];
        var prev = new Dictionary<string, string?> { [from] = null };
        var q = new Queue<string>();
        q.Enqueue(from);
        while (q.Count > 0)
        {
            var cur = q.Dequeue();
            if (cur == to) break;
            var p = g.Provinces[cur];
            foreach (var nb in p.Neighbors.Concat(p.SeaNeighbors))
            {
                if (prev.ContainsKey(nb) || !g.Provinces.TryGetValue(nb, out var np)) continue;
                if (nb != to && !g.CanEnter(owner, np.Controller)) continue;
                if (nb == to && !g.CanEnter(owner, np.Controller)) continue;
                prev[nb] = cur;
                q.Enqueue(nb);
            }
        }
        if (!prev.ContainsKey(to)) return [];
        var path = new List<string>();
        for (var c = to; c != from; c = prev[c]!) path.Add(c);
        path.Reverse();
        return path;
    }

    private static void MoveArmies(GameState g, TurnReport report, Random rng)
    {
        var besieged = new HashSet<string>();
        foreach (var a in g.Armies.OrderBy(_ => rng.Next()).ToList())
        {
            if (!g.Armies.Contains(a)) continue; // destroyed earlier this turn
            a.Morale = Math.Min(1, a.Morale + 0.1);
            if (a.Target == null || a.Target == a.Province)
            {
                a.Target = null; a.Path.Clear();
                // An army sitting in a hostile fortified province keeps up the siege.
                var here = g.Provinces[a.Province];
                if (g.AtWar(a.Owner, here.Controller) && besieged.Add(here.Id)) SiegeTick(g, here, a, report);
                continue;
            }

            a.Path = FindPath(g, a.Province, a.Target, a.Owner);
            if (a.Path.Count == 0)
            {
                report.Rejected.Add($"{Label(g, a)} has no route to {g.Provinces[a.Target].Name}.");
                a.Target = null;
                continue;
            }

            var steps = 2;
            while (steps-- > 0 && a.Path.Count > 0 && g.Armies.Contains(a))
            {
                var nextId = a.Path[0];
                var cur = g.Provinces[a.Province];
                var next = g.Provinces[nextId];
                var bySea = !cur.Neighbors.Contains(nextId); // a sea crossing ends the move (see below)
                if (bySea && g.Fleets.Count > 0)
                {
                    var zone = Trade.BasinAt(next.Lat, next.Lon) ?? Trade.BasinAt(cur.Lat, cur.Lon);
                    if (zone != null && Navy.Denied(g, a.Owner, zone))
                    {
                        report.Battles.Add($"{Label(g, a)} could not cross to {next.Name}: the enemy navy controls the {Navy.ZoneName(zone)}.");
                        a.Target = null; a.Path.Clear();
                        break;
                    }
                    a.LandingSupport = zone != null ? Navy.LandingSupport(g, a.Owner, zone) : 0;
                }
                else a.LandingSupport = 0;

                var defenders = g.Armies.Where(x => x.Province == nextId && g.AtWar(x.Owner, a.Owner)).ToList();
                if (defenders.Count > 0)
                {
                    var won = Battle(g, a, defenders, next, cur, bySea, report, rng);
                    if (!won) break;
                }
                if (!g.Armies.Contains(a)) break;

                a.Province = nextId;
                a.Path.RemoveAt(0);
                if (g.AtWar(a.Owner, next.Controller))
                {
                    var liberating = next.Owner == a.Owner || g.Allied(a.Owner, next.Owner);
                    if (next.Fort > 0 && !liberating)
                    {
                        // Fortified provinces must be besieged: one month per fort level.
                        next.SiegeBy = a.Owner;
                        next.SiegeProgress = 0;
                        besieged.Add(next.Id);
                        report.Battles.Add($"{Label(g, a)} lays siege to {next.Name} (fort level {next.Fort}).");
                    }
                    else Occupy(g, next, a.Owner, report);
                    break; // taking or besieging a province ends the move
                }
                if (bySea) break;
            }
            if (a.Province == a.Target) { a.Target = null; a.Path.Clear(); }
        }

        // Sieges collapse when the besiegers leave.
        foreach (var p in g.Provinces.Values.Where(p => p.SiegeBy != ""))
            if (!g.Armies.Any(x => x.Province == p.Id && (x.Owner == p.SiegeBy || g.Allied(x.Owner, p.SiegeBy))))
            { p.SiegeBy = ""; p.SiegeProgress = 0; }
    }

    private static void SiegeTick(GameState g, Province p, Army a, TurnReport report)
    {
        if (p.Fort <= 0) { Occupy(g, p, a.Owner, report); return; }
        if (p.SiegeBy != a.Owner) { p.SiegeBy = a.Owner; p.SiegeProgress = 0; }
        var besiegers = g.Armies.Where(x => x.Province == p.Id && g.AtWar(x.Owner, p.Controller)).Sum(x => x.Strength);
        if (g.IsMedieval())
        {
            // Castle walls hold for months: starvation or bombards bring them down, and a stormed town is sacked.
            var attacker = g.Nations.GetValueOrDefault(a.Owner);
            var defender = g.Nations.GetValueOrDefault(p.Controller);
            var guns = g.Armies.Where(x => x.Province == p.Id && x.Owner == a.Owner).Sum(x => Military.Share(x, "bombards") * x.Strength);
            var needed = (int)Math.Ceiling(p.Fort * 3 * Policies.Mult(attacker, "siege") * Policies.Mult(defender, "defense") * (guns > 0.5 ? 0.6 : 1));
            p.SiegeProgress += besiegers > 25 ? 2 : 1;
            if (p.SiegeProgress < needed) return;
            var stormed = Random.Shared.NextDouble() < 0.45;
            Occupy(g, p, a.Owner, report);
            if (stormed && attacker != null)
            {
                var loot = Math.Round(Math.Min(defender?.Treasury ?? 0, p.Gdp * 0.05) + p.Gdp * 0.03, 3);
                if (defender != null) defender.Treasury = Math.Max(0, defender.Treasury - loot * 0.5);
                attacker.Treasury += loot;
                p.Population = Math.Max(0.003, p.Population * (0.9 - Random.Shared.NextDouble() * 0.1));
                p.Devastation = Math.Min(100, p.Devastation + 40);
                p.Unrest = Math.Min(100, p.Unrest + 25);
                if (defender != null) g.AddOpinion(defender.Code, attacker.Code, -25);
                report.Events.Add(new WorldEvent
                {
                    Kind = "military", Title = $"The sack of {p.Name}", Source = "world", Day = Random.Shared.Next(1, 29), Province = p.Id, Location = p.Id,
                    Nations = [attacker.Code, p.Owner],
                    Description = $"After {p.SiegeProgress} months the walls of {p.Name} were breached and the soldiers of {attacker.Name} were let loose for three days. Houses were burned, churches stripped, women violated and the defenders put to the sword; {Era.Money(g.Era, loot)} in plunder was carted away.",
                });
            }
            else report.Battles.Add($"Starved and hopeless, {p.Name} surrendered to {attacker?.Name ?? a.Owner}.");
            return;
        }
        p.SiegeProgress += besiegers > 150 ? 2 : 1;
        if (p.SiegeProgress >= p.Fort)
        {
            report.Battles.Add($"The siege of {p.Name} succeeded.");
            Occupy(g, p, a.Owner, report);
        }
        else report.Battles.Add($"Siege of {p.Name}: {p.SiegeProgress}/{p.Fort} months.");
    }

    /// <summary>Hostile armies sharing a province fight: whoever does not hold the ground attacks.</summary>
    private static void ContactBattles(GameState g, TurnReport report, Random rng)
    {
        foreach (var p in g.Provinces.Values)
        {
            var here = g.Armies.Where(a => a.Province == p.Id).ToList();
            if (here.Count < 2) continue;
            var attacker = here.Where(a => !(a.Owner == p.Controller || g.Allied(a.Owner, p.Controller)))
                .Where(a => here.Any(d => g.AtWar(a.Owner, d.Owner)))
                .OrderByDescending(a => a.Strength).FirstOrDefault();
            if (attacker == null) continue;
            var defenders = here.Where(d => g.AtWar(attacker.Owner, d.Owner)).ToList();
            if (defenders.Count == 0) continue;
            var won = Battle(g, attacker, defenders, p, p, false, report, rng);
            if (!won && g.Armies.Contains(attacker)) Retreat(g, attacker, report);
        }
    }

    private static void Occupy(GameState g, Province p, string by, TurnReport report)
    {
        var prev = p.Controller;
        // Liberating an ally's or one's own land hands it back to its owner.
        var newController = p.Owner == by || g.Allied(by, p.Owner) ? p.Owner : by;
        if (newController == prev) return;
        p.Controller = newController;
        p.SiegeBy = ""; p.SiegeProgress = 0;
        p.Devastation = Math.Min(100, p.Devastation + 15);
        p.Unrest = Math.Min(100, p.Unrest + (newController == p.Owner ? -10 : 20));
        p.Fort = Math.Max(0, p.Fort - 1);
        var verb = newController == p.Owner ? "liberated" : "occupied";
        report.Battles.Add($"{g.Nations[by].Name} {verb} {p.Name} ({g.Nations.GetValueOrDefault(p.Owner)?.Name ?? "native lands"}).");
        if (p.IsCapital && newController != p.Owner && g.Nations.ContainsKey(p.Owner))
        {
            var owner = g.Nations[p.Owner];
            owner.Stability = Math.Max(0, owner.Stability - 15);
            owner.WarSupport = Math.Max(0, owner.WarSupport - 10);
            report.Battles.Add($"The capital of {owner.Name} has fallen!");
        }
    }

    private static bool Battle(GameState g, Army attacker, List<Army> defenders, Province where, Province from, bool amphibious, TurnReport report, Random rng)
    {
        var atkNation = g.Nations[attacker.Owner];
        var atk = Military.Power(g, attacker, where.Terrain, attacking: true, amphibious) * (0.8 + rng.NextDouble() * 0.4);
        var defMod = TerrainDefense.GetValueOrDefault(where.Terrain, 1) * (1 + 0.12 * where.Fort);
        var def = defenders.Sum(d => Military.Power(g, d, where.Terrain, attacking: false, amphibious: false)) * defMod * (0.8 + rng.NextDouble() * 0.4);
        var total = atk + def;
        var record = new BattleRecord
        {
            Id = $"B{g.Turn}-{report.BattleRecords.Count + 1}", Turn = g.Turn, Province = where.Id, From = from.Id,
            Attacker = attacker.Owner, AttackerArmy = attacker.Name, Defenders = defenders.Select(d => d.Owner).Distinct().ToList(),
            AttackerCommander = attacker.CommanderId ?? "", DefenderCommanders = defenders.Where(d => d.CommanderId != null).Select(d => d.CommanderId!).Distinct().ToList(),
            AttackerBefore = attacker.Strength, DefenderBefore = defenders.Sum(d => d.Strength),
            AttackerPower = Math.Round(atk, 1), DefenderPower = Math.Round(def, 1),
            Terrain = where.Terrain, Fort = where.Fort, Amphibious = amphibious,
            Day = rng.Next(3, 28),
        };

        var atkLoss = attacker.Strength * (0.03 + 0.09 * def / total);
        attacker.Strength = Math.Round(attacker.Strength - atkLoss, 1);
        double defLossTotal = 0;
        foreach (var d in defenders)
        {
            var loss = d.Strength * (0.03 + 0.09 * atk / total);
            d.Strength = Math.Round(d.Strength - loss, 1);
            defLossTotal += loss;
        }

        var attackerWins = atk > def;
        record.AttackerLoss = Math.Round(atkLoss, 1);
        record.DefenderLoss = Math.Round(defLossTotal, 1);
        record.AttackerWon = attackerWins;
        if (amphibious) record.Notes.Add("Amphibious landing: attackers fought at a penalty (reduced by marines and amphibious specialists).");
        if (where.Fort > 0) record.Notes.Add($"Fort level {where.Fort} strengthened the defence by {where.Fort * 12}%.");
        if (TerrainDefense.GetValueOrDefault(where.Terrain, 1) > 1.05) record.Notes.Add($"{char.ToUpperInvariant(where.Terrain[0])}{where.Terrain[1..]} terrain favoured the defenders.");
        report.BattleRecords.Add(record);
        if (!g.IsMedieval()) WarAftermath.TakePrisoners(g, record);
        var defNames = string.Join(", ", defenders.Select(d => g.Nations[d.Owner].Name).Distinct());
        report.Battles.Add(
            $"Battle of {where.Name}: {atkNation.Name} ({attacker.Name}) vs {defNames} — " +
            (attackerWins ? "attacker victory" : "defender holds") +
            $". Losses: {atkLoss:0.#}k / {defLossTotal:0.#}k.");

        if (attackerWins)
        {
            attacker.Morale = Math.Max(0.1, attacker.Morale - 0.1);
            foreach (var d in defenders) Retreat(g, d, report);
        }
        else
        {
            attacker.Morale = Math.Max(0.1, attacker.Morale - 0.3);
            foreach (var d in defenders) d.Morale = Math.Max(0.1, d.Morale - 0.08);
            attacker.Target = null;
            attacker.Path.Clear();
        }

        foreach (var x in defenders.Append(attacker).Where(x => x.Strength < 2).ToList())
        {
            g.Armies.Remove(x);
            report.Battles.Add($"{Label(g, x)} was destroyed.");
            record.Notes.Add($"{Label(g, x)} was destroyed.");
            var cmd = x.CommanderId != null ? g.Characters.FirstOrDefault(c => c.Id == x.CommanderId) : null;
            if (cmd != null) { Characters.Remember(g, cmd, $"Saw the {x.Name} destroyed at {where.Name}."); cmd.ArmyId = null; }
        }
        Military.AfterBattle(g, report, record, attacker, defenders, rng);
        foreach (var w in g.Wars.Where(w => w.Attackers.Contains(attacker.Owner) || w.Defenders.Contains(attacker.Owner)))
        {
            var sign = w.Attackers.Contains(attacker.Owner) ? 1 : -1;
            w.WarScore = Math.Clamp(w.WarScore + sign * (attackerWins ? 3 : -2), -100, 100);
        }
        return attackerWins && g.Armies.Contains(attacker);
    }

    private static void Retreat(GameState g, Army a, TurnReport report)
    {
        a.Morale = Math.Max(0.1, a.Morale - 0.35);
        a.Target = null; a.Path.Clear();
        var here = g.Provinces[a.Province];
        var safe = here.Neighbors
            .Select(id => g.Provinces[id])
            .Where(p => p.Controller == a.Owner || g.Allied(a.Owner, p.Controller))
            .Where(p => !g.Armies.Any(x => x.Province == p.Id && g.AtWar(x.Owner, a.Owner)))
            .OrderByDescending(p => p.Controller == a.Owner)
            .FirstOrDefault();
        if (safe == null)
        {
            a.Strength *= 0.5; // encircled
            report.Battles.Add($"{Label(g, a)} was encircled at {here.Name}.");
        }
        else a.Province = safe.Id;
    }

    private static string Label(GameState g, Army a) => $"{g.Nations[a.Owner].Name} {a.Name}";

    private static void UpdateWars(GameState g, TurnReport report)
    {
        foreach (var w in g.Wars.ToList())
        {
            double Value(IEnumerable<string> side) => g.Provinces.Values.Where(p => side.Contains(p.Owner)).Sum(p => p.Gdp + p.Population * 2) + 1;
            double Lost(IEnumerable<string> side) => g.Provinces.Values.Where(p => side.Contains(p.Owner) && p.Controller != p.Owner && !side.Contains(p.Controller)).Sum(p => p.Gdp + p.Population * 2);

            var occScore = (Lost(w.Defenders) / Value(w.Defenders) - Lost(w.Attackers) / Value(w.Attackers)) * 100;
            w.WarScore = Math.Clamp(w.WarScore * 0.7 + occScore * 0.3 * 1.5, -100, 100);

            foreach (var code in w.Attackers.Concat(w.Defenders))
            {
                if (!g.Nations.TryGetValue(code, out var n)) continue;
                n.WarSupport = Math.Max(0, n.WarSupport - 0.8);
            }

            // A side with no land left loses automatically.
            if (!w.Defenders.Any(d => g.ProvincesOf(d).Any(p => p.Controller == d)) || !w.Attackers.Any(a => g.ProvincesOf(a).Any(p => p.Controller == a)))
            {
                g.Wars.Remove(w);
                report.Battles.Add($"The {w.Name} has ended in total collapse of one side.");
            }
        }
    }

    // ---------------- economy & society ----------------

    private static double TradeValue(GameState g, Nation n) =>
        g.Treaties.Where(t => t.Type == "trade" && (t.A == n.Code || t.B == n.Code)).Sum(t => t.Value);

    /// <summary>Monthly budget at current GDP, tax and army size (investment excluded).</summary>
    public static Budget ProjectBudget(GameState g, Nation n)
    {
        var monthly = n.Gdp / 12;
        var efficiency = 0.75 + n.Stability / 400;
        var d = n.IsMedieval() ? 6 : 3;
        return new Budget
        {
            Revenue = Math.Round(monthly * n.TaxRate * efficiency * Policies.Mult(n, "revenue"), d),
            Civil = Math.Round(monthly * n.CivilSpending, d),
            Military = Math.Round(g.PaidStrength(n.Code) * UpkeepPerThousand(n) * Policies.Mult(n, "upkeep_army") + Navy.Upkeep(g, n) + Strategic.Upkeep(g, n), d),
            Policies = Math.Round(monthly * Policies.UpkeepShare(n), d),
            Research = Math.Round(Tech.MonthlyCost(n), d),
            Interest = Math.Round(n.Debt * Banking.DebtRate(g, n) / 12 * Policies.Mult(n, "interest"), d),
            Trade = Math.Round(n.Trade?.Revenue ?? 0, d),
        };
    }

    private static void UpdateEconomy(GameState g, TurnReport report)
    {
        foreach (var n in g.Nations.Values.Where(n => n.Alive))
        {
            var atWar = g.Enemies(n.Code).Any();
            var sanctioned = g.Treaties.Count(t => t.Type == "sanctions" && t.B == n.Code);
            var trade = TradeValue(g, n);

            // Poorer economies catch up faster; rich ones grow slowly.
            var growth = 1.2 + 5 / (1 + GdpPerCapita(n) / 6)
                + (n.Stability - 55) / 30
                - (atWar ? 1.5 : 0)
                - sanctioned * 0.6
                + Math.Min(0.8, trade * 0.1)
                + (n.Trade?.PriceEffect ?? 0)
                + n.Finance.GrowthEffect
                + Policies.Add(n, "growth")
                + (n.Code == g.PlayerNation ? Difficulty.Growth(g) : 0)
                - Shortfall(n, "energy") * 10 - Shortfall(n, "tech") * 3 - Shortfall(n, "goods") * 2 - Shortfall(n, "metals") * 2
                - Math.Max(0, (n.TaxRate - 0.3) * 8)
                - Math.Max(0, n.Debt / Math.Max(n.Gdp, 1) - 1.2) * 1.5;
            if (n.IsMedieval())
            {
                // A pre-modern economy barely grows: peace, good harvests and trade add a little; war, ruin and greedy lords take it away.
                var ruin = g.ProvincesOf(n.Code).Select(p => p.Devastation).DefaultIfEmpty(0).Average();
                growth = 0.25 + (n.Stability - 55) / 60
                    - (atWar ? 1.0 : 0)
                    + Math.Min(0.4, trade * 0.05)
                    + n.Finance.GrowthEffect
                    + Policies.Add(n, "growth")
                    + (n.Code == g.PlayerNation ? Difficulty.Growth(g) * 0.3 : 0)
                    - Shortfall(n, "food") * 6 - Shortfall(n, "goods") * 0.5
                    - ruin * 0.04
                    - Math.Max(0, (n.TaxRate - 0.15) * 10)
                    - Math.Max(0, n.Debt / Math.Max(n.Gdp, 0.01) - 0.8) * 1.5;
                n.AnnualGrowth = Math.Round(Math.Clamp(growth, -8, 3), 2);
            }
            else n.AnnualGrowth = Math.Round(Math.Clamp(growth, -12, 9), 2);
            n.Productivity *= 1 + n.AnnualGrowth / 100 / 12;

            var b = ProjectBudget(g, n);
            b.Investment = n.LastBudget.Investment; // set by invest actions earlier this turn
            n.LastBudget = b;
            n.Treasury += b.Net;
            if (n.Treasury < 0) { n.Debt += -n.Treasury; n.Treasury = 0; }
            n.Treasury = Math.Round(n.Treasury, n.IsMedieval() ? 5 : 2);
            n.Debt = Math.Round(n.Debt, n.IsMedieval() ? 5 : 2);

            var cap = n.ManpowerCap * Policies.Mult(n, "manpower");
            n.Manpower = Math.Min(cap, n.Manpower + cap * 0.02);
            n.WarSupport = Math.Clamp(n.WarSupport + Policies.Add(n, "warsupport") * 0.1, 0, 100);
        }
        foreach (var n in g.Nations.Values) n.LastBudget.Investment = 0;
    }

    /// <summary>How far short of its needs a nation fell for a good last month (0 = fully met).</summary>
    public static double Shortfall(Nation n, string good) =>
        n.Trade != null && n.Trade.Goods.TryGetValue(good, out var b) ? Math.Clamp(1 - b.Fulfilment, 0, 1) : 0;

    private static void UpdateSociety(GameState g, TurnReport report, Random rng)
    {
        foreach (var n in g.Nations.Values.Where(n => n.Alive))
        {
            var provinces = g.ProvincesOf(n.Code).ToList();
            var avgUnrest = provinces.Count > 0 ? provinces.Average(p => p.Unrest) : 0;
            var debtRatio = n.Debt / Math.Max(n.Gdp, 1);
            var target = n.IsMedieval()
                ? 58 + (0.12 - n.TaxRate) * 100 + (n.CivilSpending - 0.06) * 80 - avgUnrest * 0.25
                  - Math.Max(0, n.Debt / Math.Max(n.Gdp, 0.05) - 1) * 10
                  - (g.Enemies(n.Code).Any() ? (50 - n.WarSupport) * 0.15 : 0)
                  + Math.Min(2, n.AnnualGrowth)
                  - Shortfall(n, "food") * 35 - Shortfall(n, "goods") * 3
                  + Policies.Add(n, "stability") + (g.Enemies(n.Code).Any() ? 0 : Policies.Add(n, "peace_stability"))
                  + (n.Code == g.PlayerNation ? Difficulty.Stability(g) : 0)
                : 62
                + (0.25 - n.TaxRate) * 80
                + (n.CivilSpending - 0.15) * 60
                - avgUnrest * 0.3
                - Math.Max(0, debtRatio - 1.2) * 15
                - (g.Enemies(n.Code).Any() ? (50 - n.WarSupport) * 0.2 : 0)
                + Math.Min(5, n.AnnualGrowth)
                - Shortfall(n, "food") * 45 - Shortfall(n, "energy") * 10 - Shortfall(n, "goods") * 8
                + Policies.Add(n, "stability") + (g.Enemies(n.Code).Any() ? 0 : Policies.Add(n, "peace_stability"))
                + (n.Code == g.PlayerNation ? Difficulty.Stability(g) : 0);
            n.Stability = Math.Round(Math.Clamp(n.Stability + (target - n.Stability) * 0.12, 0, 100), 1);

            foreach (var p in provinces)
            {
                var drift = n.IsMedieval()
                    ? (n.Stability < 25 ? 0.8 : n.Stability < 40 ? 0.3 : -0.8) + (p.Controller != p.Owner ? 2 : 0) + (n.TaxRate > 0.18 ? 0.6 : 0) + Shortfall(n, "food") * 6 - (p.IsCapital ? 0.5 : 0)
                    : (n.Stability < 40 ? 1.2 : -0.6) + (p.Controller != p.Owner ? 2.5 : 0) + (n.TaxRate > 0.35 ? 0.8 : 0) + Shortfall(n, "food") * 8;
                p.Unrest = Math.Round(Math.Clamp(p.Unrest + drift + (rng.NextDouble() - 0.5), 0, 100), 1);
                p.Devastation = Math.Max(0, Math.Round(p.Devastation - 1.5, 1));
                p.Population = Math.Round(p.Population * (1 + (0.008 + Policies.Add(n, "pop_growth")) / 12 - p.Devastation / 20000), 4);
                if (p.Unrest > 85 && rng.NextDouble() < 0.15)
                    report.Battles.Add($"Riots and armed unrest are spreading in {p.Name} ({n.Name}).");
            }
        }
    }

    private static void CleanupDeadNations(GameState g, TurnReport report)
    {
        foreach (var n in g.Nations.Values.Where(n => n.Alive))
        {
            if (g.ProvincesOf(n.Code).Any()) continue;
            n.Alive = false;
            g.Armies.RemoveAll(a => a.Owner == n.Code);
            g.Treaties.RemoveAll(t => t.A == n.Code || t.B == n.Code);
            foreach (var w in g.Wars) { w.Attackers.Remove(n.Code); w.Defenders.Remove(n.Code); }
            g.Wars.RemoveAll(w => w.Attackers.Count == 0 || w.Defenders.Count == 0);
            report.Battles.Add($"{n.Name} has ceased to exist.");
        }
    }
}
