using System.Globalization;

namespace Worldline.Api.Domain;

/// <summary>A direct conversation between the player and one character (a foreign leader, an envoy, or one of the player's own people).</summary>
public sealed class Conversation
{
    public string Id { get; set; } = "";
    /// <summary>The counterpart's nation (the player's own code for internal talks).</summary>
    public string Nation { get; set; } = "";
    public string CharacterId { get; set; } = "";
    public string Subject { get; set; } = "";
    public int StartedTurn { get; set; }
    public int UpdatedTurn { get; set; }
    /// <summary>They reached out first (an envoy).</summary>
    public bool Incoming { get; set; }
    public bool Unread { get; set; }
    public List<ChatLine> Lines { get; set; } = [];
    public List<Deal> Deals { get; set; } = [];
    /// <summary>A summit: several people at one table (Participants holds their character ids).</summary>
    public bool Summit { get; set; }
    public List<string> Participants { get; set; } = [];
    /// <summary>Opinion moved by talking this turn, per nation, capped so charm alone can't buy an alliance.</summary>
    public Dictionary<string, int> Shifts { get; set; } = [];
    public int ShiftTurn { get; set; }
}

public sealed class ChatLine
{
    /// <summary>player | them | note</summary>
    public string Role { get; set; } = "";
    public string Speaker { get; set; } = "";
    public string SpeakerId { get; set; } = "";
    public string Text { get; set; } = "";
    public int Turn { get; set; }
    public string Date { get; set; } = "";
}

/// <summary>Something offered or agreed in talks. The player signs it to make it real.</summary>
public sealed class Deal
{
    public string Id { get; set; } = "";
    /// <summary>trade_deal | form_alliance | non_aggression | military_access | transfer_money | lift_sanctions | make_peace | promise</summary>
    public string Type { get; set; } = "";
    /// <summary>The nation that gives or grants (actor); the other side receives (target).</summary>
    public string Giver { get; set; } = "";
    public string Receiver { get; set; } = "";
    public double Amount { get; set; }
    public string Summary { get; set; } = "";
    /// <summary>offered | signed | declined | expired | failed</summary>
    public string Status { get; set; } = "offered";
    public string Result { get; set; } = "";
    public int Turn { get; set; }
    /// <summary>For type "order": what the player's staff will carry out once confirmed.</summary>
    public WorldAction? Order { get; set; }
}

public static class Diplomacy
{
    public static readonly string[] DealTypes =
        ["trade_deal", "form_alliance", "non_aggression", "military_access", "grant_base", "send_troops", "grant_concession", "transfer_money", "loan", "invest_abroad", "share_tech", "arms_sale", "lift_sanctions", "make_peace", "promise"];

    /// <summary>Roles that can bind their nation to a treaty.</summary>
    public static readonly string[] Negotiators = ["head_of_state", "head_of_government", "foreign"];

    public static bool CanNegotiate(Character c) => Negotiators.Contains(c.Role);

    /// <summary>Who answers when the player contacts a nation rather than a person.</summary>
    public static Character? Spokesperson(GameState g, string nation) =>
        Characters.Holder(g, nation, "foreign") ?? Characters.Holder(g, nation, "head_of_government") ?? Characters.Holder(g, nation, "head_of_state");

    /// <summary>The people on the other side of the table, alive and reachable.</summary>
    public static List<Character> People(GameState g, Conversation conv)
    {
        var ids = conv.Summit ? conv.Participants : [conv.CharacterId];
        return ids.Select(id => Characters.Find(g, id)).Where(c => c != null && c.Alive).Select(c => c!).ToList();
    }

    /// <summary>Who speaks for a nation in this conversation.</summary>
    public static Character? PartyFor(GameState g, Conversation conv, string nation) =>
        People(g, conv).FirstOrDefault(c => c.Nation == nation) ?? Spokesperson(g, nation);

    /// <summary>The foreign side of a deal.</summary>
    public static string Counterpart(GameState g, Deal d) => d.Giver == g.PlayerNation ? d.Receiver : d.Giver;

    /// <summary>Replace anyone who left office or died with whoever now speaks for their nation.</summary>
    public static void Refresh(GameState g, Conversation conv)
    {
        string Fix(string id)
        {
            var c = Characters.Find(g, id);
            if (c != null && c.Alive && (c.Active || c.Nation == g.PlayerNation)) return id;
            var nation = c?.Nation ?? conv.Nation;
            return Spokesperson(g, nation)?.Id ?? id;
        }
        conv.CharacterId = Fix(conv.CharacterId);
        conv.Participants = conv.Participants.Select(Fix).Distinct().ToList();
    }

    public static Conversation OpenSummit(GameState g, List<Character> people, string subject)
    {
        var conv = new Conversation
        {
            Id = $"C{g.NextConversationId++}", Summit = true, Nation = people[0].Nation, CharacterId = people[0].Id,
            Participants = people.Select(p => p.Id).Distinct().ToList(), Subject = subject, StartedTurn = g.Turn, UpdatedTurn = g.Turn,
        };
        g.Conversations.Add(conv);
        Say(g, conv, "note", "", $"Summit convened: {string.Join(", ", people.Select(p => $"{p.Name} ({g.Nations[p.Nation].Name})"))}.");
        return conv;
    }

    public static Conversation Open(GameState g, Character c, bool incoming, string subject)
    {
        var existing = g.Conversations.FirstOrDefault(x => !x.Summit && x.CharacterId == c.Id);
        if (existing != null) return existing;
        var conv = new Conversation
        {
            Id = $"C{g.NextConversationId++}", Nation = c.Nation, CharacterId = c.Id, Subject = subject,
            StartedTurn = g.Turn, UpdatedTurn = g.Turn, Incoming = incoming,
        };
        g.Conversations.Add(conv);
        return conv;
    }

    public static void Say(GameState g, Conversation conv, string role, string speaker, string text, string speakerId = "")
    {
        conv.Lines.Add(new ChatLine { Role = role, Speaker = speaker, SpeakerId = speakerId, Text = text.Trim(), Turn = g.Turn, Date = g.DateLabel });
        if (conv.Lines.Count > 120) conv.Lines.RemoveRange(0, conv.Lines.Count - 120);
        conv.UpdatedTurn = g.Turn;
    }

    /// <summary>Shift relations from talk, at most ±12 per conversation per month.</summary>
    public static int ApplyMood(GameState g, Conversation conv, Character c, int change)
    {
        if (conv.ShiftTurn != g.Turn) { conv.ShiftTurn = g.Turn; conv.Shifts.Clear(); }
        var so = conv.Shifts.GetValueOrDefault(c.Nation);
        change = Math.Clamp(change, -5, 5);
        var room = change >= 0 ? 12 - so : -12 - so;
        change = change >= 0 ? Math.Min(change, Math.Max(0, room)) : Math.Max(change, Math.Min(0, room));
        if (change == 0) return 0;
        conv.Shifts[c.Nation] = so + change;
        if (c.Nation == g.PlayerNation) c.Loyalty = Math.Clamp(c.Loyalty + change, 0, 100);
        else g.AddOpinion(g.PlayerNation, c.Nation, change);
        return change;
    }

    /// <summary>Checks a deal the counterpart offers; returns null if it makes no sense.</summary>
    public static Deal? Validate(GameState g, Conversation conv, Character c, string type, string giverSide, double amount, string summary)
    {
        type = type.Trim().ToLowerInvariant();
        if (!DealTypes.Contains(type)) return null;
        var me = g.PlayerNation;
        var them = c.Nation;
        if (them == me) return type == "promise" ? NewDeal(g, conv, type, them, me, 0, summary) : null; // own people make promises, not treaties
        if (type != "promise" && !CanNegotiate(c)) return null;
        var giver = giverSide == "player" ? me : them;
        var receiver = giver == me ? them : me;
        switch (type)
        {
            case "trade_deal" when g.HasTreaty("trade", me, them) || g.AtWar(me, them): return null;
            case "form_alliance" when g.HasTreaty("alliance", me, them) || g.AtWar(me, them): return null;
            case "non_aggression" when g.HasTreaty("non_aggression", me, them) || g.AtWar(me, them): return null;
            case "military_access" when g.HasTreaty("military_access", giver, receiver): return null;
            case "make_peace" when !g.AtWar(me, them): return null;
            case "lift_sanctions" when !g.Treaties.Any(t => t.Type == "sanctions" && t.A == giver && t.B == receiver): return null;
            case "transfer_money":
            case "loan":
            case "invest_abroad":
            {
                var cap = Math.Max(0.1, g.Nations[giver].Gdp * (type == "loan" ? 0.1 : 0.05));
                amount = Math.Clamp(amount <= 0 ? cap / 5 : amount, Math.Min(0.1, cap), cap);
                amount = Math.Round(amount, g.IsMedieval() ? 4 : 1);
                break;
            }
            case "arms_sale":
            {
                // The receiver buys; the cap is what the buyer can pay.
                var cap = Math.Max(0.1, g.Nations[receiver].Gdp * 0.05);
                amount = Math.Round(Math.Clamp(amount <= 0 ? cap / 5 : amount, Math.Min(0.1, cap), cap), g.IsMedieval() ? 4 : 1);
                break;
            }
            case "share_tech":
                amount = Math.Clamp(amount <= 0 ? 6 : amount, 1, 24);
                break;
            case "grant_base" when g.AtWar(me, them) || g.HasBase(receiver, giver): return null;
            case "grant_base": amount = 0; break;
            case "send_troops" when g.AtWar(me, them): return null;
            case "send_troops":
            {
                var pool = g.Armies.Where(a => a.Owner == giver && a.LentBy == null).Sum(a => a.Strength);
                if (pool < 1) return null;
                amount = Math.Round(Math.Clamp(amount <= 0 ? pool * 0.15 : amount, 0.5, pool * 0.5), 1);
                break;
            }
            case "grant_concession" when g.AtWar(me, them): return null;
            case "grant_concession": amount = Math.Clamp(Math.Round(amount <= 0 ? 1 : amount), 1, 5); break;
            case "trade_deal":
                amount = Math.Clamp(amount <= 0 ? 0.5 : amount, 0.1, 2);
                break;
        }
        // Don't stack the same open offer twice.
        if (conv.Deals.Any(d => d.Status == "offered" && d.Type == type && d.Giver == giver && d.Receiver == receiver)) return null;
        return NewDeal(g, conv, type, giver, receiver, amount, summary);
    }

    private static Deal NewDeal(GameState g, Conversation conv, string type, string giver, string receiver, double amount, string summary)
    {
        var d = new Deal { Id = $"{conv.Id}-D{conv.Deals.Count + 1}", Turn = g.Turn, Type = type, Giver = giver, Receiver = receiver, Amount = amount, Summary = summary.Trim() };
        conv.Deals.Add(d);
        return d;
    }

    public static string Describe(GameState g, Deal d)
    {
        string N(string code) => g.Nations.TryGetValue(code, out var n) ? n.Name : code;
        return d.Type switch
        {
            "trade_deal" => $"Trade agreement between {N(d.Giver)} and {N(d.Receiver)}",
            "form_alliance" => $"Defensive alliance between {N(d.Giver)} and {N(d.Receiver)}",
            "non_aggression" => $"Non-aggression pact between {N(d.Giver)} and {N(d.Receiver)}",
            "military_access" => $"{N(d.Giver)} grants military access to {N(d.Receiver)}",
            "grant_base" => $"{N(d.Giver)} lets {N(d.Receiver)} open a {(g.IsMedieval() ? "garrison" : "military base")} on its soil",
            "send_troops" => $"{N(d.Giver)} sends {d.Amount:0.#}k troops to fight under {N(d.Receiver)}'s command",
            "grant_concession" => $"{N(d.Giver)} grants {N(d.Receiver)} a {(g.IsMedieval() ? "mining or trading charter" : "resource concession")} ({d.Amount:0} level{(d.Amount >= 2 ? "s" : "")})",
            "transfer_money" => $"{N(d.Giver)} pays {Era.Money(g.Era, d.Amount)} to {N(d.Receiver)}",
            "loan" => $"{N(d.Giver)} lends {Era.Money(g.Era, d.Amount)} to {N(d.Receiver)}",
            "invest_abroad" => $"{N(d.Giver)} invests {Era.Money(g.Era, d.Amount)} in {N(d.Receiver)}",
            "share_tech" => $"{N(d.Giver)} shares technology with {N(d.Receiver)} ({d.Amount:0} months of research)",
            "arms_sale" => $"{N(d.Giver)} sells arms worth {Era.Money(g.Era, d.Amount)} to {N(d.Receiver)}",
            "lift_sanctions" => $"{N(d.Giver)} lifts sanctions on {N(d.Receiver)}",
            "make_peace" => $"Peace between {N(d.Giver)} and {N(d.Receiver)}",
            "order" => $"Order: {d.Summary}",
            _ => d.Summary,
        };
    }

    /// <summary>The player signs a deal: it takes effect now, and both sides remember it.</summary>
    public static string Sign(GameState g, Conversation conv, Deal d, Random rng)
    {
        if (d.Status != "offered") throw new ActionException("This deal is no longer on the table.");
        if (d.Type == "order" && d.Order != null)
        {
            var officer = Characters.Find(g, conv.CharacterId);
            string done;
            try { done = ActionApplier.Apply(g, d.Order, rng); }
            catch (ActionException ex) { d.Status = "failed"; d.Result = ex.Message; Say(g, conv, "note", "", $"Order failed: {ex.Message}"); throw; }
            d.Status = "signed";
            d.Result = done;
            Say(g, conv, "note", "", $"Ordered: {done}");
            Characters.Remember(g, officer, $"Carried out orders: {d.Summary}");
            HighCommand.Log(g, g.Nations[g.PlayerNation], d.Order.Type is "fleet_mission" or "move_fleet" or "refit_fleet" or "build_ship" ? "navy"
                : d.Order.Type is "squadron_mission" or "rebase_squadron" or "build_squadron" or "air_strike" or "missile_strike" or "buy_air" ? "air" : "army", done);
            g.PendingNotes.Add(done);
            return done;
        }
        var nation = d.Type == "promise" && d.Giver == d.Receiver ? d.Giver : Counterpart(g, d);
        var c = PartyFor(g, conv, nation);
        string result;
        if (d.Type == "promise")
        {
            result = $"Agreed: {d.Summary}";
            // Promises bind: the game master sees them every month until they expire and must honour or punish them.
            g.Commitments.Add(new Commitment { Nation = nation, Summary = d.Summary, Turn = g.Turn, Until = g.Turn + 12 });
        }
        else
        {
            try { result = ActionApplier.Apply(g, new WorldAction { Type = d.Type, Actor = d.Giver, Target = d.Receiver, Amount = d.Amount, Text = d.Summary }, rng); }
            catch (ActionException ex) { d.Status = "failed"; d.Result = ex.Message; throw; }
        }
        d.Status = "signed";
        d.Result = result;
        var them = g.Nations[nation];
        Say(g, conv, "note", "", $"Signed: {Describe(g, d)}.");
        Characters.Remember(g, c, $"Agreed with {g.Nations[g.PlayerNation].Name}: {Describe(g, d)}{(string.IsNullOrWhiteSpace(d.Summary) ? "" : $" ({d.Summary})")}");
        if (nation != g.PlayerNation)
            Characters.RememberAll(g, g.PlayerNation, $"Signed with {them.Name}: {Describe(g, d)}", "head_of_government", "foreign");
        g.PendingNotes.Add($"Talks with {them.Name}: {result}");
        return result;
    }

    public static void Decline(GameState g, Conversation conv, Deal d)
    {
        if (d.Status != "offered") throw new ActionException("This deal is no longer on the table.");
        d.Status = "declined";
        Say(g, conv, "note", "", $"Declined: {Describe(g, d)}.");
        var nation = Counterpart(g, d);
        if (nation != g.PlayerNation)
        {
            g.AddOpinion(g.PlayerNation, nation, conv.Incoming ? -3 : -1);
            Characters.Remember(g, PartyFor(g, conv, nation), $"{g.Nations[g.PlayerNation].Name} turned down: {Describe(g, d)}");
        }
    }

    /// <summary>Month end: stale offers lapse, and foreign governments reach out on their own.</summary>
    public static void EndOfTurn(GameState g, TurnReport report, Random rng)
    {
        foreach (var conv in g.Conversations)
            foreach (var d in conv.Deals.Where(d => d.Status == "offered" && g.Turn - d.Turn > 2))
                d.Status = "expired";
        Envoys(g, report, rng);
    }

    // ---------------- envoys: nations that contact the player unprompted ----------------

    private static void Envoys(GameState g, TurnReport report, Random rng)
    {
        var me = g.PlayerNation;
        if (!g.Nations.TryGetValue(me, out var player)) return;
        var myPower = g.ArmyStrength(me);
        var candidates = new List<(Nation N, string Kind, double Weight)>();
        foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Code != me))
        {
            if (g.Conversations.Any(c => c.Nation == n.Code && c.UpdatedTurn >= g.Turn - 3)) continue; // talked recently
            var op = g.Opinion(me, n.Code);
            var weight = Math.Sqrt(Math.Max(1, n.Gdp)) / 10 + (IsNeighbour(g, me, n.Code) ? 1.5 : 0);
            if (g.AtWar(me, n.Code))
            {
                var war = g.WarBetween(me, n.Code)!;
                var months = g.Turn - war.StartTurn;
                if (months >= 3 && g.ArmyStrength(n.Code) < myPower * 0.9) candidates.Add((n, "peace", weight * 3));
                continue;
            }
            if (g.Treaties.Any(t => t.Type == "sanctions" && t.A == me && t.B == n.Code) && op > -40) candidates.Add((n, "plea_sanctions", weight));
            if (op >= 55 && !g.HasTreaty("alliance", me, n.Code) && SharesRival(g, me, n.Code)) candidates.Add((n, "alliance", weight * 1.5));
            if (op >= 20 && !g.HasTreaty("trade", me, n.Code) && !g.Treaties.Any(t => t.Type == "sanctions" && (t.A == me || t.B == me) && (t.A == n.Code || t.B == n.Code)))
                candidates.Add((n, "trade", weight));
            if (op >= 35 && n.Gdp < player.Gdp * 0.15 && (n.Stability < 45 || n.Treasury <= 0)) candidates.Add((n, "aid", weight * 0.8));
            if (op <= -55 && g.ArmyStrength(n.Code) > myPower * 1.2 && IsNeighbour(g, me, n.Code)) candidates.Add((n, "warning", weight * 1.2));
            if (op is > -30 and < 15 && !g.HasTreaty("non_aggression", me, n.Code) && IsNeighbour(g, me, n.Code)) candidates.Add((n, "pact", weight * 0.6));
        }
        if (candidates.Count == 0) return;
        var count = rng.NextDouble() < 0.55 ? 1 : rng.NextDouble() < 0.5 ? 2 : 0;
        for (var i = 0; i < count && candidates.Count > 0; i++)
        {
            var pick = Pick(candidates, rng);
            candidates.RemoveAll(x => x.N.Code == pick.N.Code);
            var envoy = Spokesperson(g, pick.N.Code);
            if (envoy == null) continue;
            var conv = Open(g, envoy, incoming: true, Subject(pick.Kind));
            conv.Incoming = true;
            conv.Unread = true;
            var (text, deal) = EnvoyMessage(g, pick.N, envoy, pick.Kind, rng);
            Say(g, conv, "them", envoy.Name, text);
            if (deal != null)
            {
                var d = Validate(g, conv, envoy, deal.Value.Type, deal.Value.GiverSide, deal.Value.Amount, deal.Value.Summary);
                if (d != null) d.Turn = g.Turn;
            }
            report.Events.Add(new WorldEvent
            {
                Title = $"{pick.N.Name} sends an envoy",
                Description = $"{envoy.Title} {envoy.Name} has asked for talks: {Subject(pick.Kind).ToLowerInvariant()}. Open the Talks panel to reply.",
                Kind = "diplomacy", Nations = [pick.N.Code, me], Location = pick.N.CapitalProvince ?? pick.N.Code, Province = pick.N.CapitalProvince ?? "",
                Source = "world", Day = rng.Next(3, 27),
            });
        }
    }

    private static string Subject(string kind) => kind switch
    {
        "peace" => "Peace feelers",
        "plea_sanctions" => "Request to lift sanctions",
        "alliance" => "Proposal for an alliance",
        "trade" => "Trade proposal",
        "aid" => "Request for aid",
        "warning" => "A warning",
        "pact" => "Proposal for a non-aggression pact",
        _ => "Talks",
    };

    private static (string Text, (string Type, string GiverSide, double Amount, string Summary)? Deal) EnvoyMessage(GameState g, Nation n, Character c, string kind, Random rng)
    {
        var you = g.Nations[g.PlayerNation].Name;
        string R(params string[] options) => options[rng.Next(options.Length)];
        return kind switch
        {
            "peace" => (R($"This war has cost both our peoples enough. {n.Name} is prepared to stop the fighting on the present lines. Will {you} talk?",
                          $"I am authorised to discuss an end to hostilities. Neither of us gains from another winter of this."),
                        ("make_peace", "them", 0, "Ceasefire and peace on current lines")),
            "plea_sanctions" => (R($"Your sanctions are hurting ordinary people in {n.Name}, not our government. We ask that you lift them, and we are ready to make gestures in return.",
                                   $"We would like to put our relationship back on a normal footing. Lifting the sanctions would be the first step."),
                                 ("lift_sanctions", "player", 0, "Lift sanctions")),
            "alliance" => (R($"We face the same threats, and we would face them better together. {n.Name} proposes a defensive alliance with {you}.",
                             $"My government has authorised me to offer {you} a mutual defence treaty. An attack on one would be an attack on both."),
                           ("form_alliance", "them", 0, "Mutual defence treaty")),
            "trade" => (R($"Our businesses already want each other's markets. Let us give them a proper agreement: lower tariffs, simpler customs, more investment.",
                          $"{n.Name} would like to open a trade agreement with {you}. I think the figures speak for themselves."),
                        ("trade_deal", "them", Math.Round(0.3 + rng.NextDouble() * 0.7, 1), "Tariff reductions and investment")),
            "aid" => (R($"I will be frank: {n.Name} is in difficulty. A loan from {you} now would not be forgotten.",
                        $"Our treasury is under severe strain. We ask {you} for financial support, and we will remember who helped us."),
                      ("transfer_money", "player", Math.Round(Math.Clamp(g.Nations[g.PlayerNation].Gdp * 0.002, 0.5, 15), 1), "Emergency loan")),
            "warning" => (R($"I have been asked to deliver a message. {n.Name} is watching your behaviour closely, and our patience is not unlimited.",
                            $"Let me be direct. If {you} continues on its present course, {n.Name} will act to protect its interests."), null),
            "pact" => (R($"Our borders have been tense for too long. {n.Name} proposes that we each pledge not to attack the other.",
                         $"Perhaps we will never be friends, but we can agree not to be enemies. A non-aggression pact?"),
                       ("non_aggression", "them", 0, "Mutual pledge of non-aggression")),
            _ => ("We would like to talk.", null),
        };
    }

    private static (Nation N, string Kind, double Weight) Pick(List<(Nation N, string Kind, double Weight)> items, Random rng)
    {
        var total = items.Sum(x => x.Weight);
        var r = rng.NextDouble() * total;
        foreach (var x in items) { r -= x.Weight; if (r <= 0) return x; }
        return items[^1];
    }

    public static bool IsNeighbour(GameState g, string a, string b) =>
        g.ProvincesOf(a).Any(p => p.Neighbors.Any(id => g.Provinces.TryGetValue(id, out var q) && q.Owner == b));

    private static bool SharesRival(GameState g, string a, string b) =>
        g.Nations.Values.Any(n => n.Alive && n.Code != a && n.Code != b && g.Opinion(a, n.Code) <= -40 && g.Opinion(b, n.Code) <= -40);

    // ---------------- offline replies: rule-based, so talks work without an AI key ----------------

    public sealed record Reply(string Text, int Mood, string? Remember, List<(string Type, string GiverSide, double Amount, string Summary)> Deals);

    /// <summary>One person's contribution to a conversation.</summary>
    public sealed record Speech(string CharacterId, string Text, int Mood, string? Remember);
    public sealed record DealIntent(string Nation, string Type, string GiverSide, double Amount, string Summary, WorldAction? Order = null);
    /// <summary>Everything said and offered in answer to the player.</summary>
    public sealed record Exchange(List<Speech> Speeches, List<DealIntent> Deals);

    public static Exchange ToExchange(Character c, Reply r) =>
        new([new Speech(c.Id, r.Text, r.Mood, r.Remember)], r.Deals.Select(d => new DealIntent(c.Nation, d.Type, d.GiverSide, d.Amount, d.Summary)).ToList());

    /// <summary>Offline summit: the people addressed answer (or up to three at the table), each in their own voice.</summary>
    public static Exchange OfflineSummit(GameState g, Conversation conv, string message, Character? forced, Random rng)
    {
        var people = People(g, conv);
        var m = message.ToLowerInvariant();
        List<Character> speakers;
        if (forced != null) speakers = [forced];
        else
        {
            speakers = people.Where(p => m.Contains(g.Nations[p.Nation].Name.ToLowerInvariant()) || m.Contains(p.Name.Split(' ')[^1].ToLowerInvariant())).ToList();
            if (speakers.Count == 0) speakers = people.OrderBy(_ => rng.Next()).Take(3).ToList();
        }
        var speeches = new List<Speech>();
        var deals = new List<DealIntent>();
        foreach (var c in speakers)
        {
            Reply r;
            if (string.IsNullOrWhiteSpace(message))
            {
                var n = g.Nations[c.Nation];
                var op = g.Opinion(g.PlayerNation, n.Code);
                r = new Reply(string.IsNullOrWhiteSpace(n.Goals)
                    ? $"{n.Name} comes to this table in good faith{(op < -20 ? ", whatever our differences" : "")}. We want stability and fair dealing."
                    : $"Let me set out where {n.Name} stands. {n.Goals.TrimEnd('.')}.", 0, null, []);
            }
            else r = OfflineReply(g, conv, c, message, rng);
            var ex = ToExchange(c, r);
            speeches.AddRange(ex.Speeches);
            deals.AddRange(ex.Deals);
        }
        return new Exchange(speeches, deals);
    }

    private static readonly (string Key, string[] Words)[] Intents =
    [
        ("peace", ["peace", "ceasefire", "armistice", "truce"]),
        ("alliance", ["alliance", "ally", "allied", "mutual defen", "defence pact", "defense pact"]),
        ("trade", ["trade", "tariff", "market", "export", "import", "commerce"]),
        ("non-aggression pact", ["non-aggression", "non aggression", "nonaggression", "not attack"]),
        ("military access", ["access", "passage", "transit", "pass through"]),
        ("sanctions", ["sanction"]),
        ("loan", ["loan", "aid", "money", "fund", "financ", "billion"]),
    ];

    public static Reply OfflineReply(GameState g, Conversation conv, Character c, string message, Random rng)
    {
        var lower = message.ToLowerInvariant();
        var asked = Intents.Where(i => i.Words.Any(w => lower.Contains(w))).Select(i => i.Key).ToList();
        if (asked.Count > 1 && c.Nation != g.PlayerNation)
        {
            // Several proposals at once: answer each in turn.
            var parts = asked.Select(k => OfflineReplyOne(g, conv, c, k, rng)).ToList();
            return new Reply(string.Join(" ", parts.Select(p => p.Text)), (int)Math.Round(parts.Average(p => p.Mood)),
                parts.Select(p => p.Remember).FirstOrDefault(r => r != null), parts.SelectMany(p => p.Deals).ToList());
        }
        return OfflineReplyOne(g, conv, c, message, rng);
    }

    private static Reply OfflineReplyOne(GameState g, Conversation conv, Character c, string message, Random rng)
    {
        var m = message.ToLowerInvariant();
        var me = g.PlayerNation;
        var player = g.Nations[me];
        var them = g.Nations[c.Nation];
        var deals = new List<(string, string, double, string)>();
        bool Has(params string[] words) => words.Any(w => m.Contains(w));
        string R(params string[] options) => options[rng.Next(options.Length)];

        if (c.Nation == me) return OwnAdvice(g, c, m, rng);

        var op = g.Opinion(me, them.Code);
        var stronger = g.ArmyStrength(them.Code) > g.ArmyStrength(me) * 1.2;
        var canSign = CanNegotiate(c);
        var mood = Has("thank", "friend", "respect", "admire", "partner", "congratulat") ? 2 : 0;
        if (Has("or else", "threat", "destroy", "crush", "regret", "ultimatum", "invade")) mood = -4;

        if (Has("peace", "ceasefire", "armistice", "truce") && g.AtWar(me, them.Code))
        {
            var war = g.WarBetween(me, them.Code)!;
            var losing = (war.Attackers.Contains(them.Code) ? -war.WarScore : war.WarScore) > 15 || g.ArmyStrength(them.Code) < g.ArmyStrength(me) * 0.8;
            if (canSign && (losing || g.Turn - war.StartTurn > 10))
            {
                deals.Add(("make_peace", "them", 0, "Peace on current lines"));
                return new(R("Very well. Enough blood has been spilled. We will sign.", "My government is prepared to end this war. Let us put it in writing."), 3, $"Agreed to discuss peace with {player.Name}", deals);
            }
            return new(R("Peace? You will have peace when our aims are met.", "We are not ready to end this war on the present terms."), -1, null, deals);
        }
        if (g.AtWar(me, them.Code))
            return new(R("We are at war. I will not waste words on pleasantries.", "Say what you came to say. Our soldiers are still fighting yours."), mood, null, deals);

        if (Has("alliance", "ally", "allied", "mutual defen", "defence pact", "defense pact"))
        {
            if (canSign && op >= 50) { deals.Add(("form_alliance", "them", 0, "Mutual defence treaty")); return new(R($"{them.Name} would be honoured to stand with {player.Name}.", "An alliance makes sense for both of us. I can agree to that."), 3, $"Agreed an alliance in principle with {player.Name}", deals); }
            return new(op >= 20 ? R("We are friends, but an alliance is a serious step. Let us build more trust first.", "Not yet. Show us that our interests truly align.")
                                : R("An alliance? Our relations are nowhere near that point.", "I am afraid my government would never approve that."), -1, null, deals);
        }
        if (Has("trade", "tariff", "market", "export", "import", "commerce"))
        {
            if (g.HasTreaty("trade", me, them.Code)) return new("We already have a trade agreement, and it is working well.", 1, null, deals);
            if (canSign && op >= 0) { deals.Add(("trade_deal", "them", 0.6, "Reduced tariffs and investment")); return new(R("Trade benefits us both. I can agree to an agreement.", "Our businesses will be delighted. Let us sign."), 2, null, deals); }
            return new(R("With relations as they are, a trade agreement would be hard to sell at home.", "Perhaps later. First we need to see better faith from your side."), 0, null, deals);
        }
        if (Has("non-aggression", "non aggression", "nonaggression", "pact", "not attack"))
        {
            if (canSign && op >= -25) { deals.Add(("non_aggression", "them", 0, "Mutual pledge of non-aggression")); return new("A pledge not to attack each other costs nothing and calms our borders. Agreed.", 2, null, deals); }
            return new("I do not trust your government's word enough to sign such a pledge.", -1, null, deals);
        }
        if (Has("access", "passage", "transit", "pass through"))
        {
            if (canSign && op >= 35) { deals.Add(("military_access", "them", 0, "Passage for your armies")); return new("Your forces may pass through our territory. We expect them to behave.", 1, null, deals); }
            return new("Foreign troops on our soil? No.", -1, null, deals);
        }
        if (Has("sanction"))
        {
            if (g.Treaties.Any(t => t.Type == "sanctions" && t.A == them.Code && t.B == me))
            {
                if (canSign && op >= -15) { deals.Add(("lift_sanctions", "them", 0, "Lift sanctions")); return new("We have made our point. My government is willing to lift the sanctions.", 2, null, deals); }
                return new("The sanctions stay until your government changes course.", -1, null, deals);
            }
            return new("Sanctions? We would rather avoid that path entirely.", 0, null, deals);
        }
        if (Has("loan", "aid", "money", "fund", "financ", "billion"))
        {
            if (canSign && op >= 40 && them.Gdp > player.Gdp * 0.8 && them.Treasury > 1)
            {
                deals.Add(("transfer_money", "them", Math.Round(Math.Clamp(them.Gdp * 0.0005, 0.5, 6), 1), "Financial support"));
                return new("We can help. Consider it an investment in our friendship.", 2, $"Offered financial support to {player.Name}", deals);
            }
            return new("Our budget is stretched as it is. I cannot promise money.", 0, null, deals);
        }
        if (Has("goal", "want", "plan", "intend", "priorit", "what do you"))
            return new(string.IsNullOrWhiteSpace(them.Goals) ? "Our priorities are stability at home and good relations abroad." : $"Since you ask plainly: {them.Goals.TrimEnd('.')}.", 1, null, deals);
        if (mood < 0)
            return new(stronger ? R("Careful. You are in no position to make threats.", "I will pretend I did not hear that.") : R("There is no need for that tone. We want no trouble.", "Let us lower our voices, please."), mood, $"{player.Name} made threats in talks", deals);

        var greeting = op switch
        {
            >= 50 => R($"Always good to hear from our friends in {player.Name}. What can we do for you?", "It is a pleasure, as always. What is on your mind?"),
            >= 10 => R("Thank you for reaching out. How can we help?", "We are listening."),
            >= -30 => R("Our relations have seen better days, but I am willing to talk.", "Go on."),
            _ => R("I am surprised you called. Make it brief.", "What does your government want now?"),
        };
        return new(greeting, mood == 0 ? 1 : mood, null, deals);
    }

    /// <summary>The player's own people answer with what their office knows.</summary>
    private static Reply OwnAdvice(GameState g, Character c, string m, Random rng)
    {
        var n = g.Nations[c.Nation];
        var b = n.LastBudget;
        var money = (double v) => (v < 0 ? "-$" : "$") + Math.Abs(v).ToString("0.#", CultureInfo.InvariantCulture) + "bn";
        var wars = g.Wars.Where(w => w.Attackers.Contains(n.Code) || w.Defenders.Contains(n.Code)).ToList();
        var text = c.Role switch
        {
            "finance" => $"Revenue is running at {money(b.Revenue)} a month against spending of {money(b.Civil + b.Military + b.Interest)}. The treasury holds {money(n.Treasury)} and debt stands at {money(n.Debt)}. " +
                         (n.Treasury <= 0 || b.Revenue < b.Civil + b.Military + b.Interest ? "I would advise restraint." : "We have some room to invest."),
            "defence" or "chief_of_staff" or "general" or "admiral" =>
                $"We field {g.ArmyStrength(n.Code):0}k troops in {g.Armies.Count(a => a.Owner == n.Code)} armies. " +
                (wars.Count > 0 ? $"We are at war on {wars.Count} front{(wars.Count > 1 ? "s" : "")}; " + (wars.Any(w => (w.Attackers.Contains(n.Code) ? w.WarScore : -w.WarScore) < 0) ? "the situation is difficult." : "we hold the initiative.") : "We are at peace, and the army is ready.") +
                (c.ArmyId != null ? $" My own command stands ready for orders." : ""),
            "foreign" => $"Our closest friends are {string.Join(", ", Friends(g, n.Code, true))}. The governments most hostile to us are {string.Join(", ", Friends(g, n.Code, false))}.",
            "intelligence" => $"Our assessment: {string.Join(" ", g.Nations.Values.Where(x => x.Alive && x.Code != n.Code && g.Opinion(n.Code, x.Code) <= -40).OrderBy(x => g.Opinion(n.Code, x.Code)).Take(2).Select(x => $"{x.Name} is hostile and fields {g.ArmyStrength(x.Code):0}k troops."))}".Trim(),
            "opposition" => n.Stability < 50 ? "The country is uneasy, and frankly so am I. People want to see results." : "You will get no easy ride from my party, but I will not oppose what is right for the country.",
            _ => $"The country is {(n.Stability >= 60 ? "calm" : n.Stability >= 40 ? "uneasy" : "in turmoil")}, stability {n.Stability:0}. I serve at your pleasure.",
        };
        var mood = m.Contains("thank") || m.Contains("well done") ? 2 : m.Contains("fire") || m.Contains("incompet") || m.Contains("failure") ? -4 : 1;
        if (mood < 0) text = c.Loyalty < 40 ? "If that is how you feel, perhaps you should find someone else." : "I understand your frustration. I will do better.";
        return new(text, mood, mood < 0 ? "Was rebuked by the government" : null, []);
    }

    private static IEnumerable<string> Friends(GameState g, string code, bool best) =>
        g.Nations.Values.Where(x => x.Alive && x.Code != code)
            .OrderBy(x => best ? -g.Opinion(code, x.Code) : g.Opinion(code, x.Code)).Take(3).Select(x => x.Name);
}
