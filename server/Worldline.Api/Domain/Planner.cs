namespace Worldline.Api.Domain;

/// <summary>Previews a military operation before it is ordered: routes, timing, opposition and odds.</summary>
public static class Planner
{
    public sealed record ArmyPlan(string Id, string Name, double Strength, List<string> Path, int Months, bool Amphibious, bool Reachable);

    public sealed record OperationPlan(
        string Target, string TargetName, string Owner, string Controller, string Terrain, int Fort,
        double AttackStrength, double DefenceStrength, double NearbyDefence, double Odds,
        int SiegeMonths, int ArrivalMonths, List<ArmyPlan> Armies, List<string> Warnings, string Summary, double SupplyForecast = 1);

    public static OperationPlan Plan(GameState g, string owner, IReadOnlyList<string> armyIds, Province target)
    {
        var me = g.Nations[owner];
        var warnings = new List<string>();
        var plans = new List<ArmyPlan>();
        foreach (var id in armyIds)
        {
            var army = g.FindArmy(owner, id);
            if (army == null) continue;
            var path = army.Province == target.Id ? [] : Engine.FindPath(g, army.Province, target.Id, owner);
            var reachable = army.Province == target.Id || path.Count > 0;
            var (months, amphibious) = Timing(g, army.Province, path, owner);
            plans.Add(new ArmyPlan(army.Id, army.Name, army.Strength, path, months, amphibious, reachable));
            if (!reachable) warnings.Add($"{army.Name} has no route: it may only cross its own, allied, enemy (at war) or military-access land, or short sea lanes.");
        }

        var hostile = g.AtWar(owner, target.Controller);
        if (target.Controller != owner && !hostile && !g.Allied(owner, target.Controller) && !g.HasTreaty("military_access", owner, target.Controller))
            warnings.Add($"You are not at war with {g.Nations[target.Controller].Name}. Declare war first (in your orders) or the march will be refused.");

        var going = plans.Where(p => p.Reachable).Select(p => g.FindArmy(owner, p.Id)!).ToList();
        var amphib = plans.Any(p => p.Reachable && p.Amphibious);
        var atk = going.Sum(a => Military.Power(g, a, target.Terrain, attacking: true, amphibious: amphib));
        var defenders = g.Armies.Where(a => a.Province == target.Id && g.AtWar(a.Owner, owner)).ToList();
        var defMod = Engine.TerrainDefense.GetValueOrDefault(target.Terrain, 1) * (1 + 0.12 * target.Fort);
        var def = defenders.Sum(a => Military.Power(g, a, target.Terrain, attacking: false, amphibious: false)) * defMod;
        var nearby = target.Neighbors.SelectMany(n => g.Armies.Where(a => a.Province == n && g.AtWar(a.Owner, owner))).Sum(a => a.Strength);

        var odds = def <= 0 ? (atk > 0 ? 1 : 0) : WinChance(atk, def);
        var siege = hostile && target.Fort > 0 && target.Owner != owner ? (int)Math.Ceiling(target.Fort / (going.Sum(a => a.Strength) > 150 ? 2.0 : 1.0)) : 0;
        var arrival = plans.Where(p => p.Reachable).Select(p => p.Months).DefaultIfEmpty(0).Max();

        if (amphib) warnings.Add("Amphibious landing: troops fight at a heavy penalty on the beaches. Marines and an amphibious-specialist commander reduce it.");
        if (Military.Power(g, going.FirstOrDefault() ?? new Army { Owner = owner }, target.Terrain, true, false) > 0 && target.Terrain is "mountains" or "jungle" or "forest" && going.Any(a => Military.Share(a, "armour") > 0.2))
            warnings.Add($"Armour fights poorly in {target.Terrain}.");
        if (nearby > 0) warnings.Add($"{nearby:0}k hostile troops in neighbouring provinces could counter-attack.");
        if (odds < 0.35 && def > 0) warnings.Add("The attack is likely to fail. Bring more troops or wait for reinforcements to arrive together.");
        var moving = plans.Where(p => p.Reachable && p.Path.Count > 0).ToList();
        if (moving.Count > 1 && moving.Select(p => p.Months).Distinct().Count() > 1)
            warnings.Add("Your armies arrive in different months and will attack piecemeal.");

        var supply = Logistics.Forecast(g, owner, target.Id);
        if (supply < 0.5) warnings.Add(supply <= 0
            ? "The target is beyond your supply lines: troops there will starve and may be encircled. Build a depot nearer the front first."
            : $"Supply at the target will be {Logistics.Describe(supply)} ({supply:P0}): expect attrition. A depot in nearby held land would help.");
        var oddsText = def <= 0 ? "no defending army" : $"{odds:P0} chance to win the first battle";
        var summary = $"{going.Sum(a => a.Strength):0}k troops reach {target.Name} in about {arrival} month{(arrival == 1 ? "" : "s")}; {oddsText}" +
                      (siege > 0 ? $", then a {siege}-month siege." : ".");

        return new OperationPlan(target.Id, target.Name, target.Owner, target.Controller, target.Terrain, target.Fort,
            Math.Round(atk, 1), Math.Round(def, 1), Math.Round(nearby, 1), Math.Round(odds, 3), siege, arrival, plans, warnings, summary, Math.Round(supply, 3));
    }

    /// <summary>Months to walk a path: two steps a month, a sea crossing or entering hostile land ends the month.</summary>
    private static (int Months, bool Amphibious) Timing(GameState g, string start, List<string> path, string owner)
    {
        int months = 0, i = 0;
        var amphibious = false;
        var cur = start;
        while (i < path.Count)
        {
            months++;
            for (var steps = 0; steps < 2 && i < path.Count; steps++)
            {
                var next = path[i++];
                var sea = !g.Provinces[cur].Neighbors.Contains(next);
                if (sea && g.AtWar(owner, g.Provinces[next].Controller)) amphibious = true;
                var hostile = g.AtWar(owner, g.Provinces[next].Controller);
                cur = next;
                if (sea || hostile) break;
            }
            if (months > 60) break;
        }
        return (months, amphibious);
    }

    /// <summary>P(attack * U1 > defence * U2) with U ~ Uniform(0.8, 1.2), matching the battle roll.</summary>
    private static double WinChance(double atk, double def)
    {
        const int n = 40;
        var wins = 0;
        for (var i = 0; i < n; i++)
            for (var j = 0; j < n; j++)
                if (atk * (0.8 + 0.4 * (i + 0.5) / n) > def * (0.8 + 0.4 * (j + 0.5) / n)) wins++;
        return wins / (double)(n * n);
    }
}
