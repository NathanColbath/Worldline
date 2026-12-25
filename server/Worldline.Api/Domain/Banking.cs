namespace Worldline.Api.Domain;

/// <summary>A nation's central bank, bond market, sovereign wealth fund and stock-market froth (modern era).</summary>
public sealed class BankState
{
    public bool Ready { get; set; }
    /// <summary>Central bank policy rate, % a year.</summary>
    public double PolicyRate { get; set; } = 3;
    /// <summary>An independent bank sets rates itself to fight inflation; otherwise the government does.</summary>
    public bool Independent { get; set; } = true;
    /// <summary>Ten-year bond yield, % a year: what markets charge to lend now.</summary>
    public double Yield { get; set; } = 4;
    /// <summary>Average interest on the whole debt; moves slowly towards the yield as bonds roll over.</summary>
    public double DebtRate { get; set; } = 4;
    public List<double> YieldHistory { get; set; } = [];
    /// <summary>Bond-market panic 0-1: buyers' strike, failed auctions.</summary>
    public double Panic { get; set; }
    /// <summary>Sovereign wealth fund, USD bn.</summary>
    public double Fund { get; set; }
    public double FundReturn { get; set; }
    /// <summary>Speculative froth in the national stock market, 0-1.</summary>
    public double Froth { get; set; }
    public Bailout? Bailout { get; set; }
    public int LastCrisis { get; set; } = -99;
}

/// <summary>An emergency loan from the international lender, with strings attached.</summary>
public sealed class Bailout
{
    public double Amount { get; set; }
    public int Start { get; set; }
    public int MonthsLeft { get; set; }
    public double SpendingCap { get; set; }
    public double TaxFloor { get; set; }
    public double TariffCap { get; set; }
    public List<string> Conditions { get; set; } = [];
    public bool Broken { get; set; }
}

public static class Banking
{
    private static double Spread(string rating) => Array.IndexOf(Markets.Ratings, rating) switch { 0 => 0, 1 => 0.3, 2 => 0.7, 3 => 1.3, 4 => 2.6, 5 => 4.5, 6 => 8, _ => 14 };

    public static void Ensure(GameState g)
    {
        if (g.IsMedieval()) return;
        foreach (var n in g.Nations.Values.Where(n => !n.Bank.Ready))
        {
            var b = n.Bank;
            b.Ready = true;
            var infl = n.Currency.Inflation;
            b.PolicyRate = Math.Round(Math.Clamp(g.Economy.Rate - 1 + (infl - 2.5) * 0.8, 0.25, 30), 2);
            b.Independent = !Institutions.Of(n).Parliament ? n.Gdp > 3000 : true;
            b.Yield = Math.Round(b.PolicyRate * 0.6 + g.Economy.Rate * 0.4 + Spread(n.Finance.Rating) + Math.Max(0, n.Debt / Math.Max(1, n.Gdp) - 0.9) * 2, 2);
            b.DebtRate = b.Yield;
            b.YieldHistory = [b.Yield];
            // Energy exporters with surpluses, and a few traditional savers, start with wealth funds.
            var energy = n.Trade.Goods.TryGetValue("energy", out var e) ? e.Prod - e.Cons : 0;
            if (energy > 0 && n.Debt < n.Gdp * 0.6) b.Fund = Math.Round(n.Gdp * Math.Min(2.5, energy / Math.Max(1, n.Gdp) * 40), 1);
            if (n.Code is "NOR") b.Fund = Math.Max(b.Fund, n.Gdp * 3.2);
            if (n.Code is "SGP" or "CHN") b.Fund = Math.Max(b.Fund, n.Gdp * 0.25);
        }
    }

    /// <summary>Annual rate the nation pays on its debt (replaces the flat world-rate spread once the bank is set up).</summary>
    public static double DebtRate(GameState g, Nation n) => g.IsMedieval() || !n.Bank.Ready ? Markets.Rate(g, n) : Math.Max(0.002, n.Bank.DebtRate / 100);

    public static void Run(GameState g, TurnReport report, Random rng)
    {
        if (g.IsMedieval()) return;
        Ensure(g);
        var worldRet = g.Economy.History.Count > 1 ? g.Economy.Index / g.Economy.History[^2] - 1 : 0;
        foreach (var n in g.Nations.Values.Where(n => n.Alive))
        {
            var b = n.Bank;
            var me = n.Code == g.PlayerNation;
            var infl = n.Currency.Inflation;
            // ---- the central bank: an independent one leans against inflation (a Taylor rule).
            if (b.Independent || !me)
            {
                var target = Math.Clamp(2 + 1.5 * (infl - 2) + 0.4 * (n.AnnualGrowth - 2) - (n.Finance.Recession ? 1.5 : 0), 0, 30);
                b.PolicyRate = Math.Round(b.PolicyRate + Math.Clamp(target - b.PolicyRate, -0.5, 0.5), 2);
            }
            var real = b.PolicyRate - infl;
            // Tight money cools prices and growth; loose money does the opposite.
            n.Currency.Inflation = Math.Round(Math.Clamp(infl - (real - 1) * 0.03, -3, 300), 2);
            n.Productivity *= 1 - Math.Clamp(real - 1, -4, 8) * 0.00012;
            // ---- the bond market
            var debtRatio = n.Debt / Math.Max(1, n.Gdp);
            var deficit = n.LastBudget.Net < 0 ? -n.LastBudget.Net * 12 / Math.Max(1, n.Gdp) : 0;
            var fair = b.PolicyRate * 0.55 + g.Economy.Rate * 0.35 + Spread(n.Finance.Rating) + Math.Max(0, debtRatio - 0.9) * 2.2 + Math.Max(0, infl - 3) * 0.3 + b.Panic * 9;
            b.Yield = Math.Round(Math.Max(0.1, b.Yield + (fair - b.Yield) * 0.35), 2);
            b.YieldHistory.Add(b.Yield);
            if (b.YieldHistory.Count > 120) b.YieldHistory.RemoveAt(0);
            b.DebtRate = Math.Round(b.DebtRate + (b.Yield - b.DebtRate) / 48, 3);
            // Panic feeds on debt, deficits, junk ratings and a weak treasury; it fades when the numbers look safe.
            var stress = Math.Max(0, debtRatio - 1.0) * 0.5 + Math.Max(0, deficit - 0.05) * 3 + (Array.IndexOf(Markets.Ratings, n.Finance.Rating) >= 4 ? 0.15 : 0)
                + (n.Treasury < n.Gdp * 0.003 ? 0.1 : 0) - (b.Bailout is { Broken: false } ? 0.3 : 0);
            b.Panic = Math.Round(Math.Clamp(b.Panic * 0.85 + Math.Max(0, stress - 0.12) * 0.12 + (rng.NextDouble() - 0.5) * 0.02 * Realism.Wildness(g), 0, 1), 3);
            if (b.Panic > 0.35 && rng.NextDouble() < b.Panic * 0.25)
                Ev(g, report, rng, n, $"Failed bond auction in {n.Name}", $"Investors stayed away from {n.Name}'s latest bond sale. Ten-year yields jumped to {b.Yield:0.0}%.");
            // ---- the sovereign wealth fund earns the world market's return plus a little.
            if (b.Fund > 0)
            {
                b.FundReturn = Math.Round(b.Fund * (worldRet * 0.8 + 0.0025), 3);
                b.Fund = Math.Round(Math.Max(0, b.Fund + b.FundReturn), 2);
            }
            // ---- stock-market froth: cheap money and good times inflate it; it can burst.
            b.Froth = Math.Clamp(b.Froth * 0.97 + Math.Max(0, n.Finance.Confidence) * 0.02 + Math.Max(0, 1 - real) * 0.004, 0, 1);
            if (b.Froth > 0.35 && rng.NextDouble() < b.Froth * b.Froth * 0.12 * Realism.Wildness(g))
            {
                var drop = 0.15 + b.Froth * 0.25;
                n.Finance.Index = Math.Round(n.Finance.Index * (1 - drop), 1);
                n.Finance.Confidence = Math.Max(-1, n.Finance.Confidence - drop);
                b.Froth = 0.05;
                Ev(g, report, rng, n, $"{n.Name}'s stock market crashes", $"Shares lost {drop * 100:0}% in a week as a speculative bubble burst. Pension funds and banks are counting the cost.");
            }
            // ---- bailout conditions
            if (b.Bailout is { } bo && !bo.Broken)
            {
                bo.MonthsLeft--;
                var broke = n.CivilSpending > bo.SpendingCap + 0.005 || n.TaxRate < bo.TaxFloor - 0.005 || n.Trade.Tariff > bo.TariffCap + 0.005;
                if (broke)
                {
                    bo.Broken = true; b.Panic = Math.Min(1, b.Panic + 0.35);
                    Ev(g, report, rng, n, $"{n.Name} breaks its bailout terms", "The lenders have frozen the next payment. Markets are spooked again.");
                }
                else if (bo.MonthsLeft <= 0)
                {
                    b.Bailout = null;
                    Ev(g, report, rng, n, $"{n.Name} exits its bailout programme", "The lenders declared the programme complete. The country is on its own again.");
                }
            }
            // ---- a debt crisis: the player decides; computer-run nations take a bailout or default.
            if (b.Panic > 0.6 && g.Turn - b.LastCrisis > 12)
            {
                b.LastCrisis = g.Turn;
                if (me) OfferCrisis(g, n, report, rng);
                else if (rng.NextDouble() < 0.6) Rescue(g, n, report, rng);
                else Markets.ForceDefault(g, n, report, rng);
            }
        }
    }

    private static void Ev(GameState g, TurnReport report, Random rng, Nation n, string title, string text) => report.Events.Add(new WorldEvent
    {
        Kind = "economic", Title = title, Description = text, Nations = [n.Code], Location = n.CapitalProvince ?? "", Province = n.CapitalProvince ?? "", Source = "world", Day = rng.Next(3, 27),
    });

    private static void OfferCrisis(GameState g, Nation n, TurnReport report, Random rng)
    {
        var amount = Math.Round(n.Gdp * 0.04, 1);
        var ch = Choices.Make(g, "bank_crisis", "Debt crisis: the markets turn on you",
            $"Ten-year yields have hit {n.Bank.Yield:0.0}% and nobody wants your bonds. Without action the state may not be able to pay its bills.", null, "",
            ("bailout", "Accept an emergency bailout", $"{Era.Money(g, amount)} from the international lender, with conditions: spending capped, taxes held, tariffs cut, for two years. Approval -6."),
            ("print", "Have the central bank buy the debt", "Panic falls fast, but inflation jumps and the currency sinks."),
            ("austerity", "Announce deep spending cuts", "Civil spending -3% of GDP; approval -8, unrest rises; markets calm somewhat."),
            ("default", "Default on the debt", "Wipes out 40% of the debt. Credit rating D, the currency crashes, lenders never forget."))!;
        ch.Deadline = g.Turn + 1; ch.Default = "bailout";
        g.Choices.Add(ch);
        Ev(g, report, rng, n, $"Debt crisis in {n.Name}", $"Bond yields at {n.Bank.Yield:0.0}%. The government must decide how to respond.");
    }

    private static void Rescue(GameState g, Nation n, TurnReport report, Random rng)
    {
        var amount = Math.Round(n.Gdp * 0.04, 1);
        n.Treasury += amount; n.Debt += amount;
        n.Bank.Panic *= 0.4;
        n.Bank.Bailout = new Bailout
        {
            Amount = amount, Start = g.Turn, MonthsLeft = 24, SpendingCap = Math.Round(Math.Max(0.08, n.CivilSpending - 0.02), 3), TaxFloor = n.TaxRate, TariffCap = Math.Min(n.Trade.Tariff, 0.05),
            Conditions = ["civil spending capped", "taxes held", "tariffs cut to 5%"],
        };
        n.Trade.Tariff = Math.Min(n.Trade.Tariff, 0.05);
        n.CivilSpending = n.Bank.Bailout.SpendingCap;
        n.Politics.Approval = Math.Max(3, n.Politics.Approval - 6);
        Ev(g, report, rng, n, $"{n.Name} takes an emergency bailout", $"The international lender agreed {Era.Money(g, amount)} in emergency loans, in return for spending cuts and open markets.");
    }

    public static string? ApplyChoice(GameState g, Choice ch, string option, Random rng)
    {
        if (ch.Template != "bank_crisis") return null;
        var n = g.Nations[g.PlayerNation];
        var report = new TurnReport();
        switch (option)
        {
            case "bailout":
                Rescue(g, n, report, rng);
                return "The deal is signed. The money arrives, and so do the inspectors.";
            case "print":
                n.Bank.Panic *= 0.35;
                n.Currency.Inflation = Math.Round(n.Currency.Inflation + 5, 1);
                n.Currency.Rate *= 1.15;
                n.Politics.Approval = Math.Max(3, n.Politics.Approval - 2);
                return "The central bank buys everything on offer. Yields fall; prices start to rise.";
            case "austerity":
                n.CivilSpending = Math.Round(Math.Max(0.06, n.CivilSpending - 0.03), 3);
                n.Bank.Panic *= 0.6;
                n.Politics.Approval = Math.Max(3, n.Politics.Approval - 8);
                n.Strife.Level = Math.Min(100, n.Strife.Level + 8);
                return "Cuts are announced across every ministry. Unions call a general strike.";
            case "default":
                Markets.ForceDefault(g, n, report, rng);
                n.Bank.Panic = 0.3;
                return "You stop paying. The debt is smaller, and the country is a pariah in the markets.";
        }
        return null;
    }

    /// <summary>Player commands: set_rate, central_bank, fund_deposit, fund_withdraw, request_bailout.</summary>
    public static string Command(GameState g, Nation n, WorldAction a, Random rng)
    {
        Ensure(g);
        var b = n.Bank;
        switch (a.Type)
        {
            case "set_rate":
                if (b.Independent && n.Code == g.PlayerNation) throw new ActionException("The central bank is independent and sets its own rates. Take control of it first (central_bank, text = control).");
                b.PolicyRate = Math.Round(Math.Clamp(a.Amount, 0, 50), 2);
                return $"{n.Name}'s central bank rate is now {b.PolicyRate:0.##}%.";
            case "central_bank":
                var control = a.Text.Trim().ToLowerInvariant() is "control" or "off" or "political";
                if (control && b.Independent)
                {
                    b.Independent = false; b.Panic = Math.Min(1, b.Panic + 0.12); n.Finance.Confidence = Math.Max(-1, n.Finance.Confidence - 0.1);
                    return $"{n.Name} ends central bank independence. Markets do not like it.";
                }
                if (!control && !b.Independent) { b.Independent = true; b.Panic *= 0.8; return $"{n.Name}'s central bank is independent again. Markets are reassured."; }
                return "No change.";
            case "fund_deposit":
            {
                var amt = Math.Round(Math.Clamp(a.Amount, 0, Math.Max(0, n.Treasury)), 2);
                if (amt <= 0) throw new ActionException("Nothing to deposit: the treasury is empty.");
                n.Treasury -= amt; b.Fund += amt;
                return $"{Era.Money(g, amt)} moved into the sovereign wealth fund (now {Era.Money(g, b.Fund)}).";
            }
            case "fund_withdraw":
            {
                var amt = Math.Round(Math.Clamp(a.Amount, 0, b.Fund), 2);
                if (amt <= 0) throw new ActionException("The fund is empty.");
                b.Fund -= amt; n.Treasury += amt;
                return $"{Era.Money(g, amt)} withdrawn from the sovereign wealth fund (now {Era.Money(g, b.Fund)}).";
            }
            case "request_bailout":
                if (b.Bailout is { Broken: false }) throw new ActionException("You are already in a bailout programme.");
                if (b.Panic < 0.25 && Array.IndexOf(Markets.Ratings, n.Finance.Rating) < 4) throw new ActionException("The lender sees no emergency: your bonds still sell.");
                Rescue(g, n, new TurnReport(), rng);
                return $"{n.Name} accepts an emergency bailout of {Era.Money(g, b.Bailout!.Amount)}, with conditions.";
        }
        throw new ActionException("Unknown banking action.");
    }

    public static string Digest(Nation n) => !n.Bank.Ready ? "" :
        $"Money: central bank {(n.Bank.Independent ? "independent" : "government-run")} at {n.Bank.PolicyRate:0.##}%, inflation {n.Currency.Inflation:0.#}%, 10-year yield {n.Bank.Yield:0.0}%, bond panic {n.Bank.Panic:0.00}, " +
        $"wealth fund {n.Bank.Fund:0}bn{(n.Bank.Bailout is { Broken: false } bo ? $", in a bailout ({string.Join(", ", bo.Conditions)})" : "")}.";
}
