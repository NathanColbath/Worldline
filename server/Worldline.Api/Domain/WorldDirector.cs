namespace Worldline.Api.Domain;

/// <summary>
/// Keeps the world alive every month, with or without an AI game master: nations pursue their own
/// interests (trade, alliances, sanctions, arms build-ups, wars and peace), domestic politics turn over
/// (elections, protests, coups, secession), and random events strike (disasters, booms, breakthroughs).
/// Every change goes through <see cref="ActionApplier"/> so it obeys the same rules as AI actions.
/// </summary>
public static partial class WorldDirector
{
    public static void Run(GameState g, TurnReport report, Random rng, bool aiActive)
    {
        var ctx = new Ctx(g, report, rng, aiActive ? 0.55 : 1.0);
        Engine.Phase = "Deals.ServiceLoans"; Deals.ServiceLoans(g, report);
        Engine.Phase = "Deals.RunModifiers"; Deals.RunModifiers(g, report);
        Engine.Phase = "Warfare.Upkeep"; Warfare.Upkeep(g, report);
        Engine.Phase = "Concessions.Run"; Concessions.Run(g, report);
        DriftOpinions(ctx);
        Diplomacy(ctx);
        Wars(ctx);
        Militaries(ctx);
        Economies(ctx);
        Engine.Phase = "WorldDirector.Ambitions"; Ambitions(ctx);
        Life(ctx);
        Engine.Phase = "Markets.AiRespond"; Markets.AiRespond(g, report, rng);
        Engine.Phase = "WorldDirector.Strife"; RunStrife(ctx);
        Engine.Phase = "WorldDirector.PlayerStrife"; PlayerStrife(ctx); OfferRestoration(ctx);
        Engine.Phase = "Institutions.RunOffices"; Institutions.RunOffices(g, rng);
        Engine.Phase = "Bodies.Run"; Bodies.Run(g, report, rng);
        Engine.Phase = "Sanctions.Run"; Sanctions.Run(g, report, rng);
        Engine.Phase = "Currency.Run"; Currency.Run(g, report, rng);
        if (g.IsMedieval())
        {
            MedievalPolitics(ctx);
            RandomEvents(ctx, aiActive ? 3 : 5, MedievalTemplates);
            return;
        }
        Politics(ctx);
        RandomEvents(ctx, aiActive ? 2 : 4, Templates);
    }

    private sealed class Ctx(GameState g, TurnReport report, Random rng, double activity)
    {
        public GameState G { get; } = g;
        public TurnReport Report { get; } = report;
        public Random Rng { get; } = rng;
        /// <summary>Lower when an AI game master is also steering the world.</summary>
        public double Activity { get; } = activity;
        public int NewWars { get; set; }
        public HashSet<string> Busy { get; } = [];

        public bool Chance(double p) => Rng.NextDouble() < p * Activity;
        public T Pick<T>(IReadOnlyList<T> list) => list[Rng.Next(list.Count)];

        public bool Do(WorldAction a)
        {
            try { Report.Applied.Add(ActionApplier.Apply(G, a, Rng)); return true; }
            catch (ActionException) { return false; }
        }

        public void Event(string kind, string title, string description, string? province, params string[] nations) =>
            Report.Events.Add(new WorldEvent
            {
                Kind = kind, Title = title, Description = description, Province = province ?? "",
                Nations = nations.Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList(), Source = "world",
                Day = Rng.Next(1, 29),
            });
    }

    private static List<Nation> AiNations(GameState g) => g.Nations.Values.Where(n => n.Alive && n.Code != g.PlayerNation).ToList();
    private static string Cap(GameState g, Nation n) => n.CapitalProvince ?? g.ProvincesOf(n.Code).FirstOrDefault()?.Id ?? "";

    private static HashSet<string> Neighbours(GameState g, string code) =>
        g.ProvincesOf(code).SelectMany(p => p.Neighbors.Concat(p.SeaNeighbors))
            .Select(id => g.Provinces[id].Owner).Where(c => c != code && c != "").ToHashSet();

    private static HashSet<string> LandNeighbours(GameState g, string code) =>
        g.ProvincesOf(code).SelectMany(p => p.Neighbors).Select(id => g.Provinces[id].Owner).Where(c => c != code && c != "").ToHashSet();

    private static double Power(GameState g, string code) =>
        g.ArmyStrength(code) * (g.Nations.TryGetValue(code, out var n) ? n.MilitaryQuality : 1) + (n?.Gdp ?? 0) * 0.02;

    private static double BlocPower(GameState g, string code) =>
        Power(g, code) + g.Treaties.Where(t => t.Type == "alliance" && (t.A == code || t.B == code))
            .Sum(t => Power(g, t.A == code ? t.B : t.A) * 0.6);

    // ------------------------------------------------------------------ opinions

    private static void DriftOpinions(Ctx c)
    {
        var g = c.G;
        foreach (var t in g.Treaties)
        {
            var d = t.Type switch { "alliance" => 1, "trade" => c.Rng.Next(0, 2), "sanctions" => -1, _ => 0 };
            if (d != 0) g.AddOpinion(t.A, t.B, d);
        }
        foreach (var w in g.Wars)
        {
            foreach (var a in w.Attackers) foreach (var b in w.Defenders) g.AddOpinion(a, b, -2);
            // A common enemy draws co-belligerents together.
            foreach (var side in new[] { w.Attackers, w.Defenders })
                for (var i = 0; i < side.Count; i++) for (var j = i + 1; j < side.Count; j++) g.AddOpinion(side[i], side[j], 2);
        }
        foreach (var n in AiNations(g))
            if (Neighbours(g, n.Code).Any(t => g.Opinion(n.Code, t) < -60) && !g.Enemies(n.Code).Any())
                n.WarSupport = Math.Min(100, n.WarSupport + 0.8);

        // Border friction and random swings between neighbours keep relations moving.
        foreach (var n in AiNations(g).Where(_ => c.Rng.NextDouble() < 0.25))
        {
            var nb = Neighbours(g, n.Code).ToList();
            if (nb.Count == 0) continue;
            g.AddOpinion(n.Code, c.Pick(nb), g.IsMedieval() ? c.Rng.Next(-7, 4) : c.Rng.Next(-4, 4));
        }
    }

    // ------------------------------------------------------------------ diplomacy

    private static void Diplomacy(Ctx c)
    {
        var g = c.G;
        var pairs = g.Opinions.ToList();
        foreach (var (key, op) in pairs.OrderBy(_ => c.Rng.Next()).Take(400))
        {
            var codes = key.Split('|');
            if (!g.Nations.TryGetValue(codes[0], out var a) || !g.Nations.TryGetValue(codes[1], out var b) || !a.Alive || !b.Alive) continue;
            if (a.Code == g.PlayerNation || b.Code == g.PlayerNation) continue; // the player negotiates for themself
            if (c.Busy.Contains(a.Code) || c.Busy.Contains(b.Code)) continue;
            var atWar = g.AtWar(a.Code, b.Code);

            if (op > 25 && !atWar && !g.HasTreaty("trade", a.Code, b.Code) && c.Chance(0.05))
            {
                if (c.Do(new WorldAction { Type = "trade_deal", Actor = a.Code, Target = b.Code, Amount = Math.Round(0.3 + c.Rng.NextDouble(), 2) }))
                {
                    Characters.Remember(g, Characters.Holder(g, a.Code, "foreign"), $"Negotiated a trade pact with {b.Name}.");
                    Characters.Remember(g, Characters.Holder(g, b.Code, "foreign"), $"Negotiated a trade pact with {a.Name}.");
                    if (g.IsMedieval())
                        c.Event("economic", $"{a.Name} and {b.Name} grant trading privileges", $"Merchants of {a.Name} and {b.Name} won safe conduct, warehouses and lower tolls in each other's ports and markets.", Cap(g, a), a.Code, b.Code);
                    else c.Event("economic", $"{a.Name} and {b.Name} sign trade pact",
                        $"Negotiators from {a.Name} and {b.Name} agreed to cut tariffs and expand market access.", Cap(g, a), a.Code, b.Code);
                    c.Busy.Add(a.Code);
                }
            }
            else if (op > 65 && !atWar && !g.Allied(a.Code, b.Code) && SharedRival(g, a.Code, b.Code) is { } rival && c.Chance(0.04))
            {
                if (c.Do(new WorldAction { Type = "form_alliance", Actor = a.Code, Target = b.Code }))
                {
                    c.Event("diplomatic", g.IsMedieval() ? $"Alliance of {a.Name} and {b.Name}" : $"{a.Name}–{b.Name} defence pact",
                        g.IsMedieval() ? $"Fearing {g.Nations[rival].Name}, the rulers of {a.Name} and {b.Name} swore on relics to stand together, and sealed it with hostages." : $"Wary of {g.Nations[rival].Name}, {a.Name} and {b.Name} pledged to defend each other.", Cap(g, a), a.Code, b.Code, rival);
                    c.Busy.Add(a.Code); c.Busy.Add(b.Code);
                }
            }
            else if (op < -5 && g.Allied(a.Code, b.Code) && c.Chance(0.12))
            {
                if (c.Do(new WorldAction { Type = "break_alliance", Actor = a.Code, Target = b.Code }))
                    c.Event("diplomatic", $"{a.Name} walks away from {b.Name} alliance",
                        $"Years of friction ended in a formal break as {a.Name} withdrew from its alliance with {b.Name}.", Cap(g, a), a.Code, b.Code);
            }
            else if (op < -55 && !atWar && a.Gdp > 250 && !g.IsMedieval() && !g.Treaties.Any(t => t.Type == "sanctions" && t.A == a.Code && t.B == b.Code) && c.Chance(0.03))
            {
                if (c.Do(new WorldAction { Type = "sanction", Actor = a.Code, Target = b.Code }))
                    c.Event("economic", $"{a.Name} sanctions {b.Name}",
                        $"{a.Name} froze assets and restricted exports to {b.Name}, citing hostile conduct.", Cap(g, b), a.Code, b.Code);
            }
            else if (op > -15 && g.Treaties.Any(t => t.Type == "sanctions" && t.A == a.Code && t.B == b.Code) && c.Chance(0.1))
            {
                if (c.Do(new WorldAction { Type = "lift_sanctions", Actor = a.Code, Target = b.Code }))
                    c.Event("diplomatic", $"{a.Name} eases sanctions on {b.Name}",
                        $"A thaw in relations led {a.Name} to lift its sanctions on {b.Name}.", Cap(g, b), a.Code, b.Code);
            }
        }

        // Summits: a major power courts a partner.
        var majors = AiNations(g).OrderByDescending(n => n.Gdp).Take(15).ToList();
        if (majors.Count > 0 && c.Chance(0.6))
        {
            var host = c.Pick(majors);
            var guest = g.Nations.Values.Where(n => n.Alive && n.Code != host.Code && g.Opinion(host.Code, n.Code) > -30 && !g.AtWar(host.Code, n.Code))
                .OrderBy(_ => c.Rng.Next()).FirstOrDefault();
            if (guest != null)
            {
                var gain = c.Rng.Next(4, 12);
                g.AddOpinion(host.Code, guest.Code, gain);
                if (g.IsMedieval())
                    c.Event("diplomatic", $"Envoys of {guest.Name} at the court of {host.Name}", $"Ambassadors of {guest.Name} were received with feasts and gifts at the court of {host.Name}. Relations warmed (+{gain}).", Cap(g, host), host.Code, guest.Code);
                else c.Event("diplomatic", $"{host.Name} hosts {guest.Name} for state visit",
                    $"Leaders of {host.Name} and {guest.Name} met to discuss trade, security and investment. Relations warmed (+{gain}).",
                    Cap(g, host), host.Code, guest.Code);
            }
        }
    }

    private static string? SharedRival(GameState g, string a, string b) =>
        g.Nations.Values.Where(n => n.Alive && n.Code != a && n.Code != b)
            .FirstOrDefault(n => g.Opinion(a, n.Code) < -40 && g.Opinion(b, n.Code) < -40)?.Code;

    // ------------------------------------------------------------------ war & peace

    private static void Wars(Ctx c)
    {
        var g = c.G;
        g.Treaties.RemoveAll(t => t.Type == "truce" && g.Turn - t.StartTurn > 24);
        // Peace: long, lopsided or exhausting wars between AI nations end in settlements.
        foreach (var w in g.Wars.ToList())
        {
            if (w.Attackers.Contains(g.PlayerNation) || w.Defenders.Contains(g.PlayerNation)) continue;
            var age = g.Turn - w.StartTurn;
            var a = g.Nations[w.Attackers[0]]; var d = g.Nations[w.Defenders[0]];
            var exhausted = a.WarSupport < 22 || d.WarSupport < 22;
            if (age < 4 || !(Math.Abs(w.WarScore) > 45 || exhausted) || !c.Chance(0.25)) continue;
            if (g.IsMedieval()) { MedievalPeace(c, w); continue; }

            var winner = w.WarScore >= 0 ? a : d;
            var loser = winner == a ? d : a;
            var winners = winner == a ? w.Attackers : w.Defenders;
            var gains = g.Provinces.Values.Where(p => p.Owner == loser.Code && winners.Contains(p.Controller))
                .OrderByDescending(p => p.Gdp).Take(Math.Abs(w.WarScore) > 60 ? 3 : Math.Abs(w.WarScore) > 35 ? 2 : 0).ToList();
            c.Do(new WorldAction { Type = "make_peace", Actor = a.Code, Target = d.Code });
            foreach (var p in gains) c.Do(new WorldAction { Type = "transfer_province", Actor = loser.Code, Target = winner.Code, Province = p.Id });
            var terms = gains.Count == 0 ? "on the pre-war borders" : $"ceding {string.Join(", ", gains.Select(p => p.Name))} to {winner.Name}";
            c.Event("military", $"{w.Name} ends", $"{a.Name} and {d.Name} signed an armistice {terms}.", gains.FirstOrDefault()?.Id ?? Cap(g, loser), a.Code, d.Code);
            Characters.RememberAll(g, winner.Code, $"Won the {w.Name}{(gains.Count > 0 ? ", gaining " + string.Join(", ", gains.Select(p => p.Name)) : "")}.", "head_of_state", "head_of_government", "foreign", "chief_of_staff");
            Characters.RememberAll(g, loser.Code, $"Lost the {w.Name} to {winner.Name}{(gains.Count > 0 ? ", ceding " + string.Join(", ", gains.Select(p => p.Name)) : "")}.", "head_of_state", "head_of_government", "foreign", "chief_of_staff");
        }

        if (g.IsMedieval()) { MedievalWars(c); return; }
        // New wars: deep hatred + a clear military edge + a shared border. Rare by design.
        foreach (var n in AiNations(g).OrderBy(_ => c.Rng.Next()))
        {
            if (c.NewWars >= 1) break;
            if (n.Stability < 45 || n.WarSupport < 45 || g.Enemies(n.Code).Any()) continue;
            foreach (var t in Neighbours(g, n.Code))
            {
                if (!g.Nations.TryGetValue(t, out var target) || !target.Alive || g.Allied(n.Code, t) || g.HasTreaty("non_aggression", n.Code, t) || g.HasTreaty("truce", n.Code, t)) continue;
                if (g.Opinion(n.Code, t) > -70) continue;
                if (BlocPower(g, n.Code) < BlocPower(g, t) * 1.7) continue;
                var deterred = g.Nations.TryGetValue(t, out var tn) ? (tn.Air.Warheads > 0 ? 0.25 : Policies.Has(tn, "nuclear_program") ? 0.6 : 1) : 1;
                if (!c.Chance((t == g.PlayerNation ? 0.008 * Difficulty.Aggression(g) : 0.012) * deterred)) continue;
                var claim = g.ProvincesOf(t).Where(p => p.Neighbors.Any(id => g.Provinces[id].Owner == n.Code)).OrderByDescending(p => p.Gdp).FirstOrDefault();
                var goal = claim != null ? $"Seize {claim.Name}" : $"Humble {target.Name}";
                if (c.Do(new WorldAction { Type = "declare_war", Actor = n.Code, Target = t, Text = $"{n.Name}–{target.Name} War" }))
                {
                    g.Wars[^1].Goal = goal;
                    Characters.RememberAll(g, n.Code, $"Took {n.Name} to war against {target.Name}: {goal}.", "head_of_state", "head_of_government", "defence", "chief_of_staff");
                    Characters.RememberAll(g, t, $"{n.Name} attacked us in {g.DateLabel}.", "head_of_state", "head_of_government", "defence", "chief_of_staff", "foreign");
                    c.Event("military", $"{n.Name} declares war on {target.Name}!",
                        $"After months of rising tension, {n.Name} launched hostilities against {target.Name}. War goal: {goal.ToLowerInvariant()}.",
                        claim?.Id ?? Cap(g, target), n.Code, t);
                    c.NewWars++;
                }
                break;
            }
        }
    }

    // ------------------------------------------------------------------ armies, budgets

    private static void Militaries(Ctx c)
    {
        var g = c.G;
        foreach (var n in AiNations(g))
        {
            var atWar = g.Enemies(n.Code).Any();
            var threatened = Neighbours(g, n.Code).Any(t => g.Opinion(n.Code, t) < -55);
            // In peacetime nations only arm while the military budget stays affordable.
            var affordable = n.LastBudget.Military < n.LastBudget.Revenue * 0.3;
            var p = atWar ? 0.45 : threatened && affordable ? 0.04 : 0.0;
            // A medieval crown at war still cannot pay a host twice its income for long.
            if (g.IsMedieval() && atWar && n.LastBudget.Military > n.LastBudget.Revenue * 1.6) p = 0.05;
            if (p == 0 || n.Manpower < 5 || n.Treasury < n.Gdp * 0.002 || !c.Chance(p)) continue;
            var army = g.ArmyStrength(n.Code);
            var amount = Math.Round(Math.Min(n.Manpower * 0.1, Math.Max(g.IsMedieval() ? 1 : 10, army * (atWar ? 0.12 : 0.05))), 1);
            if (amount < (g.IsMedieval() ? 0.5 : 2)) continue;
            var where = atWar
                ? g.ProvincesOf(n.Code).Where(pr => pr.Controller == n.Code && pr.Neighbors.Any(id => g.Enemies(n.Code).Contains(g.Provinces[id].Controller))).Select(pr => pr.Id).FirstOrDefault()
                : null;
            if (c.Do(new WorldAction { Type = "recruit", Actor = n.Code, Province = where ?? Cap(g, n), Amount = amount, Text = g.IsMedieval() ? MedievalUnit(n, c.Rng) : "" }) && amount >= (g.IsMedieval() ? 8 : 30))
                c.Event("military", g.IsMedieval() ? $"{n.Name} musters {amount:0}k men" : $"{n.Name} mobilises {amount:0}k troops",
                    atWar ? $"{n.Name} called up reserves to reinforce its front lines." : $"Citing threats on its borders, {n.Name} expanded its armed forces.",
                    where ?? Cap(g, n), n.Code);
        }
    }

    private static void Economies(Ctx c)
    {
        var g = c.G;
        foreach (var n in AiNations(g))
        {
            var b = n.LastBudget;
            if (b.Net < -n.Gdp / 12 * 0.02 && n.TaxRate < (g.IsMedieval() ? 0.25 : 0.4) && c.Chance(0.2))
                c.Do(new WorldAction { Type = "set_tax", Actor = n.Code, Amount = n.TaxRate + 0.01 });
            else if (n.Stability < 35 && n.TaxRate > (g.IsMedieval() ? 0.05 : 0.12) && c.Chance(0.2))
                c.Do(new WorldAction { Type = "set_tax", Actor = n.Code, Amount = n.TaxRate - 0.01 });

            if (g.IsMedieval() && !g.Enemies(n.Code).Any() && b.Military > b.Revenue * 0.45 && c.Chance(0.3))
            {
                // Peace: pay off the companies and send the host home.
                if (n.Realm.LeviesRaised) MedievalRules.DismissLevies(g, n);
                else
                {
                    var big = g.Armies.Where(a => a.Owner == n.Code).OrderByDescending(a => a.Strength).FirstOrDefault();
                    if (big != null && big.Strength > 2)
                    {
                        var cut = Math.Round(big.Strength * 0.25, 1);
                        big.Strength = Math.Round(big.Strength - cut, 1);
                        n.Manpower = Math.Min(n.ManpowerCap * 1.5, n.Manpower + cut * 0.8);
                    }
                }
            }
            if (g.IsMedieval() && b.Net < 0 && n.CivilSpending > 0.055 && c.Chance(0.2))
                c.Do(new WorldAction { Type = "set_spending", Actor = n.Code, Amount = Math.Round(n.CivilSpending - 0.005, 3) });
            if (n.Treasury > n.Gdp * 0.03 && c.Chance(0.25))
            {
                var target = g.ProvincesOf(n.Code).Where(p => p.Controller == n.Code).OrderBy(p => p.Development + c.Rng.NextDouble() * 3).FirstOrDefault();
                if (target != null)
                    c.Do(new WorldAction { Type = "invest", Actor = n.Code, Province = target.Id, Amount = Math.Round(n.Treasury * 0.2, 2),
                        Text = c.Rng.NextDouble() < 0.5 ? "development" : "industry" });
            }
        }
    }

    // ------------------------------------------------------------------ domestic politics

    private static void Politics(Ctx c)
    {
        var g = c.G;
        foreach (var n in g.Nations.Values.Where(n => n.Alive).ToList())
        {
            var mine = n.Code == g.PlayerNation;
            var cap = Cap(g, n);

            // Elections on a four-year cycle, staggered per nation (the player's nation included).
            if (Institutions.HasElections(n) && !(mine && n.Politics.Parties.Count > 0) && (g.Turn + Math.Abs(n.Code.GetHashCode())) % 48 == 0)
            {
                var incumbentOdds = 0.25 + n.Stability / 140 + Math.Clamp(n.AnnualGrowth, -3, 4) / 20;
                var newsworthy = mine || n.Gdp > 400 || Neighbours(g, g.PlayerNation).Contains(n.Code);
                var office = n.Government.Contains("presidential", StringComparison.OrdinalIgnoreCase) ? "head_of_state" : "head_of_government";
                var incumbent = Characters.Holder(g, n.Code, office);
                var challenger = Characters.Holder(g, n.Code, "opposition");
                if (c.Rng.NextDouble() < incumbentOdds || Player.Is(g, incumbent))
                {
                    c.Do(new WorldAction { Type = "adjust_stability", Actor = n.Code, Amount = 3 });
                    Characters.Remember(g, incumbent, $"Won re-election in {g.DateLabel}, defeating {challenger?.Name ?? "the opposition"}.");
                    Characters.Remember(g, challenger, $"Lost the {g.DateLabel} election to {incumbent?.Name ?? "the government"}.");
                    if (newsworthy) c.Event("political", $"{incumbent?.Name ?? "Incumbents"} re-elected in {n.Name}",
                        $"Voters in {n.Name} returned {incumbent?.Title ?? "the government"} {incumbent?.Name} to power, defeating {challenger?.Name ?? "the opposition"}.", cap, n.Code);
                }
                else
                {
                    c.Do(new WorldAction { Type = "adjust_stability", Actor = n.Code, Amount = -2 });
                    if (!mine) c.Do(new WorldAction { Type = "set_tax", Actor = n.Code, Amount = n.TaxRate + (c.Rng.NextDouble() < 0.5 ? -0.02 : 0.02) });
                    var winner = Characters.Appoint(g, n, office, challenger?.Id, c.Rng, $"won the {g.DateLabel} election");
                    Characters.Remember(g, winner, $"Defeated {incumbent?.Name ?? "the government"} at the polls.");
                    if (incumbent != null) Characters.Remember(g, incumbent, $"Lost power to {winner.Name} at the {g.DateLabel} election.");
                    if (newsworthy || n.Gdp > 100) c.Event("political", $"{winner.Name} wins {n.Name} election",
                        mine ? $"{winner.Name} defeated {incumbent?.Name ?? "your party"} and becomes {winner.Title}. You remain in charge of the nation's course, but the new government has its own ideas ({string.Join(", ", winner.Traits)})."
                             : $"Voters in {n.Name} ousted {incumbent?.Name ?? "the government"}. {winner.Name} ({string.Join(", ", winner.Traits)}) promises a change of course.", cap, n.Code);
                }
            }

            if (n.Stability < 35 && c.Chance(0.12))
            {
                c.Do(new WorldAction { Type = "adjust_unrest", Province = cap, Amount = 12 });
                c.Event("social", $"Mass protests in {n.Name}", $"Tens of thousands marched in {g.Provinces[cap].Name} over living costs and government failures.", cap, n.Code);
            }

            if (!mine && !Institutions.HasElections(n) && n.Stability < 22 && c.Chance(0.05))
            {
                var ousted = Characters.Holder(g, n.Code, "head_of_state");
                var plotter = Characters.Holder(g, n.Code, "chief_of_staff");
                c.Do(new WorldAction { Type = "set_government", Actor = n.Code, Text = "Military junta" });
                var leader = Characters.Appoint(g, n, "head_of_state", plotter?.Id, c.Rng, "seized power in a coup");
                if (ousted != null && ousted.Id != leader.Id) Characters.Remember(g, ousted, $"Overthrown by {leader.Name} in a military coup.");
                n.Leader = leader.Name;
                c.Do(new WorldAction { Type = "adjust_stability", Actor = n.Code, Amount = 12 });
                c.Event("political", $"Coup in {n.Name}: {leader.Name} seizes power",
                    $"Troops loyal to {leader.Name} surrounded the presidential palace{(ousted != null ? $" and detained {ousted.Name}" : "")}. The constitution is suspended and the borders are closed.", cap, n.Code);
            }

            // Secession from provinces in open revolt.
            var rebel = g.ProvincesOf(n.Code).Where(p => p.Unrest > 88 && !p.IsCapital).OrderByDescending(p => p.Unrest).FirstOrDefault();
            if (rebel != null && g.ProvincesOf(n.Code).Count() >= 3 && c.Chance(0.06))
            {
                var name = $"{rebel.Name} Republic";
                if (c.Do(new WorldAction { Type = "independence", Actor = n.Code, Province = rebel.Id, Text = name }))
                    c.Event("political", $"{name} breaks away", $"Rebels in {rebel.Name} declared independence from {n.Name} after months of unrest.", rebel.Id, n.Code);
            }
        }
    }

    // ------------------------------------------------------------------ random events

    private sealed record EventTemplate(string Kind, double Weight, Func<Ctx, bool> Fire);

    private static readonly EventTemplate[] Templates =
    [
        new("disaster", 3, c => Disaster(c, ["mountains", "hills"], "Earthquake", p => $"A powerful earthquake struck {p.Name}, collapsing buildings and cutting power across the region.", 25, -4)),
        new("disaster", 3, c => Disaster(c, ["plains", "jungle", "forest"], "Severe flooding", p => $"Days of torrential rain flooded {p.Name}, displacing thousands.", 15, -2)),
        new("disaster", 2, c => Disaster(c, ["desert", "plains"], "Drought", p => $"A failed rainy season left {p.Name} facing crop losses and water rationing.", 8, -2)),
        new("disaster", 2, c => Disaster(c, ["forest", "tundra"], "Wildfires", p => $"Wildfires burned across {p.Name}, forcing evacuations.", 12, -1)),
        new("disaster", 2.5, c => Storm(c)),
        new("science", 2, c => Breakthrough(c)),
        new("economic", 2, c => ResourceFind(c)),
        new("economic", 2, c => Shock(c, up: true)),
        new("economic", 2, c => Shock(c, up: false)),
        new("economic", 1, c => CommodityCycle(c)),
        new("political", 2, c => Scandal(c)),
        new("social", 1.5, c => Attack(c)),
        new("social", 1.5, c => Celebration(c)),
        new("disaster", 0.4, c => Outbreak(c)),
        new("political", 0.6, c => Assassination(c)),
        new("diplomatic", 1.5, c => SpyRing(c)),
        new("military", 2, c => Skirmish(c)),
        new("political", 1, c => GeneralSpeaksOut(c)),
    ];

    private static void RandomEvents(Ctx c, int count, EventTemplate[] templates)
    {
        var total = templates.Sum(t => t.Weight);
        for (int i = 0, tries = 0; i < count && tries < count * 4; tries++)
        {
            var r = c.Rng.NextDouble() * total;
            var t = templates.First(x => (r -= x.Weight) <= 0);
            if (t.Fire(c)) i++;
        }
    }

    /// <summary>Pick a nation weighted by size, so big countries make the news more often.</summary>
    private static Nation? WeightedNation(Ctx c, Func<Nation, bool>? filter = null)
    {
        var list = c.G.Nations.Values.Where(n => n.Alive && (filter?.Invoke(n) ?? true)).ToList();
        if (list.Count == 0) return null;
        var weights = list.Select(n => Math.Sqrt(n.Gdp + n.Population * 5) + 1).ToList();
        var r = c.Rng.NextDouble() * weights.Sum();
        for (var i = 0; i < list.Count; i++) if ((r -= weights[i]) <= 0) return list[i];
        return list[^1];
    }

    private static bool Disaster(Ctx c, string[] terrain, string title, Func<Province, string> text, double devastation, double economy)
    {
        var options = c.G.Provinces.Values.Where(p => terrain.Contains(p.Terrain) && p.Population > 0.2).ToList();
        if (options.Count == 0) return false;
        var p = c.Pick(options);
        var n = c.G.Nations[p.Owner];
        c.Do(new WorldAction { Type = "devastate", Province = p.Id, Amount = devastation + c.Rng.Next(0, 10) });
        c.Do(new WorldAction { Type = "adjust_unrest", Province = p.Id, Amount = 6 });
        if (economy != 0) c.Do(new WorldAction { Type = "adjust_economy", Actor = n.Code, Amount = economy * p.Gdp / Math.Max(n.Gdp, 1) * 10 });
        c.Event("disaster", $"{title} in {n.Name}", text(p), p.Id, n.Code);
        return true;
    }

    private static bool Storm(Ctx c)
    {
        var options = c.G.Provinces.Values.Where(p => p.Coastal && Math.Abs(p.Lat) is > 8 and < 38).ToList();
        if (options.Count == 0) return false;
        var p = c.Pick(options);
        var n = c.G.Nations[p.Owner];
        var name = p.Lon > 100 || p.Lon < -150 ? "Typhoon" : p.Lon is > 40 and <= 100 ? "Cyclone" : "Hurricane";
        c.Do(new WorldAction { Type = "devastate", Province = p.Id, Amount = 20 + c.Rng.Next(0, 15) });
        c.Event("disaster", $"{name} batters {p.Name}", $"A {name.ToLowerInvariant()} made landfall in {p.Name} ({n.Name}), flooding coastal towns and halting ports.", p.Id, n.Code);
        return true;
    }

    private static bool Breakthrough(Ctx c)
    {
        var n = WeightedNation(c, x => Engine.GdpPerCapita(x) > 15);
        if (n == null) return false;
        string[] fields = ["battery chemistry", "fusion energy", "semiconductor fabrication", "gene therapy", "quantum computing", "crop science", "AI research", "space launch"];
        var field = c.Pick(fields);
        c.Do(new WorldAction { Type = "adjust_economy", Actor = n.Code, Amount = 0.8 });
        c.Event("science", $"{n.Name} breakthrough in {field}", $"Researchers in {n.Name} announced a major advance in {field}, lifting investor confidence.", Cap(c.G, n), n.Code);
        return true;
    }

    private static bool ResourceFind(Ctx c)
    {
        var options = c.G.Provinces.Values.Where(p => p.Resource is "none" or "grain" or "timber").ToList();
        if (options.Count == 0) return false;
        var p = c.Pick(options);
        string[] finds = ["oil", "gas", "rare_earths", "copper", "gold", "uranium"];
        var find = c.Pick(finds);
        p.Resource = find;
        var n = c.G.Nations[p.Owner];
        var label = find.Replace('_', ' ');
        c.Event("economic", $"{char.ToUpperInvariant(label[0])}{label[1..]} discovered in {p.Name}",
            $"Surveyors confirmed large {find.Replace('_', ' ')} deposits in {p.Name}, a potential windfall for {n.Name}.", p.Id, n.Code);
        return true;
    }

    private static bool Shock(Ctx c, bool up)
    {
        var n = WeightedNation(c);
        if (n == null) return false;
        var size = Math.Round(1 + c.Rng.NextDouble() * 2.5, 1);
        c.Do(new WorldAction { Type = "adjust_economy", Actor = n.Code, Amount = up ? size : -size });
        c.Do(new WorldAction { Type = "adjust_stability", Actor = n.Code, Amount = up ? 1 : -3 });
        if (up)
            c.Event("economic", $"Investment boom in {n.Name}", $"Strong exports and foreign investment pushed {n.Name}'s output up about {size}%.", Cap(c.G, n), n.Code);
        else
            c.Event("economic", $"Financial turmoil in {n.Name}", $"A banking scare and falling currency cut {n.Name}'s output by about {size}%.", Cap(c.G, n), n.Code);
        return true;
    }

    private static bool CommodityCycle(Ctx c)
    {
        var boom = c.Rng.NextDouble() < 0.5;
        var producers = c.G.Nations.Values.Where(n => n.Alive && c.G.ProvincesOf(n.Code).Any(p => p.Resource is "oil" or "gas")).ToList();
        if (producers.Count == 0) return false;
        c.Do(new WorldAction { Type = "supply_shock", Text = "energy", Amount = boom ? -6 : 5 });
        var lead = producers.OrderByDescending(n => n.Gdp).First();
        c.Event("economic", boom ? "Oil prices surge" : "Oil prices collapse",
            boom ? "Supply worries sent crude prices sharply higher, a windfall for energy exporters." : "A supply glut sent crude prices tumbling, squeezing energy exporters.",
            Cap(c.G, lead), producers.OrderByDescending(n => n.Gdp).Take(5).Select(n => n.Code).ToArray());
        return true;
    }

    private static bool Scandal(Ctx c)
    {
        var n = WeightedNation(c);
        if (n == null) return false;
        string[] kinds = ["a corruption scandal", "a leaked procurement deal", "an intelligence leak", "a bribery investigation"];
        var ministers = c.G.Characters.Where(x => x.Nation == n.Code && x.Alive && x.Active && x.Role is "finance" or "defence" or "foreign" or "intelligence" or "head_of_government").ToList();
        var who = ministers.Count > 0 ? ministers.OrderByDescending(x => x.Traits.Contains("Corrupt") ? 2 : 0).ThenBy(_ => c.Rng.Next()).First() : null;
        var kind = c.Pick(kinds);
        c.Do(new WorldAction { Type = "adjust_stability", Actor = n.Code, Amount = -4 });
        if (who == null) { c.Event("political", $"Scandal rocks {n.Name}", $"The government of {n.Name} is reeling from {kind}.", Cap(c.G, n), n.Code); return true; }
        if (who.Role != "head_of_government" && c.Rng.NextDouble() < 0.45)
        {
            var successor = Characters.Appoint(c.G, n, who.Role, null, c.Rng, $"replacing {who.Name} after {kind}");
            Characters.Remember(c.G, who, $"Forced to resign over {kind}.");
            c.Event("political", $"{who.Title} {who.Name} resigns in disgrace", $"{who.Name} of {n.Name} quit over {kind}. {successor.Name} takes over.", Cap(c.G, n), n.Code);
        }
        else
        {
            who.Loyalty = Math.Max(0, who.Loyalty - 10);
            Characters.Remember(c.G, who, $"Weathered {kind} that damaged their reputation.");
            c.Event("political", $"Scandal engulfs {who.Name}", $"{who.Title} {who.Name} of {n.Name} is under fire over {kind}, but refuses to step down.", Cap(c.G, n), n.Code);
        }
        return true;
    }

    private static bool Attack(Ctx c)
    {
        var n = WeightedNation(c, x => x.Stability < 60);
        if (n == null) return false;
        var p = c.G.ProvincesOf(n.Code).OrderByDescending(x => x.Population).FirstOrDefault();
        if (p == null) return false;
        c.Do(new WorldAction { Type = "adjust_stability", Actor = n.Code, Amount = -3 });
        c.Do(new WorldAction { Type = "adjust_unrest", Province = p.Id, Amount = 8 });
        c.Event("social", $"Militant attack in {p.Name}", $"An attack in {p.Name} ({n.Name}) killed dozens. Security forces were put on high alert.", p.Id, n.Code);
        return true;
    }

    private static bool Celebration(Ctx c)
    {
        var n = WeightedNation(c);
        if (n == null) return false;
        string[] what = ["hosts a major international summit", "wins a global sporting championship", "opens a landmark rail line", "celebrates a national jubilee"];
        c.Do(new WorldAction { Type = "adjust_stability", Actor = n.Code, Amount = 2 });
        c.Event("social", $"{n.Name} {c.Pick(what)}", $"National pride ran high in {n.Name} this month.", Cap(c.G, n), n.Code);
        return true;
    }

    private static bool Assassination(Ctx c)
    {
        var n = WeightedNation(c, x => x.Stability < 55);
        if (n == null) return false;
        var target = Characters.Holder(c.G, n.Code, c.Rng.NextDouble() < 0.5 ? "head_of_state" : "head_of_government");
        if (target == null) return false;
        if (c.Rng.NextDouble() < 0.75)
        {
            Characters.Remember(c.G, target, "Survived an assassination attempt.");
            c.Do(new WorldAction { Type = "adjust_stability", Actor = n.Code, Amount = 2 });
            c.Event("political", $"{target.Name} survives assassination attempt", $"Gunmen opened fire on {target.Title} {target.Name}'s motorcade in {n.Name}. {target.Name} escaped unharmed and vowed to hunt down those responsible.", Cap(c.G, n), n.Code);
        }
        else
        {
            var role = target.Role;
            Characters.Retire(c.G, target, "Assassinated.", dies: true);
            var successor = Characters.Appoint(c.G, n, role, null, c.Rng, $"after the assassination of {target.Name}");
            c.Do(new WorldAction { Type = "adjust_stability", Actor = n.Code, Amount = -12 });
            c.Event("political", $"{target.Title} {target.Name} assassinated", $"{n.Name} is in shock after {target.Name} was killed. {successor.Name} has been sworn in as {successor.Title}.", Cap(c.G, n), n.Code);
        }
        return true;
    }

    private static bool SpyRing(Ctx c)
    {
        var pairs = c.G.Opinions.Where(kv => kv.Value < -35).ToList();
        if (pairs.Count == 0) return false;
        var codes = c.Pick(pairs).Key.Split('|');
        if (!c.G.Nations.TryGetValue(codes[0], out var a) || !c.G.Nations.TryGetValue(codes[1], out var b) || !a.Alive || !b.Alive) return false;
        var (catcher, spy) = c.Rng.NextDouble() < 0.5 ? (a, b) : (b, a);
        c.G.AddOpinion(a.Code, b.Code, -8);
        var chief = Characters.Holder(c.G, catcher.Code, "intelligence");
        var exposed = Characters.Holder(c.G, spy.Code, "intelligence");
        Characters.Remember(c.G, chief, $"Uncovered a {spy.Name} spy ring.");
        Characters.Remember(c.G, exposed, $"A spy network in {catcher.Name} was exposed on their watch.");
        c.Event("diplomatic", $"{catcher.Name} uncovers {spy.Name} spy ring",
            $"{(chief != null ? $"{chief.Name}'s agents" : "Counter-intelligence")} arrested a network passing secrets to {spy.Name}. Diplomats were expelled on both sides.", Cap(c.G, catcher), catcher.Code, spy.Code);
        return true;
    }

    private static bool Skirmish(Ctx c)
    {
        var g = c.G;
        var candidates = g.Nations.Values.Where(n => n.Alive).SelectMany(n => LandNeighbours(g, n.Code).Where(t => string.CompareOrdinal(n.Code, t) < 0 && g.Opinion(n.Code, t) < -45 && !g.AtWar(n.Code, t)).Select(t => (n.Code, t))).ToList();
        if (candidates.Count == 0) return false;
        var (x, y) = c.Pick(candidates);
        var a = g.Nations[x]; var b = g.Nations[y];
        var border = g.ProvincesOf(x).FirstOrDefault(p => p.Neighbors.Any(id => g.Provinces[id].Owner == y));
        g.AddOpinion(x, y, -6);
        a.WarSupport = Math.Min(100, a.WarSupport + 4); b.WarSupport = Math.Min(100, b.WarSupport + 4);
        foreach (var army in g.Armies.Where(ar => (ar.Owner == x || ar.Owner == y) && border != null && (ar.Province == border.Id || border.Neighbors.Contains(ar.Province))))
            army.Strength = Math.Round(army.Strength * 0.995, 1);
        Characters.RememberAll(g, x, $"Border clash with {b.Name} in {g.DateLabel}.", "defence", "chief_of_staff");
        Characters.RememberAll(g, y, $"Border clash with {a.Name} in {g.DateLabel}.", "defence", "chief_of_staff");
        c.Event("military", $"Deadly clash on the {a.Name}–{b.Name} border",
            $"Troops exchanged fire near {border?.Name ?? "the frontier"}. Both governments blame each other, and calls for retaliation are growing.", border?.Id, x, y);
        return true;
    }

    private static bool GeneralSpeaksOut(Ctx c)
    {
        var gen = c.G.Characters.Where(x => x.Alive && x.Active && x.Role is "chief_of_staff" or "general" && x.Loyalty < 50).OrderBy(_ => c.Rng.Next()).FirstOrDefault();
        if (gen == null || !c.G.Nations.TryGetValue(gen.Nation, out var n)) return false;
        var leader = Characters.Holder(c.G, n.Code, "head_of_state");
        gen.Loyalty = Math.Max(0, gen.Loyalty - 8);
        Characters.Remember(c.G, gen, $"Publicly criticised {leader?.Name ?? "the government"}.");
        Characters.Remember(c.G, leader, $"Was publicly criticised by {gen.Title} {gen.Name}.");
        c.Do(new WorldAction { Type = "adjust_stability", Actor = n.Code, Amount = -2 });
        c.Event("political", $"{gen.Title} {gen.Name} breaks ranks", $"In a rare public rebuke, {gen.Name} of {n.Name} criticised {leader?.Name ?? "the government"}'s handling of defence. Observers question the officer corps' loyalty.", Cap(c.G, n), n.Code);
        return true;
    }

    private static bool Outbreak(Ctx c)
    {
        var n = WeightedNation(c, x => x.Population > 20);
        if (n == null) return false;
        var neighbours = Neighbours(c.G, n.Code).Take(4).ToList();
        foreach (var code in neighbours.Append(n.Code))
        {
            c.Do(new WorldAction { Type = "adjust_economy", Actor = code, Amount = -1.5 });
            c.Do(new WorldAction { Type = "adjust_stability", Actor = code, Amount = -2 });
        }
        c.Event("disaster", $"Disease outbreak spreads from {n.Name}",
            $"Health authorities confirmed a fast-spreading respiratory illness in {n.Name}; cases are appearing in neighbouring countries.",
            Cap(c.G, n), [n.Code, .. neighbours]);
        return true;
    }
}
