namespace Worldline.Api.Domain;

/// <summary>The world going about its own business: computer-run nations fight named campaigns, lend each other troops,
/// build bases and buy concessions, and their rivalries and friendships play out whether or not the player is involved.</summary>
public static partial class WorldDirector
{
    private static void Life(Ctx c)
    {
        Engine.Phase = "WorldDirector.Life.Operations"; Campaigns(c);
        Engine.Phase = "WorldDirector.Life.Expeditions"; Expeditions(c);
        Engine.Phase = "WorldDirector.Life.Basing"; Basing(c);
        Engine.Phase = "WorldDirector.Life.Investment"; Investment(c);
        Engine.Phase = "WorldDirector.Life.Incidents"; Incidents(c, c.Activity < 1 ? 3 : 6);
    }

    /// <summary>Nations at war launch named offensives and raids instead of only drifting toward the nearest objective.</summary>
    private static void Campaigns(Ctx c)
    {
        var g = c.G;
        foreach (var n in AiNations(g))
        {
            var enemies = g.Enemies(n.Code).ToHashSet();
            if (enemies.Count == 0) continue;
            var free = g.Armies.Where(a => a.Owner == n.Code && !Warfare.Committed(a) && a.Strength > (g.IsMedieval() ? 1.5 : 8)).OrderByDescending(a => a.Strength).ToList();
            if (free.Count == 0 || g.Operations.Count(o => o.Status == "active" && o.Owner == n.Code) >= 2) continue;
            var raid = g.IsMedieval() ? c.Chance(0.12) : c.Chance(0.03);
            if (!raid && (free.Count < 2 || !c.Chance(0.2))) continue;
            var lead = free[0];
            var dist = Engine.Distances(g, lead.Province, n.Code, raid ? 4 : 10);
            var target = dist.Keys.Select(id => g.Provinces[id]).Where(p => enemies.Contains(p.Controller))
                .OrderByDescending(p => (raid ? p.Gdp : p.Gdp + (p.IsCapital ? p.Gdp : 0)) / (1 + dist[p.Id])
                    - g.Armies.Where(x => x.Province == p.Id && g.AtWar(x.Owner, n.Code)).Sum(x => x.Strength) * 0.5)
                .FirstOrDefault();
            if (target == null) continue;
            var group = raid ? free.Take(1) : free.Take(Math.Min(3, free.Count));
            c.Do(new WorldAction { Type = "launch_operation", Actor = n.Code, Army = string.Join(",", group.Select(a => a.Id)), Province = target.Id, Text = raid ? "raid" : "offensive" });
        }
    }

    /// <summary>Friends of nations at war send them troops; the player's friends may send theirs to the player.</summary>
    private static void Expeditions(Ctx c)
    {
        var g = c.G;
        var atWar = g.Nations.Values.Where(n => n.Alive && g.Enemies(n.Code).Any()).ToList();
        if (atWar.Count == 0) return;
        foreach (var n in AiNations(g).Where(n => !g.Enemies(n.Code).Any()))
        {
            if (!c.Chance(0.035)) continue;
            var friend = atWar.Where(w => w.Code != n.Code && (g.Allied(n.Code, w.Code) || g.Opinion(n.Code, w.Code) > 45)
                    && !g.Enemies(w.Code).Any(e => g.Allied(n.Code, e) || g.Opinion(n.Code, e) > 20)
                    && !g.Armies.Any(a => a.LentBy == n.Code && a.Owner == w.Code))
                .OrderByDescending(w => g.Opinion(n.Code, w.Code) + (g.Allied(n.Code, w.Code) ? 40 : 0)).FirstOrDefault();
            if (friend == null) continue;
            var pool = g.Armies.Where(a => a.Owner == n.Code && a.LentBy == null).Sum(a => a.Strength);
            var amount = Math.Round(Math.Min(pool * (0.1 + c.Rng.NextDouble() * 0.12), g.IsMedieval() ? 5 : 40), 1);
            if (amount < (g.IsMedieval() ? 1 : 5)) continue;
            if (c.Do(new WorldAction { Type = "send_troops", Actor = n.Code, Target = friend.Code, Amount = amount }))
                c.Event("military",
                    friend.Code == g.PlayerNation ? $"{n.Name} sends {amount:0}k troops to fight at your side" : $"{n.Name} sends {amount:0}k troops to aid {friend.Name}",
                    g.IsMedieval()
                        ? $"Banners of {n.Name} were seen on the road: a contingent riding to serve {friend.Name} in its war, at {n.Name}'s expense."
                        : $"{n.Name} announced an expeditionary force for {friend.Name}'s war. The troops serve under {friend.Name}'s command while {n.Name} pays for them.",
                    friend.CapitalProvince, n.Code, friend.Code);
        }
    }

    /// <summary>Strong nations spread basing networks among their allies and clients.</summary>
    private static void Basing(Ctx c)
    {
        var g = c.G;
        var powers = AiNations(g).OrderByDescending(n => Power(g, n.Code)).Take(g.IsMedieval() ? 12 : 10).ToList();
        foreach (var n in powers)
        {
            if (!c.Chance(0.05) || n.Treasury < (g.IsMedieval() ? 0.05 : 3)) continue;
            if (g.Bases.Count(b => b.Owner == n.Code && b.Host != n.Code) >= (g.IsMedieval() ? 3 : 8)) continue;
            var host = g.Nations.Values.Where(h => h.Alive && h.Code != n.Code && !g.HasBase(n.Code, h.Code) && !g.AtWar(n.Code, h.Code)
                    && (g.Allied(n.Code, h.Code) || g.Opinion(h.Code, n.Code) > 35))
                .OrderByDescending(h => g.Opinion(h.Code, n.Code) + (g.Allied(n.Code, h.Code) ? 30 : 0) + c.Rng.Next(30)).FirstOrDefault();
            if (host == null) continue;
            var kind = g.IsMedieval() ? (c.Rng.NextDouble() < 0.5 ? "naval" : "land") : c.Pick(new[] { "land", "naval", "air" });
            if (!c.Do(new WorldAction { Type = "establish_base", Actor = n.Code, Target = host.Code, Text = kind })) continue;
            var label = Warfare.BaseLabel(g, kind);
            c.Event("military",
                host.Code == g.PlayerNation ? $"{n.Name} asks to open a {label} in your country" : $"{n.Name} opens a {label} in {host.Name}",
                host.Code == g.PlayerNation
                    ? $"{n.Name}'s envoy formally requested basing rights. Answer from the Military tab (or let it lapse in three months)."
                    : $"The deal extends {n.Name}'s reach: its forces can now be supplied and stationed in {host.Name}, which collects rent.",
                g.Bases.LastOrDefault(b => b.Owner == n.Code)?.Province, n.Code, host.Code);
        }
    }

    /// <summary>Rich nations buy mines, oilfields and plantations abroad; resentful hosts sometimes take them back.</summary>
    private static void Investment(Ctx c)
    {
        var g = c.G;
        var rich = AiNations(g).Where(n => n.Treasury > (g.IsMedieval() ? 0.05 : 5)).OrderByDescending(n => n.Treasury).Take(15).ToList();
        foreach (var n in rich)
        {
            if (!c.Chance(0.07)) continue;
            var host = g.Nations.Values.Where(h => h.Alive && h.Code != n.Code && !g.AtWar(n.Code, h.Code) && g.Opinion(h.Code, n.Code) > -10
                    && Engine.GdpPerCapita(h) < Engine.GdpPerCapita(n))
                .Select(h => (h, site: Concessions.PickSite(g, h.Code, n.Code)))
                .Where(x => x.site != null && x.site.Resource != "none" && Concessions.LevelCost(g, x.site) < n.Treasury * 0.4)
                .OrderByDescending(x => x.site!.Gdp * (1 + g.Opinion(x.h.Code, n.Code) / 100.0) * (0.5 + c.Rng.NextDouble()))
                .FirstOrDefault();
            if (host.h == null) continue;
            var levels = c.Rng.Next(1, 3);
            if (!c.Do(new WorldAction { Type = "buy_concession", Actor = n.Code, Province = host.site!.Id, Amount = levels })) continue;
            var what = Concessions.ResourceName(g, host.site.Resource);
            if (host.h.Code == g.PlayerNation)
                c.Event("economy", $"{n.Name} offers to develop {host.site.Name}'s {what}",
                    $"{n.Name} wants a concession on {host.site.Name}: it pays for the works and a signing fee, then takes half the extra output. Answer from the Trade tab.",
                    host.site.Id, n.Code, host.h.Code);
            else if (c.Chance(0.5))
                c.Event("economy", g.IsMedieval() ? $"{n.Name}'s merchants buy a charter in {host.h.Name}" : $"{n.Name} buys into {host.h.Name}'s {what}",
                    g.IsMedieval() ? $"Bankers and merchants of {n.Name} paid for the right to work {host.site.Name}'s {what}."
                        : $"State-backed firms from {n.Name} won a concession on {host.site.Name}'s {what}, deepening {n.Name}'s stake in {host.h.Name}.",
                    host.site.Id, n.Code, host.h.Code);
        }

        foreach (var con in g.Concessions.Where(x => x.Status == "active" && x.Host != g.PlayerNation).ToList())
        {
            var host = g.Nations[con.Host];
            var angry = g.Opinion(con.Host, con.Investor) < -30 || !Concessions.Accepts(g, host, con.Investor);
            if (!c.Chance(angry ? 0.04 : 0.002)) continue;
            var pay = angry ? 0 : Math.Round(con.Invested * 0.5, g.IsMedieval() ? 4 : 2);
            if (c.Do(new WorldAction { Type = "nationalize", Actor = host.Code, Text = con.Id, Amount = pay }))
                c.Event("economy", $"{host.Name} nationalises the {con.Name}",
                    pay > 0 ? $"{host.Name} bought out {g.Nations[con.Investor].Name}'s stake, paying half what was invested."
                        : $"{host.Name} seized the works without compensation. {g.Nations[con.Investor].Name} calls it theft.",
                    con.Province, host.Code, con.Investor);
        }
    }

    // ------------------------------------------------------------------ incidents between other nations

    private static Nation PickWeighted(Ctx c, List<Nation> pool)
    {
        var w = pool.Select(n => Math.Sqrt(Math.Max(0.0001, n.Gdp)) + 0.2).ToList();
        var r = c.Rng.NextDouble() * w.Sum();
        for (var i = 0; i < pool.Count; i++) { r -= w[i]; if (r <= 0) return pool[i]; }
        return pool[^1];
    }

    private static void Incidents(Ctx c, int count)
    {
        var g = c.G;
        var pool = AiNations(g);
        if (pool.Count < 2) return;
        for (var i = 0; i < count; i++)
        {
            var n = PickWeighted(c, pool);
            if (!c.Busy.Add(n.Code)) continue;
            var neighbours = LandNeighbours(g, n.Code).Where(x => x != g.PlayerNation && g.Nations.TryGetValue(x, out var y) && y.Alive).ToList();
            var rival = neighbours.Where(x => g.Opinion(n.Code, x) < -25 && !g.AtWar(n.Code, x)).OrderBy(x => g.Opinion(n.Code, x)).FirstOrDefault();
            var friend = AiNations(g).Where(x => x.Code != n.Code && g.Opinion(n.Code, x.Code) > 35).OrderByDescending(x => g.Opinion(n.Code, x.Code) + c.Rng.Next(25)).FirstOrDefault();
            var ally = g.Treaties.Where(t => t.Type == "alliance" && (t.A == n.Code || t.B == n.Code)).Select(t => t.A == n.Code ? t.B : t.A)
                .FirstOrDefault(x => x != g.PlayerNation);
            var roll = c.Rng.Next(10);
            if (roll < 3 && rival != null) Clash(c, n, g.Nations[rival]);
            else if (roll < 4 && rival != null) TradeWar(c, n, g.Nations[rival]);
            else if (roll < 5 && friend != null) Summit(c, n, friend);
            else if (roll < 6 && ally != null && g.Nations.TryGetValue(ally, out var al) && al.Alive) Exercises(c, n, al);
            else Domestic(c, n);
        }
    }

    private static void Clash(Ctx c, Nation a, Nation b)
    {
        var g = c.G;
        var border = g.ProvincesOf(a.Code).FirstOrDefault(p => p.Neighbors.Any(id => g.Provinces[id].Owner == b.Code));
        double Bleed(Nation n)
        {
            var army = g.Armies.Where(x => x.Owner == n.Code).OrderByDescending(x => x.Strength).FirstOrDefault();
            if (army == null) return 0;
            var lost = Math.Round(Math.Min(army.Strength * 0.03, g.IsMedieval() ? 0.4 : 1.5) * (0.4 + c.Rng.NextDouble()), 1);
            army.Strength = Math.Max(0.5, army.Strength - lost);
            return lost;
        }
        var la = Bleed(a); var lb = Bleed(b);
        g.AddOpinion(a.Code, b.Code, -6);
        a.WarSupport = Math.Min(100, a.WarSupport + 3); b.WarSupport = Math.Min(100, b.WarSupport + 3);
        if (border != null) border.Unrest = Math.Min(100, border.Unrest + 4);
        var killed = (la + lb) * 1000 * (0.05 + c.Rng.NextDouble() * 0.1);
        c.Event("military",
            g.IsMedieval() ? $"Border raiders of {a.Name} and {b.Name} cross swords" : $"Deadly clash on the {a.Name}–{b.Name} border",
            g.IsMedieval()
                ? $"Men of {a.Name} and {b.Name} burned each other's villages along the march. Some {killed:0} lie dead and both courts cry outrage."
                : $"Troops of {a.Name} and {b.Name} exchanged fire at a disputed border post; about {killed:0} were killed. Each side blames the other.",
            border?.Id, a.Code, b.Code);
    }

    private static void TradeWar(Ctx c, Nation a, Nation b)
    {
        var g = c.G;
        foreach (var (x, y) in new[] { (a, b), (b, a) })
            c.Do(new WorldAction { Type = "effect", Actor = x.Code, Target = "growth", Amount = -0.25, Army = "6", Text = $"trade war with {y.Name} from:{y.Code}" });
        g.AddOpinion(a.Code, b.Code, -8);
        c.Event("economy",
            g.IsMedieval() ? $"{a.Name} seizes {b.Name}'s merchant ships" : $"Trade war: {a.Name} and {b.Name} trade tariffs",
            g.IsMedieval()
                ? $"Cargoes of {b.Name} were impounded in {a.Name}'s harbours; {b.Name} answered in kind. Merchants on both sides are ruined."
                : $"{a.Name} slapped punitive tariffs on {b.Name}'s goods and {b.Name} retaliated within days. Both economies will feel it for months.",
            Cap(g, a), a.Code, b.Code);
    }

    private static void Summit(Ctx c, Nation a, Nation b)
    {
        var g = c.G;
        g.AddOpinion(a.Code, b.Code, 5);
        var signed = "";
        if (!g.HasTreaty("trade", a.Code, b.Code) && c.Chance(0.4) && c.Do(new WorldAction { Type = "trade_deal", Actor = a.Code, Target = b.Code, Amount = 0.6 }))
            signed = " and signed a trade agreement";
        else if (c.Chance(0.25) && c.Do(new WorldAction { Type = "invest_abroad", Actor = a.Code, Target = b.Code, Amount = Math.Round(Math.Max(g.IsMedieval() ? 0.002 : 0.2, a.Gdp * 0.002), g.IsMedieval() ? 4 : 1) }))
            signed = " and announced new investment";
        c.Event("diplomacy",
            g.IsMedieval() ? $"{a.Leader} feasts {b.Name}'s envoys" : $"{a.Name}–{b.Name} summit",
            g.IsMedieval()
                ? $"{a.Name} received {b.Name}'s embassy with tournaments and gifts{signed}."
                : $"Leaders of {a.Name} and {b.Name} met to deepen ties{signed}.",
            Cap(g, a), a.Code, b.Code);
    }

    private static void Exercises(Ctx c, Nation a, Nation b)
    {
        var g = c.G;
        foreach (var n in new[] { a, b })
            if (g.Armies.Where(x => x.Owner == n.Code).OrderByDescending(x => x.Strength).FirstOrDefault() is { } army)
                army.Experience = Math.Min(100, army.Experience + 3);
        g.AddOpinion(a.Code, b.Code, 3);
        foreach (var e in AiNations(g).Where(x => x.Code != b.Code && g.Opinion(x.Code, a.Code) < -40).Take(3)) g.AddOpinion(e.Code, a.Code, -2);
        c.Event("military",
            g.IsMedieval() ? $"{a.Name} and {b.Name} hold a great muster" : $"{a.Name} and {b.Name} stage joint war games",
            g.IsMedieval() ? $"The hosts of {a.Name} and {b.Name} drilled together in a show of the alliance's strength."
                : $"Thousands of troops from {a.Name} and {b.Name} rehearsed a joint defence. Their rivals called it a provocation.",
            Cap(g, a), a.Code, b.Code);
    }

    private static void Domestic(Ctx c, Nation n)
    {
        var g = c.G;
        var cap = Cap(g, n);
        var roll = c.Rng.Next(6);
        if (g.IsMedieval())
        {
            switch (roll)
            {
                case 0:
                    n.Stability = Math.Min(100, n.Stability + 2);
                    c.Event("politics", $"A great tournament in {n.Name}", $"Knights from across the land jousted before {n.Leader}; the nobility is pleased, the treasury lighter.", cap, n.Code);
                    n.Treasury = Math.Max(0, n.Treasury - n.Gdp * 0.002);
                    return;
                case 1:
                    if (g.ProvincesOf(n.Code).OrderBy(_ => c.Rng.Next()).FirstOrDefault() is { } p)
                    {
                        c.Do(new WorldAction { Type = "effect", Actor = n.Code, Province = p.Id, Target = "devastation", Amount = 8, Text = "robber barons" });
                        c.Event("disaster", $"Robber barons plague {p.Name}", $"Masterless men-at-arms hold the roads of {p.Name} to ransom. {n.Leader} has not yet moved against them.", p.Id, n.Code);
                    }
                    return;
                case 2:
                    c.Do(new WorldAction { Type = "effect", Actor = n.Code, Target = "growth", Amount = 0.3, Army = "6", Text = "a good harvest and busy fairs" });
                    c.Event("economy", $"Fat years in {n.Name}", "Full granaries and crowded fairs: the merchants of the realm are growing rich.", cap, n.Code);
                    return;
                case 3:
                    if (g.ProvincesOf(n.Code).OrderByDescending(p => p.Population).FirstOrDefault() is { } town)
                    {
                        c.Do(new WorldAction { Type = "effect", Actor = n.Code, Province = town.Id, Target = "unrest", Amount = 6, Text = "a heretic preacher" });
                        c.Event("religion", $"Heresy spreads in {town.Name}", $"A wandering preacher draws crowds in {town.Name}, denouncing the clergy. The bishop demands fire.", town.Id, n.Code);
                    }
                    return;
                case 4:
                    n.Stability = Math.Max(0, n.Stability - 3);
                    c.Event("politics", $"Feud among {n.Name}'s great lords", $"Two of {n.Name}'s mightiest houses are at each other's throats over land and precedence; {n.Leader} cannot keep the peace at court.", cap, n.Code);
                    return;
                default:
                    c.Do(new WorldAction { Type = "effect", Actor = n.Code, Target = "prestige", Amount = 3, Text = "a famous pilgrimage" });
                    c.Event("religion", $"{n.Leader} goes on pilgrimage", $"The ruler of {n.Name} set out for a holy shrine with a great retinue, to the admiration of Christendom and Islam alike.", cap, n.Code);
                    return;
            }
        }
        switch (roll)
        {
            case 0:
                c.Do(new WorldAction { Type = "effect", Actor = n.Code, Target = "growth", Amount = -0.3, Army = "3", Text = "general strike" });
                n.Stability = Math.Max(0, n.Stability - 2);
                c.Event("politics", $"General strike paralyses {n.Name}", $"Unions walked out across {n.Name} over wages and prices. Ports and railways are idle.", cap, n.Code);
                return;
            case 1:
                var minister = g.Characters.Where(x => x.Nation == n.Code && x.Alive && x.Active && x.Role is "finance" or "foreign" or "defence" or "intelligence").OrderBy(_ => c.Rng.Next()).FirstOrDefault();
                if (minister == null) goto default;
                Characters.Retire(g, minister, "Resigned in a corruption scandal");
                Characters.Ensure(g);
                n.Stability = Math.Max(0, n.Stability - 2);
                c.Event("politics", $"{n.Name}'s {minister.Title} resigns in disgrace", $"{minister.Name} quit after leaked documents showed payments from contractors. {n.Leader}'s government is shaken.", cap, n.Code);
                return;
            case 2:
                c.Do(new WorldAction { Type = "effect", Actor = n.Code, Target = "growth", Amount = 0.4, Army = "6", Text = "investment boom" });
                c.Event("economy", $"Boom times in {n.Name}", $"A rush of investment and record exports has {n.Name}'s economy running hot.", cap, n.Code);
                return;
            case 3:
                c.Do(new WorldAction { Type = "effect", Actor = n.Code, Target = "research", Amount = 4, Text = "a laboratory breakthrough" });
                c.Event("technology", $"Breakthrough in {n.Name}'s laboratories", $"Researchers in {n.Name} announced a result that could leapfrog their rivals.", cap, n.Code);
                return;
            case 4:
                n.Stability = Math.Min(100, n.Stability + 2);
                c.Event("politics", $"{n.Name} celebrates", $"A national triumph in sport and culture lifted the mood across {n.Name}.", cap, n.Code);
                return;
            default:
                c.Do(new WorldAction { Type = "effect", Actor = n.Code, Target = "stability", Amount = -3, Text = "mass protests" });
                c.Event("politics", $"Mass protests in {n.Name}", $"Hundreds of thousands marched against {n.Leader}'s government. Police and protesters clashed into the night.", cap, n.Code);
                return;
        }
    }
}
