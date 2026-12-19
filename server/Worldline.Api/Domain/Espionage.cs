namespace Worldline.Api.Domain;

/// <summary>A covert operation waiting to run at month end.</summary>
public sealed class SpyOp
{
    public string Id { get; set; } = "";
    public string Nation { get; set; } = "";
    public string Target { get; set; } = "";
    /// <summary>steal_tech | sabotage | incite | election | smear</summary>
    public string Op { get; set; } = "";
    public string Province { get; set; } = "";
    public int Turn { get; set; }
    public string Result { get; set; } = "";
    public bool Done { get; set; }
    public bool Exposed { get; set; }
}

public static class Espionage
{
    public sealed record OpDef(string Id, string Name, int Need, string Help);

    public static readonly OpDef[] Ops =
    [
        new("steal_tech", "Steal technology", 30, "Lift designs and research: productivity and research points for you."),
        new("sabotage", "Sabotage industry", 35, "Wreck factories, fields or depots in a province: lost output and devastation."),
        new("incite", "Incite unrest", 25, "Fund protests and separatists in a province: unrest rises, stability falls."),
        new("election", "Interfere in politics", 45, "Push their politics our way: their view of us improves, their stability wobbles."),
        new("smear", "Smear campaign", 20, "Leak damaging stories about their leaders abroad: others think less of them."),
    ];

    /// <summary>Network strength in a target (0-100).</summary>
    public static double Network(Nation n, string target) => n.Intel.Networks.GetValueOrDefault(target);

    public static string BuildNetwork(GameState g, Nation n, Nation target, double amount)
    {
        if (target.Code == n.Code) throw new ActionException("you cannot spy on yourself");
        amount = Math.Clamp(amount, 0.05, Math.Max(0.05, n.Gdp * 0.005));
        Pay(n, amount);
        var gain = amount / Math.Max(0.05, target.Gdp * 0.0004 + 0.05) * 6 * Skill(g, n);
        n.Intel.Networks[target.Code] = Math.Round(Math.Min(100, Network(n, target.Code) + gain), 1);
        return $"{n.Name} expanded its spy network in {target.Name} (now {n.Intel.Networks[target.Code]:0}/100).";
    }

    public static string CounterIntel(GameState g, Nation n, double amount)
    {
        amount = Math.Clamp(amount, 0.05, Math.Max(0.05, n.Gdp * 0.005));
        Pay(n, amount);
        n.Intel.CounterIntel = Math.Round(Math.Min(100, n.Intel.CounterIntel + amount / Math.Max(0.05, n.Gdp * 0.0004 + 0.05) * 5), 1);
        return $"{n.Name} strengthened counter-intelligence (now {n.Intel.CounterIntel:0}/100).";
    }

    public static string Plan(GameState g, Nation n, Nation target, string op, string province)
    {
        var def = Ops.FirstOrDefault(o => o.Id == op.Trim().ToLowerInvariant()) ?? throw new ActionException($"unknown operation '{op}' ({string.Join(", ", Ops.Select(o => o.Id))})");
        if (Network(n, target.Code) < def.Need) throw new ActionException($"your network in {target.Name} is too weak ({Network(n, target.Code):0}/{def.Need})");
        if (def.Id is "sabotage" or "incite")
        {
            var p = g.FindProvince(province) ?? g.ProvincesOf(target.Code).OrderByDescending(x => x.Industry * x.Population).FirstOrDefault() ?? throw new ActionException("no target province");
            if (p.Controller != target.Code && p.Owner != target.Code) throw new ActionException($"{p.Name} is not held by {target.Name}");
            province = p.Id;
        }
        if (g.SpyOps.Any(o => !o.Done && o.Nation == n.Code && o.Target == target.Code)) throw new ActionException($"an operation against {target.Name} is already under way");
        g.SpyOps.Add(new SpyOp { Id = $"S{g.SpyOps.Count + 1}-{g.Turn}", Nation = n.Code, Target = target.Code, Op = def.Id, Province = province, Turn = g.Turn });
        return $"{def.Name} against {target.Name} planned for this month (success ~{Chance(g, n, target, def) * 100:0}%).";
    }

    public static double Chance(GameState g, Nation n, Nation target, OpDef def) =>
        Math.Clamp((Network(n, target.Code) - def.Need * 0.5) / (Network(n, target.Code) + target.Intel.CounterIntel + 20) * 1.4 * Skill(g, n) * Tech.Mult(n, "spy"), 0.05, 0.92);

    private static double Skill(GameState g, Nation n) => 0.8 + (Characters.Holder(g, n.Code, "intelligence")?.Skill ?? 5) * 0.04;

    private static void Pay(Nation n, double bn)
    {
        n.Treasury -= bn;
        if (n.Treasury < 0) { n.Debt -= n.Treasury; n.Treasury = 0; }
        n.LastBudget.Investment += bn;
    }

    /// <summary>Month end: operations resolve, networks decay, and hostile states spy on each other.</summary>
    public static void Run(GameState g, TurnReport report, Random rng)
    {
        AiOps(g, rng);
        foreach (var op in g.SpyOps.Where(o => !o.Done).ToList())
        {
            if (!g.Nations.TryGetValue(op.Nation, out var n) || !g.Nations.TryGetValue(op.Target, out var t)) { op.Done = true; continue; }
            var def = Ops.First(o => o.Id == op.Op);
            var success = rng.NextDouble() < Chance(g, n, t, def);
            var exposed = !success && rng.NextDouble() < 0.55 || success && rng.NextDouble() < 0.12;
            op.Done = true;
            op.Exposed = exposed;
            var p = op.Province != "" && g.Provinces.TryGetValue(op.Province, out var pp) ? pp : null;
            if (success)
            {
                switch (op.Op)
                {
                    case "steal_tech":
                        n.Productivity *= 1.004;
                        n.Research.Points += Math.Max(5, t.Research.Rate * 2);
                        op.Result = $"Stolen research and designs from {t.Name}.";
                        break;
                    case "sabotage":
                        if (p != null)
                        {
                            p.Devastation = Math.Min(100, p.Devastation + 12);
                            if (p.Capacity != null) foreach (var k in p.Capacity.Keys.ToList()) p.Capacity[k] = Math.Round(p.Capacity[k] * 0.9, 4);
                            if (p.Depot > 0) p.Depot--;
                        }
                        op.Result = $"Explosions at plants in {p?.Name ?? t.Name}.";
                        break;
                    case "incite":
                        if (p != null) p.Unrest = Math.Min(100, p.Unrest + 22);
                        t.Stability = Math.Max(0, t.Stability - 2);
                        op.Result = $"Protests and riots spread in {p?.Name ?? t.Name}.";
                        break;
                    case "election":
                        g.AddOpinion(n.Code, t.Code, 12);
                        t.Stability = Math.Max(0, t.Stability - 3);
                        op.Result = $"Friendly voices are gaining ground in {t.Name}.";
                        break;
                    case "smear":
                        foreach (var o in g.Nations.Values.Where(o => o.Alive && o.Code != t.Code && o.Code != n.Code && g.Opinion(o.Code, t.Code) < 40).Take(12)) g.AddOpinion(o.Code, t.Code, -3);
                        op.Result = $"{t.Name}'s leaders are embarrassed abroad.";
                        break;
                }
            }
            else op.Result = "The operation failed.";
            if (exposed)
            {
                g.AddOpinion(n.Code, t.Code, -25);
                n.Intel.Networks[t.Code] = Math.Round(Network(n, t.Code) * 0.4, 1);
                op.Result += $" Our agents were exposed; {t.Name} has expelled diplomats.";
                Characters.Remember(g, Characters.Holder(g, t.Code, "intelligence"), $"Caught {n.Name}'s spies running a {def.Name.ToLowerInvariant()} operation");
                report.Events.Add(new WorldEvent
                {
                    Title = $"{t.Name} exposes {n.Name} spy ring", Kind = "political", Nations = [t.Code, n.Code],
                    Description = $"{t.Name} says it caught agents of {n.Name} attempting to {def.Name.ToLowerInvariant()}. Diplomats have been expelled.",
                    Location = p?.Id ?? t.CapitalProvince ?? "", Province = p?.Id ?? t.CapitalProvince ?? "", Source = "world", Day = rng.Next(3, 27),
                });
            }
            else if (success && op.Nation != g.PlayerNation && op.Target == g.PlayerNation && op.Op is "sabotage" or "incite")
                report.Events.Add(new WorldEvent
                {
                    Title = op.Op == "sabotage" ? $"Mysterious blasts in {p?.Name}" : $"Unrest flares in {p?.Name}", Kind = "disaster", Nations = [g.PlayerNation],
                    Description = op.Op == "sabotage" ? "Fires at industrial sites look like sabotage. Investigators suspect foreign involvement." : "Well-funded protest groups have appeared from nowhere.",
                    Location = p?.Id ?? "", Province = p?.Id ?? "", Source = "world", Day = rng.Next(3, 27),
                });
            if (op.Nation == g.PlayerNation) report.Applied.Add($"Covert op ({def.Name}, {t.Name}): {op.Result}");
        }
        g.SpyOps.RemoveAll(o => o.Done && g.Turn - o.Turn > 24);
        foreach (var n in g.Nations.Values)
        {
            foreach (var k in n.Intel.Networks.Keys.ToList()) n.Intel.Networks[k] = Math.Round(n.Intel.Networks[k] * 0.985, 1);
            n.Intel.CounterIntel = Math.Round(n.Intel.CounterIntel * 0.99, 1);
        }
    }

    private static void AiOps(GameState g, Random rng)
    {
        foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Code != g.PlayerNation && n.Gdp > 80))
        {
            if (rng.NextDouble() > 0.05) continue;
            var rival = g.Nations.Values.Where(t => t.Alive && t.Code != n.Code && g.Opinion(n.Code, t.Code) < -35).OrderBy(_ => rng.Next()).FirstOrDefault();
            if (rival == null) continue;
            if (Network(n, rival.Code) < 50) { n.Intel.Networks[rival.Code] = Math.Min(100, Network(n, rival.Code) + 15); continue; }
            var op = rng.NextDouble() < 0.4 ? "steal_tech" : rng.NextDouble() < 0.5 ? "sabotage" : "incite";
            var prov = g.ProvincesOf(rival.Code).OrderByDescending(p => op == "incite" ? p.Unrest : p.Industry).FirstOrDefault();
            try { Plan(g, n, rival, op, prov?.Id ?? ""); } catch (ActionException) { }
        }
    }

    /// <summary>Major powers start with networks in their rivals and some counter-intelligence.</summary>
    public static void Seed(GameState g)
    {
        foreach (var n in g.Nations.Values.Where(n => n.Alive))
        {
            if (n.Intel.CounterIntel > 0 || n.Intel.Networks.Count > 0) continue;
            n.Intel.CounterIntel = Math.Round(Math.Clamp(Math.Log10(Math.Max(1, n.Gdp)) * 12, 5, 55), 1);
            foreach (var t in g.Nations.Values.Where(t => t.Alive && t.Code != n.Code && (g.Opinion(n.Code, t.Code) < -30 || t.Gdp > 2000 && n.Gdp > 500)))
                n.Intel.Networks[t.Code] = Math.Round(Math.Clamp(Math.Log10(Math.Max(1, n.Gdp)) * 10 - 5, 5, 45), 1);
        }
    }
}

public sealed class Intel
{
    public Dictionary<string, double> Networks { get; set; } = [];
    public double CounterIntel { get; set; }
}
