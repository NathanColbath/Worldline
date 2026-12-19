namespace Worldline.Api.Domain;

public sealed class Resolution
{
    public string Id { get; set; } = "";
    /// <summary>condemn | sanctions | ceasefire | arms_embargo | climate</summary>
    public string Type { get; set; } = "";
    public string Target { get; set; } = "";
    public string War { get; set; } = "";
    public string ProposedBy { get; set; } = "";
    public string Text { get; set; } = "";
    public int Turn { get; set; }
    /// <summary>voting | passed | failed | vetoed</summary>
    public string Status { get; set; } = "voting";
    public Dictionary<string, string> Votes { get; set; } = [];
    public int Yes { get; set; }
    public int No { get; set; }
    public int Abstain { get; set; }
    public string VetoedBy { get; set; } = "";
}

public sealed class Bloc
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "trade";
    public List<string> Members { get; set; } = [];
    public double CommonTariff { get; set; } = 0.05;
    /// <summary>Joining needs a democracy (EU-style).</summary>
    public bool DemocraciesOnly { get; set; }
}

public sealed class WorldBodies
{
    public List<Resolution> Resolutions { get; set; } = [];
    public int NextResolutionId { get; set; } = 1;
    public List<Bloc> Blocs { get; set; } = [];
    public int NextSession { get; set; }
    /// <summary>Nation → turn its arms embargo ends.</summary>
    public Dictionary<string, int> ArmsEmbargoes { get; set; } = [];
}

public static class Assembly
{
    public static readonly string[] Permanent = ["USA", "RUS", "CHN", "GBR", "FRA"];

    public static void Seed(GameState g)
    {
        var w = g.Bodies;
        if (w.Blocs.Count > 0) return;
        Bloc B(string id, string name, bool demo, params string[] m) => new() { Id = id, Name = name, Members = m.Where(g.Nations.ContainsKey).ToList(), DemocraciesOnly = demo };
        w.Blocs.Add(B("EU", "European Union", true, "AUT", "BEL", "BGR", "HRV", "CYP", "CZE", "DNK", "EST", "FIN", "FRA", "DEU", "GRC", "HUN", "IRL", "ITA", "LVA", "LTU", "LUX", "MLT", "NLD", "POL", "PRT", "ROU", "SVK", "SVN", "ESP", "SWE"));
        w.Blocs.Add(B("ASEAN", "ASEAN", false, "BRN", "KHM", "IDN", "LAO", "MYS", "MMR", "PHL", "SGP", "THA", "VNM"));
        w.Blocs.Add(B("MERCOSUR", "Mercosur", false, "ARG", "BRA", "PRY", "URY"));
        w.Blocs.Add(B("USMCA", "North American trade area", false, "USA", "CAN", "MEX"));
        w.Blocs.Add(B("EAEU", "Eurasian Economic Union", false, "RUS", "BLR", "KAZ", "KGZ", "ARM"));
        w.Blocs.Add(B("GCC", "Gulf Cooperation Council", false, "SAU", "ARE", "KWT", "QAT", "BHR", "OMN"));
        w.Blocs.Add(B("AFCFTA", "African free trade area", false, "NGA", "EGY", "ZAF", "KEN", "ETH", "GHA", "CIV", "SEN", "TZA", "UGA", "RWA", "MAR", "DZA", "TUN", "AGO", "CMR"));
        w.NextSession = g.Turn + 1;
    }

    public static Bloc? BlocOf(GameState g, string nation) => g.Bodies.Blocs.FirstOrDefault(b => b.Members.Contains(nation));

    public static bool SameBloc(GameState g, string a, string b) => g.Bodies.Blocs.Any(x => x.Members.Contains(a) && x.Members.Contains(b));

    public static bool ArmsEmbargoed(GameState g, string nation) => g.Bodies.ArmsEmbargoes.TryGetValue(nation, out var until) && until > g.Turn;

    // ---------------- blocs ----------------

    public static string Join(GameState g, Nation n, string blocId)
    {
        var b = g.Bodies.Blocs.FirstOrDefault(x => x.Id.Equals(blocId, StringComparison.OrdinalIgnoreCase) || x.Name.Equals(blocId, StringComparison.OrdinalIgnoreCase))
                ?? throw new ActionException($"unknown bloc '{blocId}'");
        if (b.Members.Contains(n.Code)) return $"{n.Name} is already a member.";
        if (BlocOf(g, n.Code) is { } current) throw new ActionException($"{n.Name} must leave the {current.Name} first");
        if (b.DemocraciesOnly && !Politics.Democratic(n)) throw new ActionException($"the {b.Name} only admits democracies");
        if (b.Members.Any(m => g.AtWar(n.Code, m))) throw new ActionException("you are at war with a member");
        var support = b.Members.Count == 0 ? 100 : b.Members.Average(m => g.Opinion(n.Code, m));
        if (support < 30) throw new ActionException($"members rejected the application (average opinion {support:0}, need 30)");
        b.Members.Add(n.Code);
        n.Trade.Tariff = b.CommonTariff;
        foreach (var m in b.Members.Where(m => m != n.Code)) g.AddOpinion(n.Code, m, 10);
        return $"{n.Name} joined the {b.Name}.";
    }

    public static string Leave(GameState g, Nation n)
    {
        var b = BlocOf(g, n.Code) ?? throw new ActionException($"{n.Name} is in no bloc");
        b.Members.Remove(n.Code);
        foreach (var m in b.Members) g.AddOpinion(n.Code, m, -15);
        return $"{n.Name} left the {b.Name}.";
    }

    // ---------------- the assembly ----------------

    public static string Propose(GameState g, Nation n, string type, string target)
    {
        type = type.Trim().ToLowerInvariant();
        if (type is not ("condemn" or "sanctions" or "ceasefire" or "arms_embargo" or "climate")) throw new ActionException("resolution type must be condemn, sanctions, ceasefire, arms_embargo or climate");
        var r = new Resolution { Id = $"R{g.Bodies.NextResolutionId++}", Type = type, ProposedBy = n.Code, Turn = g.Turn };
        if (type == "ceasefire")
        {
            var war = g.Wars.FirstOrDefault(w => w.Id == target || w.Name.Contains(target, StringComparison.OrdinalIgnoreCase) || w.Attackers.Contains(target) || w.Defenders.Contains(target))
                      ?? throw new ActionException("no such war");
            r.War = war.Id;
            r.Text = $"Calls for an immediate ceasefire in the {war.Name}.";
        }
        else if (type != "climate")
        {
            var t = g.FindNation(target) ?? throw new ActionException($"unknown nation '{target}'");
            if (t.Code == n.Code) throw new ActionException("you cannot target yourself");
            r.Target = t.Code;
            r.Text = type switch
            {
                "condemn" => $"Condemns the conduct of {t.Name}.",
                "sanctions" => $"Calls on all members to impose sanctions on {t.Name}.",
                _ => $"Bans arms sales to {t.Name}.",
            };
        }
        else r.Text = "Commits members to cut emissions through a green transition.";
        if (g.Bodies.Resolutions.Any(x => x.Status == "voting" && x.Type == r.Type && x.Target == r.Target && x.War == r.War)) throw new ActionException("a similar resolution is already on the floor");
        g.Bodies.Resolutions.Add(r);
        return $"{n.Name} tabled a resolution: {r.Text}";
    }

    public static string Vote(GameState g, Nation n, string id, string vote)
    {
        var r = g.Bodies.Resolutions.FirstOrDefault(x => x.Id == id && x.Status == "voting") ?? throw new ActionException("no open resolution with that id");
        vote = vote.Trim().ToLowerInvariant();
        if (vote is not ("yes" or "no" or "abstain")) throw new ActionException("vote yes, no or abstain");
        r.Votes[n.Code] = vote;
        return $"{n.Name} will vote {vote} on: {r.Text}";
    }

    /// <summary>Every three months the assembly sits: AI members table resolutions; next month everything on the floor is voted.</summary>
    public static void Run(GameState g, TurnReport report, Random rng)
    {
        var w = g.Bodies;
        foreach (var r in w.Resolutions.Where(r => r.Status == "voting" && r.Turn < g.Turn).ToList()) Decide(g, r, report, rng);
        w.Resolutions.RemoveAll(r => r.Status != "voting" && g.Turn - r.Turn > 36);

        // Blocs: members warm to each other.
        foreach (var b in w.Blocs)
            for (var i = 0; i < b.Members.Count; i++)
                for (var j = i + 1; j < b.Members.Count; j++)
                    if (g.Opinion(b.Members[i], b.Members[j]) < 60 && rng.NextDouble() < 0.2) g.AddOpinion(b.Members[i], b.Members[j], 1);

        if (g.Turn < w.NextSession) return;
        w.NextSession = g.Turn + 3;
        var big = g.Nations.Values.Where(n => n.Alive && n.Code != g.PlayerNation && n.Gdp > 300).ToList();
        if (big.Count == 0) return;
        var war = g.Wars.OrderByDescending(x => g.Turn - x.StartTurn).FirstOrDefault();
        if (war != null && rng.NextDouble() < 0.6)
        {
            var sponsor = big.Where(n => !war.Attackers.Contains(n.Code) && !war.Defenders.Contains(n.Code)).OrderBy(_ => rng.Next()).FirstOrDefault();
            if (sponsor != null) try { Propose(g, sponsor, "ceasefire", war.Id); } catch (ActionException) { }
            var aggressor = g.Nations[war.Attackers[0]];
            var critic = big.Where(n => g.Opinion(n.Code, aggressor.Code) < -30).OrderBy(_ => rng.Next()).FirstOrDefault();
            if (critic != null && rng.NextDouble() < 0.5) try { Propose(g, critic, rng.NextDouble() < 0.5 ? "condemn" : "sanctions", aggressor.Code); } catch (ActionException) { }
        }
        if (rng.NextDouble() < 0.2)
        {
            var green = big.OrderBy(_ => rng.Next()).First();
            try { Propose(g, green, "climate", ""); } catch (ActionException) { }
        }
        var tabled = w.Resolutions.Where(r => r.Status == "voting" && r.Turn == g.Turn).ToList();
        if (tabled.Count > 0)
            report.Events.Add(new WorldEvent
            {
                Title = "World Assembly in session", Kind = "diplomacy", Nations = tabled.Select(r => r.ProposedBy).Distinct().ToList(), Source = "world", Day = 6,
                Description = "On the floor: " + string.Join(" ", tabled.Select(r => r.Text)) + " Votes are cast next month (World tab).",
            });
    }

    private static string AutoVote(GameState g, Nation n, Resolution r)
    {
        if (r.Votes.TryGetValue(n.Code, out var v)) return v;
        if (n.Code == g.PlayerNation) return "abstain";
        var sponsor = g.Opinion(n.Code, r.ProposedBy);
        switch (r.Type)
        {
            case "climate":
                return n.Trade.Goods.TryGetValue("energy", out var e) && e.Exports > e.Cons * 0.3 ? "no" : sponsor > -20 ? "yes" : "abstain";
            case "ceasefire":
                var war = g.Wars.FirstOrDefault(x => x.Id == r.War);
                if (war == null) return "abstain";
                if (war.Attackers.Contains(n.Code) || war.Defenders.Contains(n.Code))
                    return (war.Attackers.Contains(n.Code) ? war.WarScore : -war.WarScore) > 20 ? "no" : "yes";
                if (war.Attackers.Any(a => g.Allied(a, n.Code))) return "no";
                return "yes";
            default:
                if (r.Target == n.Code || g.Allied(n.Code, r.Target)) return "no";
                var view = g.Opinion(n.Code, r.Target);
                return view < -25 ? "yes" : view > 25 ? "no" : sponsor > 30 ? "yes" : "abstain";
        }
    }

    private static void Decide(GameState g, Resolution r, TurnReport report, Random rng)
    {
        var voters = g.Nations.Values.Where(n => n.Alive).ToList();
        foreach (var n in voters) r.Votes[n.Code] = AutoVote(g, n, r);
        r.Yes = r.Votes.Values.Count(v => v == "yes");
        r.No = r.Votes.Values.Count(v => v == "no");
        r.Abstain = r.Votes.Values.Count(v => v == "abstain");
        var veto = r.Type is "sanctions" or "ceasefire" or "arms_embargo" ? Permanent.FirstOrDefault(p => r.Votes.GetValueOrDefault(p) == "no") : null;
        if (veto != null) { r.Status = "vetoed"; r.VetoedBy = veto; }
        else r.Status = r.Yes > r.No ? "passed" : "failed";
        if (r.Status == "passed") Apply(g, r, rng);
        var who = r.Target != "" && g.Nations.TryGetValue(r.Target, out var tn) ? tn.Name : "";
        report.Events.Add(new WorldEvent
        {
            Title = r.Status switch { "passed" => $"Assembly passes: {Short(r, who)}", "vetoed" => $"{g.Nations[veto!].Name} vetoes {Lower(Short(r, who))}", _ => $"Assembly rejects {Lower(Short(r, who))}" },
            Description = $"{r.Text} Yes {r.Yes}, no {r.No}, abstain {r.Abstain}. {(g.PlayerNation != "" ? $"You voted {r.Votes.GetValueOrDefault(g.PlayerNation, "abstain")}." : "")}",
            Kind = "diplomacy", Nations = new[] { r.ProposedBy, r.Target }.Where(x => x != "").Distinct().ToList(), Source = "world", Day = 8,
        });
    }

    private static string Lower(string s) => s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s[1..];

    private static string Short(Resolution r, string who) => r.Type switch
    {
        "condemn" => $"Condemnation of {who}", "sanctions" => $"Sanctions on {who}", "arms_embargo" => $"Arms embargo on {who}",
        "ceasefire" => "Ceasefire call", _ => "Climate accord",
    };

    private static void Apply(GameState g, Resolution r, Random rng)
    {
        switch (r.Type)
        {
            case "condemn":
                foreach (var (n, v) in r.Votes.Where(x => x.Value == "yes")) g.AddOpinion(n, r.Target, -5);
                g.Nations[r.Target].Stability = Math.Max(0, g.Nations[r.Target].Stability - 2);
                break;
            case "sanctions":
                foreach (var n in r.Votes.Where(x => x.Value == "yes").Select(x => g.Nations[x.Key]).Where(n => n.Gdp > 50 && n.Code != g.PlayerNation).OrderByDescending(n => n.Gdp).Take(20))
                    try { ActionApplier.Apply(g, new WorldAction { Type = "sanction", Actor = n.Code, Target = r.Target }, rng); } catch (ActionException) { }
                break;
            case "arms_embargo":
                g.Bodies.ArmsEmbargoes[r.Target] = g.Turn + 24;
                break;
            case "ceasefire":
                var war = g.Wars.FirstOrDefault(w => w.Id == r.War);
                if (war == null) break;
                foreach (var side in war.Attackers.Concat(war.Defenders)) g.Nations[side].WarSupport = Math.Max(0, g.Nations[side].WarSupport - 15);
                if (!war.Attackers.Contains(g.PlayerNation) && !war.Defenders.Contains(g.PlayerNation) && rng.NextDouble() < 0.45)
                    try { ActionApplier.Apply(g, new WorldAction { Type = "make_peace", Actor = war.Attackers[0], Target = war.Defenders[0] }, rng); } catch (ActionException) { }
                break;
            case "climate":
                foreach (var n in r.Votes.Where(x => x.Value == "yes").Select(x => g.Nations[x.Key]).Where(n => n.Code != g.PlayerNation && n.Gdp > 100))
                    if (!Policies.Has(n, "green_transition") && rng.NextDouble() < 0.5) Policies.Enact(g, n, "green_transition", "Assembly climate accord");
                break;
        }
    }
}
