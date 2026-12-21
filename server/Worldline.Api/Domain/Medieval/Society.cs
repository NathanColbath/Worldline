namespace Worldline.Api.Domain;

/// <summary>The estates, faith and the Church, levies, and the plague.</summary>
public static partial class MedievalRules
{
    public static readonly string[] Faiths =
        ["catholic", "orthodox", "oriental", "sunni", "shia", "ibadi", "hindu", "theravada", "mahayana", "vajrayana", "shinto", "confucian", "tengri", "animist", "mesoamerican", "andean", "jewish"];

    private static string FaithFamily(string r) => r switch
    {
        "catholic" or "orthodox" or "oriental" => "christian",
        "sunni" or "shia" or "ibadi" => "muslim",
        "theravada" or "mahayana" or "vajrayana" or "shinto" or "confucian" => "eastern",
        _ => r,
    };

    // ------------------------------------------------------------------ estates

    private static void Estates(GameState g, TurnReport report, Random rng)
    {
        foreach (var n in g.Nations.Values.Where(n => n.Alive))
        {
            var r = n.Realm;
            var atWar = g.Enemies(n.Code).Any();
            var winning = g.Wars.Where(w => w.Attackers.Contains(n.Code) || w.Defenders.Contains(n.Code))
                .Select(w => w.Attackers.Contains(n.Code) ? w.WarScore : -w.WarScore).DefaultIfEmpty(0).Average();
            foreach (var e in r.Estates.Values)
            {
                var target = 55.0 + e.Privileges.Count * 6 + Policies.Add(n, "estate:" + e.Id) * 4;
                switch (e.Id)
                {
                    case "nobility":
                        target -= (r.Authority - 45) * 0.5 + (n.TaxRate - 0.1) * 80;
                        target += atWar ? Math.Clamp(winning / 4, -10, 10) : 0;
                        break;
                    case "clergy":
                        target += r.Excommunicated ? -25 : 0;
                        target -= g.ProvincesOf(n.Code).Count(p => p.Religion != "" && p.Religion != r.Religion) * 1.5;
                        break;
                    case "burghers":
                        target -= (n.TaxRate - 0.1) * 120 + (n.Trade.Tariff > 0.15 ? 5 : 0) + (atWar ? 6 : 0);
                        target += n.AnnualGrowth * 3;
                        break;
                }
                e.Loyalty = Math.Clamp(e.Loyalty + (Math.Clamp(target, 0, 100) - e.Loyalty) * 0.06, 0, 100);
                e.Influence = Math.Clamp(e.Influence + (20 + e.Privileges.Count * 12 - (r.Authority - 45) * 0.3 - e.Influence) * 0.02, 5, 90);
            }

            // A furious estate with real power rises up.
            foreach (var e in r.Estates.Values.Where(e => e.Loyalty < 15 && e.Influence > 25))
            {
                if (rng.NextDouble() > 0.05) continue;
                var where = g.ProvincesOf(n.Code).Where(p => p.Controller == n.Code && !p.IsCapital).OrderBy(_ => rng.Next()).FirstOrDefault()
                    ?? g.ProvincesOf(n.Code).FirstOrDefault();
                if (where == null) continue;
                var (title, text) = e.Id switch
                {
                    "nobility" => ($"The great lords of {n.Name} rise in revolt", $"Barons and magnates of {n.Name} have taken up arms against the crown around {where.Name}, burning royal manors and hanging the king's officers."),
                    "clergy" => ($"The Church turns on the crown of {n.Name}", $"Bishops of {n.Name} have closed the churches and preach against the ruler; in {where.Name} the faithful riot."),
                    _ => ($"The towns of {n.Name} shut their gates to the crown", $"The burghers of {where.Name} and other towns refuse the king's taxes, arm their militias and drive out the royal officers."),
                };
                where.Unrest = Math.Min(100, where.Unrest + 40);
                n.Stability = Math.Max(0, n.Stability - 8);
                r.Legitimacy = Math.Max(0, r.Legitimacy - 6);
                if (e.Id == "nobility")
                {
                    n.Manpower = Math.Max(0, n.Manpower * 0.7);
                    where.Controller = where.Owner == n.Code ? RebelsHold(g, n, where) : where.Controller;
                }
                if (e.Id == "burghers") n.Treasury = Math.Max(0, n.Treasury - n.Gdp * 0.02);
                e.Loyalty = 30; // the rising lets off steam
                report.Events.Add(Event(g, "political", title, text, where.Id, rng, n.Code));
            }
        }
    }

    /// <summary>Rebels hold a province: shown as controlled by the realm itself but heavily unsettled (no rebel nation needed).</summary>
    private static string RebelsHold(GameState g, Nation n, Province p)
    {
        p.Unrest = Math.Min(100, p.Unrest + 20);
        p.Devastation = Math.Min(100, p.Devastation + 15);
        return n.Code;
    }

    // ------------------------------------------------------------------ faith

    private static void Faith(GameState g, TurnReport report, Random rng)
    {
        // Provinces of another faith resent their rulers; missionaries slowly convert them.
        foreach (var p in g.Provinces.Values.Where(p => p.Owner != "" && p.Religion != ""))
        {
            if (!g.Nations.TryGetValue(p.Owner, out var n)) continue;
            var faith = n.Realm.Religion;
            if (faith == "" || p.Religion == faith) continue;
            var sameFamily = FaithFamily(p.Religion) == FaithFamily(faith);
            p.Unrest = Math.Min(100, p.Unrest + (sameFamily ? 0.15 : 0.4) * (Policies.Has(n, "religious_tolerance") ? 0.3 : 1));
            // Slow natural drift to the ruler's faith over generations, faster under missionaries and the Inquisition.
            var chance = 0.0006 * Policies.Mult(n, "convert") * (p.Development < 3 ? 1.5 : 1);
            if (rng.NextDouble() < chance)
            {
                p.Religion = faith;
                p.Unrest = Math.Min(100, p.Unrest + 10);
            }
        }

        var church = g.Church;
        // The Western Schism ends with a council; until then the Catholic world is divided.
        if (church.Antipope != "" && g.Turn >= church.SchismEndsTurn && rng.NextDouble() < 0.15)
        {
            church.Antipope = "";
            report.Events.Add(Event(g, "political", "A council ends the Great Schism", "Assembled bishops, princes and doctors of theology deposed the rival popes and elected a single pontiff. For the first time in a generation, Latin Christendom has one head.", Cap(g.Nations.GetValueOrDefault(church.Papacy) ?? g.Nations.Values.First()), rng, church.Papacy));
            foreach (var n in g.Nations.Values.Where(n => n.Realm.Religion == "catholic")) n.Realm.Legitimacy = Math.Min(100, n.Realm.Legitimacy + 3);
        }

        // Holy war: ends on schedule; joiners gain prestige and the caller's faith rallies.
        if (church.Crusade is { } c)
        {
            if (g.Turn >= c.EndTurn || !g.Nations.TryGetValue(c.Target, out var target) || !target.Alive)
            {
                church.Crusade = null;
                foreach (var j in c.Joined) if (g.Nations.TryGetValue(j, out var jn)) jn.Realm.Prestige = Math.Min(100, jn.Realm.Prestige + 5);
                report.Events.Add(Event(g, "military", $"The {(c.Kind == "jihad" ? "holy war" : "crusade")} against {g.Nations.GetValueOrDefault(c.Target)?.Name ?? c.Target} is over",
                    $"Those who took the {(c.Kind == "jihad" ? "call" : "cross")} return home, some laden with plunder, many not at all.", "", rng, [.. c.Joined]));
            }
            else
            {
                foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Code != g.PlayerNation && n.Realm.Religion == c.Religion && !c.Joined.Contains(n.Code)
                                                              && n.Code != c.Target && !g.Allied(n.Code, c.Target) && rng.NextDouble() < 0.03))
                {
                    c.Joined.Add(n.Code);
                    var war = g.Wars.FirstOrDefault(w => w.Defenders.Contains(c.Target) && w.Attackers.Contains(c.CalledBy))
                              ?? g.Wars.FirstOrDefault(w => w.Defenders.Contains(c.Target));
                    if (war != null && !war.Attackers.Contains(n.Code) && !war.Defenders.Contains(n.Code)) war.Attackers.Add(n.Code);
                    else if (war == null)
                        g.Wars.Add(new War { Id = $"W{g.NextWarId++}", Name = $"{(c.Kind == "jihad" ? "Holy War" : "Crusade")} against {target.Name}", Attackers = [n.Code], Defenders = [c.Target], StartTurn = g.Turn, Goal = "holy war" });
                    report.Applied.Add($"{n.Name} took up the {(c.Kind == "jihad" ? "holy war" : "cross")} against {target.Name}.");
                }
            }
        }

        // Excommunicated rulers bleed legitimacy; their Catholic neighbours grow hostile. The Pope may relent.
        foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Realm.Excommunicated))
        {
            if (rng.NextDouble() < 0.02 || n.Realm.Religion != "catholic")
            {
                n.Realm.Excommunicated = false;
                report.Events.Add(Event(g, "political", $"The ban on {n.Name}'s ruler is lifted", "After penance, payments and the intercession of bishops, the Holy See received the ruler back into communion.", Cap(n), rng, n.Code));
            }
        }
    }

    // ------------------------------------------------------------------ levies

    private static void Levies(GameState g, TurnReport report, Random rng)
    {
        foreach (var n in g.Nations.Values.Where(n => n.Alive))
        {
            var r = n.Realm;
            var atWar = g.Enemies(n.Code).Any();
            // Computer-run realms call their levies when war comes and send them home when it ends.
            if (n.Code != g.PlayerNation)
            {
                if (atWar && !r.LeviesRaised && n.Manpower > 3) RaiseLevies(g, n, rng);
                else if (!atWar && r.LeviesRaised && g.Turn - r.LeviesSince > 3) DismissLevies(g, n);
            }
            if (!r.LeviesRaised) continue;
            // Levies kept in the field too long grumble and go home on their own.
            var months = g.Turn - r.LeviesSince;
            if (months > 8 && rng.NextDouble() < 0.1)
            {
                if (r.Estates.TryGetValue("nobility", out var nob)) nob.Loyalty = Math.Max(0, nob.Loyalty - 5);
                foreach (var a in g.Armies.Where(a => a.Owner == n.Code))
                {
                    var levy = Military.Share(a, "levy");
                    if (levy <= 0) continue;
                    a.Strength = Math.Round(a.Strength * (1 - levy * 0.25), 1);
                }
                if (n.Code == g.PlayerNation) report.Events.Add(Event(g, "military", "Levies desert as the harvest calls", $"Peasant levies of {n.Name} have been under arms for {months} months; whole companies slipped away to bring in the harvest.", Cap(n), rng, n.Code));
            }
        }
    }

    public static string RaiseLevies(GameState g, Nation n, Random rng)
    {
        var r = n.Realm;
        if (r.LeviesRaised) return $"{n.Name}'s levies are already in the field.";
        r.LeviesRaised = true;
        r.LeviesSince = g.Turn;
        // The levy itself: up to half the realm's men of fighting age, gathered at the capital.
        var men = Math.Round(Math.Min(n.Manpower, Math.Max(1, n.ManpowerCap * 0.5)), 1);
        if (men < 0.5) return $"{n.Name} called its levies, but no men came.";
        n.Manpower -= men;
        var at = n.CapitalProvince != null && g.Provinces.TryGetValue(n.CapitalProvince, out var cap) && cap.Controller == n.Code ? cap
            : g.ProvincesOf(n.Code).FirstOrDefault(p => p.Controller == n.Code);
        if (at == null) return $"{n.Name} has nowhere to muster its levies.";
        var army = g.Armies.FirstOrDefault(a => a.Owner == n.Code && a.Province == at.Id);
        if (army == null)
        {
            army = new Army { Id = $"A{g.NextArmyId++}", Name = $"Levy of {at.Name}", Owner = n.Code, Province = at.Id, Strength = 0, Morale = 0.7 };
            g.Armies.Add(army);
        }
        Military.AddTroops(army, n, "levy", men);
        return $"{n.Name} called its levies to arms: {men:0.#}k men muster at {at.Name}.";
    }

    public static string DismissLevies(GameState g, Nation n)
    {
        var r = n.Realm;
        if (!r.LeviesRaised) return $"{n.Name} has no levies in the field.";
        r.LeviesRaised = false;
        double sent = 0;
        foreach (var a in g.Armies.Where(a => a.Owner == n.Code).ToList())
        {
            var levy = Military.Share(a, "levy");
            if (levy <= 0) continue;
            var men = a.Strength * levy;
            sent += men;
            a.Formations.RemoveAll(f => f.Type == "levy");
            a.Strength = Math.Round(a.Strength - men, 1);
            Military.Normalize(a);
            if (a.Strength < 0.5 || a.Formations.Count == 0) g.Armies.Remove(a);
        }
        n.Manpower = Math.Min(n.ManpowerCap * 2, n.Manpower + sent * 0.9);
        return $"{n.Name} sent {sent:0.#}k levies home.";
    }

    // ------------------------------------------------------------------ plague

    private static void Plague(GameState g, TurnReport report, Random rng)
    {
        // The pestilence returns every few years somewhere in the Old World.
        if (rng.NextDouble() > 0.05) return;
        var region = Geography.Regions.Where(r => r.World == "old").OrderBy(_ => rng.Next()).First();
        var hit = g.Provinces.Values.Where(p => p.Region == region.Id && p.Owner != "" && rng.NextDouble() < 0.45).ToList();
        if (hit.Count == 0) return;
        var severity = 0.03 + rng.NextDouble() * 0.09;
        foreach (var p in hit)
        {
            var loss = p.Population * severity * (0.6 + p.Development * 0.08); // towns suffer worst
            p.Population = Math.Max(0.005, p.Population - loss);
            p.Unrest = Math.Min(100, p.Unrest + 8);
        }
        var realms = hit.Select(p => p.Owner).Distinct().ToArray();
        foreach (var c in realms) if (g.Nations.TryGetValue(c, out var n)) n.Stability = Math.Max(0, n.Stability - 3);
        var worst = hit.OrderByDescending(p => p.Population).First();
        report.Events.Add(Event(g, "disaster", $"Pestilence in {region.Name}",
            $"The plague has returned to {region.Name}. In {worst.Name} and {hit.Count - 1} other provinces perhaps one in {Math.Max(4, (int)Math.Round(1 / severity))} have died; the dead are carted out each morning and the fields go untended.",
            worst.Id, rng, realms));
    }
}
