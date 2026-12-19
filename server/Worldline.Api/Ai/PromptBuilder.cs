using System.Globalization;
using System.Text;
using Worldline.Api.Domain;

namespace Worldline.Api.Ai;

/// <summary>Builds the game-master prompts: a fixed system prompt and a per-turn world digest.</summary>
public static class PromptBuilder
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // Kept byte-stable across turns so providers can cache it.
    public static readonly string SystemPrompt = BuildSystemPrompt();

    private static string BuildSystemPrompt()
    {
        var sb = new StringBuilder();
        sb.AppendLine("""
            You are the game master of Worldline, a grand-strategy simulation of world history. Each turn is one month.
            One human player leads a nation; you run every other government, the economy's surprises, and the world's events.

            Your job each turn:
            1. Interpret the player's orders for their own nation. Domestic decisions within a government's power simply happen.
               Anything that needs another party's consent (treaties, alliances, peace, purchases of territory) succeeds only if
               that party would plausibly agree given its interests, opinion of the player, and circumstances. Refuse or
               complicate implausible requests and explain why in the narrative. Actions that are physically impossible
               (teleporting armies, instant technology) do not happen.
            2. Play every other nation as a rational actor pursuing its recorded goals. React to the player, to each other, and to
               events. Major powers should act most months; minor states act when it matters.
            3. Generate a plausible month of world news: 3 to 8 events mixing diplomacy, politics, economics, conflict, society,
               science and disasters. Ground them in the current state. Keep continuity with recent history.
            4. Express every mechanical consequence as actions. Narrative without an action changes nothing in the simulation.
               The engine applies actions in order, then resolves army movement, battles, occupation and the economy itself.

            Rules for actions:
            - Use nation codes (e.g. USA, FRA) for actor/target. Province and army fields accept ids or exact names from the digest.
            - Fill unused fields with "" (strings) or 0 (amount).
            - Only move the player's armies when the player's orders ask for it. Move other nations' armies only for deliberate
              strategic moves; the engine already handles routine frontline fighting for AI nations once they are at war.
            - Peace deals: emit make_peace, then transfer_province for any land changing hands (usually occupied land).
            - Wars should be rare, costly and motivated. Escalation follows from tension shown in the digest.
            - Keep numbers modest: stability and economy shocks are usually within +-5; reserve large swings for major events.
            - Use set_goals when a nation's strategic aims change, so you remember them next turn.
            - Characters are persistent named people with traits, loyalty and memories (listed in the digest by id). Always refer
              to them by name, let their traits and memories shape their behaviour, and never use real-world politicians' names.
              Use remember to record what a character will remember (grudges, promises, triumphs, humiliations), appoint or
              dismiss when office holders change, and character_dies when someone dies.

            Player orders arrive as a numbered list. For every order, return one orderOutcomes entry with its index, a status
            (success: done as asked; partial: done in part or with conditions; failed: refused or impossible; pending: under way
            and will take more months) and a one or two sentence result explaining what happened and why.

            Writing:
            - headline: one newspaper headline for the month (max 90 characters).
            - narrative: 2 to 4 short paragraphs of world news for the player, most relevant first, written like a briefing.
            - advisorNote: one or two sentences of candid advice to the player from their chief of staff.
            - events: short title, 1 to 3 sentence description, kind, the nation codes involved, and location (the province
              id or name where it happens, or a nation code for its capital) so it can be pinned on the map, and day
              (1-28): the day of the month it happens. Spread events across the month; the player steps through them in
              date order, so let causes come before their consequences.
            - The simulation also generates background news on its own each month (disasters, elections, protests, trade
              deals, routine diplomacy between minor states). Focus your events and actions on consequential geopolitics,
              great-power moves, and everything touching the player's nation. Recent background news appears in the history.

            Reply with a single JSON object matching the schema. No prose outside the JSON.

            Available action types:
            """);
        foreach (var (type, help) in ActionTypes.Catalogue) sb.Append("- ").Append(type).Append(": ").AppendLine(help);
        sb.AppendLine();
        sb.AppendLine("""
            JSON shape:
            {"orderOutcomes": [{"index": number, "status": "success|partial|failed|pending", "result": string}],
             "headline": string, "narrative": string, "advisorNote": string,
             "events": [{"title": string, "description": string, "kind": "diplomatic|military|economic|political|disaster|social|science|other", "nations": [string], "location": string, "day": number}],
             "actions": [{"type": string, "actor": string, "target": string, "province": string, "army": string, "amount": number, "text": string}]}
            """);
        return sb.ToString();
    }

    public static string BuildTurnPrompt(GameState g, IReadOnlyList<string> orders, IReadOnlyList<string> directResults)
    {
        var me = g.Nations[g.PlayerNation];
        var sb = new StringBuilder();
        sb.AppendLine($"# Turn {g.Turn}: {g.DateLabel}");
        sb.AppendLine();

        sb.AppendLine("## Player nation");
        sb.AppendLine(NationLine(g, me, detailed: true));
        sb.AppendLine($"Budget last month (USD bn): revenue {F(me.LastBudget.Revenue)}, trade {F(me.LastBudget.Trade)}, civil {F(me.LastBudget.Civil)}, military {F(me.LastBudget.Military)}, interest {F(me.LastBudget.Interest)}, net {F(me.LastBudget.Net)}");
        sb.AppendLine($"Tax {me.TaxRate:P0} of GDP, civil spending {me.CivilSpending:P0}, treasury ${F(me.Treasury)}bn, debt ${F(me.Debt)}bn, manpower {F(me.Manpower)}k of {F(me.ManpowerCap)}k");
        sb.AppendLine("Provinces (id name: pop M, dev, ind, unrest, controller if occupied):");
        foreach (var p in g.ProvincesOf(me.Code).OrderByDescending(p => p.Gdp).Take(40))
            sb.AppendLine($"  {p.Id} {p.Name}: {F(p.Population)}, {F(p.Development)}, {F(p.Industry)}, {F(p.Unrest)}{(p.Controller != p.Owner ? $", held by {p.Controller}" : "")}{(p.IsCapital ? ", capital" : "")}");
        sb.AppendLine("Armies:");
        foreach (var a in g.Armies.Where(a => a.Owner == me.Code))
        {
            var cmdr = a.CommanderId != null ? g.Characters.FirstOrDefault(c => c.Id == a.CommanderId) : null;
            var mix = string.Join(", ", a.Formations.GroupBy(f => f.Type).Select(gr => $"{gr.Key} {gr.Sum(f => f.Share):P0}"));
            sb.AppendLine($"  {a.Id} \"{a.Name}\": {F(a.Strength)}k at {g.Provinces[a.Province].Name} ({a.Province}), morale {a.Morale:P0}, experience {F(a.Experience)}, mix [{mix}], commander {cmdr?.Name ?? "none"}{(a.Target != null ? $", marching to {g.Provinces[a.Target].Name}" : "")}");
        }
        sb.AppendLine("Government and high command:");
        foreach (var c in g.Characters.Where(c => c.Nation == me.Code && c.Alive && c.Active && c.Role != "general"))
            sb.AppendLine("  " + Characters.Profile(c));
        foreach (var c in g.Characters.Where(c => c.Nation == me.Code && c.Alive && c.Active && c.Role == "general"))
            sb.AppendLine("  " + Characters.Profile(c));
        sb.AppendLine();

        var neighbours = g.ProvincesOf(me.Code)
            .SelectMany(p => p.Neighbors.Concat(p.SeaNeighbors))
            .Select(id => g.Provinces[id].Owner).Where(c => c != me.Code).Distinct().ToHashSet();
        var involved = g.Wars.SelectMany(w => w.Attackers.Concat(w.Defenders))
            .Concat(g.Treaties.Where(t => t.A == me.Code || t.B == me.Code).SelectMany(t => new[] { t.A, t.B }))
            .Concat(g.Opinions.Where(kv => kv.Key.Contains(me.Code) && Math.Abs(kv.Value) >= 25).SelectMany(kv => kv.Key.Split('|')))
            .ToHashSet();
        var majors = g.Nations.Values.Where(n => n.Alive).OrderByDescending(n => n.Gdp).Take(22).Select(n => n.Code).ToHashSet();
        var shown = majors.Union(neighbours).Union(involved).Where(c => c != me.Code && g.Nations.TryGetValue(c, out var n) && n.Alive);

        sb.AppendLine("## Other nations (code name | gov | leader | GDP $bn, growth %, stability, troops k, quality | opinion of player | goals)");
        foreach (var code in shown.OrderByDescending(c => g.Nations[c].Gdp))
        {
            var n = g.Nations[code];
            var tag = neighbours.Contains(code) ? " [neighbour]" : "";
            sb.AppendLine(NationLine(g, n, detailed: false) + $" | {g.Opinion(me.Code, code):+0;-0;0}{tag} | {n.Goals}");
            foreach (var c in g.Characters.Where(c => c.Nation == code && c.Alive && c.Active && c.Role is "head_of_state" or "head_of_government" or "foreign" or "chief_of_staff").Take(4))
                sb.AppendLine("    " + Characters.Profile(c));
        }
        var others = g.Nations.Values.Count(n => n.Alive) - shown.Count() - 1;
        if (others > 0) sb.AppendLine($"(+{others} minor nations not listed; you may still involve them by code.)");
        sb.AppendLine();

        if (g.Market is { Ready: true } market)
        {
            sb.AppendLine("## World market (price index, 1 = start; supply/demand in $bn a month)");
            foreach (var (good, gm) in market.Goods)
                sb.AppendLine($"- {good}: price {gm.Price.ToString("0.00", Inv)}, supply {F(gm.Supply)}, demand {F(gm.Demand)}, traded {F(gm.Traded)}, unmet imports {F(gm.Unmet)}");
            var straits = market.Chokepoints.Where(c => c.Status != "open").ToList();
            if (straits.Count > 0) sb.AppendLine("Chokepoints: " + string.Join("; ", straits.Select(c => $"{c.Name} {c.Status}{(c.ClosedBy != "" ? " by " + c.ClosedBy : "")}")));
            var pt = g.Nations[g.PlayerNation].Trade;
            sb.AppendLine($"Player trade: exports ${F(pt.ExportValue)}bn/mo, imports ${F(pt.ImportValue)}bn/mo, tariff {pt.Tariff:P0}" +
                (pt.ExportBans.Count > 0 ? $", export bans: {string.Join(", ", pt.ExportBans)}" : "") + ".");
            var shortages = pt.Goods.Where(kv => kv.Value.Fulfilment < 0.95).Select(kv => $"{kv.Key} {kv.Value.Fulfilment:P0}");
            sb.AppendLine($"Player shortages: {string.Join(", ", shortages.DefaultIfEmpty("none"))}.");
            var hungry = g.Nations.Values.Where(n => n.Alive && n.Code != g.PlayerNation && n.Trade.Goods.Any(kv => kv.Key is "food" or "energy" && kv.Value.Fulfilment < 0.85))
                .Take(8).Select(n => n.Code);
            if (hungry.Any()) sb.AppendLine($"Nations in food or energy shortage: {string.Join(", ", hungry)}.");
            var stranded = g.Armies.Where(a => a.SupplyState is "low" or "cut off").Take(10).Select(a => $"{a.Owner} {a.Name} in {g.Provinces[a.Province].Name} ({a.SupplyState})");
            if (stranded.Any()) sb.AppendLine($"Armies short of supply: {string.Join("; ", stranded)}.");
            sb.AppendLine("Use set_tariff, export_ban, stockpile, close_strait and supply_shock for trade moves and shocks; invest text=depot builds supply depots.");
            if (g.Fleets.Count > 0)
            {
                var navies = g.Fleets.GroupBy(f => f.Owner).Select(x => (x.Key, Power: x.Sum(f => Navy.FleetPower(g, f).Control)))
                    .OrderByDescending(x => x.Power).Take(8).Select(x => $"{x.Key} {x.Power:0}");
                sb.AppendLine($"Naval power: {string.Join(", ", navies)}.");
                sb.AppendLine("Player fleets: " + string.Join("; ", g.Fleets.Where(f => f.Owner == g.PlayerNation)
                    .Select(f => $"{f.Name} in {Navy.ZoneName(f.Zone)} ({f.Groups.Sum(x => x.Count)} ships, {f.Mission})")));
            }
            var pl = g.Nations[g.PlayerNation];
            if (pl.Policies.Count > 0) sb.AppendLine($"Player policies: {string.Join(", ", pl.Policies)}.");
            sb.AppendLine($"Player air force: {pl.Air.Fighters:0} fighter wings, {pl.Air.Strike:0} strike wings, {pl.Air.Drones:0} drone wings, {pl.Air.Missiles:0} missile salvos, air defence {pl.Air.AirDefense:0}; warheads {pl.Air.Warheads}{(pl.Air.Alert > 0 ? $", nuclear alert {pl.Air.Alert}" : "")}.");
            if (pl.Politics.Parties.Count > 0) sb.AppendLine($"Player politics: approval {pl.Politics.Approval:0}%, governing {string.Join("+", pl.Politics.Parties.Where(p => p.InGovernment).Select(p => p.Name))}, election in {pl.Politics.NextElection - g.Turn} months.");
            sb.AppendLine($"Player research: {pl.Research.Done.Count} technologies{(pl.Research.Current != "" ? $", working on {pl.Research.Current}" : "")}. Bloc: {Assembly.BlocOf(g, pl.Code)?.Name ?? "none"}.");
            var nukes = g.Nations.Values.Where(n => n.Air.Warheads > 0).Select(n => $"{n.Code} {n.Air.Warheads}");
            sb.AppendLine($"Nuclear powers: {string.Join(", ", nukes)}.");
            var groups = g.TerrorGroups.Where(t => !t.Destroyed && t.Strength > 15).OrderByDescending(t => t.Strength).Take(6)
                .Select(t => $"{t.Name} ({Terrorism.Kind(t)}, based in {t.Base}, strength {t.Strength:0}, targets {string.Join("/", t.Targets)})");
            if (groups.Any()) sb.AppendLine($"Militant groups: {string.Join("; ", groups)}.");
            var floor = g.Bodies.Resolutions.Where(r => r.Status == "voting").Select(r => r.Text);
            if (floor.Any()) sb.AppendLine($"World Assembly floor: {string.Join(" | ", floor)}");
            var building = g.Projects.Where(x => x.Nation == g.PlayerNation).Select(x => $"{x.Label} in {g.Provinces[x.Province].Name} ({x.Progress:0}/{x.Months} mo)");
            if (building.Any()) sb.AppendLine($"Player construction: {string.Join("; ", building)}.");
            sb.AppendLine();
        }

        sb.AppendLine("## Wars");
        if (g.Wars.Count == 0) sb.AppendLine("None.");
        foreach (var w in g.Wars)
        {
            sb.AppendLine($"{w.Name} (since turn {w.StartTurn}): attackers {string.Join(",", w.Attackers)} vs defenders {string.Join(",", w.Defenders)}; war score {F(w.WarScore)} (positive favours attackers). Goal: {w.Goal}");
            var occupied = g.Provinces.Values.Where(p => p.Controller != p.Owner && (w.Attackers.Contains(p.Controller) || w.Defenders.Contains(p.Controller))).ToList();
            foreach (var p in occupied.Take(25)) sb.AppendLine($"  occupied: {p.Id} {p.Name} (owner {p.Owner}, held by {p.Controller})");
            var fronts = g.Armies.Where(a => w.Attackers.Contains(a.Owner) || w.Defenders.Contains(a.Owner))
                .GroupBy(a => a.Owner).Select(gr => $"{gr.Key} {F(gr.Sum(a => a.Strength))}k");
            sb.AppendLine($"  forces: {string.Join(", ", fronts)}");
        }
        sb.AppendLine();

        sb.AppendLine("## Treaties");
        foreach (var grp in g.Treaties.GroupBy(t => t.Type))
            sb.AppendLine($"{grp.Key}: {string.Join(", ", grp.Take(60).Select(t => $"{t.A}-{t.B}"))}{(grp.Count() > 60 ? $" (+{grp.Count() - 60} more)" : "")}");
        sb.AppendLine();

        var hot = g.Provinces.Values.Where(p => p.Unrest >= 55).OrderByDescending(p => p.Unrest).Take(12).ToList();
        if (hot.Count > 0)
        {
            sb.AppendLine("## Unrest hotspots");
            foreach (var p in hot) sb.AppendLine($"{p.Id} {p.Name} ({p.Owner}): unrest {F(p.Unrest)}");
            sb.AppendLine();
        }

        var recent = g.History.TakeLast(6).ToList();
        if (recent.Count > 0)
        {
            sb.AppendLine("## Recent history (oldest first)");
            foreach (var r in recent)
            {
                sb.AppendLine($"- {r.Date}: {r.Headline}");
                foreach (var e in r.Events.Take(10)) sb.AppendLine($"    • {e.Title}");
                if (!string.IsNullOrWhiteSpace(r.Orders)) sb.AppendLine($"    player ordered: {Trim(r.Orders, 300)}");
            }
            sb.AppendLine();
        }

        var talks = g.Conversations.Where(c => c.UpdatedTurn == g.Turn && c.Lines.Any(l => l.Turn == g.Turn && l.Role == "player")).ToList();
        if (talks.Count > 0)
        {
            sb.AppendLine("## Player's private conversations this month (treat promises and threats as real; signed deals are already applied)");
            foreach (var c in talks)
            {
                var party = Diplomacy.People(g, c);
                sb.AppendLine(c.Summit
                    ? $"- summit \"{c.Subject}\" with {string.Join(", ", party.Select(p => $"{p.Name} ({p.Title}, {p.Nation})"))}:"
                    : $"- with {party.FirstOrDefault()?.Name ?? "?"} ({party.FirstOrDefault()?.Title}, {c.Nation}):");
                foreach (var l in c.Lines.Where(l => l.Turn == g.Turn).TakeLast(10))
                    sb.AppendLine($"    {(l.Role == "player" ? "PLAYER" : l.Role == "note" ? "NOTE" : l.Speaker)}: {Trim(l.Text, 240)}");
                foreach (var d in c.Deals.Where(d => d.Turn == g.Turn && d.Status != "offered"))
                    sb.AppendLine($"    deal {d.Status}: {Diplomacy.Describe(g, d)}");
            }
            sb.AppendLine();
        }

        if (directResults.Count > 0)
        {
            sb.AppendLine("## Player commands already executed this turn (do not repeat them)");
            foreach (var d in directResults) sb.AppendLine("- " + d);
            sb.AppendLine();
        }

        sb.AppendLine(Difficulty.GameMasterNote(g));
        sb.AppendLine();
        sb.AppendLine("## Player orders for this month");
        if (orders.Count == 0) sb.AppendLine("(No new orders. Continue current policy.)");
        for (var i = 0; i < orders.Count; i++) sb.AppendLine($"{i + 1}. {orders[i].Trim()}");
        sb.AppendLine();
        sb.AppendLine($"Simulate {g.DateLabel}. Return the JSON object.");
        return sb.ToString();
    }

    private static string NationLine(GameState g, Nation n, bool detailed)
    {
        var troops = g.ArmyStrength(n.Code);
        var line = $"{n.Code} {n.Name} | {n.Government} | {(string.IsNullOrWhiteSpace(n.Leader) ? "leader unrecorded" : n.Leader)} | " +
                   $"GDP {F(n.Gdp)}, {F(n.AnnualGrowth)}%, stab {F(n.Stability)}, {F(troops)}k, q{F(n.MilitaryQuality)}";
        if (detailed) line += $" | war support {F(n.WarSupport)} | population {F(n.Population)}M | goals: {n.Goals}";
        return line;
    }

    private static string F(double v) => Math.Round(v, v is > -10 and < 10 ? 2 : 1).ToString(Inv);
    private static string Trim(string s, int max) => s.Length <= max ? s : s[..max] + "…";
}
