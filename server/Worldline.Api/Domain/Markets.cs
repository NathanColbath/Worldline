namespace Worldline.Api.Domain;

/// <summary>The world business cycle and financial markets.</summary>
public sealed class WorldEconomy
{
    /// <summary>Global sentiment, -1 (depression) to 1 (boom).</summary>
    public double Cycle { get; set; } = 0.2;
    /// <summary>Momentum of the cycle.</summary>
    public double Drift { get; set; } = 0.01;
    /// <summary>Froth built up in good times; the bigger it is, the likelier a crash.</summary>
    public double Bubble { get; set; }
    /// <summary>boom | expansion | slowdown | recession | depression.</summary>
    public string Phase { get; set; } = "expansion";
    public int PhaseSince { get; set; }
    /// <summary>World equity index (1400: merchant confidence), 100 at the start.</summary>
    public double Index { get; set; } = 100;
    public List<double> History { get; set; } = [];
    /// <summary>Base interest rate, % a year.</summary>
    public double Rate { get; set; } = 3.5;
    public List<Crisis> Crises { get; set; } = [];
    public int NextCrisisId { get; set; } = 1;
}

/// <summary>A financial or commodity shock working its way through the world.</summary>
public sealed class Crisis
{
    public string Id { get; set; } = "";
    /// <summary>crash | banking | debt | commodity | boom.</summary>
    public string Kind { get; set; } = "";
    public string Name { get; set; } = "";
    public string Origin { get; set; } = "";
    public int StartTurn { get; set; }
    public int MonthsLeft { get; set; }
    public double Severity { get; set; }
    public List<string> Hit { get; set; } = [];
}

/// <summary>One nation's place in the markets.</summary>
public sealed class NationFinance
{
    /// <summary>Business and consumer confidence, -1 to 1.</summary>
    public double Confidence { get; set; }
    public double Index { get; set; } = 100;
    public List<double> History { get; set; } = [];
    /// <summary>AAA … D.</summary>
    public string Rating { get; set; } = "A";
    public bool Recession { get; set; }
    public int RecessionMonths { get; set; }
    /// <summary>% of the workforce, modern era.</summary>
    public double Unemployment { get; set; } = 5;
    /// <summary>Growth points a year the cycle adds or takes away.</summary>
    public double GrowthEffect { get; set; }
    /// <summary>Months of stimulus still feeding confidence.</summary>
    public int Stimulus { get; set; }
    public bool Defaulted { get; set; }
}

public static class Markets
{
    public static readonly string[] Ratings = ["AAA", "AA", "A", "BBB", "BB", "B", "CCC", "D"];

    public static string PhaseOf(double cycle) => cycle switch
    {
        > 0.5 => "boom", > 0.1 => "expansion", > -0.2 => "slowdown", > -0.65 => "recession", _ => "depression",
    };

    public static string PhaseName(GameState g, string phase) => g.IsMedieval()
        ? phase switch { "boom" => "fat years", "expansion" => "good years", "slowdown" => "lean years", "recession" => "hard times", _ => "ruin" }
        : phase;

    /// <summary>Annual interest a nation pays on its debt: the world rate plus a risk spread.</summary>
    public static double Rate(GameState g, Nation n)
    {
        var w = g.Economy.Rate;
        var spread = Array.IndexOf(Ratings, n.Finance.Rating) switch { 0 => 0, 1 => 0.3, 2 => 0.7, 3 => 1.3, 4 => 2.5, 5 => 4.5, 6 => 8, _ => 12 };
        return (g.IsMedieval() ? w + spread * 1.2 : w + spread) / 100;
    }

    private static double Openness(GameState g, Nation n) =>
        n.Gdp <= 0 ? 0 : Math.Clamp((n.Trade?.ExportValue ?? 0) / n.Gdp * 4, 0.2, 1.2);

    private static string RateNation(GameState g, Nation n)
    {
        if (n.Finance.Defaulted) return "D";
        var debt = n.Debt / Math.Max(n.Gdp, 0.0001) * (g.IsMedieval() ? 2.5 : 1);
        var score = 1.4 - debt * 0.9 + (n.Stability - 50) / 60 + n.Finance.Confidence * 0.5
            + Math.Min(0.6, Engine.GdpPerCapita(n) / (g.IsMedieval() ? 1 : 60)) - (g.Enemies(n.Code).Any() ? 0.4 : 0);
        var i = score switch { > 1.6 => 0, > 1.2 => 1, > 0.8 => 2, > 0.4 => 3, > 0.0 => 4, > -0.5 => 5, _ => 6 };
        return Ratings[i];
    }

    public static void Ensure(GameState g)
    {
        if (g.Economy.History.Count > 0) return;
        g.Economy.History.Add(100);
        g.Economy.Rate = g.IsMedieval() ? 5 : 3.5;
        var rng = new Random(g.Turn + 17);
        foreach (var n in g.Nations.Values)
        {
            n.Finance.Confidence = Math.Round((n.Stability - 55) / 120 + rng.NextDouble() * 0.2 - 0.1, 3);
            n.Finance.Unemployment = Math.Round(Math.Clamp(4 + (60 - n.Stability) / 8 + rng.NextDouble() * 3, 2, 30), 1);
            n.Finance.Rating = RateNation(g, n);
            n.Finance.History = [100];
        }
    }

    /// <summary>Monthly: the world cycle turns, confidence spreads along trade routes, indices move, crises erupt and fade.</summary>
    public static void Run(GameState g, TurnReport report, Random rng)
    {
        Ensure(g);
        var e = g.Economy;
        var med = g.IsMedieval();
        var wild = Realism.Wildness(g);

        // ---- the world cycle: a slow, noisy oscillation (about 7-10 years modern, longer in 1400)
        // Deep slumps and manic booms pull back harder: policy, bankruptcies and bargains turn the tide.
        e.Drift += -0.004 * e.Cycle - (Math.Abs(e.Cycle) > 0.6 ? 0.006 * e.Cycle : 0) + (rng.NextDouble() - 0.5) * (med ? 0.02 : 0.03) * wild;
        e.Drift = Math.Clamp(e.Drift, -0.08, 0.08) * 0.97;
        e.Cycle = Math.Clamp(e.Cycle + e.Drift - Math.Clamp(g.Wars.Count - 4, 0, 6) * 0.0008, -1, 1);
        e.Bubble = Math.Max(0, e.Bubble * 0.985 + Math.Max(0, e.Cycle - 0.3) * 0.04);

        // ---- crashes: froth bursts
        if (e.Bubble > 0.15 && rng.NextDouble() < e.Bubble * e.Bubble * 0.25 * wild)
            StartCrisis(g, report, rng, "crash", WorldName(g, rng), "", 0.5 + e.Bubble);
        // ---- commodity shocks (energy in the modern world, grain and spices in 1400)
        if (rng.NextDouble() < 0.012 * wild)
        {
            var good = med ? (rng.NextDouble() < 0.6 ? "food" : "rare_earths") : (rng.NextDouble() < 0.6 ? "energy" : rng.NextDouble() < 0.5 ? "food" : "metals");
            var up = rng.NextDouble() < 0.6;
            Trade.Shock(g, good, up ? -25 : 25);
            var label = Trade.NameOf(g.Era, good).ToLowerInvariant();
            var c = StartCrisis(g, report, rng, "commodity", up ? $"{Cap(label)} price shock" : $"{Cap(label)} glut", "", 0.3);
            c.Name = up ? $"{Cap(label)} price shock" : $"{Cap(label)} glut";
            report.Events.Add(Ev(g, "economy", up ? $"{Cap(label)} prices soar" : $"{Cap(label)} prices collapse",
                up ? (med ? $"Failed harvests and closed roads have sent the price of {label} beyond the reach of the poor." : $"Supply cuts sent {label} prices surging; importers face a bill they cannot pay.")
                   : (med ? $"A glut of {label} has ruined the merchants who hoarded it." : $"A flood of supply crushed {label} prices. Exporters are hurting."),
                [], rng));
        }

        // ---- crises tick down
        foreach (var c in e.Crises.ToList())
        {
            c.MonthsLeft--;
            if (c.MonthsLeft <= 0) e.Crises.Remove(c);
        }
        var crisisDrag = e.Crises.Where(c => c.Kind is "crash" or "banking").Sum(c => c.Severity) * 0.25;

        // ---- nations
        var prevConf = g.Nations.Values.ToDictionary(n => n.Code, n => n.Finance.Confidence);
        var partners = new Dictionary<string, List<string>>();
        foreach (var t in g.Treaties.Where(t => t.Type == "trade"))
        {
            (partners.TryGetValue(t.A, out var la) ? la : partners[t.A] = []).Add(t.B);
            (partners.TryGetValue(t.B, out var lb) ? lb : partners[t.B] = []).Add(t.A);
        }
        var big = g.Nations.Values.Where(n => n.Alive).OrderByDescending(n => n.Gdp).Take(8).Select(n => n.Code).ToList();
        var bigConf = big.Count == 0 ? 0 : big.Average(c => prevConf[c]);

        foreach (var n in g.Nations.Values.Where(n => n.Alive))
        {
            var f = n.Finance;
            var open = Openness(g, n);
            var local = Math.Clamp((n.Stability - 55) / 120
                - (g.Enemies(n.Code).Any() ? 0.25 : 0)
                - Sanctions.ConfidenceDrag(g, n)
                - (n.Strife.Stage is "crisis" or "civil_war" ? 0.3 : n.Strife.Stage == "movement" ? 0.1 : 0)
                - Math.Min(0.2, Math.Max(0, n.Debt / Math.Max(n.Gdp, 0.0001) - (med ? 0.6 : 1.2)) * 0.3)
                + (f.Stimulus > 0 ? 0.2 : 0)
                + Math.Clamp((n.Trade?.PriceEffect ?? 0) * 0.05, -0.15, 0.15), -0.45, 0.3);
            var linked = partners.TryGetValue(n.Code, out var ps) ? ps.Where(prevConf.ContainsKey).Select(p => prevConf[p]).DefaultIfEmpty(bigConf).Average() : bigConf;
            var target = (med ? 0.6 : 1) * (e.Cycle * (0.35 + 0.4 * open) + linked * 0.2 * open - crisisDrag * open) + local + 0.05;
            f.Confidence = Math.Round(Math.Clamp(f.Confidence + (target - f.Confidence) * 0.25 + (rng.NextDouble() - 0.5) * 0.08 * wild, -1, 1), 3);
            if (f.Stimulus > 0) f.Stimulus--;
            f.GrowthEffect = Math.Round(f.Confidence * (med ? 0.8 : 2.5), 2);

            // Recession: confidence collapses, jobs go, the streets notice.
            var was = f.Recession;
            if (!f.Recession && f.Confidence < (med ? -0.35 : -0.2)) f.Recession = true;
            else if (f.Recession && f.Confidence > (med ? -0.1 : 0.0)) f.Recession = false;
            f.RecessionMonths = f.Recession ? f.RecessionMonths + 1 : 0;
            f.Unemployment = Math.Round(Math.Clamp(f.Unemployment + (f.Recession ? 0.25 : -0.08) + (f.Confidence < 0 ? -f.Confidence * 0.1 : 0), 2, 35), 1);
            if (f.Recession && f.RecessionMonths <= 12) n.Stability = Math.Max(0, n.Stability - 0.15);
            if (f.Recession != was && (n.Gdp > (med ? 1 : 300) || n.Code == g.PlayerNation))
                report.Events.Add(Ev(g, "economy",
                    f.Recession ? (med ? $"Hard times in {n.Name}" : $"{n.Name} falls into recession") : (med ? $"{n.Name}'s markets revive" : $"{n.Name} climbs out of recession"),
                    f.Recession ? (med ? $"Shuttered workshops and empty fairs: trade in {n.Name} has seized up." : $"Output has shrunk and unemployment is climbing to {f.Unemployment:0.#}%. Pressure is mounting on {n.Leader}.")
                        : (med ? $"Merchants are buying again in {n.Name}." : $"Growth has returned to {n.Name} after {(f.RecessionMonths == 0 ? "months" : f.RecessionMonths + " months")} of contraction."),
                    [n.Code], rng));

            // The index: confidence, growth, noise and panic.
            var move = f.Confidence * 0.012 + n.AnnualGrowth / 1200 + (rng.NextDouble() - 0.5) * (med ? 0.02 : 0.04) * wild
                - e.Crises.Where(c => c.Hit.Contains(n.Code) && c.MonthsLeft > c.Severity * 6).Sum(c => c.Severity * 0.06);
            f.Index = Math.Round(Math.Max(5, f.Index * (1 + move)), 1);
            f.History.Add(f.Index);
            if (f.History.Count > 120) f.History.RemoveAt(0);
            f.Rating = RateNation(g, n);
        }

        // ---- national bank and debt crises
        foreach (var n in g.Nations.Values.Where(n => n.Alive && !n.Finance.Defaulted))
        {
            var f = n.Finance;
            if (!med && f.Recession && f.RecessionMonths > 4 && n.Gdp > 50 && rng.NextDouble() < 0.01 * wild)
                StartCrisis(g, report, rng, "banking", $"{n.Name} banking crisis", n.Code, 0.4);
            if (!med && Array.IndexOf(Ratings, f.Rating) >= 6 && f.Confidence < -0.3 && n.Debt > n.Gdp && n.Treasury < n.Gdp * 0.01 && rng.NextDouble() < 0.03)
                Default(g, n, report, rng);
        }
        foreach (var n in g.Nations.Values.Where(n => n.Finance.Defaulted && n.Finance.Confidence > 0.1 && rng.NextDouble() < 0.05))
            n.Finance.Defaulted = false; // markets forgive, eventually

        // ---- the world index and rate
        var weights = g.Nations.Values.Where(n => n.Alive).Select(n => (n.Gdp, n.Finance.History.Count > 1 ? n.Finance.Index / n.Finance.History[^2] : 1)).ToList();
        var totalGdp = weights.Sum(w => w.Gdp);
        var ret = totalGdp <= 0 ? 1 : weights.Sum(w => w.Gdp * w.Item2) / totalGdp;
        e.Index = Math.Round(Math.Max(5, e.Index * ret), 1);
        e.History.Add(e.Index);
        if (e.History.Count > 240) e.History.RemoveAt(0);
        var targetRate = (med ? 6 : 3.5) + e.Cycle * (med ? 1.5 : 2.5) + e.Bubble * 2;
        e.Rate = Math.Round(Math.Clamp(e.Rate + (targetRate - e.Rate) * 0.1, med ? 2 : 0.25, med ? 15 : 12), 2);

        var phase = PhaseOf(e.Cycle);
        if (phase != e.Phase)
        {
            var worse = Array.IndexOf(new[] { "depression", "recession", "slowdown", "expansion", "boom" }, phase) < Array.IndexOf(new[] { "depression", "recession", "slowdown", "expansion", "boom" }, e.Phase);
            e.Phase = phase; e.PhaseSince = g.Turn;
            if (phase is "recession" or "depression" or "boom" || (!worse && phase == "expansion"))
                report.Events.Add(Ev(g, "economy",
                    med ? $"The world turns to {PhaseName(g, phase)}" : phase switch
                    {
                        "boom" => "World economy booms",
                        "recession" => "World economy slides into recession",
                        "depression" => "Global depression",
                        _ => "World economy recovers",
                    },
                    med ? $"From Bruges to Alexandria, merchants speak of {PhaseName(g, phase)}." : phase switch
                    {
                        "boom" => "Markets are at record highs and credit is cheap. Some economists warn of a bubble.",
                        "recession" => "Trade volumes are falling and factories are cutting shifts worldwide.",
                        "depression" => "The worst downturn in generations: bankruptcies, breadlines and collapsing trade.",
                        _ => "Orders are picking up and markets are rising again.",
                    },
                    [], rng));
        }
    }

    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    private static string WorldName(GameState g, Random rng) => g.IsMedieval()
        ? new[] { "The great bank failure", "The collapse of the Italian houses", "The coin debasement panic" }[rng.Next(3)]
        : new[] { "Global market crash", "The tech bubble bursts", "Credit crunch", "Black Monday", "The great deleveraging" }[rng.Next(5)];

    private static Crisis StartCrisis(GameState g, TurnReport report, Random rng, string kind, string name, string origin, double severity)
    {
        var e = g.Economy;
        var c = new Crisis { Id = $"X{e.NextCrisisId++}", Kind = kind, Name = name, Origin = origin, StartTurn = g.Turn, Severity = Math.Round(Math.Min(1.5, severity), 2), MonthsLeft = kind == "commodity" ? 6 : 12 };
        if (kind == "crash")
        {
            e.Bubble = 0;
            e.Cycle = Math.Max(-1, e.Cycle - 0.4 - severity * 0.3);
            e.Drift = Math.Min(e.Drift, -0.02);
            foreach (var n in g.Nations.Values.Where(n => n.Alive))
            {
                var open = Openness(g, n);
                n.Finance.Confidence = Math.Max(-1, n.Finance.Confidence - severity * (0.2 + 0.4 * open));
                n.Finance.Index = Math.Round(n.Finance.Index * (1 - severity * (0.15 + 0.15 * open)), 1);
                c.Hit.Add(n.Code);
            }
            report.Events.Add(Ev(g, "economy", name,
                g.IsMedieval() ? "Great banking houses have closed their doors; princes who borrowed from them cannot pay, and merchants across Christendom are ruined."
                    : $"Stock markets lost a fifth or more of their value in days. Banks are hoarding cash and the world is bracing for recession.", [], rng));
        }
        else if (kind == "banking" && g.Nations.TryGetValue(origin, out var o))
        {
            o.Finance.Confidence = Math.Max(-1, o.Finance.Confidence - 0.4);
            o.Finance.Index = Math.Round(o.Finance.Index * 0.75, 1);
            c.Hit.Add(o.Code);
            foreach (var t in g.Treaties.Where(t => t.Type == "trade" && (t.A == origin || t.B == origin)))
            {
                var p = g.Nations.GetValueOrDefault(t.A == origin ? t.B : t.A);
                if (p == null) continue;
                p.Finance.Confidence = Math.Max(-1, p.Finance.Confidence - 0.12);
                c.Hit.Add(p.Code);
            }
            report.Events.Add(Ev(g, "economy", name,
                $"Depositors queued around the block as {o.Name}'s banks froze withdrawals. The panic is spreading to {o.Name}'s trading partners.", [o.Code], rng));
        }
        g.Economy.Crises.Add(c);
        return c;
    }

    public static void ForceDefault(GameState g, Nation n, TurnReport report, Random rng) { if (!n.Finance.Defaulted) Default(g, n, report, rng); }

    /// <summary>A modern state stops paying its bondholders: debt is written down, credit and confidence collapse, lenders suffer.</summary>
    private static void Default(GameState g, Nation n, TurnReport report, Random rng)
    {
        var f = n.Finance;
        var cut = Math.Round(n.Debt * 0.4, 2);
        n.Debt -= cut;
        f.Defaulted = true;
        f.Rating = "D";
        f.Confidence = Math.Max(-1, f.Confidence - 0.3);
        f.Index = Math.Round(f.Index * 0.7, 1);
        n.Stability = Math.Max(0, n.Stability - 5);
        foreach (var l in g.Loans.Where(l => l.Borrower == n.Code).ToList())
        {
            g.Loans.Remove(l);
            g.AddOpinion(l.Lender, n.Code, -25);
        }
        var c = new Crisis { Id = $"X{g.Economy.NextCrisisId++}", Kind = "debt", Name = $"{n.Name} default", Origin = n.Code, StartTurn = g.Turn, Severity = 0.4, MonthsLeft = 12, Hit = [n.Code] };
        g.Economy.Crises.Add(c);
        report.Events.Add(Ev(g, "economy", $"{n.Name} defaults on its debt",
            $"{n.Name} missed a bond payment and announced a restructuring: creditors lose {Era.Money(g, cut)}. Its currency is in free fall.", [n.Code], rng));
    }

    /// <summary>Government stimulus: spending now for confidence and growth over the next months.</summary>
    public static string Stimulus(GameState g, Nation n, double amount)
    {
        Ensure(g);
        var cap = n.Gdp * 0.1;
        amount = Math.Round(Math.Clamp(amount <= 0 ? n.Gdp * 0.02 : amount, Math.Min(n.Gdp * 0.005, cap), cap), g.IsMedieval() ? 4 : 1);
        n.Treasury -= amount;
        if (n.Treasury < 0) { n.Debt -= n.Treasury; n.Treasury = 0; }
        var share = amount / Math.Max(n.Gdp, 0.0001);
        n.Finance.Confidence = Math.Round(Math.Min(1, n.Finance.Confidence + share * 6), 3);
        n.Finance.Stimulus = Math.Max(n.Finance.Stimulus, 6);
        return g.IsMedieval()
            ? $"{n.Name} spends {Era.Money(g, amount)} on public works and largesse to revive trade."
            : $"{n.Name} launches a {Era.Money(g, amount)} stimulus package ({share:P1} of GDP).";
    }

    /// <summary>The game master's lever on markets: a crash, a rally, a bank run or a bubble.</summary>
    public static string Shock(GameState g, Nation? n, double amount, string text)
    {
        Ensure(g);
        amount = Math.Clamp(amount, -1, 1) * Math.Min(1.5, Realism.Wildness(g));
        if (n == null)
        {
            g.Economy.Cycle = Math.Clamp(g.Economy.Cycle + amount * 0.5, -1, 1);
            foreach (var x in g.Nations.Values) x.Finance.Confidence = Math.Clamp(x.Finance.Confidence + amount * 0.5, -1, 1);
            if (amount < -0.3) g.Economy.Bubble = 0;
            if (amount > 0.3) g.Economy.Bubble += 0.1;
            return $"World markets {(amount >= 0 ? "rally" : "tumble")}{(text != "" ? $": {text}" : "")}.";
        }
        n.Finance.Confidence = Math.Round(Math.Clamp(n.Finance.Confidence + amount, -1, 1), 3);
        n.Finance.Index = Math.Round(Math.Max(5, n.Finance.Index * (1 + amount * 0.25)), 1);
        return $"{n.Name}'s markets {(amount >= 0 ? "surge" : "plunge")}{(text != "" ? $": {text}" : "")}.";
    }

    /// <summary>AI governments respond to hard times.</summary>
    public static void AiRespond(GameState g, TurnReport report, Random rng)
    {
        foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Code != g.PlayerNation && n.Finance.Recession))
        {
            if (n.Finance.Stimulus == 0 && n.Debt < n.Gdp * (g.IsMedieval() ? 0.5 : 1.3) && rng.NextDouble() < (g.IsMedieval() ? 0.04 : 0.15))
            {
                var msg = Stimulus(g, n, n.Gdp * 0.02);
                if (n.Gdp > (g.IsMedieval() ? 3 : 500)) report.Events.Add(Ev(g, "economy", g.IsMedieval() ? $"{n.Name} opens its coffers" : $"{n.Name} unveils stimulus", msg, [n.Code], rng));
            }
            else if (n.Finance.RecessionMonths > 6 && rng.NextDouble() < 0.05 && !g.IsMedieval())
            {
                n.Stability = Math.Max(0, n.Stability - 2);
                if (g.Characters.FirstOrDefault(c => c.Nation == n.Code && c.Alive && c.Active && c.Role == "finance") is { } fm)
                {
                    Characters.Retire(g, fm, "Sacked over the recession");
                    Characters.Ensure(g);
                    if (n.Gdp > 200) report.Events.Add(Ev(g, "politics", $"{n.Name}'s finance minister sacked", $"{fm.Name} paid the price for the slump.", [n.Code], rng));
                }
            }
        }
        // Bailouts: a rich friend lends to a nation in a debt crisis.
        foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Code != g.PlayerNation && Array.IndexOf(Ratings, n.Finance.Rating) >= 5 && n.Finance.Recession && rng.NextDouble() < 0.04))
        {
            var lender = g.Nations.Values.Where(x => x.Alive && x.Code != n.Code && x.Treasury > n.Gdp * 0.05 && g.Opinion(x.Code, n.Code) > 20)
                .OrderByDescending(x => x.Treasury).FirstOrDefault();
            if (lender == null) continue;
            try
            {
                var amt = Math.Round(n.Gdp * 0.05, g.IsMedieval() ? 4 : 1);
                ActionApplier.Apply(g, new WorldAction { Type = "loan", Actor = lender.Code, Target = n.Code, Amount = amt, Text = "60 months at 3%" }, rng);
                n.Finance.Confidence = Math.Min(1, n.Finance.Confidence + 0.25);
                report.Events.Add(Ev(g, "economy", g.IsMedieval() ? $"{lender.Name} bails out {n.Name}'s crown" : $"{lender.Name} bails out {n.Name}",
                    $"A rescue loan of {Era.Money(g, amt)} from {lender.Name} has calmed the markets, at a price in influence.", [lender.Code, n.Code], rng));
            }
            catch (ActionException) { }
        }
    }

    private static WorldEvent Ev(GameState g, string kind, string title, string text, List<string> nations, Random rng) => new()
    {
        Kind = kind, Title = title, Description = text, Nations = nations, Source = "world", Day = rng.Next(1, 28),
        Province = nations.Count > 0 && g.Nations.TryGetValue(nations[0], out var n) ? n.CapitalProvince ?? "" : "",
    };

    public static string Digest(GameState g)
    {
        Ensure(g);
        var e = g.Economy;
        var me = g.Nations.GetValueOrDefault(g.PlayerNation);
        var lines = new List<string>
        {
            $"World economy: {PhaseName(g, e.Phase)} (cycle {e.Cycle:+0.00;-0.00}, bubble {e.Bubble:0.00}); {(g.IsMedieval() ? "merchant confidence" : "world index")} {e.Index:0}; base rate {e.Rate:0.0}%.",
        };
        if (me != null)
            lines.Add($"Player economy: confidence {me.Finance.Confidence:+0.00;-0.00} ({me.Finance.GrowthEffect:+0.0;-0.0} growth pts/yr), {(me.Finance.Recession ? $"in recession {me.Finance.RecessionMonths} months, " : "")}{(g.IsMedieval() ? "" : $"unemployment {me.Finance.Unemployment:0.#}%, ")}index {me.Finance.Index:0}, credit {me.Finance.Rating} (borrowing at {Rate(g, me):P1}).");
        var rec = g.Nations.Values.Where(n => n.Alive && n.Finance.Recession && n.Code != g.PlayerNation).OrderByDescending(n => n.Gdp).Take(10).Select(n => n.Name).ToList();
        if (rec.Count > 0) lines.Add("In recession: " + string.Join(", ", rec) + ".");
        if (e.Crises.Count > 0) lines.Add("Crises: " + string.Join("; ", e.Crises.Select(c => $"{c.Name} ({c.MonthsLeft} months left)")) + ".");
        lines.Add("Tools: market_shock (actor = nation, or none for the world; amount -1..1) for crashes, rallies, bank runs and bubbles; stimulus for government spending.");
        return string.Join("\n", lines);
    }
}
