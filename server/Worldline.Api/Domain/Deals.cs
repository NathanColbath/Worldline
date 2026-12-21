namespace Worldline.Api.Domain;

/// <summary>
/// Agreements between nations that move real money, know-how and weapons: loans, foreign investment,
/// technology sharing and arms sales. Used by the game master, by talks and by the world director.
/// </summary>
public static class Deals
{
    public static string Lend(GameState g, Nation lender, Nation borrower, double amount, string terms, int drawMonths = 0)
    {
        if (lender.Code == borrower.Code) throw new ActionException("a nation cannot lend to itself");
        if (amount <= 0) throw new ActionException("loan amount required");
        amount = Math.Round(Math.Min(amount, Math.Max(lender.Gdp * 0.1 * Realism.Scale(g), 0.0001)), 6);
        var medieval = g.IsMedieval();
        var rate = medieval ? 0.1 : 0.05;
        var months = 24;
        // Terms such as "36 months at 8%" may set the length and rate.
        foreach (var w in terms.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var t = w.Trim(',', '.', ';', '(', ')');
            if (t.EndsWith('%') && double.TryParse(t[..^1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var r)) rate = Math.Clamp(r / 100, 0, 0.5);
        }
        var m = System.Text.RegularExpressions.Regex.Match(terms, @"(\d+)\s*(month|year)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (m.Success) months = int.Parse(m.Groups[1].Value) * (m.Groups[2].Value.StartsWith("y", StringComparison.OrdinalIgnoreCase) ? 12 : 1);
        months = Math.Clamp(months, 3, 240);
        var monthlyRate = rate / 12;
        var instalment = monthlyRate == 0 ? amount / months : amount * monthlyRate / (1 - Math.Pow(1 + monthlyRate, -months));
        drawMonths = Math.Clamp(drawMonths, 0, 60);
        if (drawMonths > 1)
        {
            // A credit line: the money arrives in monthly tranches; repayment starts once it is all drawn.
            var tranche = amount / drawMonths;
            lender.Treasury -= tranche;
            borrower.Treasury += tranche;
            g.Modifiers.Add(new Modifier { Nation = borrower.Code, Stat = "treasury", Amount = tranche, From = lender.Code,
                Reason = $"credit line from {lender.Name}", MonthsLeft = drawMonths - 1, StartTurn = g.Turn });
        }
        else
        {
            lender.Treasury -= amount;
            borrower.Treasury += amount;
        }
        g.Loans.Add(new Loan
        {
            Id = $"L{g.NextLoanId++}", Lender = lender.Code, Borrower = borrower.Code, Principal = amount, Rate = rate,
            Months = months, MonthsLeft = months, Instalment = Math.Round(instalment, 7), StartTurn = g.Turn, Terms = terms.Trim(),
            DrawMonths = drawMonths > 1 ? drawMonths : 0,
        });
        g.AddOpinion(lender.Code, borrower.Code, 4);
        return drawMonths > 1
            ? $"{lender.Name} opened a {Era.Money(g, amount)} credit line for {borrower.Name}: {Era.Money(g, amount / drawMonths)} a month for {drawMonths} months, then repaid at {rate:P0} over {months} months ({Era.Money(g, instalment)} a month)."
            : $"{lender.Name} lent {Era.Money(g, amount)} to {borrower.Name} at {rate:P0} a year over {months} months ({Era.Money(g, instalment)} a month).";
    }

    /// <summary>Collects each loan's monthly instalment. A borrower that cannot pay goes into debt; one that refuses must be told to by the game master.</summary>
    public static void ServiceLoans(GameState g, TurnReport report)
    {
        foreach (var l in g.Loans.ToList())
        {
            if (!g.Nations.TryGetValue(l.Lender, out var lender) || !g.Nations.TryGetValue(l.Borrower, out var b) || !b.Alive)
            {
                g.Loans.Remove(l);
                continue;
            }
            if (g.AtWar(l.Lender, l.Borrower))
            {
                // War cancels the debt in practice.
                report.Applied.Add($"{b.Name} stopped paying its loan from {lender.Name} because of the war.");
                g.Loans.Remove(l);
                continue;
            }
            if (l.DrawMonths > 0) { l.DrawMonths--; continue; }
            b.Treasury -= l.Instalment;
            if (lender.Alive) lender.Treasury += l.Instalment;
            if (--l.MonthsLeft <= 0)
            {
                g.Loans.Remove(l);
                if (l.Lender == g.PlayerNation || l.Borrower == g.PlayerNation)
                    report.Applied.Add($"{b.Name} has repaid its loan from {lender.Name} in full.");
            }
        }
    }

    public static string Repudiate(GameState g, Nation borrower, Nation lender)
    {
        var n = g.Loans.RemoveAll(l => l.Borrower == borrower.Code && l.Lender == lender.Code);
        if (n == 0) throw new ActionException($"{borrower.Name} owes {lender.Name} nothing");
        g.AddOpinion(borrower.Code, lender.Code, -30);
        borrower.Stability = Math.Clamp(borrower.Stability - 2, 0, 100);
        return $"{borrower.Name} repudiated its debts to {lender.Name}.";
    }

    public static readonly string[] Stats =
    [
        "treasury", "debt", "economy", "growth", "stability", "war_support", "manpower", "quality", "research", "opinion",
        "unrest", "development", "devastation", "population", "legitimacy", "prestige", "tariff",
    ];

    /// <summary>
    /// The game master's catch-all: changes any stat of a nation (or province) once, or every month for a while.
    /// target = stat, amount = change, text = reason, army = months to repeat (0 = once), province for province stats.
    /// For money flows, target nation pays: use "treasury" with a.Army months and the payer in a.Text after "from:".
    /// </summary>
    public static string Effect(GameState g, Nation? actor, WorldAction a)
    {
        var stat = a.Target.Trim().ToLowerInvariant().Replace(' ', '_');
        if (!Stats.Contains(stat)) throw new ActionException($"unknown stat '{a.Target}' (use one of: {string.Join(", ", Stats)})");
        var reason = a.Text;
        var from = "";
        var m = System.Text.RegularExpressions.Regex.Match(reason, @"from:\s*([A-Za-z]{2,4})");
        if (m.Success) { from = m.Groups[1].Value.ToUpperInvariant(); reason = reason.Remove(m.Index, m.Length).Trim(' ', ',', ';', '-'); }
        var province = g.FindProvince(a.Province);
        if (stat is "unrest" or "development" or "devastation" && province == null) throw new ActionException($"{stat} needs a province");
        if (actor == null && province == null) throw new ActionException("effect needs an actor nation or a province");
        if (from != "" && !g.Nations.ContainsKey(from)) throw new ActionException($"unknown payer '{from}'");
        var months = int.TryParse(a.Army.Trim(), out var mo) ? Math.Clamp(mo, 0, 240) : 0;
        var code = actor?.Code ?? province!.Owner;
        var once = Apply(g, code, province?.Id ?? "", stat, a.Amount, from);
        if (months > 1)
        {
            g.Modifiers.Add(new Modifier { Nation = code, Province = province?.Id ?? "", Stat = stat, Amount = a.Amount, From = from, Reason = reason, MonthsLeft = months - 1, StartTurn = g.Turn });
            return $"{once} Repeats monthly for {months} months{(reason != "" ? $": {reason}" : "")}.";
        }
        return reason != "" ? $"{once} ({reason})" : once;
    }

    /// <summary>Runs every ongoing effect once a month.</summary>
    public static void RunModifiers(GameState g, TurnReport report)
    {
        foreach (var x in g.Modifiers.ToList())
        {
            if (!g.Nations.TryGetValue(x.Nation, out var n) || !n.Alive || (x.From != "" && g.AtWar(x.From, x.Nation)))
            {
                g.Modifiers.Remove(x);
                continue;
            }
            try { Apply(g, x.Nation, x.Province, x.Stat, x.Amount, x.From); }
            catch (ActionException) { g.Modifiers.Remove(x); continue; }
            if (--x.MonthsLeft <= 0)
            {
                g.Modifiers.Remove(x);
                if (x.Nation == g.PlayerNation || x.From == g.PlayerNation) report.Applied.Add($"Ended: {x.Reason} ({n.Name}).");
            }
        }
    }

    private static string Apply(GameState g, string code, string provinceId, string stat, double amount, string from)
    {
        var n = g.Nations.GetValueOrDefault(code);
        var p = provinceId == "" ? null : g.Provinces.GetValueOrDefault(provinceId);
        var s = Realism.Scale(g);
        var name = n?.Name ?? p?.Name ?? code;
        double Lim(double v, double max) => Math.Clamp(v, -max * s, max * s);
        if (n == null && stat is not ("unrest" or "development" or "devastation" or "population")) throw new ActionException("no such nation");
        switch (stat)
        {
            case "treasury":
            {
                var v = Lim(amount, Math.Max(n!.Gdp * 0.05, 0.0001));
                n.Treasury += v;
                if (from != "" && g.Nations.TryGetValue(from, out var payer)) payer.Treasury -= v;
                return $"{name} treasury {(v >= 0 ? "+" : "")}{Era.Money(g, v)}{(from != "" ? $" from {g.Nations[from].Name}" : "")}.";
            }
            case "debt":
            {
                var v = Lim(amount, Math.Max(n!.Gdp * 0.1, 0.0001));
                n.Debt = Math.Max(0, n.Debt + v);
                return $"{name} debt {(v >= 0 ? "+" : "")}{Era.Money(g, v)}.";
            }
            case "economy": { var v = Lim(amount, 5); n!.Productivity *= 1 + v / 100; return $"{name} output {v:+0.##;-0.##}%."; }
            case "growth": { var v = Lim(amount, 1); n!.Productivity *= 1 + v / 100 / 12; return $"{name} growth {v:+0.##;-0.##} pts a year."; }
            case "stability": { var v = Lim(amount, 10); n!.Stability = Math.Clamp(n.Stability + v, 0, 100); return $"{name} stability {v:+0;-0}."; }
            case "war_support": { var v = Lim(amount, 15); n!.WarSupport = Math.Clamp(n.WarSupport + v, 0, 100); return $"{name} war support {v:+0;-0}."; }
            case "manpower": { var v = Lim(amount, Math.Max(10, n!.ManpowerCap * 0.2)); n.Manpower = Math.Max(0, n.Manpower + v); return $"{name} manpower {v:+0.#;-0.#}k."; }
            case "quality": { var v = Lim(amount, 0.1); n!.MilitaryQuality = Math.Round(Math.Max(0.2, n.MilitaryQuality + v), 3); return $"{name} military quality {v:+0.###;-0.###}."; }
            case "research": { var v = Lim(amount, Math.Max(20, n!.Research.Rate * 12)); n.Research.Points = Math.Max(0, n.Research.Points + v); return $"{name} research {v:+0.#;-0.#}."; }
            case "opinion":
            {
                if (from == "") throw new ActionException("opinion needs the other nation as from:CODE");
                var v = (int)Lim(amount, 15);
                g.AddOpinion(code, from, v);
                return $"Relations {name}–{g.Nations[from].Name} {v:+0;-0}.";
            }
            case "tariff": { var v = Lim(amount, 0.1); n!.Trade.Tariff = Math.Clamp(n.Trade.Tariff + v, 0, 0.6); return $"{name} tariff {v:+0.##;-0.##}."; }
            case "legitimacy": { var v = Lim(amount, 15); n!.Realm.Legitimacy = Math.Clamp(n.Realm.Legitimacy + v, 0, 100); return $"{name} legitimacy {v:+0;-0}."; }
            case "prestige": { var v = Lim(amount, 20); n!.Realm.Prestige = Math.Clamp(n.Realm.Prestige + v, -100, 100); return $"{name} prestige {v:+0;-0}."; }
            case "population":
            {
                var v = Lim(amount, 5) / 100;
                var where = p != null ? [p] : g.ProvincesOf(code).ToList();
                foreach (var x in where) x.Population = Math.Max(0, Math.Round(x.Population * (1 + v), 4));
                return $"{name} population {v * 100:+0.#;-0.#}%.";
            }
            case "unrest": { var v = Lim(amount, 30); p!.Unrest = Math.Clamp(p.Unrest + v, 0, 100); return $"Unrest in {p.Name} {v:+0;-0}."; }
            case "development": { var v = Lim(amount, 2); p!.Development = Math.Max(0, Math.Round(p.Development + v, 2)); return $"{p.Name} development {v:+0.##;-0.##}."; }
            default: { var v = Lim(amount, 40); p!.Devastation = Math.Clamp(p.Devastation + v, 0, 100); return $"{p.Name} devastation {v:+0;-0}."; }
        }
    }

    public static string InvestAbroad(GameState g, Nation investor, Nation host, double amount, Province? where)
    {
        if (investor.Code == host.Code) throw new ActionException("use invest for projects at home");
        if (amount <= 0) throw new ActionException("investment amount required");
        amount = Math.Round(Math.Min(amount, Math.Max(investor.Gdp * 0.05 * Realism.Scale(g), 0.0001)), 6);
        investor.Treasury -= amount;
        // Each 1% of the host's yearly output invested lifts its productivity about 0.5%.
        var lift = Math.Min(0.05 * Realism.Scale(g), amount / Math.Max(host.Gdp, 1e-6) * 0.5);
        host.Productivity *= 1 + lift;
        if (where != null && where.Owner == host.Code) where.Development = Math.Round(where.Development + Math.Min(1, amount / Math.Max(host.Gdp, 1e-6) * 20), 2);
        g.AddOpinion(investor.Code, host.Code, 5);
        // Investors earn something back: their companies' profits follow the money home as trade.
        var deal = g.Treaties.FirstOrDefault(t => t.Type == "trade" && ((t.A == investor.Code && t.B == host.Code) || (t.A == host.Code && t.B == investor.Code)));
        if (deal != null) deal.Value = Math.Min(2, deal.Value + 0.1);
        return $"{investor.Name} invested {Era.Money(g, amount)} in {host.Name}{(where != null ? $" ({where.Name})" : "")}: {host.Name}'s output +{lift * 100:0.##}%.";
    }

    public static string ShareTech(GameState g, Nation giver, Nation receiver, double months, string field)
    {
        if (giver.Code == receiver.Code) throw new ActionException("a nation cannot share technology with itself");
        months = Math.Clamp(months <= 0 ? 6 : months, 1, 24 * Realism.Scale(g));
        var gain = Math.Max(giver.Research.Rate, 0.5) * months * 0.5;
        receiver.Research.Points += gain;
        var known = Tech.For(g.Era).FirstOrDefault(t => giver.Research.Done.Contains(t.Id) && !receiver.Research.Done.Contains(t.Id)
            && (field == "" || t.Name.Contains(field, StringComparison.OrdinalIgnoreCase) || t.Branch.Contains(field, StringComparison.OrdinalIgnoreCase)));
        var extra = "";
        if (known != null && known.Requires.All(receiver.Research.Done.Contains))
        {
            receiver.Research.Done.Add(known.Id);
            extra = $" {receiver.Name} gains {known.Name}.";
        }
        g.AddOpinion(giver.Code, receiver.Code, 6);
        return $"{giver.Name} shared {(field == "" ? "technology" : field)} with {receiver.Name} (+{gain:0.#} research).{extra}";
    }

    public static string ArmsSale(GameState g, Nation seller, Nation buyer, double amount, string what)
    {
        if (seller.Code == buyer.Code) throw new ActionException("a nation cannot sell arms to itself");
        if (amount <= 0) throw new ActionException("sale amount required");
        amount = Math.Round(Math.Min(amount, Math.Max(buyer.Gdp * 0.05 * Realism.Scale(g), 0.0001)), 6);
        buyer.Treasury -= amount;
        seller.Treasury += amount;
        var boost = Math.Min(0.06 * Realism.Scale(g), amount / Math.Max(buyer.Gdp, 1e-6) * 1.5);
        buyer.MilitaryQuality = Math.Round(buyer.MilitaryQuality * (1 + boost), 3);
        bool Has(params string[] w) => w.Any(x => what.Contains(x, StringComparison.OrdinalIgnoreCase));
        if (!g.IsMedieval())
        {
            if (Has("air defen", "missile defen", "sam")) buyer.Air.AirDefense = Math.Min(100, buyer.Air.AirDefense + amount * 2);
            else if (Has("missile")) buyer.Air.Missiles += Math.Round(amount / 2, 1);
            else if (Has("drone")) buyer.Air.Drones += Math.Round(amount / 3, 1);
            else if (Has("jet", "fighter", "aircraft", "air")) buyer.Air.Fighters += Math.Round(amount / 4, 1);
        }
        g.AddOpinion(seller.Code, buyer.Code, 5);
        return $"{seller.Name} sold {(what == "" ? "arms" : what)} to {buyer.Name} for {Era.Money(g, amount)}: {buyer.Name}'s forces +{boost * 100:0.#}% quality.";
    }
}
