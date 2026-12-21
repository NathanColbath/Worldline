namespace Worldline.Api.Domain;

/// <summary>A nation's money: what it is called, what it is worth against the dollar, how it is managed, and inflation.</summary>
public sealed class CurrencyState
{
    public string Name { get; set; } = "";
    public string Code { get; set; } = "";
    public string Symbol { get; set; } = "";
    /// <summary>Units per US dollar.</summary>
    public double Rate { get; set; } = 1;
    /// <summary>float | peg | union</summary>
    public string Regime { get; set; } = "float";
    /// <summary>The currency pegged to or shared (USD, EUR...).</summary>
    public string Anchor { get; set; } = "";
    /// <summary>Peg: units of this currency per unit of the anchor.</summary>
    public double Parity { get; set; }
    /// <summary>Annual inflation, percent.</summary>
    public double Inflation { get; set; } = 2.5;
    /// <summary>Extra inflation from money printing and devaluation, fading month by month.</summary>
    public double Pulse { get; set; }
    /// <summary>Export competitiveness from a cheap currency: +0.1 is 10% cheaper than when the game began, after inflation.</summary>
    public double Edge { get; set; }
    public double StartRate { get; set; }
}

/// <summary>Currencies, pegs, currency unions, devaluation, money printing and inflation (modern era only).</summary>
public static class Currency
{
    private static readonly string[] Euro = ["AUT", "BEL", "HRV", "CYP", "EST", "FIN", "FRA", "DEU", "GRC", "IRL", "ITA", "LVA", "LTU", "LUX", "MLT", "NLD", "PRT", "SVK", "SVN", "ESP"];
    private static readonly Dictionary<string, (string Name, string Code, string Symbol, double Rate, string Peg)> Known = new()
    {
        ["USA"] = ("US dollar", "USD", "$", 1, ""), ["GBR"] = ("Pound sterling", "GBP", "£", 0.79, ""), ["JPN"] = ("Yen", "JPY", "¥", 150, ""),
        ["CHN"] = ("Renminbi", "CNY", "¥", 7.2, ""), ["IND"] = ("Indian rupee", "INR", "₹", 84, ""), ["RUS"] = ("Ruble", "RUB", "₽", 95, ""),
        ["BRA"] = ("Real", "BRL", "R$", 5.6, ""), ["CAN"] = ("Canadian dollar", "CAD", "C$", 1.38, ""), ["AUS"] = ("Australian dollar", "AUD", "A$", 1.52, ""),
        ["KOR"] = ("Won", "KRW", "₩", 1370, ""), ["MEX"] = ("Mexican peso", "MXN", "Mex$", 19, ""), ["IDN"] = ("Rupiah", "IDR", "Rp", 15800, ""),
        ["TUR"] = ("Turkish lira", "TRY", "₺", 34, ""), ["SAU"] = ("Riyal", "SAR", "﷼", 3.75, "USD"), ["CHE"] = ("Swiss franc", "CHF", "Fr", 0.88, ""),
        ["SWE"] = ("Swedish krona", "SEK", "kr", 10.6, ""), ["NOR"] = ("Norwegian krone", "NOK", "kr", 10.8, ""), ["DNK"] = ("Danish krone", "DKK", "kr", 6.9, "EUR"),
        ["POL"] = ("Złoty", "PLN", "zł", 4.0, ""), ["CZE"] = ("Koruna", "CZK", "Kč", 23.5, ""), ["HUN"] = ("Forint", "HUF", "Ft", 365, ""), ["ROU"] = ("Leu", "RON", "lei", 4.6, ""),
        ["BGR"] = ("Lev", "BGN", "лв", 1.81, "EUR"), ["UKR"] = ("Hryvnia", "UAH", "₴", 41, ""), ["ISR"] = ("Shekel", "ILS", "₪", 3.7, ""),
        ["IRN"] = ("Rial", "IRR", "﷼", 42000, ""), ["EGY"] = ("Egyptian pound", "EGP", "E£", 49, ""), ["ZAF"] = ("Rand", "ZAR", "R", 18, ""),
        ["NGA"] = ("Naira", "NGN", "₦", 1550, ""), ["ARG"] = ("Argentine peso", "ARS", "$", 1000, ""), ["COL"] = ("Colombian peso", "COP", "$", 4200, ""),
        ["CHL"] = ("Chilean peso", "CLP", "$", 950, ""), ["PER"] = ("Sol", "PEN", "S/", 3.75, ""), ["VEN"] = ("Bolívar", "VES", "Bs", 45, ""),
        ["PAK"] = ("Pakistani rupee", "PKR", "₨", 278, ""), ["BGD"] = ("Taka", "BDT", "৳", 120, ""), ["VNM"] = ("Đồng", "VND", "₫", 25400, ""),
        ["THA"] = ("Baht", "THB", "฿", 34, ""), ["MYS"] = ("Ringgit", "MYR", "RM", 4.4, ""), ["PHL"] = ("Philippine peso", "PHP", "₱", 58, ""),
        ["SGP"] = ("Singapore dollar", "SGD", "S$", 1.34, ""), ["NZL"] = ("New Zealand dollar", "NZD", "NZ$", 1.68, ""), ["ARE"] = ("Dirham", "AED", "د.إ", 3.67, "USD"),
        ["QAT"] = ("Riyal", "QAR", "﷼", 3.64, "USD"), ["KWT"] = ("Dinar", "KWD", "KD", 0.31, ""), ["PRK"] = ("North Korean won", "KPW", "₩", 900, ""),
        ["TWN"] = ("New Taiwan dollar", "TWD", "NT$", 32, ""), ["KAZ"] = ("Tenge", "KZT", "₸", 480, ""), ["ETH"] = ("Birr", "ETB", "Br", 120, ""),
        ["KEN"] = ("Kenyan shilling", "KES", "KSh", 129, ""), ["MAR"] = ("Dirham", "MAD", "DH", 9.9, ""), ["DZA"] = ("Dinar", "DZD", "DA", 134, ""),
        ["IRQ"] = ("Iraqi dinar", "IQD", "ع.د", 1310, "USD"), ["SYR"] = ("Syrian pound", "SYP", "£S", 13000, ""), ["CUB"] = ("Cuban peso", "CUP", "$", 24, "USD"),
        ["BLR"] = ("Belarusian ruble", "BYN", "Br", 3.3, ""), ["SRB"] = ("Dinar", "RSD", "дин", 108, ""), ["ISL"] = ("Króna", "ISK", "kr", 138, ""),
    };

    public static void Ensure(GameState g)
    {
        if (g.IsMedieval()) return;
        var eur = 0.92;
        foreach (var n in g.Nations.Values.Where(n => n.Currency.Code == ""))
        {
            var c = n.Currency;
            if (Euro.Contains(n.Code)) { c.Name = "Euro"; c.Code = "EUR"; c.Symbol = "€"; c.Rate = eur; c.Regime = "union"; c.Anchor = "EUR"; }
            else if (Known.TryGetValue(n.Code, out var k))
            {
                c.Name = k.Name; c.Code = k.Code; c.Symbol = k.Symbol; c.Rate = k.Rate;
                if (k.Peg != "") { c.Regime = "peg"; c.Anchor = k.Peg; c.Parity = k.Peg == "EUR" ? k.Rate / eur : k.Rate; }
                if (k.Code is "TRY" or "ARS" or "IRR" or "VES" or "EGP" or "NGN") c.Inflation = k.Code is "VES" or "ARS" ? 60 : 35;
            }
            else { c.Name = $"{n.Name} dollar"; c.Code = n.Code; c.Symbol = "$"; c.Rate = 1; c.Regime = "peg"; c.Anchor = "USD"; c.Parity = 1; }
            c.StartRate = c.Rate;
        }
    }

    /// <summary>The euro's rate, from any member (the euro floats as one).</summary>
    private static double EuroRate(GameState g) =>
        g.Nations.Values.FirstOrDefault(n => n.Alive && n.Currency.Code == "EUR" && n.Currency.Regime == "union")?.Currency.Rate ?? 0.92;

    private static double AnchorRate(GameState g, string anchor) =>
        anchor == "EUR" ? EuroRate(g)
        : anchor == "USD" ? g.Nations.TryGetValue("USA", out var us) && us.Alive && us.Currency.Code == "USD" ? us.Currency.Rate : 1
        : g.Nations.Values.FirstOrDefault(n => n.Alive && n.Currency.Code == anchor)?.Currency.Rate ?? 1;

    /// <summary>Monthly: inflation, market pressure on the rate, pegs that cost reserves or break, and the effects on people and trade.</summary>
    public static void Run(GameState g, TurnReport report, Random rng)
    {
        if (g.IsMedieval()) return;
        Ensure(g);
        // The euro area moves together: one pressure from the members' average.
        var euroMembers = g.Nations.Values.Where(n => n.Alive && n.Currency.Regime == "union" && n.Currency.Anchor == "EUR").ToList();
        double euroMove = 0;
        if (euroMembers.Count > 0) euroMove = euroMembers.Average(n => Pressure(g, n, rng)) * 0.5;
        var euro = EuroRate(g) * (1 + euroMove);

        foreach (var n in g.Nations.Values.Where(n => n.Alive))
        {
            var c = n.Currency;
            if (c.Code == "") continue;
            // Inflation drifts toward what the economy pushes it to.
            var deficit = Math.Max(0, -n.LastBudget.Net * 12 / Math.Max(1, n.Gdp));
            var target = 2.5 + deficit * 25 + c.Pulse + Sanctions.Pressure(g, n, "trade") * 4 + Math.Max(0, -n.Finance.Confidence) * 2
                + (c.Inflation > 25 ? c.Inflation * 0.4 : 0); // high inflation feeds itself
            c.Inflation = Math.Round(Math.Clamp(c.Inflation + (target - c.Inflation) * 0.08 + (rng.NextDouble() - 0.5) * 0.3, -2, 500), 2);
            c.Pulse *= 0.9;

            var p = Pressure(g, n, rng);
            switch (c.Regime)
            {
                case "union": c.Rate = euro; break;
                case "peg":
                    c.Rate = c.Parity * AnchorRate(g, c.Anchor);
                    if (p > 0.002)
                    {
                        // Holding the peg against the market burns reserves; run out and it breaks.
                        n.Treasury -= n.Gdp * (p - 0.002) * 0.25;
                        if (n.Treasury < 0) { n.Debt -= n.Treasury; n.Treasury = 0; }
                        if (n.Treasury < n.Gdp * 0.004 && p > 0.004 && rng.NextDouble() < 0.25)
                        {
                            var drop = 0.2 + rng.NextDouble() * 0.25;
                            c.Regime = "float"; c.Anchor = "";
                            c.Rate *= 1 + drop;
                            c.Pulse += drop * 30;
                            n.Stability = Math.Max(0, n.Stability - 6);
                            n.Finance.Confidence = Math.Max(-1, n.Finance.Confidence - 0.3);
                            if (n.Treasury < 0) { n.Debt -= n.Treasury; n.Treasury = 0; }
                            report.Events.Add(new WorldEvent
                            {
                                Kind = "economic", Source = "world", Day = rng.Next(3, 26), Nations = [n.Code], Location = n.CapitalProvince ?? "",
                                Title = $"The {c.Name} peg breaks", Description = $"{n.Name} ran out of reserves defending the {c.Name}; it falls {drop:P0} overnight. Prices are rising.",
                            });
                        }
                    }
                    break;
                default: c.Rate *= 1 + p + (rng.NextDouble() - 0.5) * 0.012; break;
            }
            c.Rate = Math.Max(1e-6, c.Rate);
            // Real competitiveness: the currency's fall beyond what inflation explains.
            var real = Math.Log(c.Rate / Math.Max(1e-9, c.StartRate)) - (c.Inflation - 2.5) / 1200 * Math.Max(1, g.Turn);
            c.Edge = Math.Round(Math.Clamp(real, -0.5, 0.5), 3);
            n.Productivity *= 1 + Math.Clamp(c.Edge, -0.3, 0.3) * 0.0004;
            // People feel inflation.
            if (c.Inflation > 6) n.Politics.Approval = Math.Max(3, n.Politics.Approval - (c.Inflation - 6) * 0.04);
            if (c.Inflation > 12) n.Stability = Math.Max(0, n.Stability - Math.Min(1.5, (c.Inflation - 12) * 0.03));
            if (c.Inflation > 6) n.Productivity *= 1 - Math.Min(0.004, (c.Inflation - 6) * 0.00015);
        }
        foreach (var m in euroMembers) m.Currency.Rate = euro;
    }

    /// <summary>Monthly fractional move the market wants (positive = weaker).</summary>
    private static double Pressure(GameState g, Nation n, Random rng)
    {
        var c = n.Currency;
        return Math.Clamp((c.Inflation - 2.5) / 1200 - n.Finance.Confidence * 0.004 + Sanctions.Pressure(g, n, "finance") * 0.01
            - (n.LastBudget.Trade > 0 ? 0.001 : -0.001), -0.05, 0.08);
    }

    /// <summary>
    /// Changes the currency. text = settings separated by ;: name=, code=, symbol=, devalue=PERCENT, revalue=PERCENT,
    /// peg=USD|EUR|CODE (or float), union=EUR (adopt the euro) or leave (leave a union), print=AMOUNT (create money).
    /// </summary>
    public static string Set(GameState g, Nation n, string text)
    {
        if (g.IsMedieval()) throw new ActionException("1400 realms mint coin; there is no currency policy");
        Ensure(g);
        var c = n.Currency;
        var done = new List<string>();
        foreach (var raw in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var kv = raw.Split('=', 2, StringSplitOptions.TrimEntries);
            var k = kv[0].ToLowerInvariant();
            var v = kv.Length > 1 ? kv[1] : "";
            double Num() => double.TryParse(v.TrimEnd('%'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var x) && x > 0
                ? x : throw new ActionException($"{k} needs a positive number");
            switch (k)
            {
                case "name":
                    if (c.Regime == "union") throw new ActionException("a currency union's money cannot be renamed; leave the union first");
                    if (v.Length == 0 || v.Length > 30) throw new ActionException("give a name of up to 30 letters");
                    done.Add($"renames its currency the {v}"); c.Name = v; break;
                case "code":
                    if (c.Regime == "union") throw new ActionException("leave the union first");
                    v = v.ToUpperInvariant();
                    if (v.Length is < 2 or > 4) throw new ActionException("a currency code has 2-4 letters");
                    c.Code = v; done.Add($"gives it the code {v}"); break;
                case "symbol":
                    if (c.Regime == "union") throw new ActionException("leave the union first");
                    if (v.Length is 0 or > 4) throw new ActionException("a symbol has 1-4 characters");
                    c.Symbol = v; done.Add($"uses the symbol {v}"); break;
                case "devalue":
                case "revalue":
                {
                    if (c.Regime == "union") throw new ActionException("a member of a currency union cannot change its rate alone");
                    var pct = Math.Min(60, Num()) / 100;
                    var down = k == "devalue";
                    if (down)
                    {
                        c.Rate *= 1 + pct; if (c.Regime == "peg") c.Parity *= 1 + pct;
                        c.Pulse += pct * 40;
                        n.Debt *= 1 + 0.3 * pct; // debts owed in foreign money grow
                        n.Stability = Math.Max(0, n.Stability - pct * 15);
                        n.Politics.Approval = Math.Max(3, n.Politics.Approval - pct * 25);
                        n.Finance.Confidence = Math.Max(-1, n.Finance.Confidence - pct);
                    }
                    else
                    {
                        c.Rate /= 1 + pct; if (c.Regime == "peg") c.Parity /= 1 + pct;
                        c.Pulse = Math.Max(-3, c.Pulse - pct * 15);
                        n.Politics.Approval = Math.Min(92, n.Politics.Approval + pct * 10);
                    }
                    done.Add($"{(down ? "devalues" : "revalues")} the {c.Name} by {pct:P0} to {c.Rate:0.####} per 2027 dollar");
                    break;
                }
                case "peg":
                {
                    if (c.Regime == "union") throw new ActionException("leave the union first");
                    var anchor = v.ToUpperInvariant();
                    if (anchor is "" or "FLOAT" or "NONE") { c.Regime = "float"; c.Anchor = ""; done.Add($"the {c.Name} floats freely"); break; }
                    if (anchor == c.Code) throw new ActionException("a currency cannot be pegged to itself");
                    var ar = anchor is "USD" or "EUR" ? AnchorRate(g, anchor) : g.Nations.Values.FirstOrDefault(x => x.Alive && x.Currency.Code == anchor)?.Currency.Rate
                        ?? throw new ActionException($"no currency '{anchor}'");
                    c.Regime = "peg"; c.Anchor = anchor; c.Parity = c.Rate / ar;
                    n.Finance.Confidence = Math.Min(1, n.Finance.Confidence + 0.05);
                    done.Add($"pegs the {c.Name} to the {anchor} at {c.Parity:0.####}");
                    break;
                }
                case "union":
                {
                    var anchor = v.ToUpperInvariant();
                    if (anchor == "LEAVE" || anchor == "")
                    {
                        if (c.Regime != "union") throw new ActionException($"{n.Name} is in no currency union");
                        c.Regime = "float"; c.Anchor = ""; c.Name = $"New {n.Name} currency"; c.Code = n.Code; c.Symbol = "¤";
                        c.Rate *= 1.2; c.StartRate = c.Rate / 1.2; c.Pulse += 8;
                        n.Stability = Math.Max(0, n.Stability - 8);
                        n.Finance.Confidence = Math.Max(-1, n.Finance.Confidence - 0.4);
                        done.Add($"leaves the currency union; the new money opens 20% weaker");
                        break;
                    }
                    if (anchor != "EUR") throw new ActionException("the only currency union is the euro (union=EUR)");
                    if (c.Regime == "union") throw new ActionException($"{n.Name} already uses the euro");
                    var eu = EuroRate(g);
                    c.Regime = "union"; c.Anchor = "EUR"; c.Name = "Euro"; c.Code = "EUR"; c.Symbol = "€"; c.StartRate = c.StartRate / c.Rate * eu; c.Rate = eu;
                    c.Inflation = Math.Min(c.Inflation, 6);
                    done.Add("adopts the euro");
                    break;
                }
                case "print":
                {
                    if (c.Regime == "union") throw new ActionException("only the European Central Bank prints euros");
                    var amt = Num();
                    n.Treasury += amt;
                    c.Pulse += amt / Math.Max(1, n.Gdp) * 300;
                    n.Finance.Confidence = Math.Max(-1, n.Finance.Confidence - amt / Math.Max(1, n.Gdp) * 2);
                    done.Add($"prints {Era.Money(g, amt)} of new {c.Name}");
                    break;
                }
                default: throw new ActionException($"unknown currency setting '{k}'");
            }
        }
        if (done.Count == 0) throw new ActionException("no currency changes given");
        return $"{n.Name} {string.Join("; ", done)}.";
    }

    public static string Digest(Nation n)
    {
        var c = n.Currency;
        return c.Code == "" ? "" : $"Currency: {c.Name} ({c.Code}, {c.Symbol}) {c.Rate:0.####} per USD, {c.Regime}{(c.Anchor != "" ? " to " + c.Anchor : "")}, inflation {c.Inflation:0.#}%, export edge {c.Edge:+0.00;-0.00}. Use set_currency to devalue, peg, print, rename or join/leave the euro.";
    }
}
