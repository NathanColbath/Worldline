using System.Globalization;

namespace Worldline.Api.Domain;

/// <summary>
/// An institution a nation created for itself: a council, guild, secret court, citizens' assembly, technocratic board...
/// Unlike a created office (one person), it has seats split into voting blocs, powers with real effects, written rules
/// the game master honours, a budget, influence and public trust, and a log of what it decided. Some powers bind the
/// government: a body with policy veto votes on new policies, one with war consent votes on declarations of war.
/// </summary>
public sealed class Body
{
    /// <summary>"body_N"; also the chair's Character.Role.</summary>
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>council | guild | court | assembly | board | agency | militia | custom</summary>
    public string Kind { get; set; } = "council";
    public string Purpose { get; set; } = "";
    public string ChairTitle { get; set; } = "Chair";
    public List<string> Powers { get; set; } = [];
    /// <summary>Written rules: how it works, what it may and may not do. The game master reads and honours them.</summary>
    public List<string> Rules { get; set; } = [];
    public int Seats { get; set; } = 9;
    /// <summary>Members who back the government.</summary>
    public int Loyal { get; set; }
    /// <summary>Members who vote on the merits (and follow the public mood).</summary>
    public int Independent { get; set; }
    /// <summary>Members who oppose the government.</summary>
    public int Opposed { get; set; }
    /// <summary>majority | supermajority | unanimity | chair</summary>
    public string Voting { get; set; } = "majority";
    /// <summary>Money per month (USD bn).</summary>
    public double Budget { get; set; }
    /// <summary>0-100: how far it is out of the government's hands.</summary>
    public int Independence { get; set; } = 40;
    /// <summary>0-100: weight in national life.</summary>
    public double Influence { get; set; } = 20;
    /// <summary>0-100: public trust in it.</summary>
    public double Trust { get; set; } = 50;
    /// <summary>active | suspended</summary>
    public string Status { get; set; } = "active";
    public int Created { get; set; }
    /// <summary>The player's standing instruction to it, until resolved.</summary>
    public string Directive { get; set; } = "";
    public int DirectiveTurn { get; set; }
    public List<BodyEntry> Log { get; set; } = [];
}

public sealed class BodyEntry
{
    public int Turn { get; set; }
    public string Date { get; set; } = "";
    /// <summary>founded | decision | vote | directive | refused | demand | change</summary>
    public string Kind { get; set; } = "decision";
    public string Text { get; set; } = "";
}

public static class Bodies
{
    public const int MaxBodies = 8, MaxPowers = 5, MaxRules = 8;

    public static readonly (string Id, string Label, string Effect)[] Powers =
    [
        ("planning", "Economic planning", "raises productivity, so growth"),
        ("revenue", "Tax collection", "collects more tax each month"),
        ("trade", "Trade and guilds", "earns trade income for the state; slightly slows productivity"),
        ("oversight", "Spending oversight", "cuts waste (saves money) and raises approval a little; works best when independent"),
        ("security", "Internal security", "suppresses unrest and plots, at some cost to approval"),
        ("tribunal", "Tribunals", "tries dissidents behind closed doors: unrest falls sharply, approval and trust fall"),
        ("propaganda", "Propaganda", "raises approval and war support"),
        ("welfare", "Welfare", "raises stability; costs half its budget again"),
        ("public_voice", "Public voice", "lets citizens be heard: raises stability and approval, but it makes demands"),
        ("military", "Military training", "better troop quality and more manpower"),
        ("science", "Research", "speeds research"),
        ("diplomacy", "Diplomacy", "improves relations abroad"),
        ("veto_policy", "Policy veto", "new policies need its vote (you can overrule it by decree, at a cost)"),
        ("war_consent", "War consent", "declarations of war need its vote; it cannot be overruled"),
        ("special", "Special", "no fixed effect; the game master decides what it does"),
    ];

    public static readonly string[] Kinds = ["council", "guild", "court", "assembly", "board", "agency", "militia", "custom"];
    public static readonly string[] Votings = ["majority", "supermajority", "unanimity", "chair"];

    public sealed record Template(string Id, string Label, string Name, string Kind, string Chair, string[] Powers, int Seats, string Voting, int Independence, string Purpose, string[] Rules);

    public static readonly Template[] Templates =
    [
        new("council", "Council", "Council of State", "council", "President of the Council", ["planning", "oversight", "veto_policy"], 15, "majority", 45,
            "Senior figures who review the government's plans and must approve new policies.", ["Meets monthly in closed session.", "New national policies require a majority of the Council."]),
        new("guild", "Guild", "Guild of Merchants", "guild", "Guildmaster", ["trade", "revenue"], 40, "majority", 65,
            "The great trading houses, organised to run commerce and collect dues for the state.", ["Members are elected by the trading houses.", "The Guild keeps a share of the dues it collects."]),
        new("court", "Secret court", "Secret Court", "court", "Presiding Judge", ["tribunal", "security"], 5, "chair", 10,
            "A closed tribunal for enemies of the state.", ["Proceedings are secret and verdicts are final.", "The presiding judge answers only to the head of state."]),
        new("assembly", "Citizens' assembly", "Citizens' Assembly", "assembly", "Speaker of the Assembly", ["public_voice", "oversight", "veto_policy"], 150, "majority", 85,
            "Citizens chosen by lot who debate in public and must approve new policies.", ["Members are chosen by lot every two years.", "Debates are broadcast in full."]),
        new("board", "Technocratic board", "Technocratic Board", "board", "Chair of the Board", ["planning", "science"], 9, "supermajority", 55,
            "Experts who set economic and research priorities.", ["Members must hold advanced degrees in their field.", "Decisions need two thirds of the Board."]),
        new("war_council", "War council", "War Council", "council", "Marshal of the Council", ["war_consent", "military"], 7, "majority", 30,
            "Commanders and ministers who must consent before the nation goes to war.", ["No declaration of war without the Council's vote."]),
    ];

    public static bool Has(Body b, string power) => b.Status == "active" && b.Powers.Contains(power);
    public static Body? Find(Nation n, string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;
        key = key.Trim();
        return n.Bodies.FirstOrDefault(b => b.Id.Equals(key, StringComparison.OrdinalIgnoreCase))
            ?? n.Bodies.FirstOrDefault(b => b.Name.Equals(key, StringComparison.OrdinalIgnoreCase))
            ?? n.Bodies.FirstOrDefault(b => b.Name.Contains(key, StringComparison.OrdinalIgnoreCase));
    }
    public static Body Need(Nation n, string? key) => Find(n, key) ?? throw new ActionException(
        n.Bodies.Count == 0 ? $"{n.Name} has no institutions" : $"{n.Name} has no institution '{key}'. It has: {string.Join(", ", n.Bodies.Select(b => $"{b.Name} ({b.Id})"))}");

    public static string PowerLabel(string id) => Powers.FirstOrDefault(p => p.Id == id).Label ?? id;

    /// <summary>What it should cost a month to work at full strength.</summary>
    public static double Recommended(Nation n, Body b) => Math.Round(Math.Max(0.01, n.Gdp * 0.00003 * (1 + b.Powers.Count)), 3);

    private static void Note(GameState g, Body b, string kind, string text)
    {
        b.Log.Add(new BodyEntry { Turn = g.Turn, Date = g.DateLabel, Kind = kind, Text = text.Trim() });
        if (b.Log.Count > 24) b.Log.RemoveAt(0);
    }

    private static string ParsePower(string s)
    {
        var p = s.Trim().ToLowerInvariant().Replace(' ', '_').Replace('-', '_');
        foreach (var x in Powers) if (p == x.Id || p == x.Label.ToLowerInvariant().Replace(' ', '_')) return x.Id;
        return p switch
        {
            "economy" or "growth" or "industry" or "planning_board" or "development" => "planning",
            "tax" or "taxes" or "taxation" or "dues" => "revenue",
            "commerce" or "guild" or "merchants" => "trade",
            "audit" or "budget" or "anti_corruption" or "corruption" => "oversight",
            "police" or "order" or "secret_police" => "security",
            "court" or "courts" or "justice" or "trials" or "judicial" or "purge" => "tribunal",
            "media" or "information" or "morale" => "propaganda",
            "health" or "education" or "social" or "housing" => "welfare",
            "voice" or "petitions" or "public" or "citizens" or "debate" => "public_voice",
            "army" or "training" or "defence" or "defense" => "military",
            "research" or "technology" => "science",
            "foreign" or "relations" => "diplomacy",
            "veto" or "policy" or "approve_policy" or "legislation" => "veto_policy",
            "war" or "approve_war" or "consent" => "war_consent",
            _ => Powers.Any(x => x.Id == p) ? p : throw new ActionException($"unknown power '{s}'. Powers: {string.Join(", ", Powers.Select(x => x.Id))}"),
        };
    }

    private static Dictionary<string, List<string>> ParseSpec(string text)
    {
        var d = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var i = raw.IndexOf('=');
            var k = (i < 0 ? raw : raw[..i]).Trim().ToLowerInvariant().Replace(' ', '_');
            var v = i < 0 ? "" : raw[(i + 1)..].Trim();
            if (!d.TryGetValue(k, out var list)) d[k] = list = [];
            list.Add(v);
        }
        return d;
    }

    private static int Int(string v, string what) => int.TryParse(v.Trim().TrimEnd('%'), NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) ? i : throw new ActionException($"{what} must be a whole number, got '{v}'");
    private static double Num(string v, string what) => double.TryParse(v.Trim().TrimStart('$').Replace("bn", "", StringComparison.OrdinalIgnoreCase), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : throw new ActionException($"{what} must be a number, got '{v}'");
    private static string Clip(string s, int max) { s = s.Trim(); return s.Length > max ? s[..max] : s; }

    /// <summary>Splits the seats: few opponents in a government-made body, more when the public is unhappy or it is independent.</summary>
    private static void SeedBlocs(Nation n, Body b)
    {
        var loyal = (int)Math.Round(b.Seats * Math.Clamp((1 - b.Independence / 100.0) * 0.85 + 0.05, 0.05, 0.95));
        var opposed = (int)Math.Round(b.Seats * Math.Clamp((55 - n.Politics.Approval) / 100.0 + b.Independence / 500.0, 0, 0.4));
        if (loyal + opposed > b.Seats) opposed = b.Seats - loyal;
        b.Loyal = loyal; b.Opposed = opposed; b.Independent = b.Seats - loyal - opposed;
    }

    /// <summary>Founds an institution. spec: "template=council; kind=..; powers=a,b; seats=N; voting=..; independence=N; budget=X; purpose=..; chair=Title; rule=..; rule=.."</summary>
    public static string Create(GameState g, Nation n, string name, string spec, Random rng)
    {
        if (n.IsMedieval()) throw new ActionException("1400 realms keep their estates and courts; institutions are for the modern era");
        if (n.Bodies.Count >= MaxBodies) throw new ActionException($"{n.Name} already has {MaxBodies} institutions; dissolve one first");
        var s = ParseSpec(spec ?? "");
        string? One(string k) => s.TryGetValue(k, out var v) && v.Count > 0 && v[^1] != "" ? v[^1] : null;
        var t = Templates.FirstOrDefault(x => x.Id.Equals(One("template") ?? "", StringComparison.OrdinalIgnoreCase)
            || x.Label.Equals(One("template") ?? "", StringComparison.OrdinalIgnoreCase));
        name = Clip(string.IsNullOrWhiteSpace(name) ? One("name") ?? t?.Name ?? "" : name, 60);
        if (name == "") throw new ActionException("the institution needs a name");
        if (n.Bodies.Any(b => b.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) throw new ActionException($"{n.Name} already has a {name}");
        var b = new Body
        {
            Name = name,
            Kind = One("kind") is { } k && Kinds.Contains(k.ToLowerInvariant()) ? k.ToLowerInvariant() : t?.Kind ?? "custom",
            Purpose = Clip(One("purpose") ?? t?.Purpose ?? "", 220),
            ChairTitle = Clip(One("chair") ?? One("chair_title") ?? t?.Chair ?? "Chair", 50),
            Seats = Math.Clamp(One("seats") is { } st ? Int(st, "seats") : t?.Seats ?? 9, 1, 800),
            Voting = One("voting") is { } vt ? (Votings.Contains(vt.ToLowerInvariant()) ? vt.ToLowerInvariant() : throw new ActionException($"voting must be one of {string.Join(", ", Votings)}")) : t?.Voting ?? "majority",
            Independence = Math.Clamp(One("independence") is { } ind ? Int(ind, "independence") : t?.Independence ?? 40, 0, 100),
            Created = g.Turn,
        };
        var powers = One("powers") is { } ps ? ps.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(ParsePower) : t?.Powers ?? ["special"];
        b.Powers = powers.Distinct().Take(MaxPowers).ToList();
        if (b.Powers.Count == 0) b.Powers = ["special"];
        b.Rules = (s.TryGetValue("rule", out var rules) ? rules.Where(r => r != "").Select(r => Clip(r, 160)) : t?.Rules ?? []).Take(MaxRules).ToList();
        b.Budget = One("budget") is { } bud ? Math.Max(0, Num(bud, "budget")) : Recommended(n, b);
        var id = 1;
        while (n.Bodies.Any(x => x.Id == $"body_{id}") || g.Characters.Any(c => c.Nation == n.Code && c.Role == $"body_{id}" && c.Alive && c.Active)) id++;
        b.Id = $"body_{id}";
        SeedBlocs(n, b);
        b.Influence = 10 + b.Powers.Count * 4;
        b.Trust = Math.Clamp(45 + (b.Independence - 50) * 0.3 - (b.Powers.Contains("tribunal") ? 15 : 0), 5, 90);
        n.Bodies.Add(b);
        var chair = Characters.Create(g, n, b.Id, rng);
        Characters.Remember(g, chair, $"Became the first {b.ChairTitle} of the {b.Name}.");
        Note(g, b, "founded", $"Founded with {b.Seats} seats; {chair.Name} presides. Powers: {string.Join(", ", b.Powers.Select(PowerLabel))}.");
        return $"{n.Name} founds the {b.Name}: {b.Seats} seats, {string.Join(", ", b.Powers.Select(p => PowerLabel(p).ToLowerInvariant()))}; {chair.Name} presides as {b.ChairTitle}.";
    }

    /// <summary>
    /// Reshapes an institution. text = settings separated by ;: name=, kind=, purpose=, chair_title=, chair=(person),
    /// powers=a,b | add_power= | remove_power=, rule= (adds) | drop_rule=N or text, seats=, voting=, independence=, budget=,
    /// pack=N (add loyalist seats), purge=N (expel opponents), suspend, restore.
    /// </summary>
    public static string Change(GameState g, Nation n, string key, string text, Random rng)
    {
        var b = Need(n, key);
        var s = ParseSpec(text ?? "");
        if (s.Count == 0) throw new ActionException("no changes given");
        var done = new List<string>();
        var me = n.Code == g.PlayerNation;
        foreach (var (k, vals) in s)
            foreach (var v in vals)
                switch (k)
                {
                    case "name" or "rename":
                        if (v == "") throw new ActionException("name cannot be empty");
                        b.Name = Clip(v, 60); done.Add($"renamed the {b.Name}"); break;
                    case "kind": b.Kind = Kinds.Contains(v.ToLowerInvariant()) ? v.ToLowerInvariant() : "custom"; done.Add($"kind {b.Kind}"); break;
                    case "purpose": b.Purpose = Clip(v, 220); done.Add("new purpose"); break;
                    case "chair_title":
                        b.ChairTitle = Clip(v, 50);
                        if (Characters.Holder(g, n.Code, b.Id) is { } ch) ch.Title = b.ChairTitle;
                        done.Add($"its head is now titled {b.ChairTitle}"); break;
                    case "chair":
                    {
                        var c = Characters.Appoint(g, n, b.Id, v == "" ? null : v, rng, $"chosen to lead the {b.Name}");
                        c.Title = b.ChairTitle;
                        done.Add($"{c.Name} now presides"); break;
                    }
                    case "powers":
                        b.Powers = v.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(ParsePower).Distinct().Take(MaxPowers).ToList();
                        if (b.Powers.Count == 0) b.Powers = ["special"];
                        done.Add($"powers {string.Join(", ", b.Powers.Select(PowerLabel))}"); break;
                    case "add_power":
                    {
                        var p = ParsePower(v);
                        if (!b.Powers.Contains(p))
                        {
                            if (b.Powers.Count >= MaxPowers) throw new ActionException($"the {b.Name} already has {MaxPowers} powers; remove one first");
                            b.Powers.Remove("special");
                            b.Powers.Add(p);
                        }
                        done.Add($"gains {PowerLabel(p).ToLowerInvariant()}"); break;
                    }
                    case "remove_power":
                    {
                        var p = ParsePower(v);
                        b.Powers.Remove(p);
                        if (b.Powers.Count == 0) b.Powers = ["special"];
                        // Stripping a check on the government is noticed.
                        if (p is "veto_policy" or "war_consent" or "oversight") { b.Trust = Math.Max(0, b.Trust - 6); Shift(b, 0.08); if (me) Approval(n, -1.5 * Visible(b)); }
                        done.Add($"loses {PowerLabel(p).ToLowerInvariant()}"); break;
                    }
                    case "rule":
                        if (v == "") break;
                        if (b.Rules.Count >= MaxRules) throw new ActionException($"the {b.Name} already has {MaxRules} rules; drop one first");
                        b.Rules.Add(Clip(v, 160)); done.Add($"new rule: {Clip(v, 160)}"); break;
                    case "drop_rule":
                    {
                        var i = int.TryParse(v, out var ix) ? ix - 1 : b.Rules.FindIndex(r => r.Contains(v, StringComparison.OrdinalIgnoreCase));
                        if (i < 0 || i >= b.Rules.Count) throw new ActionException($"the {b.Name} has no rule '{v}'");
                        done.Add($"drops the rule \u201c{b.Rules[i]}\u201d"); b.Rules.RemoveAt(i); break;
                    }
                    case "seats":
                    {
                        var to = Math.Clamp(Int(v, "seats"), 1, 800);
                        Resize(b, to); done.Add($"{b.Seats} seats"); break;
                    }
                    case "voting":
                        if (!Votings.Contains(v.ToLowerInvariant())) throw new ActionException($"voting must be one of {string.Join(", ", Votings)}");
                        b.Voting = v.ToLowerInvariant(); done.Add($"decides by {b.Voting}"); break;
                    case "independence":
                    {
                        var to = Math.Clamp(Int(v, "independence"), 0, 100);
                        if (to < b.Independence) { b.Trust = Math.Max(0, b.Trust - (b.Independence - to) * 0.3); if (me) Approval(n, -(b.Independence - to) * 0.04 * Visible(b)); }
                        else b.Trust = Math.Min(100, b.Trust + (to - b.Independence) * 0.15);
                        b.Independence = to; done.Add($"independence {to}"); break;
                    }
                    case "budget":
                        b.Budget = Math.Round(Math.Max(0, Num(v, "budget")), 3); done.Add($"budget {Era.Money(g, b.Budget)} a month"); break;
                    case "pack":
                    {
                        var add = Math.Clamp(v == "" ? Math.Max(1, b.Seats / 5) : Int(v, "pack"), 1, 400);
                        b.Seats += add; b.Loyal += add;
                        b.Trust = Math.Max(0, b.Trust - 30.0 * add / b.Seats - 3);
                        if (me) Approval(n, -Math.Min(6, 1 + 10.0 * add / b.Seats) * Visible(b));
                        done.Add($"packed with {add} loyalists"); break;
                    }
                    case "purge":
                    {
                        var cut = Math.Min(b.Opposed, Math.Clamp(v == "" ? b.Opposed : Int(v, "purge"), 0, 800));
                        if (cut == 0) { done.Add("nobody left to purge"); break; }
                        b.Opposed -= cut; b.Seats -= cut;
                        if (b.Seats < 1) { b.Seats = 1; b.Loyal = Math.Max(b.Loyal, 1); }
                        b.Trust = Math.Max(0, b.Trust - 40.0 * cut / (b.Seats + cut) - 4);
                        n.Strife.Level = Math.Min(100, n.Strife.Level + 2 + 10.0 * cut / (b.Seats + cut));
                        if (me) Approval(n, -Math.Min(8, 2 + 12.0 * cut / (b.Seats + cut)) * Visible(b));
                        done.Add($"expels {cut} opponents"); break;
                    }
                    case "suspend":
                        if (b.Status == "suspended") break;
                        b.Status = "suspended"; b.Trust = Math.Max(0, b.Trust - 12);
                        if (me && b.Powers.Any(p => p is "veto_policy" or "war_consent" or "public_voice")) { Approval(n, -4 * Visible(b)); n.Stability = Math.Max(0, n.Stability - 1.5 * Visible(b)); }
                        done.Add("is suspended"); break;
                    case "restore":
                        if (b.Status == "active") break;
                        b.Status = "active"; b.Trust = Math.Min(100, b.Trust + 5); done.Add("sits again"); break;
                    default: throw new ActionException($"unknown setting '{k}'. Use name, kind, purpose, chair, chair_title, powers, add_power, remove_power, rule, drop_rule, seats, voting, independence, budget, pack, purge, suspend, restore");
                }
        if (done.Count == 0) return $"The {b.Name} is unchanged.";
        var said = string.Join("; ", done).TrimEnd('.');
        Note(g, b, "change", Capital(said) + ".");
        return $"The {b.Name} ({n.Name}): {said}.";
    }

    /// <summary>How much the public notices what is done to a body: small closed councils matter less than a public assembly.</summary>
    private static double Visible(Body b) => Math.Clamp(0.25 + b.Influence / 80 + (b.Powers.Contains("public_voice") ? 0.3 : 0), 0.25, 1.2);

    private static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    private static void Approval(Nation n, double d) => n.Politics.Approval = Math.Clamp(n.Politics.Approval + d, 3, 95);

    private static void Resize(Body b, int to)
    {
        if (to == b.Seats) return;
        var f = (double)to / b.Seats;
        b.Loyal = (int)Math.Round(b.Loyal * f); b.Opposed = (int)Math.Round(b.Opposed * f);
        if (b.Loyal + b.Opposed > to) b.Opposed = Math.Max(0, to - b.Loyal);
        if (b.Loyal > to) b.Loyal = to;
        b.Independent = to - b.Loyal - b.Opposed;
        b.Seats = to;
    }

    /// <summary>Moves a share of seats from loyal to opposed (a slight, a betrayal).</summary>
    private static void Shift(Body b, double share)
    {
        var m = Math.Min(b.Loyal, (int)Math.Ceiling(b.Seats * share));
        b.Loyal -= m; b.Opposed += m;
    }

    public static string Dissolve(GameState g, Nation n, string key)
    {
        var b = Need(n, key);
        n.Bodies.Remove(b);
        if (Characters.Holder(g, n.Code, b.Id) is { } chair) Characters.Retire(g, chair, $"The {b.Name} was dissolved.");
        if (n.Code == g.PlayerNation && b.Trust > 50 && b.Powers.Any(p => p is "public_voice" or "veto_policy" or "oversight"))
        {
            Approval(n, -Math.Round((b.Trust - 40) / 8, 1));
            n.Stability = Math.Max(0, n.Stability - 1);
        }
        return $"{n.Name} dissolves the {b.Name}.";
    }

    /// <summary>The player instructs an institution; it acts on it (or refuses) at the end of the month.</summary>
    public static string Direct(GameState g, Nation n, string key, string text)
    {
        var b = Need(n, key);
        text = Clip(text ?? "", 300);
        if (text == "") throw new ActionException("write what you want it to do");
        if (b.Status != "active") throw new ActionException($"the {b.Name} is suspended; restore it first");
        b.Directive = text; b.DirectiveTurn = g.Turn;
        Note(g, b, "directive", $"Instructed: {text}");
        return $"The {b.Name} takes up your instruction; it will act on it this month.";
    }

    /// <summary>The game master records what an institution did (often answering the player's directive).</summary>
    public static string Act(GameState g, Nation n, string key, string text)
    {
        var b = Need(n, key);
        text = Clip(text ?? "", 300);
        if (text == "") throw new ActionException("text = what the institution did");
        var refused = text.StartsWith("refuse", StringComparison.OrdinalIgnoreCase) || text.StartsWith("declin", StringComparison.OrdinalIgnoreCase) || text.StartsWith("reject", StringComparison.OrdinalIgnoreCase);
        Note(g, b, refused ? "refused" : "decision", text);
        b.Directive = "";
        if (!refused) b.Influence = Math.Min(100, b.Influence + 1);
        Characters.Remember(g, Characters.Holder(g, n.Code, b.Id), $"The {b.Name}: {text}");
        return $"The {b.Name} ({n.Name}): {text}";
    }

    public sealed record VoteResult(bool Passed, int Yes, int No, string Text);

    /// <summary>Holds a vote. popularity -1..1 = how the question sits with the public and members.</summary>
    public static VoteResult Vote(GameState g, Nation n, Body b, string question, double popularity)
    {
        var rng = new Random(HashCode.Combine(g.Id, g.Turn, b.Id, question));
        if (b.Voting == "chair")
        {
            var chair = Characters.Holder(g, n.Code, b.Id);
            var ok = chair == null || chair.Loyalty + popularity * 20 + rng.Next(-10, 11) >= 40;
            var text = $"{b.ChairTitle} {chair?.Name ?? ""}".Trim() + (ok ? $" approved {question}." : $" refused {question}.");
            Note(g, b, "vote", text);
            return new VoteResult(ok, ok ? 1 : 0, ok ? 0 : 1, text);
        }
        var p = Math.Clamp(0.5 + popularity * 0.35 + (n.Politics.Approval - 50) / 200 + (rng.NextDouble() - 0.5) * 0.16, 0.03, 0.97);
        var opp = Math.Clamp(0.05 + popularity * 0.15, 0, 0.3); // a few opponents cross over on popular questions
        var yes = b.Loyal + (int)Math.Round(b.Independent * p) + (int)Math.Round(b.Opposed * opp);
        var no = b.Seats - yes;
        var passed = b.Voting switch
        {
            "unanimity" => no == 0,
            "supermajority" => yes * 3 >= b.Seats * 2,
            _ => yes * 2 > b.Seats,
        };
        var line = $"{(passed ? "Approved" : "Rejected")} {question}, {yes}\u2013{no}.";
        Note(g, b, "vote", line);
        return new VoteResult(passed, yes, no, line);
    }

    /// <summary>Every active body with the power must approve. Returns the first refusal, or null.</summary>
    public static (Body Body, VoteResult Vote)? Consent(GameState g, Nation n, string power, string question, double popularity)
    {
        foreach (var b in n.Bodies.Where(b => Has(b, power)))
        {
            var v = Vote(g, n, b, question, popularity);
            if (!v.Passed) return (b, v);
        }
        return null;
    }

    /// <summary>A policy forced through over a body's veto: it remembers.</summary>
    public static void Overruled(GameState g, Nation n, Body b, string what)
    {
        b.Trust = Math.Max(0, b.Trust - 8);
        Shift(b, 0.1);
        Approval(n, -4);
        Note(g, b, "change", $"Overruled by decree on {what}.");
    }

    /// <summary>Monthly: costs, effects of every power, drift of blocs, influence and trust, directives, demands.</summary>
    public static void Run(GameState g, TurnReport report, Random rng)
    {
        foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Bodies.Count > 0))
        {
            var me = n.Code == g.PlayerNation;
            foreach (var b in n.Bodies.ToList())
            {
                if (b.Seats < 1) Resize(b, 1);
                var rec = Recommended(n, b);
                var budgetF = Math.Clamp(Math.Sqrt(b.Budget / Math.Max(0.001, rec)), 0, 1.25);
                if (b.Status == "active")
                {
                    n.Treasury -= b.Budget * (b.Powers.Contains("welfare") ? 1.5 : 1);
                    var chair = Characters.Holder(g, n.Code, b.Id);
                    var skillF = chair == null ? 0.5 : Math.Clamp((chair.Skill - 2) / 6.0, 0.2, 1.4);
                    var cohesion = 0.5 + 0.5 * (b.Loyal + 0.5 * b.Independent) / Math.Max(1, b.Seats);
                    var eff = Math.Min(1.6, skillF * budgetF * cohesion);
                    var watchdog = Math.Min(1.6, skillF * budgetF * (0.5 + b.Independence / 100.0));
                    foreach (var p in b.Powers) Apply(g, n, b, p, p == "oversight" ? watchdog : eff, rng, 1);
                    if (b.Directive != "") Resolve(g, n, b, report, rng, eff);
                    if (b.Powers.Contains("public_voice") || (b.Influence > 55 && b.Opposed * 3 > b.Seats)) Demand(g, n, b, report, rng);
                }
                else b.Trust = Math.Max(0, b.Trust - 0.6);
                if (n.Treasury < 0) { n.Debt -= n.Treasury; n.Treasury = 0; }

                // Drift: the members follow the public mood as far as they are free to; influence and trust settle.
                var free = b.Independence / 100.0;
                var wantOpposed = Math.Clamp((58 - n.Politics.Approval) / 100.0 * (0.4 + free * 1.2), 0, 0.7);
                var wantLoyal = Math.Clamp((1 - free) * 0.9, 0.05, 0.95);
                var step = Math.Max(1, (int)Math.Ceiling(b.Seats * 0.02));
                if (rng.NextDouble() < 0.5)
                {
                    if (b.Opposed < b.Seats * wantOpposed - 0.5 && (b.Independent + b.Loyal) > 0) { var m = Math.Min(step, b.Independent > 0 ? b.Independent : b.Loyal); if (b.Independent > 0) b.Independent -= m; else b.Loyal -= m; b.Opposed += m; }
                    else if (b.Opposed > b.Seats * wantOpposed + 0.5) { var m = Math.Min(step, b.Opposed); b.Opposed -= m; b.Independent += m; }
                    if (b.Loyal > b.Seats * wantLoyal + 0.5 && b.Loyal > 0) { var m = Math.Min(step, b.Loyal); b.Loyal -= m; b.Independent += m; }
                }
                var vetoes = b.Powers.Count(p => p is "veto_policy" or "war_consent");
                var target = 12 + 5 * b.Powers.Count + 8 * vetoes + b.Independence * 0.2 + Math.Log10(b.Seats + 1) * 5 + Math.Min(12, budgetF * 10) + (b.Status == "active" ? 0 : -25);
                b.Influence = Math.Round(Math.Clamp(b.Influence + (target - b.Influence) * 0.1, 0, 100), 2);
                var trustTarget = 50 + (b.Independence - 50) * 0.35 - (b.Powers.Contains("tribunal") ? 18 : 0) + (b.Powers.Contains("public_voice") ? 8 : 0) - (b.Status == "active" ? 0 : 25);
                b.Trust = Math.Round(Math.Clamp(b.Trust + (trustTarget - b.Trust) * 0.05, 0, 100), 2);
            }
        }
    }

    /// <summary>One month of a power's work (times = 3 for a one-off push from a directive).</summary>
    private static void Apply(GameState g, Nation n, Body b, string power, double eff, Random rng, double times)
    {
        var e = eff * times;
        switch (power)
        {
            case "planning": n.Productivity *= 1 + 0.00025 * e; break;
            case "revenue": n.Treasury += n.Gdp * n.TaxRate / 12 * 0.01 * e; break;
            case "trade": n.Treasury += n.Gdp / 12 * 0.0015 * e; n.Productivity *= 1 - 0.00004 * e; break;
            case "oversight": n.Treasury += n.Gdp / 12 * 0.001 * e; Approval(n, 0.05 * e); break;
            case "security": n.Strife.Level = Math.Max(0, n.Strife.Level - 1.0 * e); Approval(n, -0.08 * times); break;
            case "tribunal":
                n.Strife.Level = Math.Max(0, n.Strife.Level - 2.0 * e);
                Approval(n, -0.25 * e);
                b.Trust = Math.Max(0, b.Trust - 0.4 * times);
                if (rng.NextDouble() < 0.15 * times && n.Strife.Level > 5)
                    Note(g, b, "decision", $"Sentenced {rng.Next(3, 40)} people accused of sedition in closed hearings.");
                break;
            case "propaganda": n.Politics.Approval = Math.Min(92, n.Politics.Approval + 0.3 * e); n.WarSupport = Math.Min(95, n.WarSupport + 0.25 * e); break;
            case "welfare": if (n.Stability < 85) n.Stability = Math.Min(85, n.Stability + 0.12 * e); break;
            case "public_voice":
                if (n.Stability < 88) n.Stability = Math.Min(88, n.Stability + 0.08 * e);
                Approval(n, 0.12 * e * (b.Trust / 60));
                break;
            case "military":
                n.MilitaryQuality = Math.Min(2.5, n.MilitaryQuality * (1 + 0.0004 * e));
                n.Manpower = Math.Min(n.ManpowerCap, n.Manpower + n.ManpowerCap * 0.0015 * e);
                break;
            case "science": n.Research.Points += Math.Max(0.2, n.Research.Rate) * 0.06 * e; break;
            case "diplomacy":
                var others = g.Nations.Values.Where(x => x.Alive && x.Code != n.Code && !g.AtWar(n.Code, x.Code)).ToList();
                if (others.Count > 0 && rng.NextDouble() < Math.Min(0.95, 0.5 * e)) g.AddOpinion(n.Code, others[rng.Next(others.Count)].Code, 2);
                break;
        }
    }

    private static readonly (string Word, string Power)[] DirectiveWords =
    [
        ("growth", "planning"), ("plan", "planning"), ("industr", "planning"), ("productiv", "planning"), ("econom", "planning"),
        ("tax", "revenue"), ("collect", "revenue"), ("dues", "revenue"), ("revenue", "revenue"),
        ("trade", "trade"), ("export", "trade"), ("merchant", "trade"), ("market", "trade"),
        ("audit", "oversight"), ("waste", "oversight"), ("corrupt", "oversight"), ("spending", "oversight"), ("budget", "oversight"),
        ("unrest", "security"), ("riot", "security"), ("protest", "security"), ("order", "security"), ("plot", "security"),
        ("traitor", "tribunal"), ("dissident", "tribunal"), ("trial", "tribunal"), ("try ", "tribunal"), ("arrest", "tribunal"), ("purge", "tribunal"),
        ("morale", "propaganda"), ("campaign", "propaganda"), ("support", "propaganda"), ("media", "propaganda"),
        ("health", "welfare"), ("school", "welfare"), ("housing", "welfare"), ("poor", "welfare"), ("welfare", "welfare"),
        ("listen", "public_voice"), ("consult", "public_voice"), ("hearing", "public_voice"), ("debate", "public_voice"),
        ("train", "military"), ("army", "military"), ("troop", "military"), ("recruit", "military"),
        ("research", "science"), ("technolog", "science"), ("science", "science"), ("study", "science"),
        ("relations", "diplomacy"), ("ally", "diplomacy"), ("abroad", "diplomacy"), ("envoy", "diplomacy"),
    ];

    /// <summary>Acts on the player's instruction if the game master has not: complies (a strong push of the matching power) or refuses.</summary>
    private static void Resolve(GameState g, Nation n, Body b, TurnReport report, Random rng, double eff)
    {
        var text = b.Directive;
        b.Directive = "";
        var chair = Characters.Holder(g, n.Code, b.Id);
        var loyalShare = (double)b.Loyal / Math.Max(1, b.Seats);
        var lower = text.ToLowerInvariant();
        var power = DirectiveWords.Where(w => lower.Contains(w.Word) && b.Powers.Contains(w.Power)).Select(w => w.Power).FirstOrDefault();
        // Independence resists the government, not the body's own work: an instruction within its remit is usually taken up.
        var comply = Math.Clamp(0.35 + loyalShare * 0.5 + ((chair?.Loyalty ?? 60) - 50) / 200.0 - b.Independence / 300.0 + (power != null ? 0.4 : -0.1), 0.1, 0.95);
        if (rng.NextDouble() > comply)
        {
            var why = b.Opposed * 2 > b.Seats ? "its opponents hold the floor" : power == null ? "it is outside its powers" : b.Independence >= 60 ? "it guards its independence" : "its members would not agree";
            Note(g, b, "refused", $"Declined your instruction ({why}): {text}");
            Characters.Remember(g, chair, $"The {b.Name} declined an instruction from the government.");
            if (n.Code == g.PlayerNation) g.PendingNotes.Add($"The {b.Name} declined your instruction: {text}");
            return;
        }
        if (power != null) Apply(g, n, b, power, Math.Max(0.3, eff), rng, 3);
        else b.Trust = Math.Min(100, b.Trust + 1);
        b.Influence = Math.Min(100, b.Influence + 1);
        var how = power != null ? $" through its {PowerLabel(power).ToLowerInvariant()}" : "";
        Note(g, b, "decision", $"Acted on your instruction{how}: {text}");
        Characters.Remember(g, chair, $"Carried out the government's instruction: {text}");
        if (n.Code == g.PlayerNation) g.PendingNotes.Add($"The {b.Name} acted on your instruction{how}: {text}");
    }

    /// <summary>A public body, or a strong one its opponents control, presses the government.</summary>
    private static void Demand(GameState g, Nation n, Body b, TurnReport report, Random rng)
    {
        if (b.Log.Any(e => e.Kind == "demand" && g.Turn - e.Turn < 3)) return;
        if (rng.NextDouble() > 0.1 + b.Influence / 400) return;
        var war = g.Wars.Any(w => w.Attackers.Contains(n.Code) || w.Defenders.Contains(n.Code));
        var demand =
            war && n.WarSupport < 40 ? "an end to the war through negotiation" :
            n.Strife.Level > 45 ? "an end to the crackdown and talks with the opposition" :
            n.Politics.Approval < 35 ? "a change of course, or early elections" :
            n.TaxRate > 0.36 ? "lower taxes" :
            n.Stability < 45 ? "more spending on public services" :
            n.Debt > n.Gdp * 1.1 ? "a plan to bring down the national debt" :
            rng.NextDouble() < 0.5 ? "more say in the national budget" : "a public inquiry into government spending";
        Note(g, b, "demand", $"Demands {demand}.");
        if (b.Opposed * 2 > b.Seats) Approval(n, -0.6);
        if (n.Code != g.PlayerNation) return;
        g.PendingNotes.Add($"The {b.Name} demands {demand}.");
        report.Events.Add(new WorldEvent
        {
            Kind = "political", Source = "world", Title = $"{b.Name} demands {demand}", Nations = [n.Code], Day = rng.Next(5, 26),
            Description = $"The {b.Name} ({b.Seats} seats, influence {b.Influence:0}) presses the government for {demand}.",
            Location = n.CapitalProvince ?? "",
        });
    }

    /// <summary>One line for the game master.</summary>
    public static string Digest(GameState g, Nation n, Body b)
    {
        var chair = Characters.Holder(g, n.Code, b.Id);
        var sb = new System.Text.StringBuilder();
        sb.Append($"{b.Id} \"{b.Name}\" ({b.Kind}{(b.Status == "active" ? "" : ", SUSPENDED")}): {b.ChairTitle} {chair?.Name ?? "vacant"}");
        sb.Append($"; powers {string.Join(", ", b.Powers)}; {b.Seats} seats ({b.Loyal} loyal, {b.Independent} independent, {b.Opposed} opposed), decides by {b.Voting}");
        sb.Append($"; influence {b.Influence:0}, trust {b.Trust:0}, independence {b.Independence}, budget {Era.Money(g, b.Budget)}/mo");
        if (b.Purpose != "") sb.Append($"; purpose: {b.Purpose}");
        if (b.Rules.Count > 0) sb.Append($"; rules: {string.Join(" / ", b.Rules)}");
        if (b.Directive != "") sb.Append($"; PLAYER'S INSTRUCTION this month: \"{b.Directive}\" (answer with institution_act, plus effect for any change it makes)");
        var last = b.Log.LastOrDefault(e => e.Kind is "decision" or "vote" or "demand" or "refused");
        if (last != null) sb.Append($"; last: {last.Text}");
        return sb.ToString();
    }
}
