namespace Worldline.Api.Domain;

/// <summary>
/// Ambitions: every computer-run nation picks a concrete aim (a war of conquest, an alliance, a boom, an arms build-up,
/// a grand scheme, the ruin of a rival) and works toward it month by month, so the world moves with purpose.
/// </summary>
public static partial class WorldDirector
{
    private static readonly (string Name, string Kind)[] ModernWonders =
    [
        ("Lunar Gateway Base", "prestige"), ("Continental Fusion Grid", "economy"), ("Great Desert Canal", "economy"),
        ("National Artificial Mind", "research"), ("Hyperloop Spine", "economy"), ("Weather Control Array", "dread"),
        ("Asteroid Mining Fleet", "economy"), ("Orbital Strike Platform", "dread"), ("Arcology Capital", "stability"),
        ("Super-Soldier Programme", "military"), ("Deep-Sea City", "prestige"), ("Space Elevator", "prestige"),
        ("Quantum Codebreaker", "research"), ("Mars Expedition", "prestige"), ("Great Sea Wall", "stability"),
        ("Robot Legions", "military"), ("Genetic Renaissance Institute", "research"), ("Doomsday Device", "dread"),
    ];

    private static readonly (string Name, string Kind)[] MedievalWonders =
    [
        ("Great Cathedral", "prestige"), ("Royal University", "research"), ("Grand Canal", "economy"), ("Great Wall", "stability"),
        ("Royal Arsenal", "military"), ("Treasure Fleet", "economy"), ("Palace of Wonders", "prestige"), ("Alchemists' Tower", "research"),
        ("Order of Holy Knights", "military"), ("Hall of Relics", "stability"), ("Great Bombard Foundry", "dread"), ("Royal Mint", "economy"),
        ("Pilgrim Road", "prestige"), ("Tower of Skulls", "dread"), ("Library of All Tongues", "research"),
    ];

    private static void Ambitions(Ctx c)
    {
        var g = c.G;
        Schemes.Advance(g, c.Report);
        Finance(c);
        var wars = 0;
        foreach (var n in AiNations(g).OrderBy(_ => c.Rng.Next()).ToList())
        {
            var a = n.Ambition;
            if (a != null && a.Status != "active")
            {
                if (g.Turn - a.EndTurn >= 6) n.Ambition = null;
                continue;
            }
            if (a == null)
            {
                if (c.Rng.NextDouble() < 0.07) ChooseAmbition(c, n);
                continue;
            }
            try { AdvanceAmbition(c, n, a, ref wars); }
            catch (KeyNotFoundException) { End(c, n, a, false, "The plan fell apart."); }
        }
    }

    /// <summary>Broke crowns and governments borrow from rich friends; lenders that are owed and hostile may be defaulted on.</summary>
    private static void Finance(Ctx c)
    {
        var g = c.G;
        var med = g.IsMedieval();
        foreach (var n in AiNations(g))
        {
            var strained = n.Treasury <= 0 && n.Debt > n.Gdp * (med ? 0.4 : 0.6) && n.LastBudget.Net < 0;
            if (strained && c.Rng.NextDouble() < 0.05 && !g.Loans.Any(l => l.Borrower == n.Code && g.Turn - l.StartTurn < 24))
            {
                var lender = g.Nations.Values
                    .Where(o => o.Alive && o.Code != n.Code && o.Code != g.PlayerNation && o.Treasury > n.Gdp * 0.05 && g.Opinion(n.Code, o.Code) > 0 && !g.AtWar(n.Code, o.Code))
                    .OrderByDescending(o => g.Opinion(n.Code, o.Code) + o.Treasury / Math.Max(n.Gdp, 1e-6)).FirstOrDefault();
                if (lender != null && c.Do(new WorldAction { Type = "loan", Actor = lender.Code, Target = n.Code, Amount = Math.Round(n.Gdp * 0.03, 6), Text = med ? "36 months at 12%" : "60 months at 6%" })
                    && Notable(g, n))
                    c.Event("economic", med ? $"{lender.Name} bankers lend to {n.Name}" : $"{lender.Name} bails out {n.Name}",
                        med ? $"With its coffers empty, {n.Name} pledged its revenues to lenders from {lender.Name}." : $"{lender.Name} extended an emergency credit line to cash-strapped {n.Name}.",
                        Cap(g, n), n.Code, lender.Code);
            }
            // A hostile borrower may simply stop paying.
            foreach (var l in g.Loans.Where(l => l.Borrower == n.Code && l.Lender != g.PlayerNation).ToList())
                if (g.Opinion(n.Code, l.Lender) < -50 && c.Rng.NextDouble() < 0.05)
                    c.Do(new WorldAction { Type = "repudiate_loan", Actor = n.Code, Target = l.Lender });
            foreach (var l in g.Loans.Where(l => l.Borrower == n.Code && l.Lender == g.PlayerNation).ToList())
                if (g.Opinion(n.Code, l.Lender) < -50 && c.Rng.NextDouble() < 0.03 * Difficulty.Aggression(g)
                    && c.Do(new WorldAction { Type = "repudiate_loan", Actor = n.Code, Target = l.Lender }))
                    c.Event("economic", $"{n.Name} refuses to repay {g.Nations[l.Lender].Name}",
                        $"{n.Name} announced it will no longer pay its debts to {g.Nations[l.Lender].Name}, citing hostile conduct.", Cap(g, n), n.Code, l.Lender);
        }
    }

    /// <summary>Is this nation big or close enough to the player that its plans make the news?</summary>
    private static bool Notable(GameState g, Nation n, Ambition? a = null)
    {
        if (a != null && a.Target == g.PlayerNation) return true;
        if (Neighbours(g, g.PlayerNation).Contains(n.Code)) return true;
        if (g.IsMedieval() && n.Realm.Rank == 1) return true;
        return g.Nations.Values.Where(x => x.Alive).OrderByDescending(x => x.Gdp).Take(25).Any(x => x.Code == n.Code);
    }

    /// <summary>Favours the next step of the nation's long plan.</summary>
    private static double Agenda(Nation n, string kind, double w) => n.Agenda.Count > 0 && n.Agenda[0] == kind ? w * 6 : w;

    /// <summary>What a nation means to do after this aim: rearm then strike, enrich then build, and so on.</summary>
    private static List<string> PlanAfter(string kind, Random rng) => kind switch
    {
        "alliance" => rng.NextDouble() < 0.5 ? ["arms", "conquer"] : ["prosperity", "wonder"],
        "arms" => rng.NextDouble() < 0.6 ? ["conquer"] : ["alliance", "subvert"],
        "prosperity" => rng.NextDouble() < 0.5 ? ["wonder"] : ["arms", "alliance"],
        "subvert" => ["arms", "conquer"],
        "conquer" => rng.NextDouble() < 0.5 ? ["prosperity", "arms"] : ["alliance"],
        "wonder" => ["prosperity"],
        _ => [],
    };

    private static void ChooseAmbition(Ctx c, Nation n)
    {
        var g = c.G;
        var med = g.IsMedieval();
        var wild = Realism.Wildness(g);
        var options = new List<(double W, Func<Ambition?> Make)>();
        var myPower = BlocPower(g, n.Code);
        var atWar = g.Enemies(n.Code).Any();

        // Conquest: a weaker neighbour we dislike.
        var prey = LandNeighbours(g, n.Code)
            .Where(t => g.Nations.TryGetValue(t, out var tn) && tn.Alive && !g.Allied(n.Code, t) && !g.HasTreaty("non_aggression", n.Code, t))
            .Where(t => g.Opinion(n.Code, t) < (med ? -10 : wild > 2 ? 0 : wild > 1 ? -12 : -30) && myPower >= BlocPower(g, t) * (wild > 2 ? 1.05 : wild > 1 ? 1.2 : 1.4))
            .OrderBy(t => g.Opinion(n.Code, t)).FirstOrDefault();
        if (prey != null && !atWar && n.Stability >= 35)
        {
            var w = (med ? 4 : 2.5 * wild) * (prey == g.PlayerNation ? Difficulty.Aggression(g) : 1);
            options.Add((Agenda(n, "conquer", w), () =>
            {
                var t = g.Nations[prey];
                var land = g.ProvincesOf(prey).Where(p => p.Neighbors.Any(id => g.Provinces[id].Owner == n.Code))
                    .OrderByDescending(p => p.Gdp).Take(c.Rng.Next(1, 4)).ToList();
                if (land.Count == 0) return null;
                var names = string.Join(", ", land.Select(p => p.Name));
                var holy = med && n.Realm.Religion != "" && t.Realm.Religion != "" && n.Realm.Religion != t.Realm.Religion;
                return new Ambition
                {
                    Kind = "conquer", Target = prey, Provinces = land.Select(p => p.Id).ToList(),
                    Title = holy ? $"Holy war: wrest {names} from {t.Name}" : med ? $"Win {names} from {t.Name}" : $"Seize {names} from {t.Name}",
                };
            }));
        }

        // Alliance: a friendly nation not yet bound to us.
        var friend = g.Nations.Values
            .Where(o => o.Alive && o.Code != n.Code && o.Code != g.PlayerNation && !g.Allied(n.Code, o.Code) && !g.AtWar(n.Code, o.Code))
            .Where(o => g.Opinion(n.Code, o.Code) > 5 || SharedRival(g, n.Code, o.Code) != null)
            .OrderByDescending(o => g.Opinion(n.Code, o.Code) + o.Gdp / Math.Max(1, n.Gdp) * 10).FirstOrDefault();
        if (friend != null)
            options.Add((Agenda(n, "alliance", 2), () => new Ambition
            {
                Kind = "alliance", Target = friend.Code,
                Title = med ? $"Bind {friend.Name} by marriage and alliance" : $"Forge an alliance with {friend.Name}",
            }));

        options.Add((Agenda(n, "prosperity", 2), () => new Ambition
        {
            Kind = "prosperity", Baseline = n.Gdp,
            Title = med ? "Fill the royal coffers: wealth up 15%" : "Grow the economy by 15%",
        }));

        var threatened = Neighbours(g, n.Code).Any(t => g.Opinion(n.Code, t) < -40);
        var army = g.ArmyStrength(n.Code);
        if (army > 0 && n.Manpower > army * 0.3)
            options.Add((Agenda(n, "arms", threatened ? 3 : 1), () => new Ambition
            {
                Kind = "arms", Baseline = g.ArmyStrength(n.Code),
                Title = med ? $"Raise a host of {g.ArmyStrength(n.Code) * 1.5:0}k men" : $"Build the army to {g.ArmyStrength(n.Code) * 1.5:0}k troops",
            }));

        // Grand schemes: the bigger and richer, the grander the dream.
        var rich = g.Nations.Values.Where(x => x.Alive).OrderByDescending(x => x.Gdp).Take(60).Any(x => x.Code == n.Code);
        if (rich && Schemes.Of(g, n.Code).Count() < 2)
            options.Add((Agenda(n, "wonder", 1.2 * wild), () =>
            {
                var list = med ? MedievalWonders : ModernWonders;
                var (name, kind) = list[c.Rng.Next(list.Length)];
                if (med && name is "Great Cathedral" or "Order of Holy Knights")
                {
                    var faith = n.Realm.Religion;
                    var christian = faith is "catholic" or "orthodox" or "coptic" or "hussite";
                    if (!christian) name = name == "Great Cathedral"
                        ? (faith is "sunni" or "shia" or "ibadi" ? "Great Mosque" : faith is "jewish" ? "Great Synagogue" : "Great Temple")
                        : (faith is "sunni" or "shia" or "ibadi" ? "Order of Ghazi Warriors" : "Order of Temple Guardians");
                }
                var cap = g.Provinces.GetValueOrDefault(Cap(g, n));
                var full = med && name is "Great Cathedral" or "Great Mosque" or "Great Temple" or "Great Synagogue" or "Palace of Wonders" && cap != null ? $"{name} of {cap!.Name}" : name;
                var cost = n.Gdp * (0.05 + c.Rng.NextDouble() * 0.1) * (wild > 2 ? 1.6 : 1);
                try { Schemes.Start(g, n, full, kind, cost, Cap(g, n)); } catch (ActionException) { return null; }
                var s = g.Schemes[^1];
                return new Ambition { Kind = "wonder", SchemeId = s.Id, Title = $"Build the {s.Name}", Deadline = g.Turn + s.Months + 6 };
            }));

        // Ruin a rival without open war.
        var rival = g.Nations.Values.Where(o => o.Alive && o.Code != n.Code && g.Opinion(n.Code, o.Code) < (wild > 1 ? -25 : -40) && !g.AtWar(n.Code, o.Code))
            .OrderBy(o => g.Opinion(n.Code, o.Code)).FirstOrDefault();
        if (rival != null)
            options.Add((Agenda(n, "subvert", 1.5 * (rival.Code == g.PlayerNation ? Difficulty.Aggression(g) : 1)), () => new Ambition
            {
                Kind = "subvert", Target = rival.Code,
                Title = med ? $"Undermine {rival.Name} with gold and traitors" : $"Destabilise {rival.Name}",
            }));

        if (options.Count == 0) return;
        var pick = c.Rng.NextDouble() * options.Sum(o => o.W);
        foreach (var (w, make) in options)
        {
            if ((pick -= w) > 0) continue;
            var a = make();
            if (a == null) return;
            a.StartTurn = g.Turn;
            if (a.Deadline == 0) a.Deadline = g.Turn + c.Rng.Next(30, 61);
            n.Ambition = a;
            // Long plans: each aim is a step toward the next one.
            if (n.Agenda.Count > 0 && n.Agenda[0] == a.Kind) n.Agenda.RemoveAt(0);
            else if (n.Agenda.Count == 0 || c.Rng.NextDouble() < 0.3) n.Agenda = PlanAfter(a.Kind, c.Rng);
            if (Notable(g, n, a))
            {
                var t = g.Nations.GetValueOrDefault(a.Target);
                var where = a.Provinces.FirstOrDefault() ?? (t != null ? Cap(g, t) : Cap(g, n));
                c.Event(a.Kind is "conquer" or "arms" ? "military" : a.Kind == "prosperity" ? "economic" : a.Kind == "wonder" ? "political" : "diplomatic",
                    med ? $"{n.Name} sets its heart on a new design" : $"{n.Name} unveils a new national ambition",
                    $"{LeaderOf(n)} has made it plain: {Lower(a.Title)}.{(a.Target == g.PlayerNation ? $" That aim runs straight through {g.Nations[g.PlayerNation].Name}." : "")}",
                    where, n.Code, a.Target);
            }
            return;
        }
    }

    private static void AdvanceAmbition(Ctx c, Nation n, Ambition a, ref int wars)
    {
        var g = c.G;
        var med = g.IsMedieval();
        var t = g.Nations.GetValueOrDefault(a.Target);
        if (a.Target != "" && (t == null || !t.Alive)) { End(c, n, a, a.Kind == "conquer", a.Kind == "conquer" ? $"{t?.Name ?? "The rival"} is no more." : "The other party is gone."); return; }

        switch (a.Kind)
        {
            case "conquer":
            {
                var owned = a.Provinces.Count(id => g.Provinces[id].Owner == n.Code);
                if (owned == a.Provinces.Count) { End(c, n, a, true, "The land is ours."); return; }
                var war = g.WarBetween(n.Code, t!.Code);
                if (war != null)
                {
                    a.WarStarted = true;
                    var held = a.Provinces.Count(id => g.Provinces[id].Controller == n.Code || g.Provinces[id].Owner == n.Code);
                    a.Progress = Math.Round(100.0 * held / a.Provinces.Count);
                    a.Note = $"At war: holding {held} of {a.Provinces.Count} provinces.";
                    return;
                }
                if (a.WarStarted) { End(c, n, a, owned * 2 >= a.Provinces.Count, owned > 0 ? $"Peace left {owned} of {a.Provinces.Count} provinces in our hands." : "The war ended without the land."); return; }
                if (g.Turn > a.Deadline) { End(c, n, a, false, "The moment passed."); return; }
                a.Progress = Math.Min(100, a.Progress + c.Rng.Next(4, 11));
                if (c.Rng.NextDouble() < 0.3) c.Do(new WorldAction { Type = "change_opinion", Actor = n.Code, Target = t.Code, Amount = -3 });
                if (c.Rng.NextDouble() < 0.25 && n.Manpower > 3 && n.Treasury > n.Gdp * 0.002)
                {
                    var amount = Math.Round(Math.Min(n.Manpower * 0.1, Math.Max(med ? 0.5 : 2, g.ArmyStrength(n.Code) * 0.05)), 1);
                    var border = g.ProvincesOf(n.Code).Where(p => p.Neighbors.Any(id => g.Provinces[id].Owner == t.Code)).Select(p => p.Id).FirstOrDefault();
                    c.Do(new WorldAction { Type = "recruit", Actor = n.Code, Province = border ?? Cap(g, n), Amount = amount, Text = med ? MedievalUnit(n, c.Rng) : "" });
                    a.Note = med ? "Mustering men on the border." : "Massing troops on the border.";
                }
                if (a.Progress >= 50 && a.Progress - 10 < 50 && Notable(g, n, a))
                    c.Event("military", med ? $"{n.Name} gathers a host against {t.Name}" : $"{n.Name} masses forces on the {t.Name} border",
                        med ? $"Envoys from {t.Name} report banners gathering and siege engines on the roads. Few doubt where {n.Name} means to strike."
                            : $"Satellite imagery shows {n.Name} moving armour and supply columns toward {t.Name}. Diplomats warn of war within months.",
                        a.Provinces[0], n.Code, t.Code);
                if (a.Progress < 100 || wars >= 1 || c.NewWars >= 2 || g.Enemies(n.Code).Any() || g.HasTreaty("truce", n.Code, t.Code) || n.Stability < 30) return;
                if (BlocPower(g, n.Code) < BlocPower(g, t.Code) * 1.1) { a.Note = "Waiting for the odds to improve."; return; }
                var odds = (t.Code == g.PlayerNation ? 0.25 * Difficulty.Aggression(g) : 0.3) * (t.Air.Warheads > 0 ? 0.3 : 1);
                if (c.Rng.NextDouble() > odds) return;
                var goal = a.Title;
                if (c.Do(new WorldAction { Type = "declare_war", Actor = n.Code, Target = t.Code, Text = $"{n.Name}–{t.Name} War" }))
                {
                    g.Wars[^1].Goal = goal;
                    a.WarStarted = true; wars++; c.NewWars++;
                    a.Note = "War declared.";
                    Characters.RememberAll(g, n.Code, $"Went to war on {t.Name}: {goal}.", "head_of_state", "head_of_government", "defence", "chief_of_staff");
                    Characters.RememberAll(g, t.Code, $"{n.Name} attacked us in {g.DateLabel}.", "head_of_state", "head_of_government", "defence", "chief_of_staff", "foreign");
                    c.Event("military", $"{n.Name} declares war on {t.Name}!",
                        med ? $"The long-gathered host of {n.Name} crossed into {t.Name}. Its aim: {Lower(goal)}." : $"{n.Name} launched its long-prepared offensive against {t.Name}. War aim: {Lower(goal)}.",
                        a.Provinces[0], n.Code, t.Code);
                }
                return;
            }
            case "alliance":
            {
                if (g.Allied(n.Code, t!.Code)) { End(c, n, a, true, $"{t.Name} is now our ally."); return; }
                if (g.AtWar(n.Code, t.Code) || g.Turn > a.Deadline) { End(c, n, a, false, $"{t.Name} would not be won over."); return; }
                if (c.Rng.NextDouble() < 0.5) c.Do(new WorldAction { Type = "change_opinion", Actor = n.Code, Target = t.Code, Amount = c.Rng.Next(2, 6) });
                if (!g.HasTreaty("trade", n.Code, t.Code) && c.Rng.NextDouble() < 0.12)
                    c.Do(new WorldAction { Type = "trade_deal", Actor = n.Code, Target = t.Code, Amount = 0.5 });
                if (med && a.Note == "" && g.Opinion(n.Code, t.Code) > 20 && c.Rng.NextDouble() < 0.2
                    && c.Do(new WorldAction { Type = "arrange_marriage", Actor = n.Code, Target = t.Code, Text = $"A match between the houses of {n.Name} and {t.Name}" }))
                    a.Note = "A marriage was arranged.";
                if (n.Gdp > t.Gdp * 0.5 && c.Rng.NextDouble() < 0.08)
                    c.Do(new WorldAction { Type = "invest_abroad", Actor = n.Code, Target = t.Code, Amount = Math.Round(n.Gdp * 0.005, 6) });
                if (!med && n.Research.Rate > t.Research.Rate && c.Rng.NextDouble() < 0.05)
                    c.Do(new WorldAction { Type = "share_tech", Actor = n.Code, Target = t.Code, Amount = 4 });
                var op = g.Opinion(n.Code, t.Code);
                a.Progress = Math.Clamp(Math.Round(op / 40.0 * 100), 0, 99);
                if (op > 40 && c.Rng.NextDouble() < 0.3 && c.Do(new WorldAction { Type = "form_alliance", Actor = n.Code, Target = t.Code }))
                {
                    if (Notable(g, n) || Notable(g, t))
                        c.Event("diplomatic", med ? $"{n.Name} and {t.Name} swear alliance" : $"{n.Name} and {t.Name} sign a pact",
                            med ? $"After long courting, the rulers of {n.Name} and {t.Name} exchanged oaths and hostages." : $"Months of courtship by {n.Name} ended in a mutual defence treaty with {t.Name}.",
                            Cap(g, t), n.Code, t.Code);
                    End(c, n, a, true, $"{t.Name} is now our ally.", announce: false);
                }
                return;
            }
            case "prosperity":
            {
                a.Progress = Math.Clamp(Math.Round((n.Gdp / Math.Max(a.Baseline, 1e-9) - 1) / 0.15 * 100), 0, 100);
                if (a.Progress >= 100) { End(c, n, a, true, "The economy has grown as planned."); return; }
                if (g.Turn > a.Deadline) { End(c, n, a, false, "Growth fell short."); return; }
                if (n.Treasury > n.Gdp * 0.01 && c.Rng.NextDouble() < 0.3)
                {
                    var p = g.ProvincesOf(n.Code).Where(x => x.Controller == n.Code).OrderBy(x => x.Development + c.Rng.NextDouble() * 3).FirstOrDefault();
                    if (p != null && c.Do(new WorldAction { Type = "invest", Actor = n.Code, Province = p.Id, Amount = Math.Round(n.Treasury * 0.25, 4),
                            Text = c.Rng.NextDouble() < 0.5 ? "development" : "industry" }))
                        a.Note = med ? $"Building markets and mills in {p.Name}." : $"Investing in {p.Name}.";
                }
                if (!med && n.Research.Spending < 0.025 && c.Rng.NextDouble() < 0.08)
                    c.Do(new WorldAction { Type = "research_spending", Actor = n.Code, Amount = Math.Round(n.Research.Spending + 0.002, 3) });
                return;
            }
            case "arms":
            {
                var army = g.ArmyStrength(n.Code);
                a.Progress = Math.Clamp(Math.Round((army / Math.Max(a.Baseline, 0.1) - 1) / 0.5 * 100), 0, 100);
                if (a.Progress >= 100) { End(c, n, a, true, "The army stands at full strength."); return; }
                if (g.Turn > a.Deadline) { End(c, n, a, false, "The treasury could not pay for it."); return; }
                var affordable = n.LastBudget.Military < n.LastBudget.Revenue * (med ? 0.6 : 0.4);
                if (affordable && n.Manpower > 2 && c.Rng.NextDouble() < 0.35)
                {
                    var amount = Math.Round(Math.Min(n.Manpower * 0.1, Math.Max(med ? 0.5 : 2, a.Baseline * 0.06)), 1);
                    if (c.Do(new WorldAction { Type = "recruit", Actor = n.Code, Province = Cap(g, n), Amount = amount, Text = med ? MedievalUnit(n, c.Rng) : "" }))
                        a.Note = $"Raised {amount:0.#}k more troops.";
                }
                else if (!affordable) a.Note = "Paused: the war chest is empty.";
                // Buy abroad from a friendly power with a bigger arms industry.
                if (c.Rng.NextDouble() < 0.06 && n.Treasury > n.Gdp * 0.01
                    && g.Nations.Values.Where(o => o.Alive && o.Code != n.Code && o.Code != g.PlayerNation && g.Opinion(n.Code, o.Code) > 20 && o.Gdp > n.Gdp * 2)
                        .OrderByDescending(o => o.Gdp).FirstOrDefault() is { } seller
                    && c.Do(new WorldAction { Type = "arms_sale", Actor = seller.Code, Target = n.Code, Amount = Math.Round(n.Gdp * 0.004, 6), Text = med ? "armour and horses" : "weapons systems" }))
                    a.Note = $"Bought arms from {seller.Name}.";
                return;
            }
            case "wonder":
            {
                var s = g.Schemes.FirstOrDefault(x => x.Id == a.SchemeId);
                if (s == null || s.Status == "abandoned") { End(c, n, a, false, "The works were abandoned."); return; }
                a.Progress = Math.Round(100.0 * (s.Months - s.MonthsLeft) / s.Months);
                if (s.Status == "done") { End(c, n, a, true, $"The {s.Name} stands complete.", announce: false); return; }
                a.Note = $"{s.MonthsLeft} months of work left.";
                return;
            }
            case "subvert":
            {
                if (g.Turn > a.Deadline) { End(c, n, a, false, $"{t!.Name} weathered every plot."); return; }
                if (c.Rng.NextDouble() > 0.35) return;
                var spot = g.ProvincesOf(t!.Code).OrderByDescending(p => p.Unrest + c.Rng.NextDouble() * 20).FirstOrDefault();
                if (spot == null) return;
                c.Do(new WorldAction { Type = "adjust_unrest", Province = spot.Id, Amount = c.Rng.Next(6, 14) });
                c.Do(new WorldAction { Type = "adjust_stability", Actor = t.Code, Amount = -c.Rng.Next(1, 4) });
                a.Progress = Math.Min(100, a.Progress + 20);
                a.Note = med ? $"Bribed lords and agitators in {spot.Name}." : $"Funded agitators in {spot.Name}.";
                // The victim may catch the hand behind it.
                var caught = c.Rng.NextDouble() < 0.25;
                if (caught) c.Do(new WorldAction { Type = "change_opinion", Actor = n.Code, Target = t.Code, Amount = -8 });
                if (caught || t.Code == g.PlayerNation || Notable(g, t))
                    c.Event("political",
                        med ? (caught ? $"Agents of {n.Name} unmasked in {spot.Name}" : $"Unrest stirred in {spot.Name}") : (caught ? $"{n.Name} caught meddling in {t.Name}" : $"Mysterious unrest grips {spot.Name}"),
                        med ? (caught ? $"Men carrying {n.Name}'s gold were seized in {spot.Name} after whipping up the lords and the mob against {t.Name}'s crown." : $"Seditious preachers and well-paid troublemakers have set {spot.Name} against its masters. Rumour names a foreign purse.")
                            : (caught ? $"Investigators traced money and propaganda networks behind unrest in {spot.Name} back to {n.Name}." : $"Protests and sabotage spread in {spot.Name}. Officials suspect foreign funding but have named no one."),
                        spot.Id, caught ? new[] { t.Code, n.Code } : new[] { t.Code });
                if (a.Progress >= 100) End(c, n, a, true, $"{t.Name} is weakened and divided.", announce: false);
                return;
            }
            default:
                // Ambitions set by the game master: they track time only; the game master writes the rest.
                a.Progress = Math.Clamp(Math.Round(100.0 * (g.Turn - a.StartTurn) / Math.Max(1, a.Deadline - a.StartTurn)), 0, 99);
                if (g.Turn > a.Deadline) End(c, n, a, false, "Time ran out.", announce: false);
                return;
        }
    }

    private static void End(Ctx c, Nation n, Ambition a, bool achieved, string note, bool announce = true)
    {
        var g = c.G;
        a.Status = achieved ? "achieved" : "failed";
        a.EndTurn = g.Turn;
        a.Note = note;
        if (achieved) a.Progress = 100;
        Characters.RememberAll(g, n.Code, $"{(achieved ? "Achieved" : "Failed")} our aim to {Lower(a.Title)}.", "head_of_state", "head_of_government");
        if (achieved) n.Stability = Math.Clamp(n.Stability + 2, 0, 100);
        if (!announce || !Notable(g, n, a)) return;
        var t = g.Nations.GetValueOrDefault(a.Target);
        c.Event(achieved ? "political" : "political",
            Trim(achieved ? $"{n.Name} achieves its aim: {Lower(a.Title)}" : $"{n.Name} abandons its aim: {Lower(a.Title)}", 110),
            achieved ? $"{n.Name} has done what it set out to do: {Lower(a.Title)}. {note}" : $"{n.Name} gave up its aim to {Lower(a.Title)}. {note}",
            a.Provinces.FirstOrDefault() ?? (t != null ? Cap(g, t) : Cap(g, n)), n.Code, a.Target);
    }

    private static string Trim(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";
    private static string LeaderOf(Nation n) => string.IsNullOrWhiteSpace(n.Leader) ? $"The government of {n.Name}" : n.Leader;
    private static string Lower(string s) => s.Length > 1 && char.IsUpper(s[0]) && !char.IsUpper(s[1]) && !s.StartsWith("Holy") ? char.ToLowerInvariant(s[0]) + s[1..] : s;

    /// <summary>The game master gives a nation a new ambition (bold ones welcome); progress then runs on time.</summary>
    public static string SetAmbition(GameState g, Nation n, WorldAction act)
    {
        var parts = act.Text.Split('|', 2, StringSplitOptions.TrimEntries);
        var kind = parts.Length == 2 ? parts[0].ToLowerInvariant() : "custom";
        var title = parts.Length == 2 ? parts[1] : act.Text.Trim();
        if (title.Length == 0) throw new ActionException("an ambition needs a title");
        if (kind is not ("conquer" or "alliance" or "subvert" or "custom")) kind = "custom";
        var t = g.FindNation(act.Target);
        if (kind != "custom" && t == null) kind = "custom";
        var provinces = act.Province.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(g.FindProvince).Where(p => p != null && t != null && p.Owner == t.Code).Select(p => p!.Id).ToList();
        if (kind == "conquer" && provinces.Count == 0) kind = "custom";
        n.Ambition = new Ambition
        {
            Kind = kind, Title = title.Length > 120 ? title[..120] : title, Target = t?.Code ?? "", Provinces = provinces,
            StartTurn = g.Turn, Deadline = g.Turn + (int)Math.Clamp(act.Amount <= 0 ? 36 : act.Amount, 6, 120),
        };
        return $"{n.Name} now aims to {Lower(n.Ambition.Title)}.";
    }
}
