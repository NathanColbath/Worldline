namespace Worldline.Api.Domain;

/// <summary>What a nation is working toward right now: a concrete aim that the world director pushes forward each month.</summary>
public sealed class Ambition
{
    /// <summary>conquer | alliance | prosperity | arms | wonder | subvert | custom</summary>
    public string Kind { get; set; } = "";
    public string Title { get; set; } = "";
    /// <summary>The other nation involved, if any.</summary>
    public string Target { get; set; } = "";
    public List<string> Provinces { get; set; } = [];
    public int StartTurn { get; set; }
    public int Deadline { get; set; }
    /// <summary>0-100.</summary>
    public double Progress { get; set; }
    /// <summary>Starting measure for growth aims (wealth, army size).</summary>
    public double Baseline { get; set; }
    public string SchemeId { get; set; } = "";
    public bool WarStarted { get; set; }
    /// <summary>active | achieved | failed</summary>
    public string Status { get; set; } = "active";
    /// <summary>The latest step taken toward it.</summary>
    public string Note { get; set; } = "";
    public int EndTurn { get; set; }
}

/// <summary>An extraordinary undertaking that takes months and money: moon bases, great cathedrals, wonder weapons.</summary>
public sealed class Scheme
{
    public string Id { get; set; } = "";
    public string Owner { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>economy | stability | research | military | prestige | dread</summary>
    public string Kind { get; set; } = "prestige";
    public string Province { get; set; } = "";
    public double Cost { get; set; }
    public int Months { get; set; }
    public int MonthsLeft { get; set; }
    /// <summary>How big the payoff is when it completes (0.4-5).</summary>
    public double Strength { get; set; } = 1;
    public int StartTurn { get; set; }
    /// <summary>building | done | abandoned</summary>
    public string Status { get; set; } = "building";
    public int EndTurn { get; set; }
}

/// <summary>How far-fetched the world is allowed to be: how the game master judges orders, and how big swings can get.</summary>
public static class Realism
{
    public const string Grounded = "grounded", Cinematic = "cinematic", Unhinged = "unhinged";
    public static readonly string[] Levels = [Grounded, Cinematic, Unhinged];

    /// <summary>Multiplier on the limits of shock actions (stability, economy, opinion, supply).</summary>
    public static double Scale(GameState g) => g.Realism switch { Grounded => 1, Unhinged => 2.5, _ => 1.5 };
    /// <summary>Multiplier on how long grand schemes take.</summary>
    public static double SchemeTime(GameState g) => g.Realism switch { Grounded => 1.3, Unhinged => 0.55, _ => 0.85 };
    /// <summary>Multiplier on what a finished scheme gives.</summary>
    public static double SchemePayoff(GameState g) => g.Realism switch { Grounded => 0.8, Unhinged => 1.8, _ => 1.2 };
    /// <summary>How often computer-run nations reach for grand schemes and wild ambitions.</summary>
    public static double Wildness(GameState g) => g.Realism switch { Grounded => 0.4, Unhinged => 2.5, _ => 1.2 };

    public static string GameMasterNote(GameState g) => (g.Realism, g.IsMedieval()) switch
    {
        (Grounded, _) => "REALISM GROUNDED: keep to real-world plausibility. Refuse or complicate implausible orders; physically impossible acts do not happen; keep shocks modest (usually within +-5).",
        (Unhinged, false) => "REALISM ANYTHING GOES: the player may attempt nearly anything, however outlandish: wonder weapons, moon colonies, cloned armies, " +
            "buying or merging whole countries, cults of personality, mad science. Make it happen in some form, at a price and with consequences just as wild, " +
            "and let other nations go equally wild in their own ambitions. Refuse only what makes no sense at all. Big swings are welcome.",
        (Unhinged, true) => "REALISM ANYTHING GOES: the player may attempt nearly anything, however outlandish: alchemy that works, relics with real power, " +
            "prophecies that come true, crusades to the ends of the earth, buying a papacy, legendary beasts and lost kingdoms. Make it happen in some form, " +
            "at a price and with consequences just as wild, and let other realms chase equally wild ambitions. Refuse only what makes no sense at all.",
        (_, false) => "REALISM CINEMATIC: a blockbuster version of the world. Bold and unusual orders mostly work if the nation can pay for them, with drama, " +
            "costs and side effects. Near-future technology, daring coups, outrageous diplomacy and grand projects are fair game; only flat impossibilities " +
            "(magic, teleportation) fail. Rival nations play just as boldly. Shocks may run larger than real life for big moments.",
        _ => "REALISM CINEMATIC: history as legend tells it. Bold and unusual commands mostly work if the realm can pay for them, with drama, costs and " +
            "side effects. Daring marriages, outrageous claims, impossible sieges and grand works are fair game; only plain sorcery fails. " +
            "Rival realms play just as boldly.",
    };

    public static string Label(GameState g) => g.Realism switch { Grounded => "Grounded", Unhinged => "Anything goes", _ => "Cinematic" };
}

/// <summary>Starting, paying for and finishing grand schemes.</summary>
public static class Schemes
{
    public static readonly string[] Kinds = ["economy", "stability", "research", "military", "prestige", "dread"];

    public static IEnumerable<Scheme> Of(GameState g, string owner) => g.Schemes.Where(s => s.Owner == owner && s.Status == "building");

    public static string Start(GameState g, Nation actor, string name, string kind, double cost, string province)
    {
        name = name.Trim();
        if (name.Length == 0) throw new ActionException("a scheme needs a name");
        if (name.Length > 80) name = name[..80];
        kind = kind.Trim().ToLowerInvariant();
        if (!Kinds.Contains(kind)) kind = "prestige";
        if (Of(g, actor.Code).Count() >= 3) throw new ActionException($"{actor.Name} already has three grand schemes under way");
        if (Of(g, actor.Code).Any(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) throw new ActionException($"{name} is already under way");
        var gdp = Math.Max(actor.Gdp, 0.01);
        if (cost <= 0) cost = gdp * 0.08;
        cost = Math.Clamp(cost, gdp * 0.01, gdp * 2);
        var p = g.FindProvince(province);
        if (p != null && p.Owner != actor.Code) p = null;
        var monthly = gdp / 12 * 0.03;
        var months = (int)Math.Clamp(Math.Round(cost / monthly * Realism.SchemeTime(g)), 3, 72);
        var s = new Scheme
        {
            Id = $"S{g.NextSchemeId++}", Owner = actor.Code, Name = name, Kind = kind, Province = p?.Id ?? actor.CapitalProvince ?? "",
            Cost = Math.Round(cost, 6), Months = months, MonthsLeft = months, StartTurn = g.Turn,
            Strength = Math.Round(Math.Clamp(cost / gdp * 12, 0.4, 3) * Realism.SchemePayoff(g), 2),
        };
        g.Schemes.Add(s);
        return $"{actor.Name} begins {name}: {Era.Money(g, cost)} over {months} months.";
    }

    public static string Cancel(GameState g, Nation actor, string name)
    {
        var s = Of(g, actor.Code).FirstOrDefault(x => x.Id == name || x.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? throw new ActionException($"no scheme '{name}' under way");
        s.Status = "abandoned"; s.EndTurn = g.Turn;
        return $"{actor.Name} abandons {s.Name}.";
    }

    /// <summary>Bills each scheme for the month and completes those that are finished.</summary>
    public static void Advance(GameState g, TurnReport report)
    {
        g.Schemes.RemoveAll(s => s.Status != "building" && g.Turn - s.EndTurn > 24);
        foreach (var s in g.Schemes.Where(s => s.Status == "building").ToList())
        {
            if (!g.Nations.TryGetValue(s.Owner, out var n) || !n.Alive) { s.Status = "abandoned"; s.EndTurn = g.Turn; continue; }
            n.LastBudget.Investment += s.Cost / s.Months;
            if (--s.MonthsLeft > 0) continue;
            s.Status = "done"; s.EndTurn = g.Turn;
            var effect = Complete(g, n, s);
            report.Applied.Add($"{n.Name} completes {s.Name}: {effect}");
            report.Events.Add(new WorldEvent
            {
                Kind = s.Kind == "dread" ? "military" : s.Kind == "research" ? "science" : s.Kind == "economy" ? "economic" : "political",
                Title = $"{n.Name} completes the {s.Name}",
                Description = $"After {s.Months} months and {Era.Money(g, s.Cost)}, {n.Name} unveiled the {s.Name}. {effect}",
                Province = s.Province, Nations = [n.Code], Source = "world", Day = 14,
            });
            Characters.RememberAll(g, n.Code, $"Completed the {s.Name}.", "head_of_state", "head_of_government");
        }
    }

    private static string Complete(GameState g, Nation n, Scheme s)
    {
        var k = s.Strength;
        var p = g.Provinces.GetValueOrDefault(s.Province);
        switch (s.Kind)
        {
            case "economy":
                n.Productivity *= 1 + 0.03 * k;
                if (p != null) p.Development = Math.Round(p.Development + k, 2);
                return $"Output rises about {3 * k:0.#}%.";
            case "stability":
                n.Stability = Math.Clamp(n.Stability + 6 * k, 0, 100);
                foreach (var pr in g.ProvincesOf(n.Code)) pr.Unrest = Math.Max(0, pr.Unrest - 8 * k);
                return "The country rallies around it; unrest fades.";
            case "research":
                n.Research.Points += Math.Max(n.Research.Rate, 1) * 6 * k;
                return "Its scholars leap ahead in research.";
            case "military":
                n.MilitaryQuality = Math.Round(n.MilitaryQuality * (1 + 0.05 * k), 3);
                n.Manpower += n.ManpowerCap * 0.2 * k;
                return "The armed forces grow stronger and better.";
            case "dread":
                n.WarSupport = Math.Clamp(n.WarSupport + 10 * k, 0, 100);
                foreach (var o in g.Nations.Values.Where(o => o.Alive && o.Code != n.Code))
                    g.AddOpinion(n.Code, o.Code, -(int)Math.Round(4 * k));
                n.MilitaryQuality = Math.Round(n.MilitaryQuality * (1 + 0.04 * k), 3);
                return "The world looks on in fear.";
            default:
                foreach (var o in g.Nations.Values.Where(o => o.Alive && o.Code != n.Code))
                    g.AddOpinion(n.Code, o.Code, (int)Math.Round(4 * k));
                n.Stability = Math.Clamp(n.Stability + 3 * k, 0, 100);
                if (g.IsMedieval()) n.Realm.Prestige = Math.Clamp(n.Realm.Prestige + 15 * k, -100, 100);
                return "Its prestige soars abroad.";
        }
    }
}
