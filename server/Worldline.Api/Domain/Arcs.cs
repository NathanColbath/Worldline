namespace Worldline.Api.Domain;

/// <summary>
/// Stories that unfold over several months. Each stage is a decision; what you choose decides the next stage, and
/// a teaser for it ends the month ("Next month: ..."). Modern era only.
/// </summary>
public sealed class Arc
{
    public string Id { get; set; } = "";
    public string Template { get; set; } = "";
    public string Title { get; set; } = "";
    public int Stage { get; set; }
    /// <summary>The path taken so far (option ids).</summary>
    public List<string> Path { get; set; } = [];
    public string Target { get; set; } = "";
    public string Character { get; set; } = "";
    public string Province { get; set; } = "";
    public int Started { get; set; }
    /// <summary>When the next stage fires (0 = waiting on a decision).</summary>
    public int NextTurn { get; set; }
    public string Teaser { get; set; } = "";
    /// <summary>active | ended</summary>
    public string Status { get; set; } = "active";
    public List<FateEntry> Log { get; set; } = [];
}

public static class Arcs
{
    private static readonly string[] Templates = ["defector", "scandal", "border", "outbreak", "rising_star"];

    private static void Log(GameState g, Arc a, string text) => a.Log.Add(new FateEntry { Turn = g.Turn, Date = g.DateLabel, Text = text });

    public static void Run(GameState g, TurnReport report, Random rng)
    {
        if (g.IsMedieval() || !Fate.InPower(g) || !g.Nations.TryGetValue(g.PlayerNation, out var me) || !me.Alive) return;
        // Fire due stages.
        foreach (var a in g.Arcs.Where(a => a.Status == "active" && a.NextTurn > 0 && a.NextTurn <= g.Turn).ToList())
        {
            a.NextTurn = 0; a.Teaser = "";
            Stage(g, me, a, report, rng);
        }
        // Start a new story now and then.
        var active = g.Arcs.Count(a => a.Status == "active");
        var lastStart = g.Arcs.Count > 0 ? g.Arcs.Max(a => a.Started) : -99;
        if (active < 2 && g.Turn - lastStart >= 4 && rng.NextDouble() < 0.22 * Realism.Wildness(g))
        {
            var used = g.Arcs.Where(a => g.Turn - a.Started < 36).Select(a => a.Template).ToHashSet();
            var options = Templates.Where(t => !used.Contains(t) && Valid(g, me, t)).ToList();
            if (options.Count == 0) return;
            var a = new Arc { Id = $"A{g.NextArcId++}", Template = options[rng.Next(options.Count)], Started = g.Turn };
            if (!Setup(g, me, a, rng)) return;
            g.Arcs.Add(a);
            Stage(g, me, a, report, rng);
        }
    }

    private static Nation? Foe(GameState g, Nation me, Random rng, bool neighbour = false) =>
        g.Nations.Values.Where(n => n.Alive && n.Code != me.Code && !g.Allied(n.Code, me.Code) && (!neighbour || Diplomacy.IsNeighbour(g, n.Code, me.Code)))
            .OrderBy(n => g.Opinion(n.Code, me.Code) + rng.Next(0, 30)).FirstOrDefault();

    private static bool Valid(GameState g, Nation me, string t) => t switch
    {
        "border" => g.Nations.Values.Any(n => n.Alive && n.Code != me.Code && Diplomacy.IsNeighbour(g, n.Code, me.Code) && !g.AtWar(n.Code, me.Code) && !g.Allied(n.Code, me.Code)),
        "scandal" => g.Characters.Any(c => c.Nation == me.Code && c.Alive && c.Active && c.Role is "finance" or "defence" or "foreign" or "head_of_government" && c.Id != g.PlayerCharacterId),
        _ => true,
    };

    private static bool Setup(GameState g, Nation me, Arc a, Random rng)
    {
        switch (a.Template)
        {
            case "defector":
                var f = Foe(g, me, rng); if (f == null) return false;
                a.Target = f.Code; a.Title = $"The defector from {f.Name}"; return true;
            case "scandal":
                var who = g.Characters.Where(c => c.Nation == me.Code && c.Alive && c.Active && c.Role is "finance" or "defence" or "foreign" or "head_of_government" && c.Id != g.PlayerCharacterId)
                    .OrderBy(c => c.Loyalty + rng.Next(0, 20)).First();
                a.Character = who.Id; a.Title = $"The {who.Title} affair"; return true;
            case "border":
                var nb = Foe(g, me, rng, neighbour: true); if (nb == null || g.AtWar(nb.Code, me.Code)) return false;
                a.Target = nb.Code; a.Title = $"Trouble on the {nb.Name} border";
                a.Province = g.ProvincesOf(me.Code).Where(p => p.Neighbors.Any(x => g.Provinces.TryGetValue(x, out var q) && q.Owner == nb.Code)).Select(p => p.Id).FirstOrDefault() ?? me.CapitalProvince ?? "";
                return true;
            case "outbreak":
                var p = g.ProvincesOf(me.Code).OrderByDescending(x => x.Population + rng.NextDouble()).Skip(rng.Next(0, 3)).FirstOrDefault();
                a.Province = p?.Id ?? me.CapitalProvince ?? ""; a.Title = $"The {(p?.Name ?? "capital")} fever"; return true;
            case "rising_star":
                var star = Characters.Create(g, me, "rising_star", rng);
                star.Title = "Rising star of the party"; star.Skill = Math.Max(star.Skill, 7); star.Loyalty = 55;
                a.Character = star.Id; a.Title = $"The rise of {star.Name}"; return true;
        }
        return false;
    }

    private static void Offer(GameState g, Nation me, Arc a, TurnReport report, Random rng, string title, string text, params (string, string, string)[] opts)
    {
        var ch = Choices.Make(g, $"arc_{a.Id}", title, text, g.Nations.GetValueOrDefault(a.Target), a.Province, opts)!;
        ch.Character = a.Character; ch.Deadline = g.Turn + 2;
        g.Choices.Add(ch);
        Log(g, a, title);
        report.Events.Add(new WorldEvent
        {
            Title = title, Description = text + " A decision is needed.", Kind = "decision", Nations = a.Target != "" ? [me.Code, a.Target] : [me.Code],
            Location = a.Province != "" ? a.Province : me.CapitalProvince ?? "", Source = "world", Day = rng.Next(3, 26),
        });
    }

    private static void End(GameState g, Arc a, TurnReport report, Nation me, string title, string text, string kind = "political")
    {
        a.Status = "ended"; a.Teaser = ""; a.NextTurn = 0;
        Log(g, a, title);
        report.Events.Add(new WorldEvent { Title = title, Description = text, Kind = kind, Nations = [me.Code], Location = a.Province != "" ? a.Province : me.CapitalProvince ?? "", Source = "world", Day = 20 });
    }

    /// <summary>Presents the current stage.</summary>
    private static void Stage(GameState g, Nation me, Arc a, TurnReport report, Random rng)
    {
        var t = g.Nations.GetValueOrDefault(a.Target);
        var c = Characters.Find(g, a.Character);
        var last = a.Path.LastOrDefault() ?? "";
        switch (a.Template, a.Stage)
        {
            case ("defector", 0):
                Offer(g, me, a, report, rng, $"A colonel from {t!.Name} asks for asylum",
                    $"A senior officer of {t.Name}'s intelligence service walked into our embassy with a briefcase of files. {t.Name} demands him back.",
                    ("accept", "Grant asylum", "Learn his secrets; relations with " + t.Name + " suffer."),
                    ("trade", "Trade him back for concessions", "Money from " + t.Name + "; our services are unhappy."),
                    ("return", "Send him back", "Relations improve; nothing learned.")); break;
            case ("defector", 1):
                Offer(g, me, a, report, rng, "The defector's files name a mole",
                    $"The colonel's documents point to a {t!.Name} agent inside one of our ministries.",
                    ("quiet", "Roll up the network quietly", "Counter-intelligence gains; no scandal."),
                    ("public", "Arrest them publicly", $"A triumph at home, a humiliation for {t.Name}: relations crash."),
                    ("feed", "Feed them false information", $"Our spy network in {t.Name} grows; risky if discovered.")); break;
            case ("defector", 2):
                Offer(g, me, a, report, rng, $"{t!.Name} retaliates",
                    $"{t.Name} expels our diplomats and threatens consequences over the affair.",
                    ("apologise", "Smooth it over", "Relations recover a little; looks weak at home."),
                    ("expel", "Expel theirs in return", "Relations worsen; approval rises."),
                    ("sanction", "Impose sanctions", $"Trade with {t.Name} suffers; a real rupture.")); break;

            case ("scandal", 0):
                Offer(g, me, a, report, rng, $"Rumours about {c?.Title} {c?.Name}",
                    $"Journalists are asking about contracts signed by {c?.Name}. Nothing is printed yet.",
                    ("investigate", "Investigate quietly", "Find out the truth first."),
                    ("defend", "Back your minister", $"{c?.Name} owes you; if it is true, it will hurt."),
                    ("ignore", "Ignore it", "Hope it goes away.")); break;
            case ("scandal", 1):
                if (last == "investigate" && rng.NextDouble() < 0.5) { End(g, a, report, me, $"{c?.Name} cleared", $"An internal review found nothing improper. The rumours fade."); return; }
                Offer(g, me, a, report, rng, $"The {c?.Title} affair breaks",
                    $"Front pages carry leaked contracts signed by {c?.Name}. The opposition smells blood.",
                    ("sack", "Sack the minister", "Approval recovers; the minister will not forget."),
                    ("inquiry", "Order a public inquiry", "Costly and slow; it may dig deeper than you like."),
                    ("attack", "Attack the press", "Approval falls; your base cheers.")); break;
            case ("scandal", 2):
                if (rng.NextDouble() < 0.5)
                {
                    End(g, a, report, me, "Inquiry clears the government", "The inquiry blames officials, not ministers. You survive with a lecture.");
                    me.Politics.Approval = Math.Min(95, me.Politics.Approval + 3); return;
                }
                Offer(g, me, a, report, rng, "The inquiry reaches your office",
                    "Documents suggest your office knew about the contracts. Calls for your resignation begin.",
                    ("testify", "Testify in person", "A gamble: a strong performance ends it; a poor one sinks you."),
                    ("stonewall", "Stonewall", "Approval falls; impeachment talk grows."),
                    ("blame", "Blame your staff", $"Approval holds; loyalty in government falls.")); break;

            case ("border", 0):
                Offer(g, me, a, report, rng, $"Shots fired on the {t!.Name} border",
                    $"A patrol exchanged fire with {t.Name} troops near {g.Provinces.GetValueOrDefault(a.Province)?.Name ?? "the border"}. Two soldiers are wounded.",
                    ("stand_down", "Order restraint", "De-escalate; hawks are unhappy."),
                    ("reinforce", "Reinforce the border", "Costs money; deters them."),
                    ("retaliate", "Return fire in force", "War support rises; this could escalate.")); break;
            case ("border", 1):
                if (last == "stand_down" && g.Opinion(a.Target, me.Code) > -40) { End(g, a, report, me, $"Calm returns to the {t!.Name} border", "Both sides pulled back. The incident is closed."); return; }
                Offer(g, me, a, report, rng, $"The {t!.Name} border heats up",
                    $"{t.Name} moves troops to the frontier and its media talk of provocations.",
                    ("summit", "Propose an emergency summit", $"Relations improve if {t.Name} accepts."),
                    ("ultimatum", "Issue an ultimatum", "They back down, or it is war."),
                    ("mobilise", "Mobilise", "War support and manpower rise; so does the risk.")); break;
            case ("border", 2):
                if (last == "summit") { End(g, a, report, me, $"Summit ends the {t!.Name} border crisis", $"Leaders agreed a hotline and a demilitarised strip. Both claim victory.", "diplomatic"); g.AddOpinion(me.Code, a.Target, 20); return; }
                if (last == "mobilise" && g.Opinion(a.Target, me.Code) < -30 && rng.NextDouble() < 0.5)
                {
                    try { ActionApplier.Apply(g, new WorldAction { Type = "declare_war", Actor = a.Target, Target = me.Code, Text = "Border war" }, rng); }
                    catch (ActionException) { }
                    End(g, a, report, me, $"{t!.Name} attacks!", $"The border crisis has turned into war. {t.Name}'s troops are crossing.", "military"); return;
                }
                End(g, a, report, me, $"{t!.Name} backs down", $"{t.Name} pulled its troops back from the frontier. Your firmness paid off, this time.");
                me.WarSupport = Math.Min(100, me.WarSupport + 4); return;

            case ("outbreak", 0):
                Offer(g, me, a, report, rng, $"A strange fever in {g.Provinces.GetValueOrDefault(a.Province)?.Name}",
                    "Hospitals report a cluster of cases of an unknown respiratory illness. Doctors are worried.",
                    ("quarantine", "Quarantine the region", "Slows the spread; the local economy suffers."),
                    ("monitor", "Monitor closely", "No cost yet."),
                    ("downplay", "Downplay it", "Keeps markets calm; dangerous if it spreads.")); break;
            case ("outbreak", 1):
                if (last == "quarantine" && rng.NextDouble() < 0.6) { End(g, a, report, me, "The fever is contained", "The quarantine worked. Cases have fallen to zero."); return; }
                Offer(g, me, a, report, rng, "The fever spreads",
                    "Cases are rising in several cities. Hospitals are filling.",
                    ("lockdown", "National lockdown", "Output falls sharply for months; lives saved."),
                    ("vaccines", "Crash vaccine programme", "Expensive; works in a few months."),
                    ("carry_on", "Keep the country open", "The economy holds; deaths and anger rise.")); break;
            case ("outbreak", 2):
                End(g, a, report, me, last == "carry_on" ? "The epidemic burns out, at a terrible cost" : "The epidemic is beaten",
                    last == "carry_on" ? "Hospitals were overwhelmed for weeks. The country is grieving and angry." : "Cases are falling everywhere. Life returns to normal.");
                if (last == "carry_on") { me.Stability = Math.Max(0, me.Stability - 6); me.Politics.Approval = Math.Max(3, me.Politics.Approval - 6); } else me.Politics.Approval = Math.Min(95, me.Politics.Approval + 4);
                return;

            case ("rising_star", 0):
                Offer(g, me, a, report, rng, $"{c?.Name}: the party's new darling",
                    $"{c?.Name}, a young and gifted politician, is drawing crowds. Some say the party has found its next leader.",
                    ("promote", "Bring them into government", "A loyal talent, if you keep them close."),
                    ("sideline", "Sideline them", "Safer now; they will resent it."),
                    ("ignore", "Let them be", "See what happens.")); break;
            case ("rising_star", 1):
                if (last == "promote" && (c?.Loyalty ?? 0) >= 60) { End(g, a, report, me, $"{c?.Name} proves a loyal lieutenant", $"{c?.Name} has thrived in government and speaks of you as a mentor."); return; }
                Offer(g, me, a, report, rng, $"{c?.Name} challenges you",
                    $"In a televised speech, {c?.Name} criticised your leadership and hinted at running for the top job.",
                    ("reconcile", "Make peace with them", "Offer a senior post; it may hold them."),
                    ("crush", "Crush the challenge", "Expel them from the party; the party splits a little."),
                    ("debate", "Take them on in public", "A gamble: win and you are stronger.")); break;
            case ("rising_star", 2):
                var gov = me.Politics.Parties.Where(p => p.InGovernment).Sum(p => p.Seats);
                var odds = Math.Clamp(0.3 - (me.Politics.Approval - 40) / 80 + (last == "crush" ? 0.15 : 0), 0.05, 0.7);
                if (me.Politics.Parties.Count > 0 && rng.NextDouble() < odds && c != null)
                {
                    End(g, a, report, me, $"{c.Name} topples you in a party revolt", $"The party has chosen {c.Name} as its leader. Your time is up.");
                    var heir = Characters.Appoint(g, me, Institutions.LeaderRole(me), c.Id, rng, "won the party leadership");
                    Fate.Fall(g, "party", heir, rng);
                    return;
                }
                End(g, a, report, me, $"The leadership challenge fails", $"{c?.Name}'s bid collapsed. Your grip on the party is stronger than ever.");
                me.Politics.Approval = Math.Min(95, me.Politics.Approval + 3);
                if (c != null) Characters.Retire(g, c, "Lost the leadership challenge");
                return;
        }
    }

    /// <summary>Applies a decision on a story stage, and sets up the next one.</summary>
    public static string? ApplyChoice(GameState g, Choice ch, string option, Random rng)
    {
        if (!ch.Template.StartsWith("arc_")) return null;
        var a = g.Arcs.FirstOrDefault(x => x.Id == ch.Template[4..]);
        if (a == null) return "The story has moved on.";
        var me = g.Nations[g.PlayerNation];
        var t = g.Nations.GetValueOrDefault(a.Target);
        var c = Characters.Find(g, a.Character);
        void Op(int d) { if (t != null) g.AddOpinion(t.Code, me.Code, d); }
        void Pay(double v) { me.Treasury -= v; if (me.Treasury < 0) { me.Debt -= me.Treasury; me.Treasury = 0; } }
        string result = option switch
        {
            // defector
            "accept" => Do(() => { Op(-20); me.MilitaryQuality *= 1.01; }, "He talks for days. His files are gold."),
            "trade" => Do(() => { var v = Math.Clamp(t!.Gdp * 0.002, 0.2, 5); t.Treasury -= v; me.Treasury += v; Op(-5); }, "He goes home in exchange for a quiet payment."),
            "return" => Do(() => Op(12), "He is handed over at dawn. We will not hear from him again."),
            "quiet" => Do(() => me.Intel.CounterIntel = Math.Min(100, me.Intel.CounterIntel + 15), "The mole and two handlers are quietly detained."),
            "public" => Do(() => { Op(-30); me.Politics.Approval = Math.Min(95, me.Politics.Approval + 4); }, "The arrests lead every bulletin."),
            "feed" => Do(() => { if (t != null) me.Intel.Networks[t.Code] = Math.Min(100, Espionage.Network(me, t.Code) + 20); }, "Every report the mole sends home is now ours."),
            "apologise" => Do(() => { Op(10); me.Politics.Approval = Math.Max(3, me.Politics.Approval - 2); }, "A careful statement cools things down."),
            "expel" => Do(() => { Op(-10); me.Politics.Approval = Math.Min(95, me.Politics.Approval + 2); }, "Their diplomats have 48 hours to leave."),
            "sanction" => Do(() => { if (t != null) { try { ActionApplier.Apply(g, new WorldAction { Type = "sanction", Actor = me.Code, Target = t.Code }, rng); } catch (ActionException) { } } }, "Sanctions are announced."),
            // scandal
            "investigate" => Do(() => { }, "A small team starts digging, quietly."),
            "defend" => Do(() => { if (c != null) c.Loyalty = Math.Min(100, c.Loyalty + 15); }, $"You stand by {c?.Name} in public."),
            "sack" => Do(() => { if (c != null) { Characters.Retire(g, c, "Sacked over a scandal"); Characters.Ensure(g); } me.Politics.Approval = Math.Min(95, me.Politics.Approval + 3); }, $"{c?.Name} is out."),
            "inquiry" => Do(() => Pay(me.Gdp * 0.0005), "A judge will lead a public inquiry."),
            "attack" => Do(() => { me.Politics.Approval = Math.Max(3, me.Politics.Approval - 3); }, "You call it a smear by a hostile press."),
            "testify" => Do(() => { if (rng.NextDouble() < 0.55) me.Politics.Approval = Math.Min(95, me.Politics.Approval + 6); else { me.Politics.Approval = Math.Max(3, me.Politics.Approval - 10); g.Fate.ImpeachmentTurn = -99; } }, "You face the cameras for four hours."),
            "stonewall" => Do(() => { me.Politics.Approval = Math.Max(3, me.Politics.Approval - 7); g.Fate.ImpeachmentTurn = -99; }, "You refuse to answer. The headlines are brutal."),
            "blame" => Do(() => { foreach (var x in g.Characters.Where(x => x.Nation == me.Code && x.Alive && x.Active && x.Id != g.PlayerCharacterId && Characters.CivilRoles.Contains(x.Role))) x.Loyalty = Math.Max(0, x.Loyalty - 8); }, "Three aides resign. Your ministers wonder who is next."),
            // border
            "stand_down" => Do(() => me.WarSupport = Math.Max(0, me.WarSupport - 3), "Troops are told to hold fire."),
            "reinforce" => Do(() => { Pay(me.Gdp * 0.0008); Op(-5); }, "Reinforcements roll towards the frontier."),
            "retaliate" => Do(() => { Op(-20); me.WarSupport = Math.Min(100, me.WarSupport + 8); }, "Our artillery answers."),
            "summit" => Do(() => Op(8), "An emergency summit is set for next month."),
            "ultimatum" => Do(() => { if (t != null && g.ArmyStrength(t.Code) < g.ArmyStrength(me.Code) * 0.8) { Op(5); a.Path.Add("backed_down"); } else { Op(-25); a.Path.Add("defiant"); } }, "Your ultimatum is delivered."),
            "mobilise" => Do(() => { me.WarSupport = Math.Min(100, me.WarSupport + 10); me.Manpower = Math.Min(me.ManpowerCap, me.Manpower * 1.05); Op(-15); }, "Reservists are called up."),
            // outbreak
            "quarantine" => Do(() => me.Productivity *= 0.997, "The region is sealed off."),
            "monitor" => Do(() => { }, "Health officials watch the numbers."),
            "downplay" => Do(() => { }, "Officials say there is no cause for alarm."),
            "lockdown" => Do(() => { me.Productivity *= 0.985; me.Stability = Math.Max(0, me.Stability - 2); }, "The country shuts its doors."),
            "vaccines" => Do(() => Pay(me.Gdp * 0.003), "Labs and factories race to produce a vaccine."),
            "carry_on" => Do(() => { }, "Shops and schools stay open."),
            // rising star
            "promote" => Do(() => { if (c != null) { c.Loyalty = Math.Min(100, c.Loyalty + (rng.NextDouble() < 0.6 ? 15 : -5)); } }, $"{c?.Name} joins the government."),
            "sideline" => Do(() => { if (c != null) c.Loyalty = Math.Max(0, c.Loyalty - 25); }, $"{c?.Name} is shuffled off to a minor committee."),
            "reconcile" => Do(() => { if (c != null) c.Loyalty = Math.Min(100, c.Loyalty + 20); a.Status = "ended"; Log(g, a, "Reconciled."); }, $"A handshake and a senior post for {c?.Name}."),
            "crush" => Do(() => { me.Politics.Approval = Math.Max(3, me.Politics.Approval - 3); }, $"{c?.Name} is expelled; their supporters are furious."),
            "debate" => Do(() => { if (rng.NextDouble() < 0.5) { me.Politics.Approval = Math.Min(95, me.Politics.Approval + 5); a.Status = "ended"; Log(g, a, "Won the debate."); } else me.Politics.Approval = Math.Max(3, me.Politics.Approval - 5); }, "The debate is watched by millions."),
            _ => "",
        };
        if (a.Status != "active") return result;
        a.Path.Add(option);
        a.Stage++;
        // Where the story ends early.
        var ends = a.Template switch
        {
            "defector" => a.Stage == 1 && option == "return" || a.Stage == 2 && option == "quiet" || a.Stage >= 3,
            "scandal" => a.Stage == 1 && option == "defend" && rng.NextDouble() < 0.4 || a.Stage >= 3,
            "border" => a.Stage >= 3,
            "outbreak" => a.Stage >= 3,
            "rising_star" => a.Stage >= 3,
            _ => true,
        };
        if (ends) { a.Status = "ended"; Log(g, a, "The story closed."); return result; }
        a.NextTurn = g.Turn + 1 + (rng.NextDouble() < 0.3 ? 1 : 0);
        a.Teaser = (a.Template, a.Stage) switch
        {
            ("defector", 1) => "The defector's files are being decoded. What else is in them?",
            ("defector", 2) => $"{t?.Name} is preparing its answer to the affair.",
            ("scandal", 1) => "Journalists are still digging.",
            ("scandal", 2) => "The inquiry calls its first witnesses.",
            ("border", 1) => $"{t?.Name}'s generals are meeting about the border.",
            ("border", 2) => $"The world waits to see how {t?.Name} answers.",
            ("outbreak", 1) => "Doctors are counting new cases.",
            ("outbreak", 2) => "The epidemic reaches its peak.",
            ("rising_star", 1) => $"{c?.Name} is giving interviews.",
            ("rising_star", 2) => $"The party votes on its leadership. Will {c?.Name} strike?",
            _ => "",
        };
        return result;

        static string Do(Action act, string text) { act(); return text; }
    }

    /// <summary>What to look out for next month: story teasers, elections, ultimatums, plots.</summary>
    public static List<string> Cliffhangers(GameState g)
    {
        var list = new List<string>();
        if (!g.Nations.TryGetValue(g.PlayerNation, out var me)) return list;
        list.AddRange(g.Arcs.Where(a => a.Status == "active" && a.Teaser != "").Select(a => a.Teaser));
        if (g.Fate.Status == "exile") list.Add(g.Fate.Support >= 45 ? $"Support for your return stands at {g.Fate.Support:0}%. Is it time to go home?" : $"Your supporters at home are waiting. Support: {g.Fate.Support:0}%.");
        var dp = me.Politics;
        if (Institutions.HasElections(me) && dp.Parties.Count > 0 && dp.NextElection - g.Turn is > 0 and <= 3)
            list.Add($"Election in {dp.NextElection - g.Turn} month{(dp.NextElection - g.Turn == 1 ? "" : "s")}: your approval is {dp.Approval:0}%.");
        foreach (var u in g.Ultimatums.Where(u => u.Status == "pending" && (u.From == me.Code || u.To == me.Code)).Take(2))
            list.Add(u.To == me.Code ? $"{g.Nations[u.From].Name}'s ultimatum to you expires soon." : $"Your ultimatum to {g.Nations[u.To].Name} is about to expire.");
        foreach (var r in g.Rivals.Where(r => r.Status == "active" && r.Kind is "nemesis" or "betrayer").Take(1))
            if (Characters.Find(g, r.CharacterId) is { } c) list.Add($"{c.Name} is plotting something. Nobody knows what.");
        if (me.Strife.Stage is "movement" or "crisis") list.Add($"The {(me.Strife.Movement != "" ? me.Strife.Movement : "opposition")} is planning its next move.");
        foreach (var ch in g.Choices.Where(c => !c.Resolved && c.Template == "fate_impeach")) list.Add("Parliament votes on your impeachment.");
        return list.Distinct().Take(4).ToList();
    }

    public static string Digest(GameState g)
    {
        var act = g.Arcs.Where(a => a.Status == "active").ToList();
        return act.Count == 0 ? "" : "Ongoing stories in the player's country (the engine runs them; mention them in the narrative): " +
            string.Join("; ", act.Select(a => $"{a.Title} (stage {a.Stage + 1}, so far: {string.Join(" > ", a.Path)})"));
    }
}
