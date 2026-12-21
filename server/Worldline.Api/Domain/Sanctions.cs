namespace Worldline.Api.Domain;

/// <summary>A demand with a deadline and a stated consequence.</summary>
public sealed class Ultimatum
{
    public string Id { get; set; } = "";
    public string From { get; set; } = "";
    public string To { get; set; } = "";
    /// <summary>Demand specs: pay=AMOUNT, cede=PROVINCE, lift_sanctions, break_alliance=CODE, access, peace, withdraw, custom=TEXT.</summary>
    public List<string> Demands { get; set; } = [];
    public string Summary { get; set; } = "";
    /// <summary>war | sanctions | none</summary>
    public string Consequence { get; set; } = "war";
    public int Issued { get; set; }
    public int Deadline { get; set; }
    /// <summary>pending | accepted | rejected | enforced | backed_down | lapsed</summary>
    public string Status { get; set; } = "pending";
    public string Outcome { get; set; } = "";
}

/// <summary>
/// Sanctions by measure (trade, finance, arms, travel), coalitions of sanctioners, and ultimatums.
/// Pressure on a target grows with the sanctioners' share of the world economy and fades as the target finds ways round it.
/// </summary>
public static class Sanctions
{
    public static readonly (string Id, string Label, string Effect)[] Measures =
    [
        ("trade", "Trade embargo", "no trade between you; both lose the trade, the target loses growth"),
        ("finance", "Financial sanctions", "no loans or investment; the target's markets and growth suffer"),
        ("arms", "Arms embargo", "no arms sales; the target's forces slowly degrade without parts"),
        ("travel", "Travel bans", "no flights; the elite are cut off, stability falls a little"),
    ];
    public static readonly string[] All = ["trade", "finance", "arms", "travel"];

    /// <summary>Measures a sanctions treaty covers (old saves: everything).</summary>
    public static IEnumerable<string> Of(Treaty t) => t.Measures.Count == 0 ? All : t.Measures;
    public static bool Covers(Treaty t, string measure) => t.Type == "sanctions" && Of(t).Contains(measure);

    /// <summary>True if either nation sanctions the other with this measure.</summary>
    public static bool Blocks(GameState g, string a, string b, string measure) =>
        g.Treaties.Any(t => t.Type == "sanctions" && ((t.A == a && t.B == b) || (t.A == b && t.B == a)) && Of(t).Contains(measure));

    public static void Check(GameState g, Nation a, Nation b, string measure, string what)
    {
        if (Blocks(g, a.Code, b.Code, measure)) throw new ActionException($"{what} is blocked by sanctions between {a.Name} and {b.Name}");
    }

    private static List<string> Parse(string? text)
    {
        var words = (text ?? "").ToLowerInvariant().Split([',', ';', ' ', '+'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length == 0 || words.Contains("full") || words.Contains("all")) return [.. All];
        var list = new List<string>();
        foreach (var w in words)
        {
            var m = w switch
            {
                "trade" or "embargo" or "trade_embargo" => "trade",
                "finance" or "financial" or "banking" or "assets" or "investment" => "finance",
                "arms" or "weapons" or "arms_embargo" or "military" => "arms",
                "travel" or "flights" or "visas" or "travel_ban" => "travel",
                _ => throw new ActionException($"unknown sanction measure '{w}' (use trade, finance, arms, travel or full)"),
            };
            if (!list.Contains(m)) list.Add(m);
        }
        return list;
    }

    /// <summary>Imposes (or widens) sanctions. text = measures, empty for all.</summary>
    public static string Impose(GameState g, Nation actor, Nation target, string? text)
    {
        if (actor.Code == target.Code) throw new ActionException("a nation cannot sanction itself");
        var measures = Parse(text);
        var t = g.Treaties.FirstOrDefault(x => x.Type == "sanctions" && x.A == actor.Code && x.B == target.Code);
        if (t != null)
        {
            var before = Of(t).ToList();
            var added = measures.Where(m => !before.Contains(m)).ToList();
            if (added.Count == 0) throw new ActionException("those sanctions are already in place");
            t.Measures = [.. before, .. added];
            Apply(g, actor, target, added);
            g.AddOpinion(actor.Code, target.Code, -8);
            return $"{actor.Name} widens its sanctions on {target.Name}: {Names(added)}.";
        }
        g.Treaties.Add(new Treaty { Type = "sanctions", A = actor.Code, B = target.Code, StartTurn = g.Turn, Measures = measures });
        Apply(g, actor, target, measures);
        g.AddOpinion(actor.Code, target.Code, -15 - 3 * measures.Count);
        return $"{actor.Name} imposes sanctions on {target.Name}: {Names(measures)}.";
    }

    private static void Apply(GameState g, Nation actor, Nation target, List<string> measures)
    {
        if (measures.Contains("trade"))
            g.Treaties.RemoveAll(x => x.Type == "trade" && ((x.A == actor.Code && x.B == target.Code) || (x.A == target.Code && x.B == actor.Code)));
        // Frozen assets: a slice of the target's reserves held abroad, scaled by the sanctioner's weight.
        if (measures.Contains("finance") && target.Treasury > 0)
            target.Treasury -= target.Treasury * Math.Min(0.15, Weight(g, actor) * 0.2);
    }

    public static string Lift(GameState g, Nation actor, Nation target, string? text)
    {
        var t = g.Treaties.FirstOrDefault(x => x.Type == "sanctions" && x.A == actor.Code && x.B == target.Code)
            ?? throw new ActionException("no sanctions to lift");
        if (string.IsNullOrWhiteSpace(text) || Parse(text).Count == All.Length)
        {
            g.Treaties.Remove(t);
            g.AddOpinion(actor.Code, target.Code, 10);
            return $"{actor.Name} lifts its sanctions on {target.Name}.";
        }
        var drop = Parse(text);
        t.Measures = Of(t).Where(m => !drop.Contains(m)).ToList();
        if (t.Measures.Count == 0) g.Treaties.Remove(t);
        g.AddOpinion(actor.Code, target.Code, 4 * drop.Count);
        return $"{actor.Name} eases sanctions on {target.Name}: lifts {Names(drop)}.";
    }

    private static string Names(IEnumerable<string> ms) => string.Join(", ", ms.Select(m => Measures.First(x => x.Id == m).Label.ToLowerInvariant()));

    /// <summary>A sanctioner's weight: its share of the world economy, so a superpower's sanctions bite and a micro-state's do not.</summary>
    private static double Weight(GameState g, Nation n)
    {
        var world = g.Nations.Values.Where(x => x.Alive).Sum(x => x.Gdp);
        return world <= 0 ? 0 : Math.Min(1.2, n.Gdp / world * 5);
    }

    /// <summary>Pressure 0-1.5 on a target for one measure, fading as it adapts (half strength after three years).</summary>
    public static double Pressure(GameState g, Nation target, string measure)
    {
        double p = 0;
        foreach (var t in g.Treaties.Where(t => t.Type == "sanctions" && t.B == target.Code && Of(t).Contains(measure)))
            if (g.Nations.TryGetValue(t.A, out var s) && s.Alive)
                p += Weight(g, s) / (1 + Math.Max(0, g.Turn - t.StartTurn) / 36.0);
        return Math.Min(1.5, p);
    }

    /// <summary>Drag on market confidence (used by Markets).</summary>
    public static double ConfidenceDrag(GameState g, Nation n) =>
        Math.Min(0.35, Pressure(g, n, "finance") * 0.15 + Pressure(g, n, "trade") * 0.06 + g.Treaties.Count(t => t.Type == "sanctions" && t.B == n.Code) * 0.02);

    /// <summary>Monthly effects of sanctions, and ultimatums coming due.</summary>
    public static void Run(GameState g, TurnReport report, Random rng)
    {
        g.Treaties.RemoveAll(t => t.Type == "sanctions" && (!g.Nations.TryGetValue(t.A, out var a) || !a.Alive || !g.Nations.TryGetValue(t.B, out var b) || !b.Alive));
        foreach (var n in g.Nations.Values.Where(n => n.Alive && g.Treaties.Any(t => t.Type == "sanctions" && t.B == n.Code)))
        {
            double tr = Pressure(g, n, "trade"), fi = Pressure(g, n, "finance"), ar = Pressure(g, n, "arms"), tv = Pressure(g, n, "travel");
            n.Productivity *= 1 - 0.0005 * tr - 0.0004 * fi;
            n.MilitaryQuality = Math.Max(0.3, n.MilitaryQuality * (1 - 0.0008 * ar));
            n.Stability = Math.Max(0, n.Stability - 0.06 * tv - 0.03 * (tr + fi));
            // A rally round the flag at first, resentment later.
            var since = g.Treaties.Where(t => t.Type == "sanctions" && t.B == n.Code).Min(t => g.Turn - t.StartTurn);
            if (since < 6) n.Politics.Approval = Math.Min(90, n.Politics.Approval + 0.4 * (tr + fi));
            else n.Politics.Approval = Math.Max(3, n.Politics.Approval - 0.1 * (tr + fi));
        }
        foreach (var t in g.Treaties.Where(t => t.Type == "sanctions" && Of(t).Contains("finance")).ToList())
            if (g.Nations.TryGetValue(t.A, out var s)) s.Productivity *= 1 - 0.00005;

        RunUltimatums(g, report, rng);
        AiUltimatums(g, report, rng);
    }

    // ---------------- coalitions ----------------

    /// <summary>Asks allies and friends to join sanctions on a target. Each decides by its view of the target, of the asker, and what it would lose.</summary>
    public static string CallCoalition(GameState g, Nation actor, Nation target, Random rng)
    {
        var mine = g.Treaties.FirstOrDefault(t => t.Type == "sanctions" && t.A == actor.Code && t.B == target.Code)
            ?? throw new ActionException($"{actor.Name} must sanction {target.Name} itself before asking others to");
        var measures = Of(mine).ToList();
        var joined = new List<string>();
        var refused = new List<string>();
        var asked = g.Nations.Values.Where(n => n.Alive && n.Code != actor.Code && n.Code != target.Code
                && !g.Treaties.Any(t => t.Type == "sanctions" && t.A == n.Code && t.B == target.Code)
                && (g.Allied(n.Code, actor.Code) || g.Opinion(n.Code, actor.Code) >= 30))
            .OrderByDescending(n => n.Gdp).Take(15).ToList();
        if (asked.Count == 0) throw new ActionException($"{actor.Name} has no allies or friends to ask");
        foreach (var n in asked)
        {
            var exposure = n.Trade.Partners.GetValueOrDefault(target.Code) / Math.Max(0.01, n.Gdp / 12) * 10;
            var score = (g.Allied(n.Code, actor.Code) ? 0.35 : 0) + g.Opinion(n.Code, actor.Code) / 200.0 - g.Opinion(n.Code, target.Code) / 150.0
                - Math.Min(0.5, exposure) - (g.Allied(n.Code, target.Code) ? 1 : 0) + (rng.NextDouble() - 0.5) * 0.3;
            if (score > 0.25)
            {
                g.Treaties.Add(new Treaty { Type = "sanctions", A = n.Code, B = target.Code, StartTurn = g.Turn, Measures = [.. measures] });
                Apply(g, n, target, measures);
                g.AddOpinion(n.Code, target.Code, -12);
                g.AddOpinion(n.Code, actor.Code, 3);
                joined.Add(n.Name);
            }
            else { refused.Add(n.Name); g.AddOpinion(n.Code, actor.Code, -1); }
        }
        return joined.Count == 0
            ? $"No one joins {actor.Name}'s sanctions on {target.Name} ({string.Join(", ", refused.Take(6))} declined)."
            : $"{string.Join(", ", joined)} join{(joined.Count == 1 ? "s" : "")} {actor.Name}'s sanctions on {target.Name}" + (refused.Count > 0 ? $"; {string.Join(", ", refused.Take(5))} declined." : ".");
    }

    // ---------------- ultimatums ----------------

    /// <summary>The calendar month of a future turn.</summary>
    public static string When(GameState g, int turn)
    {
        var m = g.Month - 1 + (turn - g.Turn);
        var y = g.Year + (int)Math.Floor(m / 12.0);
        m = ((m % 12) + 12) % 12;
        return $"{System.Globalization.CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(m + 1)} {y}";
    }

    public static double Credibility(GameState g, string code) => g.Credibility.GetValueOrDefault(code, 60);
    private static void Shift(GameState g, string code, double d) => g.Credibility[code] = Math.Clamp(Credibility(g, code) + d, 0, 100);

    /// <summary>Military weight: troops x quality, plus air and sea in a rough way.</summary>
    private static double Might(GameState g, Nation n) =>
        g.Armies.Where(a => a.Owner == n.Code).Sum(a => a.Strength) * n.MilitaryQuality + Math.Sqrt(Math.Max(0, n.Gdp)) * 2;

    /// <summary>Issues an ultimatum. text = demands separated by ; amount-free specs (see Ultimatum.Demands); consequence = war | sanctions | none.</summary>
    public static string Issue(GameState g, Nation from, Nation to, string demands, string? consequence, int months)
    {
        if (from.Code == to.Code) throw new ActionException("a nation cannot threaten itself");
        if (g.Ultimatums.Any(u => u.From == from.Code && u.To == to.Code && u.Status == "pending")) throw new ActionException($"{from.Name} already has an ultimatum before {to.Name}");
        var list = demands.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        if (list.Count == 0) throw new ActionException("an ultimatum needs at least one demand");
        var parts = new List<string>();
        foreach (var d in list) parts.Add(Describe(g, from, to, d));
        var cons = (consequence ?? "war").Trim().ToLowerInvariant() switch { "sanction" or "sanctions" => "sanctions", "none" or "" or "nothing" => "none", _ => "war" };
        var u = new Ultimatum
        {
            Id = $"U{g.Ultimatums.Count + 1}", From = from.Code, To = to.Code, Demands = list, Consequence = cons,
            Issued = g.Turn, Deadline = g.Turn + Math.Clamp(months <= 0 ? 2 : months, 1, 6),
            Summary = string.Join("; ", parts),
        };
        g.Ultimatums.Add(u);
        g.AddOpinion(from.Code, to.Code, -10);
        g.AddOpinion(to.Code, from.Code, -20);
        to.WarSupport = Math.Min(100, to.WarSupport + (cons == "war" ? 8 : 3));
        if (to.Code == g.PlayerNation) OfferToPlayer(g, u);
        var by = When(g, u.Deadline);
        return $"{from.Name} issues an ultimatum to {to.Name}: {u.Summary}. Deadline {by}, or {(cons == "war" ? "war" : cons == "sanctions" ? "sanctions" : "consequences")}.";
    }

    /// <summary>Checks and describes one demand.</summary>
    private static string Describe(GameState g, Nation from, Nation to, string spec)
    {
        var kv = spec.Split('=', 2, StringSplitOptions.TrimEntries);
        var k = kv[0].ToLowerInvariant().Replace(' ', '_');
        var v = kv.Length > 1 ? kv[1] : "";
        switch (k)
        {
            case "pay":
                if (!double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var amt) || amt <= 0) throw new ActionException("pay= needs an amount");
                return $"pay {Era.Money(g, amt)}";
            case "cede":
                var p = g.FindProvince(v) ?? throw new ActionException($"unknown province '{v}'");
                if (p.Owner != to.Code) throw new ActionException($"{p.Name} does not belong to {to.Name}");
                return $"hand over {p.Name}";
            case "lift_sanctions":
                if (!g.Treaties.Any(t => t.Type == "sanctions" && t.A == to.Code && t.B == from.Code)) throw new ActionException($"{to.Name} has no sanctions on {from.Name}");
                return "lift its sanctions";
            case "break_alliance":
                var x = g.FindNation(v) ?? throw new ActionException($"unknown nation '{v}'");
                if (!g.Allied(to.Code, x.Code)) throw new ActionException($"{to.Name} is not allied with {x.Name}");
                return $"break its alliance with {x.Name}";
            case "access": return $"open its borders to {from.Name}'s armies";
            case "peace":
                if (!g.AtWar(from.Code, to.Code)) throw new ActionException($"{from.Name} and {to.Name} are not at war");
                return "make peace";
            case "withdraw": return $"pull its troops back from the border with {from.Name}";
            case "custom":
                if (v.Length == 0) throw new ActionException("custom= needs the demand in words");
                return v.Length > 140 ? v[..140] : v;
            default: throw new ActionException($"unknown demand '{k}' (pay, cede, lift_sanctions, break_alliance, access, peace, withdraw, custom)");
        }
    }

    /// <summary>How hard the demands are to swallow: 0 easy, 1+ humiliating.</summary>
    private static double Severity(GameState g, Nation to, Ultimatum u)
    {
        double s = 0;
        foreach (var d in u.Demands)
        {
            var kv = d.Split('=', 2, StringSplitOptions.TrimEntries);
            s += kv[0].ToLowerInvariant() switch
            {
                "pay" => double.TryParse(kv.ElementAtOrDefault(1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var a) ? Math.Min(1.2, a / Math.Max(1, to.Gdp) * 20) : 0.2,
                "cede" => g.FindProvince(kv.ElementAtOrDefault(1)) is { } p ? (p.IsCapital ? 3 : 0.45 + Math.Min(0.4, p.Population * 0.05)) : 0.5,
                "lift_sanctions" => 0.2,
                "break_alliance" => 0.5,
                "access" => 0.3,
                "peace" => 0.2,
                "withdraw" => 0.15,
                _ => 0.35,
            };
        }
        return s;
    }

    /// <summary>Chance a computer-run nation gives in.</summary>
    private static double AcceptChance(GameState g, Nation to, Nation from, Ultimatum u)
    {
        var helpers = g.Nations.Values.Where(n => n.Alive && n.Code != to.Code && g.Allied(n.Code, to.Code) && !g.Allied(n.Code, from.Code)).Sum(n => Might(g, n)) * 0.5;
        var ratio = (Might(g, from) + 1) / (Might(g, to) + helpers + 1);
        var threat = u.Consequence == "war" ? 1.0 : u.Consequence == "sanctions" ? Math.Min(1, Weight(g, from)) * 0.6 : 0.2;
        var leader = Characters.Holder(g, to.Code, Institutions.LeaderRole(to));
        var stubborn = leader?.Traits.Count(t => t is "Hawk" or "Nationalist" or "Proud" or "Brave" or "Reckless") ?? 0;
        var x = Math.Log(ratio) * 0.9 * threat - Severity(g, to, u) * 1.4 + (Credibility(g, from.Code) - 60) / 60 + g.Opinion(to.Code, from.Code) / 200.0 - stubborn * 0.35 + 0.2;
        return Math.Clamp(1 / (1 + Math.Exp(-x * 2)), 0.02, 0.95);
    }

    /// <summary>The target gives in: every demand is carried out.</summary>
    private static string Comply(GameState g, Ultimatum u, Random rng)
    {
        var from = g.Nations[u.From]; var to = g.Nations[u.To];
        var done = new List<string>();
        void Do(WorldAction a) { try { done.Add(ActionApplier.Apply(g, a, rng)); } catch (ActionException e) { done.Add($"(could not: {e.Message})"); } }
        foreach (var d in u.Demands)
        {
            var kv = d.Split('=', 2, StringSplitOptions.TrimEntries);
            var v = kv.ElementAtOrDefault(1) ?? "";
            switch (kv[0].ToLowerInvariant())
            {
                case "pay":
                    var amt = double.Parse(v, System.Globalization.CultureInfo.InvariantCulture);
                    to.Treasury -= amt; if (to.Treasury < 0) { to.Debt -= to.Treasury; to.Treasury = 0; }
                    from.Treasury += amt; done.Add($"{to.Name} pays {Era.Money(g, amt)}.");
                    break;
                case "cede": Do(new WorldAction { Type = "transfer_province", Actor = to.Code, Target = from.Code, Province = v }); break;
                case "lift_sanctions": done.Add(Lift(g, to, from, null)); break;
                case "break_alliance": Do(new WorldAction { Type = "break_alliance", Actor = to.Code, Target = v }); break;
                case "access": Do(new WorldAction { Type = "military_access", Actor = to.Code, Target = from.Code }); break;
                case "peace": Do(new WorldAction { Type = "make_peace", Actor = to.Code, Target = from.Code }); break;
                case "withdraw":
                    var border = g.ProvincesOf(to.Code).Where(p => p.Neighbors.Any(id => g.Provinces[id].Owner == from.Code)).Select(p => p.Id).ToHashSet();
                    foreach (var a in g.Armies.Where(a => a.Owner == to.Code && border.Contains(a.Province)))
                        if (to.CapitalProvince != null && !border.Contains(to.CapitalProvince)) { a.Province = to.CapitalProvince; a.Target = null; a.Path.Clear(); }
                    done.Add($"{to.Name} pulls its troops back from the border.");
                    break;
                default: done.Add($"{to.Name} agrees: {v}."); break;
            }
        }
        // Giving in costs face at home and abroad.
        to.Stability = Math.Max(0, to.Stability - 4);
        to.Politics.Approval = Math.Max(3, to.Politics.Approval - 6);
        Shift(g, from.Code, 8);
        g.AddOpinion(to.Code, from.Code, -15);
        return string.Join(" ", done);
    }

    private static void Event(TurnReport report, GameState g, string title, string text, params string[] nations) =>
        report.Events.Add(new WorldEvent { Kind = "diplomatic", Title = title, Description = text, Source = "world", Nations = [.. nations], Day = 15,
            Location = g.Nations.TryGetValue(nations[0], out var n) ? n.CapitalProvince ?? "" : "" });

    private static void RunUltimatums(GameState g, TurnReport report, Random rng)
    {
        foreach (var u in g.Ultimatums.Where(u => u.Status == "pending").ToList())
        {
            if (!g.Nations.TryGetValue(u.From, out var from) || !from.Alive || !g.Nations.TryGetValue(u.To, out var to) || !to.Alive) { u.Status = "lapsed"; continue; }
            if (to.Code == g.PlayerNation)
            {
                // The player answers through the decision; silence past the deadline is a refusal.
                if (g.Turn >= u.Deadline && !g.Choices.Any(c => c.Template == "ultimatum_in" && c.Target == u.Id && !c.Resolved)) Refused(g, u, report, rng);
                continue;
            }
            // Computer-run targets answer within the time given.
            if (g.Turn < u.Deadline && rng.NextDouble() < 0.5) continue;
            if (rng.NextDouble() < AcceptChance(g, to, from, u))
            {
                u.Status = "accepted";
                u.Outcome = Comply(g, u, rng);
                Event(report, g, $"{to.Name} gives in to {from.Name}", $"{to.Name} accepted the ultimatum ({u.Summary}). {u.Outcome}", from.Code, to.Code);
            }
            else Refused(g, u, report, rng);
        }
    }

    private static void Refused(GameState g, Ultimatum u, TurnReport report, Random rng)
    {
        var from = g.Nations[u.From]; var to = g.Nations[u.To];
        u.Status = "rejected";
        Event(report, g, $"{to.Name} rejects {from.Name}'s ultimatum", $"{to.Name} refused to {u.Summary}.", from.Code, to.Code);
        to.Politics.Approval = Math.Min(92, to.Politics.Approval + 3);
        if (u.Consequence == "none") { u.Outcome = "No consequence had been named."; return; }
        if (from.Code == g.PlayerNation) { OfferEnforce(g, u); return; }
        // Computer-run issuers usually make good on the threat.
        if (rng.NextDouble() < 0.75) Enforce(g, u, report, rng);
        else { u.Status = "backed_down"; Shift(g, from.Code, -15); u.Outcome = $"{from.Name} did not follow through."; }
    }

    private static void Enforce(GameState g, Ultimatum u, TurnReport report, Random rng)
    {
        var from = g.Nations[u.From]; var to = g.Nations[u.To];
        string r;
        try
        {
            r = u.Consequence == "sanctions" ? Impose(g, from, to, null)
                : ActionApplier.Apply(g, new WorldAction { Type = "declare_war", Actor = from.Code, Target = to.Code }, rng);
        }
        catch (ActionException e) { r = e.Message; }
        u.Status = "enforced"; u.Outcome = r;
        Shift(g, from.Code, 5);
        Event(report, g, u.Consequence == "war" ? $"{from.Name} goes to war over its ultimatum" : $"{from.Name} makes good on its threat", r, from.Code, to.Code);
    }

    private static void OfferToPlayer(GameState g, Ultimatum u)
    {
        var from = g.Nations[u.From];
        var c = Choices.Make(g, "ultimatum_in", $"Ultimatum from {from.Name}",
            $"{from.Name} demands that you {u.Summary}, by {When(g, u.Deadline)}. If you refuse: {(u.Consequence == "war" ? "war" : u.Consequence == "sanctions" ? "sanctions" : "unspecified consequences")}.",
            null, "", ("accept", "Give in", "Every demand is carried out. Stability -4, approval -6, and they will expect more."),
            ("reject", "Refuse", "Approval +3. They may carry out their threat."));
        if (c == null) return;
        c.Target = u.Id; c.Deadline = u.Deadline;
        g.Choices.Add(c);
    }

    private static void OfferEnforce(GameState g, Ultimatum u)
    {
        var to = g.Nations[u.To];
        var c = Choices.Make(g, "ultimatum_out", $"{to.Name} defies you",
            $"{to.Name} refused your ultimatum ({u.Summary}). You threatened {(u.Consequence == "war" ? "war" : "sanctions")}.",
            null, "", ("enforce", u.Consequence == "war" ? "Declare war" : "Impose sanctions", "Your word holds: credibility rises."),
            ("back_down", "Back down", "No war, but credibility -20, approval -5 and the world takes note."));
        if (c == null) return;
        c.Target = u.Id; c.Deadline = g.Turn + 2;
        g.Choices.Add(c);
    }

    /// <summary>Answers to the two ultimatum decisions.</summary>
    public static string? ApplyChoice(GameState g, Choice c, string option, Random rng)
    {
        if (c.Template is not ("ultimatum_in" or "ultimatum_out")) return null;
        var u = g.Ultimatums.FirstOrDefault(x => x.Id == c.Target) ?? throw new ActionException("that ultimatum is gone");
        var report = new TurnReport();
        if (c.Template == "ultimatum_in")
        {
            if (option == "accept") { u.Status = "accepted"; u.Outcome = Comply(g, u, rng); return u.Outcome; }
            Refused(g, u, report, rng);
            return $"You refuse {g.Nations[u.From].Name}'s ultimatum. {u.Outcome}";
        }
        if (option == "enforce") { Enforce(g, u, report, rng); return u.Outcome; }
        u.Status = "backed_down";
        Shift(g, u.From, -20);
        var me = g.Nations[u.From];
        me.Politics.Approval = Math.Max(3, me.Politics.Approval - 5);
        u.Outcome = "You backed down.";
        return $"You let {g.Nations[u.To].Name}'s defiance pass. Your threats will carry less weight.";
    }

    /// <summary>Computer-run nations bent on conquest sometimes try an ultimatum first.</summary>
    private static void AiUltimatums(GameState g, TurnReport report, Random rng)
    {
        if (g.IsMedieval() && rng.NextDouble() < 0.5) return;
        foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Code != g.PlayerNation && n.Ambition is { } am && am.Kind == "conquer" && am.Target != "").ToList())
        {
            if (rng.NextDouble() > 0.06) continue;
            var target = g.Nations.GetValueOrDefault(n.Ambition!.Target!);
            if (target == null || !target.Alive || g.AtWar(n.Code, target.Code) || g.Ultimatums.Any(u => u.From == n.Code && u.To == target.Code && u.Status == "pending")) continue;
            if (Might(g, n) < Might(g, target) * 1.1) continue;
            var prov = n.Ambition.Provinces.Select(g.FindProvince).FirstOrDefault(p => p != null && p.Owner == target.Code && !p.IsCapital);
            if (prov == null) continue;
            try
            {
                var r = Issue(g, n, target, $"cede={prov.Id}", "war", 2);
                Event(report, g, $"{n.Name} threatens {target.Name}", r, n.Code, target.Code);
            }
            catch (ActionException) { }
        }
    }

    /// <summary>A line for the game master.</summary>
    public static string Digest(GameState g, Nation me)
    {
        var parts = new List<string>();
        var on = g.Treaties.Where(t => t.Type == "sanctions" && t.B == me.Code).Select(t => $"{t.A} ({string.Join("/", Of(t))})").ToList();
        var by = g.Treaties.Where(t => t.Type == "sanctions" && t.A == me.Code).Select(t => $"{t.B} ({string.Join("/", Of(t))})").ToList();
        if (on.Count > 0) parts.Add("Sanctioned by: " + string.Join(", ", on));
        if (by.Count > 0) parts.Add("Sanctioning: " + string.Join(", ", by));
        foreach (var u in g.Ultimatums.Where(u => u.Status == "pending" && (u.From == me.Code || u.To == me.Code)))
            parts.Add($"Ultimatum {u.From}->{u.To}: {u.Summary} by {When(g, u.Deadline)}, else {u.Consequence}");
        parts.Add($"credibility {Credibility(g, me.Code):0}");
        return string.Join(". ", parts);
    }
}
