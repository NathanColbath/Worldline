using System.Globalization;
using System.Text;
using System.Text.Json;
using Worldline.Api.Ai;
using Worldline.Api.Domain;

namespace Worldline.Api.Services;

/// <summary>Direct conversations with characters. The AI plays the person; offline, a rule-based voice answers.</summary>
public sealed class DialogueService(TurnService turns, ILogger<DialogueService> log)
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static readonly Dictionary<string, object> Schema = new()
    {
        ["type"] = "object",
        ["properties"] = new Dictionary<string, object>
        {
            ["reply"] = new { type = "string" },
            ["opinionChange"] = new { type = "integer" },
            ["remember"] = new { type = "string" },
            ["deals"] = new Dictionary<string, object>
            {
                ["type"] = "array",
                ["items"] = new Dictionary<string, object>
                {
                    ["type"] = "object",
                    ["properties"] = new Dictionary<string, object>
                    {
                        ["type"] = new { type = "string", @enum = Diplomacy.DealTypes },
                        ["giver"] = new { type = "string", @enum = new[] { "them", "player" } },
                        ["amount"] = new { type = "number" },
                        ["summary"] = new { type = "string" },
                    },
                    ["required"] = new[] { "type", "giver", "amount", "summary" },
                    ["additionalProperties"] = false,
                },
            },
        },
        ["required"] = new[] { "reply", "opinionChange", "remember", "deals" },
        ["additionalProperties"] = false,
    };

    private const string System = """
        You voice one character in Worldline, an alternate-history grand strategy game set in a fictional present day.
        The player leads a nation and is speaking to your character directly. Stay in character: speak as this person,
        with their traits, loyalties, memories and their nation's interests. All characters are fictional; never claim
        to be, or quote, a real-world politician.

        Be a realistic negotiator. Protect your nation's interests, weigh relative power, opinion and history, and do not
        agree to everything. Friendly nations are generous; hostile ones are guarded or defiant. Threats from a weaker
        nation are dismissed; from a stronger one they may frighten. Keep replies short and spoken: 1-4 sentences, no lists.

        Return JSON only:
        - reply: what your character says.
        - opinionChange: -5..5, how this exchange changes your nation's view of the player (or, for the player's own
          people, your loyalty). Small numbers; 0 for routine talk.
        - remember: one short line your character will remember from this exchange, or "" if nothing notable.
        - deals: concrete agreements your character offers or accepts right now, for the player to sign. Only include a
          deal if your character genuinely agrees to it now. giver is the side that gives or grants ("them" = your
          nation, "player"); for mutual treaties use "them". Types:
            trade_deal (amount 0.1-2 = size), form_alliance, non_aggression, military_access (giver grants passage),
            transfer_money (amount = USD bn, giver pays, never repaid), loan (giver lends amount USD bn; summary = terms such
            as "36 months at 6%"), invest_abroad (giver invests amount USD bn in the other's economy), share_tech (giver hands
            over amount = months of research; summary = the field), arms_sale (giver sells weapons worth amount USD bn, the
            other side pays; summary = what), grant_base (giver lets the other open a military base on its soil; summary =
            land, naval or air), send_troops (giver sends amount thousand troops to fight under the other's command),
            grant_concession (giver lets the other develop a mine, oilfield or plantation; amount = levels 1-5, the other
            pays), lift_sanctions (giver lifts its sanctions), make_peace (only if at war),
            promise (any other commitment: put it in summary; use this for land, votes, recognition, secret pledges; the
            game master enforces signed promises in later months).
          In the 1400 era amounts are millions of ducats, not USD bn. Prefer a concrete type over promise whenever one fits.
          Only heads of state, heads of government and foreign ministers may offer binding treaties; everyone else may only
          make promises. The player's own ministers and generals never sign treaties with their own country.
        """;

    private static readonly Dictionary<string, object> SummitSchema = new()
    {
        ["type"] = "object",
        ["properties"] = new Dictionary<string, object>
        {
            ["replies"] = new Dictionary<string, object>
            {
                ["type"] = "array",
                ["items"] = new Dictionary<string, object>
                {
                    ["type"] = "object",
                    ["properties"] = new Dictionary<string, object>
                    {
                        ["speaker"] = new { type = "string" },
                        ["text"] = new { type = "string" },
                        ["opinionChange"] = new { type = "integer" },
                        ["remember"] = new { type = "string" },
                    },
                    ["required"] = new[] { "speaker", "text", "opinionChange", "remember" },
                    ["additionalProperties"] = false,
                },
            },
            ["deals"] = new Dictionary<string, object>
            {
                ["type"] = "array",
                ["items"] = new Dictionary<string, object>
                {
                    ["type"] = "object",
                    ["properties"] = new Dictionary<string, object>
                    {
                        ["nation"] = new { type = "string" },
                        ["type"] = new { type = "string", @enum = Diplomacy.DealTypes },
                        ["giver"] = new { type = "string", @enum = new[] { "them", "player" } },
                        ["amount"] = new { type = "number" },
                        ["summary"] = new { type = "string" },
                    },
                    ["required"] = new[] { "nation", "type", "giver", "amount", "summary" },
                    ["additionalProperties"] = false,
                },
            },
        },
        ["required"] = new[] { "replies", "deals" },
        ["additionalProperties"] = false,
    };

    private const string SummitSystem = """
        You voice the delegates at a summit in Worldline, an alternate-history grand strategy game set in a fictional
        present day. The player leads one nation and chairs or attends the meeting. Every delegate is a fictional
        character; never claim to be, or quote, a real-world politician.

        Each delegate speaks for their own nation's interests, with their own traits and memories. Delegates can agree
        or disagree with each other, not only with the player: rivals bicker, allies back each other up, the weak defer
        to the strong. Be realistic and do not let everyone agree to everything.

        Return JSON only:
        - replies: 1-3 delegates respond, in speaking order. Pick whoever the player addressed, then whoever has the most
          at stake. If a delegate is named in "Floor given to", only that delegate speaks. speaker = the delegate's id
          (e.g. "C123"). text = 1-3 spoken sentences. opinionChange -5..5 = how that delegate's nation now views the
          player. remember = one short line that delegate will remember, or "".
        - deals: concrete agreements a delegate offers or accepts with the PLAYER right now, for the player to sign.
          nation = the delegate's nation code. giver "them" = that nation gives or grants; "player" = the player does;
          mutual treaties use "them". Types: trade_deal (amount 0.1-2), form_alliance, non_aggression, military_access,
          transfer_money (amount USD bn, never repaid), loan (giver lends amount; summary = terms), invest_abroad (amount),
          share_tech (amount = months of research), arms_sale (giver sells weapons worth amount; the other side pays),
          grant_base (giver hosts the other's base), send_troops (giver sends amount thousand troops), grant_concession
          (giver grants a resource concession, amount = levels), lift_sanctions, make_peace (only if at war), promise (anything else: summary; enforced later by the game master).
          In the 1400 era amounts are millions of ducats. Prefer a concrete type over promise whenever one fits.
          A joint agreement with several nations is one deal per nation. Only heads of state, heads of government and
          foreign ministers bind their nation; others may only make promises.
        """;

    private static readonly Dictionary<string, object> AdviserSchema = new()
    {
        ["type"] = "object",
        ["properties"] = new Dictionary<string, object>
        {
            ["reply"] = new { type = "string" },
            ["charts"] = new Dictionary<string, object>
            {
                ["type"] = "array",
                ["items"] = new Dictionary<string, object>
                {
                    ["type"] = "object",
                    ["properties"] = new Dictionary<string, object>
                    {
                        ["kind"] = new { type = "string", @enum = Adviser.ChartKinds.Select(k => k.Id).ToArray() },
                        ["nations"] = new { type = "array", items = new { type = "string" } },
                    },
                    ["required"] = new[] { "kind", "nations" },
                    ["additionalProperties"] = false,
                },
            },
            ["orders"] = new Dictionary<string, object>
            {
                ["type"] = "array",
                ["items"] = new Dictionary<string, object>
                {
                    ["type"] = "object",
                    ["properties"] = new Dictionary<string, object>
                    {
                        ["type"] = new { type = "string", @enum = Adviser.OrderTypes.ToArray() },
                        ["army"] = new { type = "string" }, ["province"] = new { type = "string" }, ["target"] = new { type = "string" },
                        ["text"] = new { type = "string" }, ["amount"] = new { type = "number" }, ["summary"] = new { type = "string" },
                    },
                    ["required"] = new[] { "type", "army", "province", "target", "text", "amount", "summary" },
                    ["additionalProperties"] = false,
                },
            },
        },
        ["required"] = new[] { "reply", "charts", "orders" },
        ["additionalProperties"] = false,
    };

    /// <summary>The player's chief adviser: answers, explains, draws charts from real data and drafts orders. Pure.</summary>
    public async Task<Adviser.Answer> AdviseAsync(GameState g, string message, string providerId, CancellationToken ct)
    {
        var ai = turns.Provider(providerId);
        if (ai.Id == "offline") return Adviser.Offline(g, message, Random.Shared);
        var charts = string.Join("\n", Adviser.ChartKinds.Select(k => $"  {k.Id}: {k.Help}"));
        var rules = string.Join("\n", Adviser.Rules.Select(r => "  - " + r.Text));
        var system = "You are the chief adviser to the player, who leads a nation in Worldline, an alternate-history grand strategy game set in a fictional present day. "
            + "You are loyal, sharp and candid. Answer in 2-6 sentences, concrete, with numbers from the briefing. Explain game systems when asked, using the rules below. "
            + "Never invent statistics: when the player wants a chart or graph, or when a picture would help, request one of the charts below and the game draws it from real data. "
            + "When the player asks you to do something, draft it as orders they will confirm. "
            + "Reply with exactly this JSON shape and nothing else (charts are objects, not strings): "
            + "{\"reply\":\"First short paragraph.\\n\\nSecond paragraph.\\n- a bullet\\n- another\",\"charts\":[{\"kind\":\"goods\",\"nations\":[]}],\"orders\":[]}. "
            + "Format the reply for a narrow panel: short paragraphs of one or two sentences separated by a blank line, and '- ' bullet lines for any list of three or more points.\n\n"
            + "Return JSON only:\n- reply: what you say.\n- charts: 0-3 charts to draw. kind is one of the list; nations = nation codes or names for compare_* charts (empty otherwise).\n"
            + "- orders: concrete orders the player asked for or accepted, each with type, the fields it needs (army = army/fleet/squadron id, province = province id, target, text, amount) and a short summary. "
            + "Use type queue with text = a written order for things only the game master can resolve (diplomacy, deals, anything not in the list). "
            + "Examples: set_tax {amount 0.28}; enact_policy {text policy id}; research {text tech id}; invest {province, text factory tech, amount}; move_army {army, province}; queue {text}.\n\n"
            + "Charts:\n" + charts + "\n\nRules of the game:\n" + rules;
        var sb = new StringBuilder();
        sb.AppendLine(Adviser.Context(g));
        sb.AppendLine(Staff.Context(g));
        sb.AppendLine("Policies available: " + string.Join(", ", Policies.For(g.Era).Select(p => p.Id)));
        sb.AppendLine("Technologies available: " + string.Join(", ", Tech.For(g.Era).Where(t => Tech.Available(g.Nations[g.PlayerNation], t)).Select(t => t.Id)));
        sb.AppendLine("## Conversation so far");
        foreach (var l in g.Adviser.Lines.TakeLast(16)) sb.AppendLine($"{(l.Role == "player" ? "LEADER" : "YOU")}: {l.Text}");
        sb.AppendLine($"LEADER: {message}");
        sb.AppendLine("Answer. Return the JSON object.");
        var text = await ai.CompleteAsync(system, sb.ToString(), 1800, ct, AdviserSchema);
        if (string.IsNullOrWhiteSpace(text)) return new Adviser.Answer("(No answer.)", [], []);
        return Adviser.ParseAi(text) ?? new Adviser.Answer(text.Trim(), [], []);
    }

    /// <summary>Gets the answer (one person, or several at a summit). Pure: reads the state, changes nothing.</summary>
    public async Task<Diplomacy.Exchange> ExchangeAsync(GameState g, Conversation conv, Character c, Character? forced, string message, string providerId, CancellationToken ct)
    {
        var ai = turns.Provider(providerId);
        if (conv.Summit)
        {
            if (ai.Id == "offline") return Diplomacy.OfflineSummit(g, conv, message, forced, Random.Shared);
            return await SummitAsync(ai, g, conv, forced, message, ct);
        }
        if (Staff.IsStaff(g, c))
        {
            if (ai.Id == "offline")
            {
                var (text, orders) = Staff.Offline(g, c, message, Random.Shared);
                return new([new Diplomacy.Speech(c.Id, text, 0, null)], orders.Select(o => new Diplomacy.DealIntent(c.Nation, "order", "player", 0, o.Summary, o.Order)).ToList());
            }
            return await StaffAsync(ai, g, conv, c, message, ct);
        }
        if (ai.Id == "offline") return Diplomacy.ToExchange(c, Diplomacy.OfflineReply(g, conv, c, message, Random.Shared));
        return Diplomacy.ToExchange(c, await ReplyAsync(ai, g, conv, c, message, ct));
    }

    private static readonly Dictionary<string, object> StaffSchema = new()
    {
        ["type"] = "object",
        ["properties"] = new Dictionary<string, object>
        {
            ["reply"] = new { type = "string" },
            ["remember"] = new { type = "string" },
            ["orders"] = Staff.OrderSchema,
        },
        ["required"] = new[] { "reply", "remember", "orders" },
        ["additionalProperties"] = false,
    };

    /// <summary>The player's own officer: reports from the staff picture and drafts orders for confirmation.</summary>
    private async Task<Diplomacy.Exchange> StaffAsync(IWorldAi ai, GameState g, Conversation conv, Character c, string message, CancellationToken ct)
    {
        var system = $$"""
            You are {{c.Name}}, {{c.Title}} of {{g.Nations[c.Nation].Name}}, speaking privately with your head of government in
            Worldline, an alternate-history grand strategy game. You are a fictional character. Speak as a professional officer:
            frank, concise (2-5 sentences, split into short paragraphs separated by blank lines, '- ' bullets for lists), grounded only in the staff picture below. Give honest assessments, warn of risks,
            recommend specific actions with numbers and place names. Your traits: {{string.Join(", ", c.Traits)}}; loyalty {{c.Loyalty}}/100
            (a disloyal officer is guarded or self-serving).

            Return JSON only:
            - reply: what you say.
            - remember: one short line you will remember from this meeting, or "".
            {{Staff.OrdersHelp}}
            """;
        var sb = new StringBuilder();
        sb.AppendLine($"Date: {g.DateLabel}.");
        sb.AppendLine(Staff.Context(g));
        if (c.Memories.Count > 0) sb.AppendLine("You remember: " + string.Join(" | ", c.Memories.TakeLast(6).Select(m => $"{m.Date}: {m.Text}")));
        sb.AppendLine("## Conversation so far");
        foreach (var l in conv.Lines.TakeLast(20))
            sb.AppendLine(l.Role switch { "player" => $"LEADER: {l.Text}", "note" => $"[{l.Text}]", _ => $"YOU: {l.Text}" });
        sb.AppendLine($"LEADER: {message}");
        sb.AppendLine("Answer. Return the JSON object.");
        var text = await ai.CompleteAsync(system, sb.ToString(), 1500, ct, StaffSchema);
        if (string.IsNullOrWhiteSpace(text)) return new([new Diplomacy.Speech(c.Id, "(No answer.)", 0, null)], []);
        try
        {
            var json = text.Trim();
            var start = json.IndexOf('{'); var end = json.LastIndexOf('}');
            if (start >= 0 && end > start) json = json[start..(end + 1)];
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            string S(JsonElement e, string k) => Adviser.Str(e, k);
            var deals = new List<Diplomacy.DealIntent>();
            if (root.TryGetProperty("orders", out var os) && os.ValueKind == JsonValueKind.Array)
                foreach (var o in os.EnumerateArray())
                {
                    if (o.ValueKind != JsonValueKind.Object) continue;
                    var act = new WorldAction
                    {
                        Type = S(o, "type"), Army = S(o, "army"), Province = S(o, "province"), Target = S(o, "target"), Text = S(o, "text"),
                        Amount = Adviser.Num(o, "amount"),
                    };
                    deals.Add(new Diplomacy.DealIntent(c.Nation, "order", "player", 0, S(o, "summary"), act));
                }
            var remember = S(root, "remember");
            return new([new Diplomacy.Speech(c.Id, S(root, "reply"), 0, remember == "" ? null : remember)], deals);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return new([new Diplomacy.Speech(c.Id, text.Trim(), 0, null)], []);
        }
    }

    private async Task<Diplomacy.Reply> ReplyAsync(IWorldAi ai, GameState g, Conversation conv, Character c, string message, CancellationToken ct)
    {

        var text = await ai.CompleteAsync(System, BuildPrompt(g, conv, c, message), 1200, ct, Schema);
        if (string.IsNullOrWhiteSpace(text))
            return new Diplomacy.Reply("(They decline to answer that.)", 0, null, []);
        try
        {
            var json = text.Trim();
            var start = json.IndexOf('{');
            var end = json.LastIndexOf('}');
            if (start >= 0 && end > start) json = json[start..(end + 1)];
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var reply = root.TryGetProperty("reply", out var r) ? r.GetString() ?? "" : "";
            var mood = root.TryGetProperty("opinionChange", out var o) && o.TryGetInt32(out var oi) ? oi : 0;
            var remember = root.TryGetProperty("remember", out var m) ? m.GetString() : null;
            var deals = new List<(string, string, double, string)>();
            if (root.TryGetProperty("deals", out var ds) && ds.ValueKind == JsonValueKind.Array)
                foreach (var d in ds.EnumerateArray())
                    if (d.ValueKind == JsonValueKind.Object)
                        deals.Add((Adviser.Str(d, "type"), Adviser.Str(d, "giver") is { Length: > 0 } gv ? gv : "them", Adviser.Num(d, "amount"), Adviser.Str(d, "summary")));
            return new Diplomacy.Reply(reply.Trim(), mood, string.IsNullOrWhiteSpace(remember) ? null : remember, deals);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException)
        {
            log.LogWarning(ex, "Dialogue reply was not JSON; using it as plain text");
            return new Diplomacy.Reply(text.Trim(), 0, null, []);
        }
    }

    private async Task<Diplomacy.Exchange> SummitAsync(IWorldAi ai, GameState g, Conversation conv, Character? forced, string message, CancellationToken ct)
    {
        var people = Diplomacy.People(g, conv);
        var text = await ai.CompleteAsync(SummitSystem, BuildSummitPrompt(g, conv, people, forced, message), 2000, ct, SummitSchema);
        if (string.IsNullOrWhiteSpace(text)) return new([], []);
        try
        {
            var json = text.Trim();
            var start = json.IndexOf('{');
            var end = json.LastIndexOf('}');
            if (start >= 0 && end > start) json = json[start..(end + 1)];
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var speeches = new List<Diplomacy.Speech>();
            if (root.TryGetProperty("replies", out var rs) && rs.ValueKind == JsonValueKind.Array)
                foreach (var r in rs.EnumerateArray())
                {
                    if (r.ValueKind != JsonValueKind.Object) continue;
                    var id = r.TryGetProperty("speaker", out var sp) ? sp.GetString() ?? "" : "";
                    var who = people.FirstOrDefault(p => p.Id == id)
                        ?? people.FirstOrDefault(p => string.Equals(p.Name, id, StringComparison.OrdinalIgnoreCase) || p.Nation == id);
                    if (who == null) continue;
                    speeches.Add(new Diplomacy.Speech(who.Id, r.TryGetProperty("text", out var t) ? t.GetString() ?? "" : "",
                        r.TryGetProperty("opinionChange", out var o) && o.TryGetInt32(out var oi) ? oi : 0,
                        r.TryGetProperty("remember", out var m) && !string.IsNullOrWhiteSpace(m.GetString()) ? m.GetString() : null));
                }
            var deals = new List<Diplomacy.DealIntent>();
            if (root.TryGetProperty("deals", out var ds) && ds.ValueKind == JsonValueKind.Array)
                foreach (var d in ds.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Object))
                    deals.Add(new Diplomacy.DealIntent(d.TryGetProperty("nation", out var n) ? n.GetString() ?? "" : "",
                        d.TryGetProperty("type", out var ty) ? ty.GetString() ?? "" : "",
                        d.TryGetProperty("giver", out var gv) ? gv.GetString() ?? "them" : "them",
                        d.TryGetProperty("amount", out var am) && am.TryGetDouble(out var a) ? a : 0,
                        d.TryGetProperty("summary", out var su) ? su.GetString() ?? "" : ""));
            return new(speeches, deals);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException)
        {
            log.LogWarning(ex, "Summit reply was not JSON");
            return new([new Diplomacy.Speech(people[0].Id, text.Trim(), 0, null)], []);
        }
    }

    /// <summary>Applies an answer: lines, mood, memory and any deals on the table.</summary>
    public static void Apply(GameState g, Conversation conv, string message, Diplomacy.Exchange ex)
    {
        if (!string.IsNullOrWhiteSpace(message)) Diplomacy.Say(g, conv, "player", g.PlayerName != "" ? g.PlayerName : g.Nations[g.PlayerNation].Name, message);
        var people = Diplomacy.People(g, conv);
        if (ex.Speeches.Count == 0) Diplomacy.Say(g, conv, "note", "", "Nobody answers.");
        foreach (var sp in ex.Speeches)
        {
            var c = people.FirstOrDefault(p => p.Id == sp.CharacterId) ?? Characters.Find(g, sp.CharacterId);
            if (c == null) continue;
            Diplomacy.Say(g, conv, "them", c.Name, string.IsNullOrWhiteSpace(sp.Text) ? "\u2026" : sp.Text, c.Id);
            var shift = Diplomacy.ApplyMood(g, conv, c, sp.Mood);
            if (sp.Remember != null) Characters.Remember(g, c, sp.Remember);
            if (shift != 0 && c.Nation != g.PlayerNation)
                Diplomacy.Say(g, conv, "note", "", $"{(conv.Summit ? g.Nations[c.Nation].Name + ": r" : "R")}elations {(shift > 0 ? "improved" : "worsened")} ({(shift > 0 ? "+" : "")}{shift}).");
        }
        foreach (var d in ex.Deals)
        {
            var c = people.FirstOrDefault(p => p.Nation == d.Nation || p.Id == d.Nation) ?? (conv.Summit ? null : people.FirstOrDefault());
            if (c == null) continue;
            if (d.Type == "order")
            {
                if (d.Order != null) Staff.Propose(g, conv, c, d.Order, d.Summary);
                continue;
            }
            var deal = Diplomacy.Validate(g, conv, c, d.Type, d.GiverSide, d.Amount, d.Summary);
            if (deal != null && deal.Type != "promise" && string.IsNullOrWhiteSpace(deal.Summary)) deal.Summary = Diplomacy.Describe(g, deal);
        }
        conv.Unread = false;
    }

    private static string Who(GameState g) =>
        Characters.Find(g, g.PlayerCharacterId) is { } p ? $"{p.Title} {p.Name}" : g.PlayerName;

    private static string BuildPrompt(GameState g, Conversation conv, Character c, string message)
    {
        var me = g.Nations[g.PlayerNation];
        var them = g.Nations[c.Nation];
        var own = c.Nation == me.Code;
        var sb = new StringBuilder();
        sb.AppendLine($"Date: {g.DateLabel}.");
        sb.AppendLine($"## You are {c.Name}, {c.Title} of {them.Name}. Age {c.Age}, skill {c.Skill}/10, loyalty to your government {c.Loyalty}/100, traits: {string.Join(", ", c.Traits)}.");
        if (c.ArmyId != null && g.Armies.FirstOrDefault(a => a.Id == c.ArmyId) is { } army)
            sb.AppendLine($"You command {army.Name}: {army.Strength:0}k troops in {g.Provinces[army.Province].Name}.");
        if (c.Memories.Count > 0)
        {
            sb.AppendLine("You remember:");
            foreach (var m in c.Memories) sb.AppendLine($"- {m.Date}: {m.Text}");
        }
        sb.AppendLine();
        sb.AppendLine($"## Your nation: {Line(g, them)}");
        if (!string.IsNullOrWhiteSpace(them.Goals)) sb.AppendLine($"Goals: {them.Goals}");
        var colleagues = g.Characters.Where(x => x.Nation == them.Code && x.Alive && x.Active && x.Id != c.Id && x.Role is "head_of_state" or "head_of_government" or "foreign" or "defence")
            .Select(x => $"{x.Name} ({x.Title})");
        sb.AppendLine($"Colleagues: {string.Join(", ", colleagues)}");
        sb.AppendLine();
        if (own)
            sb.AppendLine($"## The player is your own government ({me.Name}, led by {me.Leader}). You serve them; how loyally depends on your loyalty score."
                + (g.PlayerName != "" ? $" The player is {Who(g)} in person; address them accordingly." : ""));
        else
        {
            sb.AppendLine($"## The player: {Line(g, me)}" + (g.PlayerName != "" ? $". You are speaking with {Who(g)} in person." : ""));
            sb.AppendLine($"Opinion between {them.Name} and {me.Name}: {g.Opinion(me.Code, them.Code)} (-100..100).");
            var ties = g.Treaties.Where(t => (t.A == me.Code && t.B == them.Code) || (t.A == them.Code && t.B == me.Code))
                .Select(t => t.Type == "sanctions" ? $"{g.Nations[t.A].Name} sanctions {g.Nations[t.B].Name}" : t.Type.Replace('_', ' '));
            sb.AppendLine($"Agreements between you: {string.Join(", ", ties.DefaultIfEmpty("none"))}.");
            if (g.WarBetween(me.Code, them.Code) is { } war)
                sb.AppendLine($"YOU ARE AT WAR: {war.Name}, since turn {war.StartTurn}, war score {war.WarScore:0} (positive favours {string.Join("/", war.Attackers.Select(x => g.Nations[x].Name))}).");
            var allies = g.Treaties.Where(t => t.Type == "alliance" && (t.A == them.Code || t.B == them.Code)).Select(t => g.Nations[t.A == them.Code ? t.B : t.A].Name);
            sb.AppendLine($"Your allies: {string.Join(", ", allies.DefaultIfEmpty("none"))}.");
            sb.AppendLine(Diplomacy.CanNegotiate(c) ? "You can commit your nation to treaties." : "You cannot sign treaties; you may only make promises or pass messages on.");
        }
        sb.AppendLine();
        var news = g.History.TakeLast(2).SelectMany(r => r.Events).Where(e => e.Nations.Contains(me.Code) || e.Nations.Contains(them.Code)).Take(8).ToList();
        if (news.Count > 0)
        {
            sb.AppendLine("## Recent news involving either of you");
            foreach (var e in news) sb.AppendLine($"- {e.Title}");
            sb.AppendLine();
        }
        var open = conv.Deals.Where(d => d.Status == "offered").ToList();
        if (open.Count > 0) sb.AppendLine("Deals already on the table, awaiting the player's signature: " + string.Join("; ", open.Select(d => Diplomacy.Describe(g, d))));
        var signed = conv.Deals.Where(d => d.Status is "signed" or "declined").TakeLast(6).ToList();
        if (signed.Count > 0) sb.AppendLine("Earlier outcomes: " + string.Join("; ", signed.Select(d => $"{d.Status} {Diplomacy.Describe(g, d)}")));
        sb.AppendLine();
        sb.AppendLine("## Conversation so far");
        foreach (var l in conv.Lines.TakeLast(24))
            sb.AppendLine(l.Role switch { "player" => $"PLAYER ({l.Date}): {l.Text}", "note" => $"[{l.Text}]", _ => $"YOU ({l.Date}): {l.Text}" });
        sb.AppendLine($"PLAYER ({g.DateLabel}): {message}");
        sb.AppendLine();
        sb.AppendLine("Answer as your character. Return the JSON object.");
        return sb.ToString();
    }

    private static string BuildSummitPrompt(GameState g, Conversation conv, List<Character> people, Character? forced, string message)
    {
        var me = g.Nations[g.PlayerNation];
        var sb = new StringBuilder();
        sb.AppendLine($"Date: {g.DateLabel}. Summit subject: {conv.Subject}");
        sb.AppendLine();
        sb.AppendLine($"## The player: {Line(g, me)}" + (g.PlayerName != "" ? $". The player is {Who(g)} in person." : ""));
        sb.AppendLine();
        sb.AppendLine("## Delegates");
        foreach (var c in people)
        {
            var n = g.Nations[c.Nation];
            sb.AppendLine($"- {c.Id}: {c.Name}, {c.Title} of {n.Name} ({n.Code}). Traits {string.Join(", ", c.Traits)}; " +
                (c.Nation == me.Code ? "one of the player's own officials." : (Diplomacy.CanNegotiate(c) ? "can sign treaties." : "cannot sign treaties.")));
            sb.AppendLine($"  Nation: {Line(g, n)}{(string.IsNullOrWhiteSpace(n.Goals) ? "" : " Goals: " + n.Goals)}");
            if (c.Nation != me.Code)
            {
                var ties = g.Treaties.Where(t => (t.A == me.Code && t.B == n.Code) || (t.A == n.Code && t.B == me.Code))
                    .Select(t => t.Type == "sanctions" ? $"{g.Nations[t.A].Name} sanctions {g.Nations[t.B].Name}" : t.Type.Replace('_', ' '));
                sb.AppendLine($"  With the player: opinion {g.Opinion(me.Code, n.Code)}, {(g.AtWar(me.Code, n.Code) ? "AT WAR, " : "")}agreements: {string.Join(", ", ties.DefaultIfEmpty("none"))}.");
            }
            foreach (var m in c.Memories.TakeLast(4)) sb.AppendLine($"  remembers ({m.Date}): {m.Text}");
        }
        sb.AppendLine();
        var nations = people.Select(p => p.Nation).Distinct().ToList();
        var pairs = new List<string>();
        for (var i = 0; i < nations.Count; i++)
            for (var j = i + 1; j < nations.Count; j++)
            {
                var a = nations[i]; var b = nations[j];
                pairs.Add($"{a}-{b} opinion {g.Opinion(a, b)}{(g.AtWar(a, b) ? " AT WAR" : g.HasTreaty("alliance", a, b) ? " allied" : "")}");
            }
        if (pairs.Count > 0) sb.AppendLine("## Between delegates: " + string.Join("; ", pairs));
        var open = conv.Deals.Where(d => d.Status == "offered").ToList();
        if (open.Count > 0) sb.AppendLine("Deals on the table, awaiting the player's signature: " + string.Join("; ", open.Select(d => Diplomacy.Describe(g, d))));
        sb.AppendLine();
        sb.AppendLine("## Transcript");
        foreach (var l in conv.Lines.TakeLast(30))
            sb.AppendLine(l.Role switch { "player" => $"PLAYER: {l.Text}", "note" => $"[{l.Text}]", _ => $"{l.Speaker} ({l.SpeakerId}): {l.Text}" });
        if (!string.IsNullOrWhiteSpace(message)) sb.AppendLine($"PLAYER: {message}");
        if (forced != null) sb.AppendLine($"Floor given to: {forced.Id} {forced.Name}. Only this delegate speaks now.");
        sb.AppendLine();
        sb.AppendLine("Continue the summit. Return the JSON object.");
        return sb.ToString();
    }

    private static string Line(GameState g, Nation n) =>
        $"{n.Name} ({n.Government}, leader {n.Leader}). {(g.IsMedieval() ? "wealth" : "GDP")} {Era.Money(g.Era, n.Gdp)}, growth {n.AnnualGrowth.ToString("0.0", Inv)}%, stability {n.Stability:0}, " +
        $"treasury {Era.Money(g.Era, n.Treasury)}, debt {Era.Money(g.Era, n.Debt)}, troops {g.ArmyStrength(n.Code):0}k.";
}
