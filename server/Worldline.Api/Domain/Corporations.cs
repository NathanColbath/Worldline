namespace Worldline.Api.Domain;

/// <summary>A big company: it grows with its country and sector, lobbies the government, sometimes offers bribes, and moves abroad when treated badly.</summary>
public sealed class Corporation
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Nation { get; set; } = "";
    /// <summary>energy | tech | finance | arms | industry | consumer | mining | media | shipping</summary>
    public string Sector { get; set; } = "";
    /// <summary>Market value, USD bn.</summary>
    public double Value { get; set; }
    public double Influence { get; set; }
    /// <summary>-100 (hostile to the government) .. 100 (loyal).</summary>
    public double Mood { get; set; }
    public bool StateOwned { get; set; }
    public int LastMove { get; set; } = -99;
    public List<FateEntry> Log { get; set; } = [];
}

public static class Corporations
{
    private static readonly (string Sector, string[] Words)[] Names =
    [
        ("energy", ["Petroleum", "Energy", "Power", "Gas"]), ("tech", ["Systems", "Digital", "Semiconductor", "Networks"]),
        ("finance", ["Bank", "Capital", "Insurance", "Holdings"]), ("arms", ["Defence", "Aerospace", "Arms", "Dynamics"]),
        ("industry", ["Steel", "Motors", "Heavy Industries", "Engineering"]), ("consumer", ["Foods", "Retail", "Brands", "Pharma"]),
        ("mining", ["Mining", "Minerals", "Metals", "Resources"]), ("media", ["Media", "Broadcasting", "Press"]), ("shipping", ["Shipping", "Logistics", "Lines"]),
    ];
    private static readonly string[] Suffix = ["Group", "Corporation", "Holdings", "", "International", "& Co"];

    public static void Ensure(GameState g)
    {
        if (g.IsMedieval() || g.Corporations.Count > 0) return;
        var rng = new Random(HashCode.Combine(g.Id, 77));
        var top = g.Nations.Values.Where(n => n.Alive).OrderByDescending(n => n.Gdp).Take(30).Select(n => n.Code).ToHashSet();
        foreach (var n in g.Nations.Values.Where(n => n.Alive && (top.Contains(n.Code) || n.Code == g.PlayerNation || n.Gdp > 150)))
        {
            var count = n.Gdp > 5000 ? 4 : n.Gdp > 1000 ? 3 : top.Contains(n.Code) || n.Code == g.PlayerNation ? 2 : 1;
            var root = n.Name.Split(' ')[0];
            var sectors = Names.OrderBy(_ => rng.Next()).Take(count).ToList();
            var energy = n.Trade.Goods.TryGetValue("energy", out var e) && e.Prod > e.Cons;
            if (energy && !sectors.Any(s => s.Sector == "energy")) sectors[0] = Names[0];
            foreach (var (sector, words) in sectors)
            {
                var name = $"{(rng.NextDouble() < 0.6 ? root : root[..Math.Min(4, root.Length)] + new[] { "co", "tek", "ex", "on" }[rng.Next(4)])} {words[rng.Next(words.Length)]} {Suffix[rng.Next(Suffix.Length)]}".Trim();
                g.Corporations.Add(new Corporation
                {
                    Id = $"C{g.Corporations.Count + 1}", Name = name, Nation = n.Code, Sector = sector,
                    Value = Math.Round(n.Gdp * (0.02 + rng.NextDouble() * 0.05), 1), Influence = Math.Round(20 + rng.NextDouble() * 40), Mood = Math.Round(rng.NextDouble() * 40 - 10),
                    StateOwned = sector is "energy" or "arms" && !Institutions.Of(n).Parliament && rng.NextDouble() < 0.7,
                });
            }
        }
    }

    private static void Log(GameState g, Corporation c, string t)
    {
        c.Log.Add(new FateEntry { Turn = g.Turn, Date = g.DateLabel, Text = t });
        if (c.Log.Count > 10) c.Log.RemoveAt(0);
    }

    /// <summary>What the company wants from its government, given the state of things.</summary>
    private static double MoodTarget(GameState g, Nation n, Corporation c)
    {
        var t = 20.0;
        t -= (n.TaxRate - 0.25) * 150;
        t -= n.Treasury <= 0 ? 5 : 0;
        if (n.Policies.Contains("protectionism")) t += c.Sector is "industry" or "mining" or "arms" ? 15 : c.Sector is "shipping" or "consumer" or "tech" ? -15 : 0;
        if (n.Policies.Contains("free_trade")) t += c.Sector is "shipping" or "consumer" or "tech" or "finance" ? 12 : c.Sector == "industry" ? -8 : 0;
        if (n.Policies.Contains("green_transition") && c.Sector is "energy" or "mining") t -= 20;
        if (n.Policies.Contains("anti_corruption")) t -= 6;
        if (c.Sector == "arms" && g.Wars.Any(w => w.Attackers.Contains(n.Code) || w.Defenders.Contains(n.Code))) t += 25;
        if (g.Treaties.Any(x => x.Type == "sanctions" && (x.A == n.Code || x.B == n.Code))) t -= c.Sector is "shipping" or "finance" or "energy" ? 15 : 5;
        t += n.Finance.Confidence * 20;
        return Math.Clamp(t, -100, 100);
    }

    public static void Run(GameState g, TurnReport report, Random rng)
    {
        if (g.IsMedieval()) return;
        Ensure(g);
        var me = g.Nations.GetValueOrDefault(g.PlayerNation);
        var choiceOpen = g.Choices.Any(x => !x.Resolved && x.Template.StartsWith("corp_"));
        foreach (var c in g.Corporations.ToList())
        {
            if (!g.Nations.TryGetValue(c.Nation, out var n) || !n.Alive) { g.Corporations.Remove(c); continue; }
            var idx = n.Finance.History.Count > 1 ? n.Finance.Index / n.Finance.History[^2] - 1 : 0;
            c.Value = Math.Round(Math.Max(0.5, c.Value * (1 + idx * 1.3 + (rng.NextDouble() - 0.5) * 0.02)), 1);
            c.Influence = Math.Round(Math.Clamp(c.Influence + (c.Value / Math.Max(1, n.Gdp) * 400 - c.Influence) * 0.03, 5, 95), 1);
            c.Mood = Math.Round(c.Mood + (MoodTarget(g, n, c) - c.Mood) * 0.12, 1);
            if (c.StateOwned || g.Turn - c.LastMove < 4 || rng.NextDouble() > 0.08 + c.Influence / 600) continue;
            c.LastMove = g.Turn;
            var mine = n.Code == g.PlayerNation;
            // Unhappy: relocate. Happy or neutral: lobby, sometimes with a bribe.
            if (c.Mood < -45 && rng.NextDouble() < 0.5)
            {
                if (mine && !choiceOpen)
                {
                    Offer(g, report, rng, c, $"{c.Name} threatens to leave", $"{c.Name} ({SectorName(c.Sector)}, worth {Era.Money(g, c.Value)}) says it will move its headquarters abroad unless conditions improve.",
                        ("incentives", "Offer incentives to stay", $"Costs {Era.Money(g, c.Value * 0.05)}; the company stays and its mood improves."),
                        ("nationalize", "Nationalise it", "The state takes it over: no relocation, but investors flee."),
                        ("let_go", "Let it go", $"About {Era.Money(g, c.Value * 0.02)} of output a year leaves with it."));
                    choiceOpen = true;
                }
                else if (!mine) Relocate(g, report, rng, c, n);
                continue;
            }
            if (!mine || choiceOpen) continue;
            var (want, detail) = Demand(n, c);
            var bribe = rng.NextDouble() < 0.25 + (n.Politics.Approval < 40 ? 0.1 : 0);
            var amount = Math.Round(Math.Max(0.05, c.Value * 0.004), 2);
            if (bribe)
                Offer(g, report, rng, c, $"A private offer from {c.Name}", $"Through an intermediary, {c.Name} offers {Era.Money(g, amount)} for your party's coffers if you {want}.",
                    ("take", "Take the money", $"+{Era.Money(g, amount)}, and {detail}. If it ever comes out, a scandal."),
                    ("refuse", "Refuse politely", "The company is offended."),
                    ("expose", "Expose the offer", "Approval rises; the company is furious."));
            else
                Offer(g, report, rng, c, $"{c.Name} lobbies the government", $"{c.Name}, one of the country's biggest companies, asks you to {want}.",
                    ("grant", "Grant the request", $"{Cap(detail)}; the company's mood improves."),
                    ("refuse", "Refuse", "Its mood worsens."));
            choiceOpen = true;
        }
    }

    private static string Cap(string s) => s.Length > 0 ? char.ToUpperInvariant(s[0]) + s[1..] : s;
    public static string SectorName(string s) => s switch { "arms" => "defence", "tech" => "technology", _ => s };

    private static (string Want, string Detail) Demand(Nation n, Corporation c) => c.Sector switch
    {
        "energy" or "mining" when n.Policies.Contains("green_transition") => ("drop the green transition", "the green transition is repealed"),
        "industry" or "arms" when !n.Policies.Contains("protectionism") => ("protect home industry with tariffs", "tariffs rise by 5 points"),
        "shipping" or "consumer" or "tech" when n.Trade.Tariff > 0.08 => ("cut tariffs", "tariffs fall by 5 points"),
        "arms" => ("buy more of its weapons", "military quality rises a little, at a cost"),
        _ when n.TaxRate > 0.25 => ("cut corporate taxes", "taxes fall by 2 points"),
        _ => ("fund a big infrastructure project it would build", "the state spends on it, and growth gets a small push"),
    };

    private static void Offer(GameState g, TurnReport report, Random rng, Corporation c, string title, string text, params (string, string, string)[] opts)
    {
        var ch = Choices.Make(g, "corp_" + c.Id, title, text, null, g.Nations[c.Nation].CapitalProvince ?? "", opts)!;
        ch.Deadline = g.Turn + 2;
        // Ignoring a company is refusing it; letting it go is the default only when it threatens to leave.
        ch.Default = opts.Any(o => o.Item1 == "refuse") ? "refuse" : opts[^1].Item1;
        g.Choices.Add(ch);
        report.Events.Add(new WorldEvent { Kind = "economic", Title = title, Description = text + " A decision is needed.", Nations = [c.Nation], Source = "world", Day = rng.Next(3, 26), Location = g.Nations[c.Nation].CapitalProvince ?? "" });
    }

    private static void Relocate(GameState g, TurnReport report, Random rng, Corporation c, Nation n)
    {
        var dest = g.Nations.Values.Where(x => x.Alive && x.Code != n.Code && x.TaxRate < n.TaxRate).OrderByDescending(x => x.Finance.Confidence + x.Stability / 100).FirstOrDefault();
        if (dest == null) return;
        n.Productivity *= 1 - Math.Min(0.01, c.Value / Math.Max(1, n.Gdp) * 0.3);
        c.Nation = dest.Code; c.Mood = 30;
        Log(g, c, $"Moved its headquarters to {dest.Name}.");
        report.Events.Add(new WorldEvent { Kind = "economic", Title = $"{c.Name} moves to {dest.Name}", Description = $"Fed up with conditions in {n.Name}, {c.Name} has moved its headquarters to {dest.Name}.", Nations = [n.Code, dest.Code], Source = "world", Day = rng.Next(3, 26), Location = dest.CapitalProvince ?? "" });
    }

    public static string? ApplyChoice(GameState g, Choice ch, string option, Random rng)
    {
        if (!ch.Template.StartsWith("corp_")) return null;
        var c = g.Corporations.FirstOrDefault(x => x.Id == ch.Template[5..]);
        if (c == null) return "The company is gone.";
        var n = g.Nations[g.PlayerNation];
        void Pay(double v) { n.Treasury -= v; if (n.Treasury < 0) { n.Debt -= n.Treasury; n.Treasury = 0; } }
        string GrantDemand()
        {
            var (want, _) = Demand(n, c);
            if (want.StartsWith("drop the green")) Policies.Repeal(g, n, "green_transition", $"lobbying by {c.Name}");
            else if (want.StartsWith("protect")) n.Trade.Tariff = Math.Min(0.6, n.Trade.Tariff + 0.05);
            else if (want.StartsWith("cut tariffs")) n.Trade.Tariff = Math.Max(0, n.Trade.Tariff - 0.05);
            else if (want.StartsWith("buy more")) { Pay(n.Gdp * 0.001); n.MilitaryQuality = Math.Min(2.5, n.MilitaryQuality * 1.01); }
            else if (want.StartsWith("cut corporate")) n.TaxRate = Math.Max(0.03, n.TaxRate - 0.02);
            else { Pay(n.Gdp * 0.0015); n.Productivity *= 1.002; }
            return want;
        }
        switch (option)
        {
            case "incentives": Pay(c.Value * 0.05); c.Mood = Math.Min(100, c.Mood + 50); Log(g, c, "Paid to stay."); return $"{c.Name} stays, for a price.";
            case "nationalize": return Nationalize(g, n, c);
            case "let_go": Relocate(g, new TurnReport(), rng, c, n); return $"{c.Name} packs up and leaves.";
            case "grant": var w = GrantDemand(); c.Mood = Math.Min(100, c.Mood + 25); Log(g, c, $"The government agreed to {w}."); return $"You agree to {w}. {c.Name} is pleased.";
            case "refuse": c.Mood = Math.Max(-100, c.Mood - 15); Log(g, c, "Rebuffed by the government."); return $"{c.Name} will remember the snub.";
            case "take":
            {
                var amt = Math.Round(Math.Max(0.05, c.Value * 0.004), 2);
                n.Treasury += amt; GrantDemand(); c.Mood = Math.Min(100, c.Mood + 30);
                n.Corruption = Math.Min(100, n.Corruption + 12);
                Log(g, c, "Paid off the government.");
                return "The money arrives quietly. Somebody, somewhere, keeps a record.";
            }
            case "expose":
                n.Politics.Approval = Math.Min(95, n.Politics.Approval + 4); c.Mood = Math.Max(-100, c.Mood - 40); c.Value *= 0.9;
                Log(g, c, "Exposed for attempted bribery.");
                return $"You publish the offer. {c.Name}'s shares fall and its chairman resigns.";
        }
        return null;
    }

    private static string Nationalize(GameState g, Nation n, Corporation c)
    {
        c.StateOwned = true; c.Nation = n.Code; c.Mood = 0;
        n.Finance.Confidence = Math.Max(-1, n.Finance.Confidence - 0.15);
        n.Bank.Panic = Math.Min(1, n.Bank.Panic + 0.05);
        n.Treasury += Math.Round(c.Value * 0.01, 2);
        Log(g, c, "Nationalised.");
        return $"The state takes over {c.Name}. Foreign investors take note.";
    }

    /// <summary>Player commands: nationalize_corp, break_up_corp, court_corp.</summary>
    public static string Command(GameState g, Nation n, WorldAction a)
    {
        var c = g.Corporations.FirstOrDefault(x => x.Id == a.Target || x.Name.Equals(a.Target, StringComparison.OrdinalIgnoreCase)) ?? throw new ActionException("No such company.");
        if (c.Nation != n.Code) throw new ActionException($"{c.Name} is not based in {n.Name}.");
        switch (a.Type)
        {
            case "nationalize_corp": if (c.StateOwned) throw new ActionException("It is already state-owned."); return Nationalize(g, n, c);
            case "break_up_corp":
                if (c.Value < n.Gdp * 0.02) throw new ActionException($"{c.Name} is not big enough to break up.");
                var half = Math.Round(c.Value / 2, 1);
                c.Value = half; c.Influence *= 0.6; c.Mood = Math.Max(-100, c.Mood - 40);
                g.Corporations.Add(new Corporation { Id = $"C{g.Corporations.Count + 1}", Name = c.Name + " Spin-off", Nation = n.Code, Sector = c.Sector, Value = half, Influence = c.Influence * 0.6, Mood = -10 });
                n.Productivity *= 1.002;
                Log(g, c, "Broken up by the competition authority.");
                return $"{c.Name} is split in two. Competition improves; its owners are furious.";
            case "court_corp":
                var cost = Math.Round(Math.Max(0.05, c.Value * 0.02), 2);
                n.Treasury -= cost; if (n.Treasury < 0) { n.Debt -= n.Treasury; n.Treasury = 0; }
                c.Mood = Math.Min(100, c.Mood + 30);
                return $"Contracts and dinners: {c.Name} warms to the government ({Era.Money(g, cost)}).";
        }
        throw new ActionException("Unknown company action.");
    }

    public static string Digest(GameState g)
    {
        var mine = g.Corporations.Where(c => c.Nation == g.PlayerNation).OrderByDescending(c => c.Value).Take(5).ToList();
        return mine.Count == 0 ? "" : "Player's big companies: " + string.Join("; ", mine.Select(c => $"{c.Name} ({c.Sector}, {c.Value:0}bn, mood {c.Mood:0}{(c.StateOwned ? ", state-owned" : "")})"));
    }
}
