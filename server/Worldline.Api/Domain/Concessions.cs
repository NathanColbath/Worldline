namespace Worldline.Api.Domain;

/// <summary>A foreign-owned resource operation (RGO): an investor pays to develop a province's mines, wells, plantations or
/// fisheries, the province produces more, and the investor takes a share of the extra output every month.</summary>
public sealed class Concession
{
    public string Id { get; set; } = "";
    public string Investor { get; set; } = "";
    public string Host { get; set; } = "";
    public string Province { get; set; } = "";
    public string Resource { get; set; } = "none";
    public string Name { get; set; } = "";
    /// <summary>Extraction levels this investor built (1-5).</summary>
    public int Level { get; set; }
    public double Invested { get; set; }
    /// <summary>Investor's cut of the extra output.</summary>
    public double Share { get; set; } = 0.5;
    public int StartTurn { get; set; }
    /// <summary>offered (waiting for the player's answer) | active | nationalised.</summary>
    public string Status { get; set; } = "active";
    public double Earned { get; set; }
    public double LastDividend { get; set; }
}

public static class Concessions
{
    public const int MaxLevel = 5;

    /// <summary>Output gained per extraction level: more where there is something worth digging up.</summary>
    public static double Boost(Province p) => p.Rgo * (p.Resource == "none" ? 0.03 : 0.07);

    public static string ResourceName(GameState g, string r) => r switch
    {
        "oil" => "oil", "gas" => "gas", "rare_earths" => "rare-earth", "uranium" => "uranium", "gold" => "gold", "silver" => "silver",
        "iron" => g.IsMedieval() ? "iron" : "iron ore", "coal" => "coal", "copper" => "copper", "grain" => g.IsMedieval() ? "grain" : "agribusiness",
        "timber" => "timber", "fish" => "fishing", "spices" => "spice", "silk" => "silk", _ => g.IsMedieval() ? "trading" : "industrial",
    };

    public static double LevelCost(GameState g, Province p) => Math.Round(Math.Max(g.IsMedieval() ? 0.002 : 0.3, p.Gdp * 0.08), g.IsMedieval() ? 4 : 2);

    private static string Title(GameState g, Nation investor, Province p) => g.IsMedieval()
        ? $"{investor.Name} {ResourceName(g, p.Resource)} charter at {p.Name}"
        : $"{investor.Name} {ResourceName(g, p.Resource)} concession in {p.Name}";

    /// <summary>Would an AI host sell this?</summary>
    public static bool Accepts(GameState g, Nation host, string investor)
    {
        if (g.AtWar(host.Code, investor)) return false;
        var op = g.Opinion(host.Code, investor);
        var wary = host.Government.Contains("communist", StringComparison.OrdinalIgnoreCase) || host.Government.Contains("revolution", StringComparison.OrdinalIgnoreCase)
            || host.Government.Contains("junta", StringComparison.OrdinalIgnoreCase);
        return op > (wary ? 30 : -15);
    }

    /// <summary>The investor's best pick in a host the caller did not name a province for.</summary>
    public static Province? PickSite(GameState g, string host, string investor) =>
        g.ProvincesOf(host).Where(p => p.Controller == host && p.Rgo < MaxLevel && !g.Concessions.Any(c => c.Province == p.Id && c.Status != "nationalised" && c.Investor != investor))
            .OrderByDescending(p => (p.Resource == "none" ? 0.4 : 1) * p.Gdp).FirstOrDefault();

    /// <summary>Investor buys (or expands) a concession. <paramref name="granted"/> means the host already agreed.</summary>
    public static string Buy(GameState g, Nation investor, Province? p, int levels, bool granted, Nation? host = null)
    {
        p ??= host != null ? PickSite(g, host.Code, investor.Code) : null;
        if (p == null) throw new ActionException("no province with room for a concession");
        host = g.Nations.GetValueOrDefault(p.Owner) ?? throw new ActionException($"{p.Name} has no owner");
        if (host.Code == investor.Code) throw new ActionException($"{p.Name} is {investor.Name}'s own: use invest with text extraction");
        if (p.Controller != host.Code) throw new ActionException($"{p.Name} is occupied");
        if (g.AtWar(investor.Code, host.Code)) throw new ActionException($"{investor.Name} is at war with {host.Name}");
        var other = g.Concessions.FirstOrDefault(c => c.Province == p.Id && c.Status != "nationalised" && c.Investor != investor.Code);
        if (other != null) throw new ActionException($"{p.Name}'s concession belongs to {g.Nations[other.Investor].Name}");
        levels = Math.Clamp(levels <= 0 ? 1 : levels, 1, MaxLevel);
        levels = Math.Min(levels, MaxLevel - p.Rgo);
        if (levels <= 0) throw new ActionException($"{p.Name} is fully developed already");
        var price = LevelCost(g, p) * levels;
        var c = g.Concessions.FirstOrDefault(x => x.Province == p.Id && x.Investor == investor.Code && x.Status == "active");
        var label = g.IsMedieval() ? "charter" : "concession";

        if (!granted && c == null)
        {
            if (host.Code == g.PlayerNation)
            {
                var offer = new Concession
                {
                    Id = $"C{g.NextConcessionId++}", Investor = investor.Code, Host = host.Code, Province = p.Id, Resource = p.Resource,
                    Name = Title(g, investor, p), Level = levels, Invested = price, StartTurn = g.Turn, Status = "offered",
                };
                g.Concessions.Add(offer);
                return $"{investor.Name} offers {Era.Money(g, price)} for a {label} on {p.Name}'s {ResourceName(g, p.Resource)}. Awaiting {host.Name}'s answer.";
            }
            if (!Accepts(g, host, investor.Code)) throw new ActionException($"{host.Name} will not sell a {label} to {investor.Name}");
        }
        Settle(g, investor, host, price);
        p.Rgo += levels;
        if (c == null)
        {
            c = new Concession { Id = $"C{g.NextConcessionId++}", Investor = investor.Code, Host = host.Code, Province = p.Id, Resource = p.Resource, Name = Title(g, investor, p), StartTurn = g.Turn };
            g.Concessions.Add(c);
        }
        c.Level += levels;
        c.Invested += price;
        g.AddOpinion(investor.Code, host.Code, 3);
        return $"{investor.Name} {(c.Level > levels ? "expands" : "opens")} the {c.Name} (level {c.Level}, {Era.Money(g, price)}): {p.Name}'s output rises {levels * (p.Resource == "none" ? 3 : 7)}%.";
    }

    /// <summary>The investor pays for the works; the host takes a signing fee.</summary>
    private static void Settle(GameState g, Nation investor, Nation host, double price)
    {
        investor.Treasury -= price;
        if (investor.Treasury < 0) { investor.Debt -= investor.Treasury; investor.Treasury = 0; }
        host.Treasury += price * 0.15;
    }

    public static string Answer(GameState g, Concession offer, bool accept)
    {
        var investor = g.Nations[offer.Investor];
        var host = g.Nations[offer.Host];
        g.Concessions.Remove(offer);
        if (!accept)
        {
            g.AddOpinion(offer.Investor, offer.Host, -4);
            return $"{host.Name} turns down {investor.Name}'s offer for {g.Provinces[offer.Province].Name}.";
        }
        return Buy(g, investor, g.Provinces[offer.Province], offer.Level, granted: true);
    }

    /// <summary>The host takes the operation over. The works stay; the investor's income stops.</summary>
    public static string Nationalise(GameState g, Nation host, string key, double compensation)
    {
        var c = g.Concessions.FirstOrDefault(x => x.Status == "active" && x.Host == host.Code
                    && (x.Id == key || string.Equals(g.Provinces[x.Province].Name, key, StringComparison.OrdinalIgnoreCase) || x.Province == key))
            ?? throw new ActionException($"no foreign concession '{key}' in {host.Name}");
        var investor = g.Nations[c.Investor];
        c.Status = "nationalised";
        var paid = Math.Clamp(compensation, 0, c.Invested);
        if (paid > 0) { host.Treasury -= paid; if (host.Treasury < 0) { host.Debt -= host.Treasury; host.Treasury = 0; } investor.Treasury += paid; }
        var share = c.Invested <= 0 ? 1 : 1 - paid / c.Invested;
        g.AddOpinion(host.Code, investor.Code, -(int)Math.Round(10 + 30 * share));
        host.Stability = Math.Min(100, host.Stability + 2);
        return $"{host.Name} nationalises the {c.Name}{(paid > 0 ? $", paying {Era.Money(g, paid)} in compensation" : " without compensation")}. {investor.Name} is {(share > 0.6 ? "furious" : "displeased")}.";
    }

    /// <summary>A nation builds extraction in its own province (invest text = extraction).</summary>
    public static string BuildOwn(GameState g, Nation n, Province p)
    {
        if (p.Owner != n.Code || p.Controller != n.Code) throw new ActionException($"{p.Name} is not held by {n.Name}");
        if (p.Rgo >= MaxLevel) throw new ActionException($"{p.Name}'s extraction is fully built");
        var cost = LevelCost(g, p);
        n.Treasury -= cost;
        if (n.Treasury < 0) { n.Debt -= n.Treasury; n.Treasury = 0; }
        p.Rgo++;
        return $"{n.Name} expands {ResourceName(g, p.Resource)} extraction in {p.Name} to level {p.Rgo} ({Era.Money(g, cost)}).";
    }

    /// <summary>Monthly dividends, plus concessions lost to conquest or war.</summary>
    public static void Run(GameState g, TurnReport report)
    {
        foreach (var c in g.Concessions.ToList())
        {
            if (!g.Provinces.TryGetValue(c.Province, out var p) || !g.Nations.TryGetValue(c.Investor, out var investor) || !investor.Alive) { g.Concessions.Remove(c); continue; }
            if (c.Status == "offered") { if (g.Turn - c.StartTurn > 3) g.Concessions.Remove(c); continue; }
            if (c.Status != "active") { if (g.Turn - c.StartTurn > 240) g.Concessions.Remove(c); continue; }
            if (p.Owner == c.Investor) { g.Concessions.Remove(c); continue; } // annexed: it is simply theirs now
            if (p.Owner != c.Host && g.Nations.TryGetValue(p.Owner, out var newHost))
            {
                // The new ruler honours the deal only if it gets on with the investor.
                if (g.Opinion(p.Owner, c.Investor) > 0 && !g.AtWar(p.Owner, c.Investor)) c.Host = p.Owner;
                else { c.Host = p.Owner; c.Status = "nationalised"; report.Events.Add(Seized(g, c, newHost, investor, "conquered the province and")); continue; }
            }
            if (g.AtWar(c.Host, c.Investor))
            {
                c.Status = "nationalised";
                report.Events.Add(Seized(g, c, g.Nations[c.Host], investor, "went to war with the owners and"));
                continue;
            }
            if (p.Controller != c.Host) { c.LastDividend = 0; continue; }
            var boost = Boost(p);
            var extra = p.Gdp * boost / (1 + boost) * Math.Min(1.0, (double)c.Level / Math.Max(1, p.Rgo));
            var div = Math.Round(extra / 12 * c.Share, g.IsMedieval() ? 6 : 4);
            investor.Treasury += div;
            c.Earned += div;
            c.LastDividend = div;
        }
    }

    private static WorldEvent Seized(GameState g, Concession c, Nation by, Nation investor, string how) => new()
    {
        Kind = "economy", Title = $"{by.Name} seizes the {c.Name}",
        Description = $"{by.Name} {how} took over the {ResourceName(g, c.Resource)} works {investor.Name} had built.",
        Province = c.Province, Location = c.Province, Nations = [by.Code, investor.Code], Source = "world", Day = 10,
    };

    public static string Digest(GameState g)
    {
        var p = g.PlayerNation;
        var parts = new List<string>();
        var mine = g.Concessions.Where(c => c.Status == "active" && c.Investor == p).Select(c => $"{c.Name} L{c.Level} {Era.Money(g, c.LastDividend)}/mo").ToList();
        var theirs = g.Concessions.Where(c => c.Status == "active" && c.Host == p).Select(c => $"{c.Name} L{c.Level}").ToList();
        var offers = g.Concessions.Where(c => c.Status == "offered" && c.Host == p).Select(c => $"{g.Nations[c.Investor].Name} wants {g.Provinces[c.Province].Name}").ToList();
        if (mine.Count > 0) parts.Add("Player concessions abroad: " + string.Join("; ", mine));
        if (theirs.Count > 0) parts.Add("Foreign concessions in player land: " + string.Join("; ", theirs));
        if (offers.Count > 0) parts.Add("Concession offers awaiting the player: " + string.Join("; ", offers));
        var top = g.Concessions.Where(c => c.Status == "active" && c.Investor != p && c.Host != p).GroupBy(c => c.Investor)
            .OrderByDescending(x => x.Sum(c => c.Level)).Take(4).Select(x => $"{g.Nations[x.Key].Name} in {string.Join("/", x.Select(c => g.Nations[c.Host].Name).Distinct().Take(4))}").ToList();
        if (top.Count > 0) parts.Add("Biggest foreign investors: " + string.Join("; ", top));
        return string.Join("\n", parts);
    }
}
