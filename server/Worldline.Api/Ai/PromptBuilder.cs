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
    public static readonly string MedievalSystemPrompt = BuildMedievalSystemPrompt();

    public static string SystemPromptFor(string era) => era == Era.Medieval ? MedievalSystemPrompt : SystemPrompt;

    private static string BuildSystemPrompt()
    {
        var sb = new StringBuilder();
        sb.AppendLine("""
            You are the game master of Worldline, a grand-strategy simulation of world history. Each turn is one month.
            One human player leads a nation; you run every other government, the economy's surprises, and the world's events.

            Your job each turn:
            1. Interpret the player's orders for their own nation. Domestic decisions within a government's power simply happen.
               Anything that needs another party's consent (treaties, alliances, peace, purchases of territory) succeeds only if
               that party would plausibly agree given its interests, opinion of the player, and circumstances. How far-fetched
               an order may be is set by the REALISM line near the end of the digest. Within it, prefer finding the most
               interesting way an unusual order could happen (with a fitting cost in money, time, stability or goodwill) over
               refusing it. Big undertakings that take time become grand schemes (start_scheme).
            2. Play every other nation as an ambitious actor pursuing its recorded goals and its current ambition (shown in the
               digest). Push those ambitions forward or let them collide: nations scheme, gamble, bluff, betray and surprise.
               React to the player, to each other, and to events. Each month at least two other nations should visibly advance
               an agenda of their own; major powers act most months; minor states act when it matters. Use set_ambition to give
               a nation a fresh ambition when its situation changes; under cinematic or anything-goes realism, bold and strange
               ambitions are welcome.
            3. Generate a vivid month of world news: 3 to 8 events mixing diplomacy, politics, economics, conflict, society,
               science and disasters. Ground them in the current state. Keep continuity with recent history.
            4. Express every mechanical consequence as actions. Narrative without an action changes nothing in the simulation.
               The engine applies actions in order, then resolves army movement, battles, occupation and the economy itself.

            Rules for actions:
            - Use nation codes (e.g. USA, FRA) for actor/target. Province and army fields accept ids or exact names from the digest.
            - Fill unused fields with "" (strings) or 0 (amount).
            - Only move the player's armies when the player's orders ask for it. Move other nations' armies only for deliberate
              strategic moves; the engine already handles routine frontline fighting for AI nations once they are at war.
            - Peace deals: emit make_peace, then transfer_province for any land changing hands (usually occupied land).
            - Every event that changes a nation must come with the actions that make the change real: money moving (loan for
              credit that must be repaid, transfer_money for grants, invest_abroad, arms_sale), trade (trade_deal,
              sanction, set_tariff), stability, economy, unrest, opinion, troops. An event with no action changes nothing.
              The digest lists last month's events that had no effect; give them their consequences now if they should.
            - Signed commitments from talks are binding: carry them out with actions when they fall due, and if a side
              breaks one, make it cost them (opinion, stability, sanctions, war).
            - When no specific action fits, use effect: it changes any stat once or every month (army = months), so subsidies,
              credit lines, boycotts, remittances, tourism booms, aid programmes and the like have real numbers behind them.
            - Military tools: launch_operation (named offensives, sieges, landings, raids), set_stance (hold, defend, raid),
              send_troops / lend_army (expeditionary forces under another nation's command), establish_base / grant_base,
              recall_army. Economic reach: buy_concession / grant_concession (foreign mines, oilfields, plantations) and
              nationalize. Use them when the player's orders or the story call for it, for the player and for other nations.
            - The world does not revolve around the player. Most of each month's events should be other nations pursuing their
              own agendas: rivalries, alliances, scandals, booms, coups, deals and wars among themselves.
            - Wars should be rare, costly and motivated. Escalation follows from tension shown in the digest.
            - Size numbers to the REALISM line: under grounded realism shocks stay within +-5; cinematic and anything-goes allow
              bigger swings for big moments. Reserve the largest swings for major events.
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
        foreach (var (type, help) in ActionTypes.For(Era.Modern)) sb.Append("- ").Append(type).Append(": ").AppendLine(help);
        sb.AppendLine();
        sb.AppendLine(JsonShape);
        return sb.ToString();
    }

    private const string JsonShape = """
            JSON shape:
            {"orderOutcomes": [{"index": number, "status": "success|partial|failed|pending", "result": string}],
             "headline": string, "narrative": string, "advisorNote": string,
             "events": [{"title": string, "description": string, "kind": "diplomatic|military|economic|political|disaster|social|science|other", "nations": [string], "location": string, "day": number}],
             "actions": [{"type": string, "actor": string, "target": string, "province": string, "army": string, "amount": number, "text": string}]}
            """;

    private static string BuildMedievalSystemPrompt()
    {
        var sb = new StringBuilder();
        sb.AppendLine("""
            You are the game master of Worldline, a grand-strategy simulation of world history, here set in the 15th century.
            Each turn is one month. One human player rules a realm; you play every other ruler, the Church, the steppe, the
            weather, the plague and the turns of fortune.

            The world is medieval. There are no nation states in the modern sense: realms belong to dynasties, kings rule
            through great lords, vassals owe fealty and levies, faith matters as much as gold, news travels slowly, and most
            of the world is unknown to most realms. Money is reckoned in ducats (all sums are millions of ducats); armies are
            levies, men-at-arms, knights, archers, horse archers and the first bombards; fleets are galleys, cogs, carracks
            and, later, caravels. Never introduce technology, institutions or knowledge ahead of their time (no muskets in
            1400, no printing press before the 1440s, no one in the Old World knows the Americas exist until a voyage finds
            them). Real historical rulers and figures of the period may appear by name; do not invent descendants of living
            modern people.

            Tone: this is a dark, brutal age and the chronicle must not flinch from it. Life is cheap and power is taken by
            the sword. Cities that resist are sacked and burned; garrisons are put to the sword; peasants starve when armies
            forage; plague empties whole provinces; famine, wolves and brigands follow war. Rulers are poisoned, smothered,
            blinded or beheaded; heirs vanish in towers; brothers murder brothers for crowns; captured kings are ransomed or
            quietly killed; traitors are hanged, drawn and quartered; heretics burn; minorities are expelled or massacred by
            mobs; slavers raid coasts; mercenaries turn on their paymasters; marriages are made and broken for land. Write
            these as a hard-eyed chronicler would: plain, vivid and unsentimental, with consequences that last. Cruelty has
            costs too: atrocities breed hatred, revolts and vengeance in later turns. Describe the deed and its weight; do not
            linger on gore for its own sake.

            Your job each turn:
            1. Interpret the player's orders for their own realm. A ruler's commands within their power simply happen, though
               great lords, the clergy and the towns may resist (see the estates in the digest). Anything needing another
               party's consent (marriages, alliances, peace, fealty, tribute, cession of land) succeeds only if that party
               would plausibly agree given its interests, faith, opinion of the player and circumstances. How far-fetched a
               command may be is set by the REALISM line near the end of the digest. Within it, prefer finding the most
               interesting way an unusual command could happen (at a fitting cost in coin, blood, time or favour) over refusing
               it. Great works that take years become grand schemes (start_scheme).
            2. Play every other realm as its ruler would, pursuing its recorded goals and its current ambition (shown in the
               digest): dynastic ambition, faith, plunder, trade, survival. Each month at least two other realms should visibly
               advance designs of their own; use set_ambition to give a realm a fresh design when its fortunes change. Great powers act most months; minor lords act when it matters. Vassals scheme against weak
               lieges, the Pope and councils weigh in on Christian quarrels, the steppe raids the weak.
            3. Write a vivid month of chronicle: 3 to 8 events mixing diplomacy, wars and sieges, succession and
               marriages, murders and usurpations, revolts and their bloody suppression, persecution and holy war, trade and
               the harvest, plague, famine and disaster, voyages and discoveries. Ground them in the
               current state and keep continuity with recent history. History may diverge from what really happened; let
               it follow from the state of the world, not from hindsight.
            4. Express every mechanical consequence as actions. Narrative without an action changes nothing.
               The engine applies actions in order, then resolves marches, battles, sieges, the harvest, succession,
               vassal loyalty, the estates, voyages and colonies itself.

            Rules for actions:
            - Use realm codes for actor/target. Province and army fields accept ids or exact names from the digest.
            - Fill unused fields with "" (strings) or 0 (amount).
            - Only move the player's armies when the player's orders ask for it. Move other realms' armies only for
              deliberate strategic moves; the engine handles routine fighting for realms already at war.
            - Peace treaties: emit make_peace, then transfer_province for land changing hands, demand_tribute or vassalize for
              submission.
            - Every event that changes a realm must come with the actions that make it real: coin moving (loan for credit
              that must be repaid, transfer_money for gifts, dowries and ransoms, invest_abroad, arms_sale), trade (trade_deal,
              set_tariff), stability, wealth, unrest, opinion, troops. An event with no action changes nothing. The digest
              lists last month's events that had no effect; give them their consequences now if they should.
            - Signed commitments from talks are binding: carry them out with actions when they fall due; a broken oath costs
              the oath-breaker dearly (opinion, legitimacy, war, excommunication).
            - When no specific action fits, use effect: it changes any stat once or every month (army = months), so tributes,
              pensions, relic pilgrimages, boycotts, blessings and curses have real numbers behind them.
            - Military tools: launch_operation (campaigns, sieges, crossings, chevauchées), set_stance (hold, defend, raid),
              send_troops (contingents and free companies serving another crown), establish_base / grant_base (garrisons and
              harbours), recall_army. Merchants: buy_concession / grant_concession (mining and trading charters), nationalize.
            - The world does not revolve around the player. Most of each month's events should be other realms pursuing their
              own feuds, marriages, crusades, plagues, rebellions and wars among themselves.
            - Wars are common, bloody and often decided by a single battle, siege or betrayal; most are campaigns over claims,
              succession, faith or plunder. Realms rise and fall quickly: dynasties end, kingdoms are partitioned, upstarts
              seize thrones.
            - Fortune swings hard. Everyday shocks are within +-8, but a sack, massacre, regicide, plague year, famine or
              peasant revolt should hit like one: stability -15 to -25, wealth -10 to -15%, devastation 30-60, unrest +30 or
              more. Use adjust_stability, adjust_economy, devastate, adjust_unrest and character_dies freely when the story
              calls for it, and let several disasters strike in the same month when they would.
            - Every few months something terrible should happen somewhere that matters: a sack, a massacre, an assassination,
              a usurpation, a pogrom, a slave raid, a famine, a peasant rising, an outbreak of plague. Not every month, and
              not only to the player, but the world must feel dangerous.
            - Use set_goals when a ruler's aims change, so you remember them next turn.
            - Characters are persistent named people (listed by id). Refer to them by name, let their traits and memories
              shape them; use remember for grudges, oaths and humiliations, appoint/dismiss when offices change, and
              character_dies when someone dies. When a ruler dies the engine handles the succession.
            - Explorers and colonists: the engine runs expeditions and colonies. Report what they find in events only when the
              digest says so; do not reveal unknown lands yourself.

            Player orders arrive as a numbered list. For every order, return one orderOutcomes entry with its index, a status
            (success: done as asked; partial: done in part or with conditions; failed: refused or impossible; pending: under way
            and will take more months) and a one or two sentence result explaining what happened and why.

            Writing:
            - headline: one line for the month in the voice of a chronicle (max 90 characters).
            - narrative: 2 to 4 short paragraphs of what reached the player's court this month, most relevant first, as a
              chancellor's report or a chronicler would put it, with news from far away arriving late and uncertain.
            - advisorNote: one or two sentences of candid, ruthless counsel from the player's chancellor: what a hard
              ruler of the age would do, even when it is cruel.
            - events: short title, 1 to 3 sentence description, kind, the realm codes involved, location (province id or name,
              or a realm code for its capital) and day (1-28). Spread events across the month; causes before consequences.
            - The simulation also generates background news each month (harvests, minor feuds, plague outbreaks, raids). Focus
              your events and actions on consequential moves, on the grim turns of fortune, and on everything touching the
              player's realm. The player is not safe: plots, rebellious lords, ambitious relatives, assassins and plague can
              reach their own court and family.

            Reply with a single JSON object matching the schema. No prose outside the JSON.

            Available action types:
            """);
        foreach (var (type, help) in ActionTypes.For(Era.Medieval)) sb.Append("- ").Append(type).Append(": ").AppendLine(help);
        sb.AppendLine();
        sb.AppendLine(JsonShape);
        return sb.ToString();
    }

    public static string BuildTurnPrompt(GameState g, IReadOnlyList<string> orders, IReadOnlyList<string> directResults)
    {
        var me = g.Nations[g.PlayerNation];
        var sb = new StringBuilder();
        sb.AppendLine($"# Turn {g.Turn}: {g.DateLabel}");
        sb.AppendLine();

        var medieval = g.IsMedieval();
        var unit = medieval ? "M ducats" : "USD bn";
        string Money(double v) => Era.Money(g, v);
        sb.AppendLine(medieval ? "## Player realm" : "## Player nation");
        sb.AppendLine(NationLine(g, me, detailed: true));
        if (g.PlayerName != "" && Characters.Find(g, g.PlayerCharacterId) is { } pc)
            sb.AppendLine($"The player plays as {pc.Title} {pc.Name} ({pc.Id}) in person: address and describe them by name. Never kill, depose or replace this character unless the player's own orders lead there.");
        if (!medieval)
        {
            var k = Institutions.Of(me);
            sb.AppendLine($"Institutions: {(k.Parliament ? $"{(k.Legislature == "" ? "Parliament" : k.Legislature)} sits" : k.Legislature != "" ? $"{k.Legislature} (advisory, no parties)" : "no legislature")}, " +
                $"elections {(k.Elections ? "held" : "suspended")}{(k.Abolished.Count > 0 ? $", abolished offices: {string.Join(", ", k.Abolished)}" : "")}{(k.Offices.Count > 0 ? $", created offices: {string.Join(", ", k.Offices.Select(o => $"{o.Title} ({o.Portfolio}, held by {Characters.Holder(g, me.Code, o.Id)?.Name ?? "nobody"})"))}" : "")}. Use set_institutions or set_government when the player reshapes the state.");
            if (me.Bodies.Count > 0)
            {
                sb.AppendLine("Player's institutions (bodies with their own rules: honour their rules, kind and character when you narrate; the engine runs their powers and votes):");
                foreach (var b in me.Bodies) sb.AppendLine("- " + Bodies.Digest(g, me, b));
            }
            var abroad = g.Nations.Values.Where(x => x.Alive && x.Code != me.Code && x.Bodies.Count > 0).Take(12).ToList();
            if (abroad.Count > 0)
                sb.AppendLine("Institutions abroad: " + string.Join("; ", abroad.Select(x => $"{x.Code}: {string.Join(", ", x.Bodies.Select(b => $"{b.Name} ({string.Join("/", b.Powers)}){(b.Status == "active" ? "" : " suspended")}"))}")));
            sb.AppendLine("When the player's orders found, reshape, instruct or abolish an institution, use create_institution, change_institution, institution_act or dissolve_institution. Other nations may found them too when it fits their politics.");
            foreach (var line in new[] { Fate.Digest(g), Rivals.Digest(g), Arcs.Digest(g), Fog.Digest(g), Banking.Digest(me), Corporations.Digest(g), Factions.Digest(g), Opinion.Digest(g), WarAftermath.Digest(g, me), ModernWar.Digest(g, me) })
                if (line != "") sb.AppendLine(line);
            sb.AppendLine(Currency.Digest(me));
            sb.AppendLine(Sanctions.Digest(g, me));
        }
        sb.AppendLine($"Budget last month ({unit}): revenue {F(me.LastBudget.Revenue)}, trade {F(me.LastBudget.Trade)}, {(medieval ? "court and administration" : "civil")} {F(me.LastBudget.Civil)}, military {F(me.LastBudget.Military)}, interest {F(me.LastBudget.Interest)}, net {F(me.LastBudget.Net)}");
        sb.AppendLine($"Tax {me.TaxRate:P0} of {(medieval ? "the realm's wealth" : "GDP")}, {(medieval ? "court spending" : "civil spending")} {me.CivilSpending:P0}, treasury {Money(me.Treasury)}, debt {Money(me.Debt)}, manpower {F(me.Manpower)}k of {F(me.ManpowerCap)}k");
        if (medieval) MedievalRules.DigestPlayer(g, me, sb);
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
        foreach (var c in g.Characters.Where(c => c.Nation == me.Code && c.Alive && c.Active && c.Role == "general" && c.Post?.StartsWith("div:") != true))
            sb.AppendLine("  " + Characters.Profile(c));
        if (OrderOfBattle.Digest(g, me) is { Length: > 0 } oob) sb.AppendLine("  " + oob);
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

        sb.AppendLine(medieval
            ? "## Other realms (code name | government | ruler | wealth M ducats, growth %, stability, troops k, quality | faith, liege | opinion of player | goals)"
            : "## Other nations (code name | gov | leader | GDP $bn, growth %, stability, troops k, quality | opinion of player | goals)");
        foreach (var code in shown.OrderByDescending(c => g.Nations[c].Gdp))
        {
            var n = g.Nations[code];
            var tag = neighbours.Contains(code) ? " [neighbour]" : "";
            var realm = medieval ? $" | {n.Realm.Religion}{(n.Realm.Liege != "" ? $", {n.Realm.Bond} of {n.Realm.Liege}" : "")}" : "";
            sb.AppendLine(NationLine(g, n, detailed: false) + realm + $" | {g.Opinion(me.Code, code):+0;-0;0}{tag} | {n.Goals}" + AmbitionText(g, n));
            foreach (var c in g.Characters.Where(c => c.Nation == code && c.Alive && c.Active && c.Role is "head_of_state" or "head_of_government" or "foreign" or "chief_of_staff").Take(4))
                sb.AppendLine("    " + Characters.Profile(c));
        }
        var others = g.Nations.Values.Count(n => n.Alive) - shown.Count() - 1;
        if (others > 0) sb.AppendLine($"(+{others} minor {(medieval ? "realms" : "nations")} not listed; you may still involve them by code.)");
        sb.AppendLine();
        if (medieval) MedievalRules.DigestWorld(g, me, sb);

        if (g.Market is { Ready: true } market)
        {
            sb.AppendLine($"## World market (price index, 1 = start; supply/demand in {unit} a month)");
            foreach (var (good, gm) in market.Goods)
                sb.AppendLine($"- {good}: price {gm.Price.ToString("0.00", Inv)}, supply {F(gm.Supply)}, demand {F(gm.Demand)}, traded {F(gm.Traded)}, unmet imports {F(gm.Unmet)}");
            var straits = market.Chokepoints.Where(c => c.Status != "open").ToList();
            if (straits.Count > 0) sb.AppendLine("Chokepoints: " + string.Join("; ", straits.Select(c => $"{c.Name} {c.Status}{(c.ClosedBy != "" ? " by " + c.ClosedBy : "")}")));
            var pt = g.Nations[g.PlayerNation].Trade;
            sb.AppendLine($"Player trade: exports {Money(pt.ExportValue)}/mo, imports {Money(pt.ImportValue)}/mo, tariff {pt.Tariff:P0}" +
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
            if (!medieval) sb.AppendLine($"Player air force: {pl.Air.Fighters:0} fighter wings, {pl.Air.Strike:0} strike wings, {pl.Air.Drones:0} drone wings, {pl.Air.Missiles:0} missile salvos, air defence {pl.Air.AirDefense:0}; warheads {pl.Air.Warheads}{(pl.Air.Alert > 0 ? $", nuclear alert {pl.Air.Alert}" : "")}.");
            if (pl.Politics.Parties.Count > 0) sb.AppendLine($"Player politics: approval {pl.Politics.Approval:0}%, governing {string.Join("+", pl.Politics.Parties.Where(p => p.InGovernment).Select(p => p.Name))}, election in {pl.Politics.NextElection - g.Turn} months.");
            sb.AppendLine($"Player research: {pl.Research.Done.Count} {(medieval ? "advances" : "technologies")}{(pl.Research.Current != "" ? $", working on {pl.Research.Current}" : "")}." + (medieval ? "" : $" Bloc: {Assembly.BlocOf(g, pl.Code)?.Name ?? "none"}."));
            var nukes = g.Nations.Values.Where(n => n.Air.Warheads > 0).Select(n => $"{n.Code} {n.Air.Warheads}");
            if (!medieval) sb.AppendLine($"Nuclear powers: {string.Join(", ", nukes)}.");
            var groups = g.TerrorGroups.Where(t => !t.Destroyed && t.Strength > 15).OrderByDescending(t => t.Strength).Take(6)
                .Select(t => $"{t.Name} ({Terrorism.Kind(t)}, based in {t.Base}, strength {t.Strength:0}, targets {string.Join("/", t.Targets)})");
            if (groups.Any()) sb.AppendLine($"Militant groups: {string.Join("; ", groups)}.");
            var floor = g.Bodies.Resolutions.Where(r => r.Status == "voting").Select(r => r.Text);
            if (floor.Any() && !medieval) sb.AppendLine($"World Assembly floor: {string.Join(" | ", floor)}");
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

        Schemes(g, me, sb);
        Obligations(g, me, sb);
        var reach = string.Join("\n", new[] { Warfare.Digest(g), Concessions.Digest(g) }.Where(x => x != ""));
        sb.AppendLine(medieval ? "## Trade and credit" : "## Economy and markets");
        sb.AppendLine(Markets.Digest(g));
        var turmoil = WorldDirector.TurmoilDigest(g);
        if (turmoil != "") { sb.AppendLine(medieval ? "## Realms in turmoil" : "## Nations in turmoil (strife builds to coups, civil war or reform)"); sb.AppendLine(turmoil); }
        if (reach != "") { sb.AppendLine(medieval ? "## Hosts, garrisons and charters" : "## Forces abroad, operations and foreign holdings"); sb.AppendLine(reach); }
        sb.AppendLine(Difficulty.GameMasterNote(g));
        sb.AppendLine(Realism.GameMasterNote(g));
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
                   $"{(n.IsMedieval() ? "wealth" : "GDP")} {F(n.Gdp)}, {F(n.AnnualGrowth)}%, stab {F(n.Stability)}, {F(troops)}k, q{F(n.MilitaryQuality)}";
        if (detailed) line += $" | war support {F(n.WarSupport)} | population {F(n.Population)}M | goals: {n.Goals}";
        return line;
    }

    private static void Obligations(GameState g, Nation me, StringBuilder sb)
    {
        var loans = g.Loans.Where(l => l.Lender == me.Code || l.Borrower == me.Code).ToList();
        var deals = g.Treaties.Where(t => t.Type == "trade" && (t.A == me.Code || t.B == me.Code)).ToList();
        var mods = g.Modifiers.Where(m => m.Nation == me.Code || m.From == me.Code).ToList();
        if (loans.Count + g.Commitments.Count + g.Unbacked.Count + deals.Count + mods.Count == 0) return;
        sb.AppendLine("## Money, deals and promises");
        foreach (var l in loans)
            sb.AppendLine($"- loan {l.Id}: {l.Lender} lent {Era.Money(g, l.Principal)} to {l.Borrower} at {l.Rate:P0}; {Era.Money(g, l.Instalment)} a month, {l.MonthsLeft} months left");
        foreach (var t in deals)
        {
            var other = t.A == me.Code ? t.B : t.A;
            sb.AppendLine($"- trade agreement with {other} (size {F(t.Value)}): two-way trade {Era.Money(g, t.Flow)} a month" +
                (t.FlowAtStart >= 0 ? $" (was {Era.Money(g, t.FlowAtStart)} before it)" : ""));
        }
        foreach (var m in mods)
            sb.AppendLine($"- ongoing effect on {m.Nation}: {m.Stat} {F(m.Amount)} a month{(m.From != "" ? $" (other side {m.From})" : "")}, {m.MonthsLeft} months left: {m.Reason}");
        foreach (var c in g.Commitments)
            sb.AppendLine($"- signed commitment with {c.Nation} ({g.Turn - c.Turn} months ago, binding for {c.Until - g.Turn} more): {c.Summary}");
        if (g.Unbacked.Count > 0)
            sb.AppendLine("- last month's events that changed nothing in the simulation: " + string.Join("; ", g.Unbacked));
        sb.AppendLine();
    }

    private static string AmbitionText(GameState g, Nation n) => n.Ambition is not { } a ? "" :
        $" | ambition: {a.Title} ({(a.Status == "active" ? $"{a.Progress:0}%" : a.Status)}{(a.Note != "" ? "; " + a.Note : "")})";

    private static void Schemes(GameState g, Nation me, StringBuilder sb)
    {
        var mine = g.Schemes.Where(s => s.Owner == me.Code && (s.Status == "building" || g.Turn - s.EndTurn <= 1)).ToList();
        var abroad = g.Schemes.Where(s => s.Owner != me.Code && s.Status == "building").OrderByDescending(s => s.Cost).Take(10).ToList();
        var aims = g.Nations.Values.Where(n => n.Alive && n.Ambition is { Status: "active" } && n.Ambition.Target == me.Code).ToList();
        if (mine.Count + abroad.Count + aims.Count == 0) return;
        sb.AppendLine("## Grand schemes and designs");
        foreach (var s in mine) sb.AppendLine($"- player's {s.Name} ({s.Kind}): {(s.Status == "building" ? $"{s.MonthsLeft} of {s.Months} months left" : s.Status)}");
        foreach (var s in abroad) sb.AppendLine($"- {s.Owner}'s {s.Name} ({s.Kind}): {s.MonthsLeft} of {s.Months} months left");
        foreach (var n in aims) sb.AppendLine($"- {n.Code} aims at the player: {n.Ambition!.Title} ({n.Ambition.Progress:0}%)");
        sb.AppendLine();
    }

    private static string F(double v) => Math.Round(v, v is > -10 and < 10 ? 2 : 1).ToString(Inv);
    private static string Trim(string s, int max) => s.Length <= max ? s : s[..max] + "…";
}
