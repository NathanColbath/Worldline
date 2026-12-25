namespace Worldline.Api.Domain;

public sealed class Party
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>left | centre_left | centre | centre_right | right | green | nationalist</summary>
    public string Ideology { get; set; } = "";
    /// <summary>Share of seats, 0-100.</summary>
    public double Seats { get; set; }
    public string Color { get; set; } = "";
    public bool InGovernment { get; set; }
}

public sealed class DomesticPolitics
{
    public List<Party> Parties { get; set; } = [];
    /// <summary>Public approval of the government, 0-100.</summary>
    public double Approval { get; set; } = 50;
    public int NextElection { get; set; }
    public int LastProtest { get; set; } = -99;
    public List<double> ApprovalHistory { get; set; } = [];
    /// <summary>Parties of a dissolved parliament, restored if it sits again.</summary>
    public List<Party> Dissolved { get; set; } = [];
}

public static class Politics
{
    private static readonly (string Id, string Name, string Color)[] Ideologies =
    [
        ("left", "Left", "#d9534a"), ("centre_left", "Social Democrats", "#e24d8b"), ("green", "Greens", "#0aac23"),
        ("centre", "Liberals", "#d28e05"), ("centre_right", "Conservatives", "#338ced"), ("right", "Right", "#5a6bd8"), ("nationalist", "Nationalists", "#8a5a2a"),
    ];

    /// <summary>How each ideology feels about each policy (-1 hates … 1 loves).</summary>
    private static readonly Dictionary<string, Dictionary<string, double>> Stances = new()
    {
        ["conscription"] = new() { ["nationalist"] = 1, ["right"] = 0.6, ["centre_right"] = 0.2, ["centre"] = -0.3, ["centre_left"] = -0.4, ["left"] = -0.6, ["green"] = -0.8 },
        ["professional_army"] = new() { ["centre_right"] = 0.6, ["centre"] = 0.5, ["right"] = 0.4, ["centre_left"] = 0.2 },
        ["war_economy"] = new() { ["nationalist"] = 0.9, ["right"] = 0.4, ["centre"] = -0.4, ["centre_left"] = -0.5, ["left"] = -0.6, ["green"] = -0.9 },
        ["naval_expansion"] = new() { ["nationalist"] = 0.8, ["right"] = 0.6, ["centre_right"] = 0.4, ["green"] = -0.5, ["left"] = -0.4 },
        ["industrial_subsidies"] = new() { ["centre_left"] = 0.6, ["left"] = 0.5, ["nationalist"] = 0.6, ["centre"] = -0.4, ["centre_right"] = -0.2 },
        ["research_program"] = new() { ["centre"] = 0.7, ["centre_left"] = 0.6, ["green"] = 0.6, ["centre_right"] = 0.5, ["left"] = 0.3, ["right"] = 0.2 },
        ["stimulus"] = new() { ["left"] = 0.9, ["centre_left"] = 0.8, ["green"] = 0.5, ["centre"] = 0.1, ["centre_right"] = -0.6, ["right"] = -0.5 },
        ["austerity"] = new() { ["centre_right"] = 0.8, ["right"] = 0.6, ["centre"] = 0.4, ["centre_left"] = -0.6, ["left"] = -1, ["green"] = -0.5, ["nationalist"] = -0.3 },
        ["anti_corruption"] = new() { ["centre"] = 0.8, ["green"] = 0.7, ["centre_left"] = 0.6, ["left"] = 0.5, ["centre_right"] = 0.3 },
        ["free_trade"] = new() { ["centre"] = 1, ["centre_right"] = 0.7, ["centre_left"] = 0.2, ["left"] = -0.6, ["nationalist"] = -0.8, ["green"] = -0.2 },
        ["protectionism"] = new() { ["nationalist"] = 0.9, ["left"] = 0.5, ["right"] = 0.4, ["centre"] = -0.8, ["centre_right"] = -0.4 },
        ["rationing"] = new() { ["left"] = 0.2, ["green"] = 0.2, ["centre"] = -0.5, ["centre_right"] = -0.7, ["right"] = -0.6 },
        ["green_transition"] = new() { ["green"] = 1, ["centre_left"] = 0.7, ["left"] = 0.5, ["centre"] = 0.3, ["centre_right"] = -0.2, ["right"] = -0.6, ["nationalist"] = -0.5 },
        ["reserve_mandate"] = new() { ["nationalist"] = 0.5, ["centre_right"] = 0.3, ["centre"] = 0.2 },
        ["state_media"] = new() { ["nationalist"] = 0.7, ["right"] = 0.2, ["centre"] = -0.9, ["centre_left"] = -0.9, ["left"] = -0.7, ["green"] = -0.9, ["centre_right"] = -0.5 },
        ["open_immigration"] = new() { ["green"] = 0.8, ["left"] = 0.7, ["centre_left"] = 0.6, ["centre"] = 0.5, ["centre_right"] = -0.3, ["right"] = -0.8, ["nationalist"] = -1 },
        ["nuclear_program"] = new() { ["nationalist"] = 0.9, ["right"] = 0.5, ["centre_right"] = 0.1, ["centre"] = -0.5, ["centre_left"] = -0.6, ["left"] = -0.8, ["green"] = -1 },
    };

    public static bool Democratic(Nation n)
    {
        var gov = n.Government.ToLowerInvariant();
        return (gov.Contains("democra") || gov.Contains("republic") || gov.Contains("parliament") || gov.Contains("constitutional"))
               && !gov.Contains("authoritarian") && !gov.Contains("one-party") && !gov.Contains("theocra") && !gov.Contains("military") && !gov.Contains("socialist republic");
    }

    public static void Seed(GameState g, Random rng)
    {
        foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Politics.NextElection == 0))
        {
            n.Politics.Approval = Math.Round(Math.Clamp(n.Stability * 0.8 + rng.Next(-8, 8), 20, 75), 1);
            n.Politics.NextElection = g.Turn + 6 + Math.Abs(n.Code.GetHashCode()) % 42;
            if (!Institutions.HasParliament(n)) continue;
            SeedParties(n, rng);
        }
    }

    public static void SeedParties(Nation n, Random rng)
    {
        {
            var count = n.Gdp > 300 ? 5 : 4;
            var picks = Ideologies.OrderBy(_ => rng.Next()).Take(count).OrderBy(i => Array.IndexOf(Ideologies, i)).ToList();
            var weights = picks.Select(_ => 0.5 + rng.NextDouble()).ToList();
            var total = weights.Sum();
            for (var i = 0; i < picks.Count; i++)
                n.Politics.Parties.Add(new Party { Id = picks[i].Id, Name = picks[i].Name, Ideology = picks[i].Id, Color = picks[i].Color, Seats = Math.Round(weights[i] / total * 100, 1) });
            FormGovernment(n, n.Politics.Parties.OrderByDescending(p => p.Seats).First());
        }
    }

    /// <summary>The largest party governs, with ideological neighbours until it holds a majority.</summary>
    private static void FormGovernment(Nation n, Party lead)
    {
        foreach (var p in n.Politics.Parties) p.InGovernment = false;
        lead.InGovernment = true;
        var order = Ideologies.Select(i => i.Id).ToList();
        var seats = lead.Seats;
        foreach (var p in n.Politics.Parties.Where(p => p != lead).OrderBy(p => Math.Abs(order.IndexOf(p.Ideology) - order.IndexOf(lead.Ideology))))
        {
            if (seats > 50) break;
            p.InGovernment = true;
            seats += p.Seats;
        }
    }

    public static double Stance(string policy, string ideology) =>
        Stances.TryGetValue(policy, out var s) ? s.GetValueOrDefault(ideology) : 0;

    /// <summary>Share of parliament that would vote for a policy (100 outside democracies).</summary>
    public static double Support(Nation n, string policy)
    {
        if (n.Politics.Parties.Count == 0 || !Institutions.HasParliament(n)) return 100;
        double yes = 0;
        foreach (var p in n.Politics.Parties)
        {
            var s = Stance(policy, p.Ideology);
            var share = p.InGovernment ? Math.Clamp(0.75 + s * 0.4, 0, 1) : Math.Clamp(0.25 + s * 0.7, 0, 1);
            yes += p.Seats * share;
        }
        return Math.Round(yes, 1);
    }

    /// <summary>Monthly: approval drifts with the country's mood; protests when it collapses; the player's elections.</summary>
    public static void Run(GameState g, TurnReport report, Random rng)
    {
        foreach (var n in g.Nations.Values.Where(n => n.Alive))
        {
            var dp = n.Politics;
            var atWar = g.Enemies(n.Code).Any();
            var target = 48 + (n.Stability - 55) * 0.6 + Math.Clamp(n.AnnualGrowth, -5, 6) * 3
                - Engine.Shortfall(n, "food") * 40 - Engine.Shortfall(n, "energy") * 15
                - (atWar && n.WarSupport < 40 ? 8 : 0) + (atWar && n.WarSupport > 65 ? 4 : 0);
            dp.Approval = Math.Round(Math.Clamp(dp.Approval + (target - dp.Approval) * 0.15 + (rng.NextDouble() - 0.5) * 2, 3, 97), 1);
            dp.ApprovalHistory.Add(dp.Approval);
            if (dp.ApprovalHistory.Count > 60) dp.ApprovalHistory.RemoveAt(0);

            if (dp.Approval < 30 && g.Turn - dp.LastProtest >= 3 && rng.NextDouble() < 0.5)
            {
                dp.LastProtest = g.Turn;
                var cap = n.CapitalProvince != null && g.Provinces.TryGetValue(n.CapitalProvince, out var cp) ? cp : null;
                if (cap != null) cap.Unrest = Math.Min(100, cap.Unrest + 12);
                n.Stability = Math.Max(0, n.Stability - 2);
                if (n.Code == g.PlayerNation || n.Gdp > 500)
                    report.Events.Add(new WorldEvent
                    {
                        Title = $"Mass protests in {n.Name}", Kind = "political", Nations = [n.Code], Location = cap?.Id ?? "", Province = cap?.Id ?? "", Source = "world", Day = rng.Next(2, 27),
                        Description = $"Hundreds of thousands march against the government, whose approval has sunk to {dp.Approval:0}%.",
                    });
            }

            if (n.Code == g.PlayerNation && dp.Parties.Count > 0 && Institutions.HasElections(n) && g.Turn >= dp.NextElection) Election(g, n, report, rng);
        }
    }

    private static void Election(GameState g, Nation n, TurnReport report, Random rng)
    {
        var dp = n.Politics;
        dp.NextElection = g.Turn + 48;
        var gov = dp.Parties.Where(p => p.InGovernment).ToList();
        var opp = dp.Parties.Where(p => !p.InGovernment).ToList();
        // Seats swing with approval: below 45 the government loses ground.
        var swing = (dp.Approval - 45) * 0.6 + (rng.NextDouble() - 0.5) * 6;
        var govSeats = gov.Sum(p => p.Seats);
        var moved = Math.Clamp(swing, -govSeats + 5, 100 - govSeats - 5);
        foreach (var p in gov) p.Seats = Math.Max(1, p.Seats + moved * p.Seats / Math.Max(1, govSeats));
        var oppSeats = opp.Sum(p => p.Seats);
        foreach (var p in opp) p.Seats = Math.Max(1, p.Seats - moved * p.Seats / Math.Max(1, oppSeats));
        var total = dp.Parties.Sum(p => p.Seats);
        foreach (var p in dp.Parties) p.Seats = Math.Round(p.Seats / total * 100, 1);

        var lead = gov.OrderByDescending(p => p.Seats).First();
        if (gov.Sum(p => p.Seats) >= 50)
        {
            FormGovernment(n, lead);
            dp.Approval = Math.Min(97, dp.Approval + 5);
            report.Events.Add(new WorldEvent { Title = $"{lead.Name} re-elected in {n.Name}", Kind = "political", Nations = [n.Code], Location = n.CapitalProvince ?? "", Province = n.CapitalProvince ?? "", Source = "world", Day = 10,
                Description = $"Voters returned the government with {gov.Sum(p => p.Seats):0}% of seats. Approval stood at {dp.Approval:0}%." });
            Characters.RememberAll(g, n.Code, "Won the election", "head_of_government");
            return;
        }
        var winner = dp.Parties.Where(p => !p.InGovernment).OrderByDescending(p => p.Seats).First();
        FormGovernment(n, winner);
        var office = n.Government.Contains("presidential", StringComparison.OrdinalIgnoreCase) ? "head_of_state" : "head_of_government";
        var challenger = Characters.Holder(g, n.Code, "opposition");
        // Losing the election costs the player their office: they choose exile, the successor, or the end.
        var playerLost = Player.Is(g, Characters.Holder(g, n.Code, office)) && Fate.InPower(g);
        var newLeader = Characters.Appoint(g, n, office, challenger?.Id, rng, $"won the {g.DateLabel} election for the {winner.Name}");
        if (playerLost) Fate.Fall(g, "election", newLeader, rng);
        Characters.Appoint(g, n, "opposition", null, rng, "leads the new opposition");
        // The new majority repeals what it hates.
        var repealed = n.Policies.Where(pol => dp.Parties.Where(p => p.InGovernment).Average(p => Stance(pol, p.Ideology)) < -0.4).ToList();
        foreach (var pol in repealed) Policies.Repeal(g, n, pol, $"repealed by the new {winner.Name} government");
        dp.Approval = 55;
        n.Stability = Math.Max(0, n.Stability - 4);
        report.Events.Add(new WorldEvent
        {
            Title = $"{winner.Name} win {n.Name} election", Kind = "political", Nations = [n.Code], Location = n.CapitalProvince ?? "", Province = n.CapitalProvince ?? "", Source = "world", Day = 10,
            Description = $"The government lost its majority. {newLeader.Name} of the {winner.Name} takes office" +
                          (repealed.Count > 0 ? $" and promises to scrap {string.Join(", ", repealed.Select(p => Policies.Find(p)?.Name ?? p))}." : "."),
        });
    }
}
