namespace Worldline.Api.Domain;

/// <summary>Public opinion on one issue: how much people care, and how they rate the government on it.</summary>
public sealed class IssuePoll
{
    public string Key { get; set; } = "";
    public string Label { get; set; } = "";
    /// <summary>0-100: how much it matters to voters now.</summary>
    public double Salience { get; set; } = 30;
    /// <summary>% who approve of the government's handling.</summary>
    public double Approve { get; set; } = 45;
    public List<double> History { get; set; } = [];
}

/// <summary>
/// Issue-by-issue polling for the player's country. Each issue's rating follows what is happening (growth, unrest,
/// war, scandals, policies); salience decides which ones move overall approval. Corruption is also exposed from here.
/// </summary>
public static class Opinion
{
    private static readonly (string Key, string Label)[] Issues =
    [
        ("economy", "Economy and jobs"), ("prices", "Cost of living"), ("security", "Crime and security"), ("war", "War and defence"),
        ("corruption", "Corruption"), ("taxes", "Taxes"), ("health", "Health and services"), ("immigration", "Immigration"), ("environment", "Environment"),
    ];

    public static void Ensure(GameState g)
    {
        if (g.IsMedieval() || g.Polls.Count > 0) return;
        foreach (var (k, l) in Issues) g.Polls.Add(new IssuePoll { Key = k, Label = l });
        if (g.Nations.TryGetValue(g.PlayerNation, out var n)) Update(g, n, new Random(g.Turn), 1);
    }

    public static void Run(GameState g, TurnReport report, Random rng)
    {
        if (g.IsMedieval() || !g.Nations.TryGetValue(g.PlayerNation, out var n)) return;
        Ensure(g);
        Update(g, n, rng, 0.25);
        // Approval drifts towards the salience-weighted issue ratings.
        var w = g.Polls.Sum(p => p.Salience);
        if (w > 0 && Fate.InPower(g))
        {
            var weighted = g.Polls.Sum(p => p.Approve * p.Salience) / w;
            n.Politics.Approval = Math.Clamp(n.Politics.Approval + (weighted - n.Politics.Approval) * 0.025, 3, 95);
        }
        // Hidden corruption comes out sooner or later.
        if (n.Corruption > 25 && rng.NextDouble() < (n.Corruption - 20) / 400)
        {
            var hit = Math.Round(n.Corruption / 6, 1);
            n.Politics.Approval = Math.Max(3, n.Politics.Approval - hit);
            n.Corruption = Math.Max(0, n.Corruption - 20);
            var p = g.Polls.FirstOrDefault(x => x.Key == "corruption");
            if (p != null) { p.Salience = Math.Min(100, p.Salience + 30); p.Approve = Math.Max(2, p.Approve - 15); }
            report.Events.Add(new WorldEvent
            {
                Kind = "political", Title = $"Corruption scandal rocks {n.Name}", Source = "world", Nations = [n.Code], Day = rng.Next(3, 27), Location = n.CapitalProvince ?? "",
                Description = "Journalists have published evidence of payments from big companies to people close to the government. Approval falls sharply.",
            });
        }
        n.Corruption = Math.Max(0, n.Corruption - 0.3);
    }

    private static void Update(GameState g, Nation n, Random rng, double pace)
    {
        var war = g.Wars.FirstOrDefault(w => w.Attackers.Contains(n.Code) || w.Defenders.Contains(n.Code));
        bool P(string id) => n.Policies.Contains(id);
        foreach (var p in g.Polls)
        {
            double target, salience;
            switch (p.Key)
            {
                case "economy": target = 48 + Math.Clamp(n.AnnualGrowth, -6, 6) * 3.5 - Math.Clamp(n.Finance.Unemployment - 5, 0, 15) * 1.6 - (n.Finance.Recession ? 7 : 0) + (war != null && war.Defenders.Contains(n.Code) ? 8 : 0); salience = 45 + (n.Finance.Recession ? 30 : 0) + Math.Max(0, n.Finance.Unemployment - 7) * 2; break;
                case "prices": target = 55 - Math.Max(0, n.Currency.Inflation - 2) * 4; salience = 20 + Math.Max(0, n.Currency.Inflation - 3) * 6; break;
                case "security": target = 60 - n.Strife.Level * 0.6 - g.TerrorGroups.Count(t => t.Targets.Contains(n.Code)) * 4; salience = 20 + n.Strife.Level * 0.6; break;
                case "war":
                    target = war == null ? 55 : n.WarSupport * 0.9 - n.Forces.Exhaustion * 0.25 + (war.Defenders.Contains(n.Code) ? 12 : 0);
                    salience = war == null ? 10 : 50 + n.Forces.Exhaustion * 0.4; break;
                case "corruption": target = 50 - n.Corruption * 0.8 + (P("anti_corruption") ? 12 : 0); salience = 15 + n.Corruption * 0.6; break;
                case "taxes": target = 60 - (n.TaxRate - 0.2) * 150; salience = 15 + Math.Max(0, n.TaxRate - 0.3) * 120; break;
                case "health": target = 35 + n.CivilSpending * 100 - (P("austerity") ? 12 : 0); salience = 25 + (P("austerity") ? 15 : 0) + (g.Arcs.Any(a => a.Template == "outbreak" && a.Status == "active") ? 40 : 0); break;
                case "immigration": target = 50 - (P("open_immigration") ? 10 : 0) - n.Demography.Refugees * 0.5; salience = 15 + n.Demography.Refugees * 0.8 + (P("open_immigration") ? 10 : 0); break;
                default: target = 45 + (P("green_transition") ? 15 : 0); salience = 12 + (P("green_transition") ? 8 : 0); break;
            }
            p.Approve = Math.Round(Math.Clamp(p.Approve + (Math.Clamp(target, 2, 95) - p.Approve) * pace + (rng.NextDouble() - 0.5) * 3, 2, 95), 1);
            p.Salience = Math.Round(Math.Clamp(p.Salience + (Math.Clamp(salience, 5, 100) - p.Salience) * pace, 5, 100), 1);
            p.History.Add(p.Approve);
            if (p.History.Count > 36) p.History.RemoveAt(0);
        }
    }

    /// <summary>What the polls say about an order (for the order preview).</summary>
    public static string? Comment(GameState g, string text)
    {
        if (g.Polls.Count == 0) return null;
        var m = text.ToLowerInvariant();
        IssuePoll? P(string k) => g.Polls.FirstOrDefault(x => x.Key == k);
        var p = m.Contains("war") || m.Contains("attack") || m.Contains("invade") || m.Contains("offensive") ? P("war")
            : m.Contains("tax") ? P("taxes") : m.Contains("corrupt") ? P("corruption") : m.Contains("immigra") || m.Contains("refugee") || m.Contains("border") ? P("immigration")
            : m.Contains("health") || m.Contains("hospital") || m.Contains("welfare") || m.Contains("austerity") ? P("health")
            : m.Contains("crime") || m.Contains("police") || m.Contains("crackdown") || m.Contains("security") ? P("security")
            : m.Contains("green") || m.Contains("climate") || m.Contains("environment") ? P("environment")
            : m.Contains("economy") || m.Contains("jobs") || m.Contains("growth") ? P("economy") : null;
        if (p == null) return null;
        var top = g.Polls.OrderByDescending(x => x.Salience).First();
        return $"Polls: {p.Approve:0}% approve of your handling of {p.Label.ToLowerInvariant()}{(top.Key == p.Key ? ", the issue voters care about most" : "")}.";
    }

    public static string Digest(GameState g) => g.Polls.Count == 0 ? "" :
        "Polls (approval of the government by issue, most important first): " + string.Join(", ", g.Polls.OrderByDescending(p => p.Salience).Take(5).Select(p => $"{p.Label} {p.Approve:0}%"));
}
