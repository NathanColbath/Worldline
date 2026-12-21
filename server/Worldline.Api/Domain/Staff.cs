using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Worldline.Api.Domain;

/// <summary>
/// The player's own military staff in conversation: the Chief of Staff (and other officers) report from the same
/// picture as the High Command briefings and turn the player's spoken instructions into orders to confirm.
/// </summary>
public static class Staff
{
    /// <summary>Orders an officer may put on the table. Nothing nuclear, nothing diplomatic.</summary>
    public static readonly HashSet<string> OrderTypes =
    [
        "move_army", "recruit", "disband", "assign_commander", "set_command", "invest", "fleet_mission", "move_fleet", "refit_fleet",
        "squadron_mission", "rebase_squadron", "build_squadron", "build_ship", "air_strike", "missile_strike", "buy_air", "raid_group", "counter_terror",
    ];

    public static bool IsStaff(GameState g, Character c) =>
        c.Nation == g.PlayerNation && c.Role is "chief_of_staff" or "defence" or "admiral" or "general" or "intelligence";

    /// <summary>The picture the officer reasons from: briefings, forces and the fronts, with ids for orders.</summary>
    public static string Context(GameState g)
    {
        var me = g.Nations[g.PlayerNation];
        var sb = new StringBuilder();
        sb.AppendLine("## Staff briefings");
        foreach (var b in HighCommand.Brief(g).Take(14))
            sb.AppendLine($"- [{b.Area}/{b.Level}] {b.Title}: {b.Text}{(b.Suggest != null ? $" (suggested order: {b.Suggest})" : "")}");
        sb.AppendLine();
        sb.AppendLine($"High command runs: army {(me.Command.Army ? "yes" : "no")}, navy {(me.Command.Navy ? "yes" : "no")}, air {(me.Command.Air ? "yes" : "no")}; posture {me.Command.Posture}. Manpower available {me.Manpower:0}k. Treasury {Era.Money(me.Era, me.Treasury)}.");
        sb.AppendLine("## Our armies (id | name | location id/name | troops k | supply | target)");
        foreach (var a in g.Armies.Where(a => a.Owner == me.Code))
            sb.AppendLine($"- {a.Id} | {a.Name} | {a.Province}/{g.Provinces[a.Province].Name} | {a.Strength:0} | {a.SupplyState} | {(a.Target != null ? g.Provinces[a.Target].Name : "-")}");
        var enemies = g.Enemies(me.Code).ToHashSet();
        var front = g.Provinces.Values.Where(p => (enemies.Contains(p.Controller) || p.Owner == me.Code && p.Controller != me.Code)
                                                  && p.Neighbors.Any(id => g.Provinces.TryGetValue(id, out var q) && q.Controller == me.Code)).Take(30).ToList();
        if (front.Count > 0)
        {
            sb.AppendLine("## Enemy-held provinces on our front (id | name | holder | enemy troops k)");
            foreach (var p in front)
                sb.AppendLine($"- {p.Id} | {p.Name} | {p.Controller} | {g.Armies.Where(a => a.Province == p.Id && enemies.Contains(a.Owner)).Sum(a => a.Strength):0}");
        }
        var border = g.ProvincesOf(me.Code).Where(p => p.Controller == me.Code && p.Neighbors.Any(id => g.Provinces.TryGetValue(id, out var q) && q.Controller != me.Code)).Take(20);
        sb.AppendLine("## Our border provinces (id | name | fort)");
        foreach (var p in border) sb.AppendLine($"- {p.Id} | {p.Name} | {p.Fort}");
        var fleets = g.Fleets.Where(f => f.Owner == me.Code).ToList();
        if (fleets.Count > 0) sb.AppendLine("## Fleets: " + string.Join("; ", fleets.Select(f => $"{f.Id} {f.Name} in {Navy.ZoneName(f.Zone)} ({f.Groups.Sum(x => x.Count)} ships, {f.Mission})")));
        var sq = g.Squadrons.Where(s => s.Owner == me.Code).ToList();
        if (sq.Count > 0) sb.AppendLine("## Squadrons: " + string.Join("; ", sq.Take(16).Select(s => $"{s.Id} {s.Name} at {g.Provinces[s.Base].Name} ({s.Mission}, {s.Readiness:P0})")));
        return sb.ToString();
    }

    public const string OrdersHelp = """
        - orders: concrete orders the player gave or agreed to, ready to carry out once confirmed. Only include an order when
          the player asks for it or accepts your recommendation. Each has type (one of: move_army, recruit, disband,
          assign_commander, set_command, invest, fleet_mission, move_fleet, refit_fleet, squadron_mission, rebase_squadron,
          build_squadron, build_ship, air_strike, missile_strike, buy_air, raid_group, counter_terror), and the fields it needs,
          using exact ids from the lists: army (army, fleet or squadron id), province (province id), target, text, amount,
          and summary (a short line like "1st Army to Kharkiv"). Examples: move_army {army, province}; recruit {province, amount
          thousand troops, text unit type}; set_command {text army|navy|air|posture, target on|off|defensive|balanced|aggressive};
          invest {province, text depot|fort, amount}; air_strike {province, text industry|army|depot|infrastructure}.
          Use "" or 0 for fields an order does not need.
        """;

    public static readonly Dictionary<string, object> OrderSchema = new()
    {
        ["type"] = "array",
        ["items"] = new Dictionary<string, object>
        {
            ["type"] = "object",
            ["properties"] = new Dictionary<string, object>
            {
                ["type"] = new { type = "string", @enum = OrderTypes.ToArray() },
                ["army"] = new { type = "string" }, ["province"] = new { type = "string" }, ["target"] = new { type = "string" },
                ["text"] = new { type = "string" }, ["amount"] = new { type = "number" }, ["summary"] = new { type = "string" },
            },
            ["required"] = new[] { "type", "army", "province", "target", "text", "amount", "summary" },
            ["additionalProperties"] = false,
        },
    };

    // ---------------- offline voice ----------------

    public static (string Text, List<(WorldAction Order, string Summary)> Orders) Offline(GameState g, Character c, string message, Random rng)
    {
        var m = message.ToLowerInvariant();
        var me = g.Nations[g.PlayerNation];
        var orders = new List<(WorldAction, string)>();
        var briefs = HighCommand.Brief(g);
        bool Has(params string[] w) => w.Any(m.Contains);

        // Delegation and posture.
        if (Has("take over", "run the war", "you command", "handle the", "take charge", "take command"))
        {
            var areas = Has("navy", "fleet") ? ["navy"] : Has("air") ? ["air"] : Has("everything", "all forces", "whole war", "the war") ? new[] { "army", "navy", "air" } : ["army"];
            foreach (var a in areas) orders.Add((new WorldAction { Type = "set_command", Text = a, Target = "on" }, $"High command takes the {a}"));
        }
        if (Has("hand back", "i'll command", "i will command", "stand down the high command", "give me control"))
            foreach (var a in new[] { "army", "navy", "air" }) orders.Add((new WorldAction { Type = "set_command", Text = a, Target = "off" }, $"Hand the {a} back"));
        if (Has("aggressive", "offensive", "attack everywhere", "all-out", "all out"))
            orders.Add((new WorldAction { Type = "set_command", Text = "posture", Target = "aggressive" }, "Posture: aggressive"));
        else if (Has("defensive", "hold the line", "dig in", "defend"))
            orders.Add((new WorldAction { Type = "set_command", Text = "posture", Target = "defensive" }, "Posture: defensive"));

        // "send the 1st Army to Kharkiv"
        var army = g.Armies.Where(a => a.Owner == me.Code).OrderByDescending(a => a.Name.Length).FirstOrDefault(a => m.Contains(a.Name.ToLowerInvariant()));
        if (army != null && Has("send", "move", "march", "attack", "advance", "take", "to "))
        {
            var target = g.Provinces.Values.Where(p => p.Name.Length > 3 && m.Contains(p.Name.ToLowerInvariant()))
                .OrderByDescending(p => p.Name.Length).ThenBy(p => p.Controller == me.Code ? 1 : 0).FirstOrDefault();
            if (target != null) orders.Add((new WorldAction { Type = "move_army", Army = army.Id, Province = target.Id }, $"{army.Name} to {target.Name}"));
        }

        // "raise 50k troops"
        var num = Regex.Match(m, @"(\d{1,4})\s*(k|thousand)");
        if (Has("raise", "recruit", "mobilise", "mobilize", "more troops", "reinforce"))
        {
            var amount = num.Success ? double.Parse(num.Groups[1].Value, CultureInfo.InvariantCulture) : Math.Round(Math.Min(me.Manpower * 0.25, 50));
            var site = briefs.Select(b => b.Suggest).FirstOrDefault(s => s?.Type == "recruit")?.Province
                       ?? g.ProvincesOf(me.Code).Where(p => p.Controller == me.Code).OrderByDescending(p => p.Neighbors.Count(id => g.Enemies(me.Code).Contains(g.Provinces[id].Controller))).ThenByDescending(p => p.IsCapital).First().Id;
            var type = Has("armour", "armor", "tank") ? "armour" : Has("artillery") ? "artillery" : Has("mechan") ? "mechanized" : "infantry";
            orders.Add((new WorldAction { Type = "recruit", Province = site, Amount = amount, Text = type }, $"Raise {amount:0}k {type} at {g.Provinces[site].Name}"));
        }

        // "do what you recommend"
        if (Has("do it", "carry out", "your recommendation", "what you recommend", "your advice", "make it so", "approved", "go ahead"))
            foreach (var b in briefs.Where(b => b.Suggest != null).Take(3))
                orders.Add((b.Suggest!, b.SuggestLabel));

        string text;
        if (orders.Count > 0)
            text = rng.NextDouble() < 0.5 ? "Understood. I have drawn up the orders; confirm and they go out at once." : "Very good. The orders are ready for your signature.";
        else
        {
            var area = Has("navy", "fleet", "sea") ? "navy" : Has("air", "squadron", "jets") ? "air" : Has("spy", "intel", "enemy strength", "how many") ? "intel" : "army";
            var pick = briefs.Where(b => b.Area == area || area == "army" && b.Area == "strategic").OrderBy(b => b.Level switch { "danger" => 0, "warn" => 1, "info" => 2, _ => 3 }).Take(3).ToList();
            if (pick.Count == 0) pick = briefs.Take(3).ToList();
            text = string.Join(" ", pick.Select(b => $"{b.Title}. {b.Text}"));
            var advice = pick.FirstOrDefault(b => b.Suggest != null);
            if (advice != null) text += $" My recommendation: {advice.SuggestLabel.ToLowerInvariant()}. Say the word and I'll issue it.";
            if (pick.Count == 0) text = "All quiet, sir. The forces are ready.";
        }
        return (text, orders);
    }

    /// <summary>Puts an order on the table for the player to confirm.</summary>
    public static Deal? Propose(GameState g, Conversation conv, Character c, WorldAction order, string summary)
    {
        if (!IsStaff(g, c) || !OrderTypes.Contains(order.Type)) return null;
        order.Actor = g.PlayerNation;
        if (conv.Deals.Any(d => d.Status == "offered" && d.Type == "order" && d.Order?.ToString() == order.ToString())) return null;
        var d = new Deal
        {
            Id = $"{conv.Id}-D{conv.Deals.Count + 1}", Turn = g.Turn, Type = "order", Giver = g.PlayerNation, Receiver = g.PlayerNation,
            Summary = string.IsNullOrWhiteSpace(summary) ? order.ToString() : summary.Trim(), Order = order,
        };
        conv.Deals.Add(d);
        return d;
    }
}
