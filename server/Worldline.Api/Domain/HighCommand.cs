namespace Worldline.Api.Domain;

/// <summary>What the player has delegated to the high command, and what it has done with it.</summary>
public sealed class CommandState
{
    public bool Army { get; set; }
    public bool Navy { get; set; }
    public bool Air { get; set; }
    /// <summary>defensive | balanced | aggressive</summary>
    public string Posture { get; set; } = "balanced";
    public List<CommandLog> Log { get; set; } = [];
}

public sealed class CommandLog
{
    public int Turn { get; set; }
    public string Date { get; set; } = "";
    public string Area { get; set; } = "";
    public string Officer { get; set; } = "";
    public string Text { get; set; } = "";
}

public sealed class Briefing
{
    public string Area { get; set; } = "";
    public string Officer { get; set; } = "";
    public string OfficerId { get; set; } = "";
    /// <summary>good | info | warn | danger</summary>
    public string Level { get; set; } = "info";
    public string Title { get; set; } = "";
    public string Text { get; set; } = "";
    /// <summary>Optional suggested order for a one-click button.</summary>
    public WorldAction? Suggest { get; set; }
    public string SuggestLabel { get; set; } = "";
    public string Province { get; set; } = "";
}

public static class HighCommand
{
    /// <summary>Does the computer run this nation's forces in this area? Always for AI nations; for the player only if delegated.</summary>
    public static bool Controls(GameState g, string nation, string area)
    {
        if (nation != g.PlayerNation) return true;
        if (!g.Nations.TryGetValue(nation, out var n)) return false;
        return area switch { "army" => n.Command.Army, "navy" => n.Command.Navy, "air" => n.Command.Air, _ => false };
    }

    public static string Set(GameState g, Nation n, string area, string value)
    {
        area = area.Trim().ToLowerInvariant();
        value = value.Trim().ToLowerInvariant();
        var on = value is "on" or "true" or "1" or "yes";
        switch (area)
        {
            case "army": n.Command.Army = on; break;
            case "navy": n.Command.Navy = on; break;
            case "air": n.Command.Air = on; break;
            case "posture":
                if (value is not ("defensive" or "balanced" or "aggressive")) throw new ActionException("posture must be defensive, balanced or aggressive");
                n.Command.Posture = value;
                Log(g, n, "command", $"Posture set to {value}.");
                return $"High command posture: {value}.";
            default: throw new ActionException("area must be army, navy, air or posture");
        }
        Log(g, n, area, on ? $"Took over the {area}." : $"Handed the {area} back to the government.");
        return on ? $"High command now runs the {area}." : $"You now command the {area} directly.";
    }

    public static void Log(GameState g, Nation n, string area, string text)
    {
        var officer = area switch
        {
            "navy" => Characters.Holder(g, n.Code, "admiral"),
            "air" => Characters.Holder(g, n.Code, "defence"),
            _ => Characters.Holder(g, n.Code, "chief_of_staff"),
        };
        n.Command.Log.Add(new CommandLog { Turn = g.Turn, Date = g.DateLabel, Area = area, Officer = officer?.Name ?? "High command", Text = text });
        if (n.Command.Log.Count > 80) n.Command.Log.RemoveAt(0);
    }

    // ---------------- briefings ----------------

    public static List<Briefing> Brief(GameState g)
    {
        var me = g.Nations[g.PlayerNation];
        var code = me.Code;
        var list = new List<Briefing>();
        var cos = Characters.Holder(g, code, "chief_of_staff");
        var adm = Characters.Holder(g, code, "admiral");
        var air = Characters.Holder(g, code, "defence");
        var spy = Characters.Holder(g, code, "intelligence");
        Briefing B(string area, Character? who, string level, string title, string text) =>
            new() { Area = area, Officer = who != null ? $"{who.Title} {who.Name}" : "Staff", OfficerId = who?.Id ?? "", Level = level, Title = title, Text = text };

        var enemies = g.Enemies(code).Select(e => g.Nations[e]).ToList();
        var myTroops = g.ArmyStrength(code);

        // ---- Army: fronts
        foreach (var e in enemies)
        {
            var war = g.WarBetween(code, e.Code)!;
            var score = war.Attackers.Contains(code) ? war.WarScore : -war.WarScore;
            var ours = g.Armies.Where(a => a.Owner == code && Adjacent(g, a.Province, e.Code)).Sum(a => a.Strength);
            var theirs = g.Armies.Where(a => a.Owner == e.Code && Adjacent(g, a.Province, code)).Sum(a => a.Strength);
            var taken = g.Provinces.Values.Count(p => p.Owner == e.Code && p.Controller == code);
            var lost = g.Provinces.Values.Count(p => p.Owner == code && p.Controller == e.Code);
            var ratio = theirs <= 0 ? 9 : ours / theirs;
            var level = ratio < 0.7 ? "danger" : ratio < 1.1 ? "warn" : "good";
            var b = B("army", cos, level, $"Front with {e.Name}: {ours:0}k vs {theirs:0}k",
                $"War score {score:0}. We hold {taken} of their provinces; they hold {lost} of ours. " +
                (ratio < 0.7 ? "We are badly outnumbered on this front and must reinforce or fall back to fortified lines."
                    : ratio < 1.1 ? "The front is evenly matched. A concentrated push could break it, or bleed us."
                    : "We have the advantage here. Now is the time to press an offensive."));
            if (ratio < 1 && me.Manpower > 20)
            {
                var where = g.ProvincesOf(code).Where(p => p.Controller == code && Adjacent(g, p.Id, e.Code)).OrderByDescending(p => p.Fort).FirstOrDefault();
                if (where != null) { b.Suggest = new WorldAction { Type = "recruit", Province = where.Id, Amount = Math.Round(Math.Min(me.Manpower * 0.3, Math.Max(20, theirs - ours)), 0), Text = "infantry" }; b.SuggestLabel = $"Raise {b.Suggest.Amount:0}k at {where.Name}"; b.Province = where.Id; }
            }
            list.Add(b);
        }
        if (enemies.Count == 0)
        {
            var threats = g.Nations.Values.Where(n => n.Alive && n.Code != code && g.Opinion(code, n.Code) < -40 && Diplomacy.IsNeighbour(g, code, n.Code))
                .Select(n => (N: n, Near: g.Armies.Where(a => a.Owner == n.Code && Adjacent(g, a.Province, code)).Sum(a => a.Strength))).Where(x => x.Near > 0).OrderByDescending(x => x.Near).Take(3).ToList();
            foreach (var t in threats)
                list.Add(B("army", cos, t.Near > myTroops * 0.6 ? "warn" : "info", $"{t.N.Name} has {t.Near:0}k troops on our border",
                    $"Relations are hostile ({g.Opinion(code, t.N.Code)}). Our whole army is {myTroops:0}k. {(t.Near > myTroops * 0.6 ? "If they attack we would struggle; consider fortifying the border." : "We can hold them for now.")}"));
            if (threats.Count == 0) list.Add(B("army", cos, "good", "No immediate land threats", $"The army stands at {myTroops:0}k troops with {me.Manpower:0}k reservists available."));
        }
        var starving = g.Armies.Where(a => a.Owner == code && (a.SupplyState is "low" or "cut off" || a.Encircled)).ToList();
        foreach (var a in starving)
        {
            var depotSite = g.Provinces[a.Province].Neighbors.Select(id => g.Provinces[id]).Where(p => p.Controller == code).OrderByDescending(p => g.SupplyMap.GetValueOrDefault(p.Id)).FirstOrDefault();
            var b = B("army", cos, "danger", $"{a.Name} is {(a.Encircled ? "encircled" : "short of supply")}", $"Lost {a.Attrition:0.#}k men last month in {g.Provinces[a.Province].Name}. A depot nearby or a withdrawal would save it.");
            if (depotSite != null && depotSite.Depot < 3) { b.Suggest = new WorldAction { Type = "invest", Province = depotSite.Id, Text = "depot", Amount = 2 }; b.SuggestLabel = $"Depot at {depotSite.Name}"; b.Province = depotSite.Id; }
            list.Add(b);
        }
        var idle = g.Armies.Where(a => a.Owner == code && a.Target == null && enemies.Count > 0 && !g.Provinces[a.Province].Neighbors.Any(id => enemies.Any(e => g.Provinces[id].Controller == e.Code))).ToList();
        if (idle.Count > 0 && !me.Command.Army)
            list.Add(B("army", cos, "info", $"{idle.Count} armies are idle behind the lines", "Hand the army to high command, or send them forward from the Military tab."));

        // ---- Navy
        var zones = g.Fleets.Where(f => f.Owner == code).Select(f => f.Zone).Distinct().ToList();
        foreach (var z in zones)
        {
            var ours = Navy.ControlIn(g, code, z);
            var hostile = g.Fleets.Where(f => f.Zone == z && f.Owner != code && (g.AtWar(f.Owner, code) || g.Opinion(code, f.Owner) < -40)).GroupBy(f => f.Owner)
                .Select(x => (N: g.Nations[x.Key], P: x.Sum(f => Navy.FleetPower(g, f).Control))).OrderByDescending(x => x.P).FirstOrDefault();
            if (hostile.N == null) { list.Add(B("navy", adm, "good", $"We control the {Navy.ZoneName(z)}", $"No hostile fleets contest it. Our strength there: {ours:0}.")); continue; }
            var r = ours / Math.Max(1, hostile.P);
            list.Add(B("navy", adm, r < 0.8 ? "danger" : r < 1.2 ? "warn" : "good", $"{Navy.ZoneName(z)}: us {ours:0} vs {hostile.N.Name} {hostile.P:0}",
                r < 0.8 ? $"{hostile.N.Name} outguns us here. We should avoid battle, raid with submarines, or reinforce."
                : r < 1.2 ? "Control of these waters is contested." : "We have command of the sea here."));
        }
        var (blocked, raided) = Navy.Interdicted(g, code);
        blocked.IntersectWith(me.Trade.Basins);
        raided.IntersectWith(me.Trade.Basins);
        foreach (var z in blocked) list.Add(B("navy", adm, "danger", $"Enemy blockade in the {Navy.ZoneName(z)}", "Our trade through these waters has stopped. Escorts or a decisive battle could lift it."));
        foreach (var z in raided) list.Add(B("navy", adm, "warn", $"Submarine raids in the {Navy.ZoneName(z)}", "Shipping losses are raising our trade costs. Anti-submarine escorts would help."));
        foreach (var f in g.Fleets.Where(f => f.Owner == code && f.Groups.Any(x => x.Health < 0.7)))
        {
            var b = B("navy", adm, "warn", $"The {f.Name} needs repairs", "Several ships are badly damaged and will fight poorly.");
            b.Suggest = new WorldAction { Type = "refit_fleet", Army = f.Id }; b.SuggestLabel = "Refit";
            list.Add(b);
        }
        if (zones.Count == 0) list.Add(B("navy", adm, "info", "We have no navy at sea", "Shipyards on our coast can build one. See the Navy section."));

        // ---- Air
        foreach (var e in enemies)
        {
            var mine = AirUnits.AirPower(g, me); var theirs = AirUnits.AirPower(g, e);
            list.Add(B("air", air, me.Air.Edge > 1.03 ? "good" : me.Air.Edge < 0.97 ? "danger" : "warn", $"Air war with {e.Name}: {(me.Air.Edge > 1.03 ? "we hold the skies" : me.Air.Edge < 0.97 ? "they hold the skies" : "contested")}",
                $"Our fighter strength {mine:0} against theirs {theirs:0}; their air defence {e.Air.AirDefense:0}/100. Combat bonus for our troops: {(me.Air.Edge - 1) * 100:+0;-0;0}%."));
            var target = g.Provinces.Values.Where(p => p.Controller == e.Code).OrderBy(p => g.ProvincesOf(code).Min(q => Trade.Dist(q.Lat, q.Lon, p.Lat, p.Lon))).FirstOrDefault();
            if (target != null && AirUnits.InRange(g, me, target, true).Count == 0 && g.Squadrons.Any(s => s.Owner == code && s.Mission == "strike"))
                list.Add(B("air", air, "warn", $"Our strike squadrons cannot reach {e.Name}", "Rebase them to an airbase nearer the front, or switch missions."));
        }
        var tired = g.Squadrons.Where(s => s.Owner == code && s.Readiness < 0.5).ToList();
        if (tired.Count > 0) list.Add(B("air", air, "warn", $"{tired.Count} squadrons below half readiness", "Rotate them to reserve for a month to recover aircraft and crews."));
        if (me.Air.Missiles < 3 && enemies.Count > 0)
        {
            var b = B("air", air, "warn", "Missile stocks are low", $"{me.Air.Missiles:0} salvos left.");
            b.Suggest = new WorldAction { Type = "buy_air", Text = "missiles", Amount = 4 }; b.SuggestLabel = "Order 4 salvos";
            list.Add(b);
        }
        if (enemies.Count == 0 && tired.Count == 0) list.Add(B("air", air, "good", "Air force ready", $"{g.Squadrons.Count(s => s.Owner == code)} squadrons, air defence {me.Air.AirDefense:0}/100, {me.Air.Missiles:0} missile salvos."));

        // ---- Intelligence: estimates are as good as our networks
        foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Code != code && (g.AtWar(code, n.Code) || g.Opinion(code, n.Code) < -40)).OrderByDescending(n => g.ArmyStrength(n.Code)).Take(4))
        {
            var net = me.Intel.Networks.GetValueOrDefault(n.Code);
            var err = Math.Max(0.05, 0.5 - net / 200);
            var t = g.ArmyStrength(n.Code);
            var rnd = new Random(g.Turn * 31 + n.Code.GetHashCode());
            var est = t * (1 + (rnd.NextDouble() * 2 - 1) * err);
            var ships = g.Fleets.Where(f => f.Owner == n.Code).Sum(f => f.Groups.Sum(x => x.Count));
            list.Add(B("intel", spy, net < 20 ? "warn" : "info", $"{n.Name}: about {est:0}k troops (\u00b1{err * 100:0}%)",
                $"{ships} warships, roughly {AirUnits.AirPower(g, n) * (1 + (rnd.NextDouble() - 0.5) * err):0} fighter strength, {(n.Air.Warheads > 0 ? $"{n.Air.Warheads} nuclear warheads" : "no nuclear weapons")}. " +
                (net < 20 ? "Our network there is thin; treat these figures with caution." : $"Network strength {net:0}.")));
        }

        // ---- Counter-terrorism
        foreach (var t in g.TerrorGroups.Where(t => !t.Destroyed && t.Targets.Contains(code) && t.Strength > 15).OrderByDescending(t => t.Strength).Take(3))
        {
            var b = B("intel", spy, t.Strength > 45 ? "danger" : "warn", $"Threat: the {t.Name} (strength {t.Strength:0})",
                $"A {Terrorism.Kind(t)} group based in {g.Nations[t.Base].Name}; {t.Attacks} attacks so far. Our counter-terrorism capability is {me.CounterTerror:0}/100.");
            b.Suggest = new WorldAction { Type = "raid_group", Text = t.Id }; b.SuggestLabel = t.Base == code ? "Raid them" : "Strike their base";
            list.Add(b);
        }

        // ---- Strategic
        if (enemies.Any(e => e.Air.Warheads > 0))
            list.Add(B("strategic", cos, "danger", "We are at war with a nuclear power", "Any strike on their homeland risks escalation. Keep objectives limited."));
        return list;
    }

    private static bool Adjacent(GameState g, string provinceId, string nation) =>
        g.Provinces.TryGetValue(provinceId, out var p) && (p.Controller == nation || p.Neighbors.Any(id => g.Provinces.TryGetValue(id, out var q) && q.Controller == nation));
}
