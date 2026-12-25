namespace Worldline.Api.Domain;

/// <summary>
/// The player's own fate: they can lose power (an election, impeachment, a coup, an assassin, old age), then choose to
/// flee into exile and fight their way back, play on as whoever replaced them, or end the game with a verdict on their legacy.
/// </summary>
public sealed class PlayerFate
{
    /// <summary>in_power | fallen (deciding) | exile | ended</summary>
    public string Status { get; set; } = "in_power";
    /// <summary>election | impeachment | coup | assassination | death | resigned | party</summary>
    public string Reason { get; set; } = "";
    public string Fallen { get; set; } = "";
    public string Successor { get; set; } = "";
    public string FallenGovernment { get; set; } = "";
    public int Since { get; set; }
    /// <summary>Exile: the nation sheltering the player.</summary>
    public string Host { get; set; } = "";
    /// <summary>Exile: support at home for a return, 0-100.</summary>
    public double Support { get; set; }
    /// <summary>Exile: war chest, USD bn.</summary>
    public double Funds { get; set; }
    public List<string> Backers { get; set; } = [];
    public int Attempts { get; set; }
    public int Falls { get; set; }
    public int Comebacks { get; set; }
    public int LastAttempt { get; set; } = -99;
    /// <summary>Extra assassination danger from plots (a nemesis, a terror group), decays each month.</summary>
    public double Threat { get; set; }
    public int ImpeachmentTurn { get; set; } = -99;
    /// <summary>Baseline when the player took charge, for the legacy verdict.</summary>
    public int StartTurn { get; set; }
    public double StartGdp { get; set; }
    public int StartProvinces { get; set; }
    public bool Baseline { get; set; }
    public int Legacy { get; set; }
    public string Verdict { get; set; } = "";
    public string Epilogue { get; set; } = "";
    public List<FateEntry> Log { get; set; } = [];
}

public sealed class FateEntry
{
    public int Turn { get; set; }
    public string Date { get; set; } = "";
    public string Text { get; set; } = "";
}

public static class Fate
{
    public static bool InPower(GameState g) => g.Fate.Status == "in_power";
    public static bool Ended(GameState g) => g.Fate.Status == "ended";

    public static readonly HashSet<string> ExileCommands = ["exile_rally", "exile_appeal", "exile_broadcast", "exile_return", "exile_give_up"];

    private static void Note(GameState g, string text)
    {
        g.Fate.Log.Add(new FateEntry { Turn = g.Turn, Date = g.DateLabel, Text = text });
        if (g.Fate.Log.Count > 40) g.Fate.Log.RemoveAt(0);
    }

    public static void EnsureBaseline(GameState g)
    {
        var f = g.Fate;
        if (f.Baseline || !g.Nations.TryGetValue(g.PlayerNation, out var n)) return;
        f.Baseline = true;
        f.StartTurn = g.Turn;
        f.StartGdp = n.Gdp;
        f.StartProvinces = g.ProvincesOf(n.Code).Count();
    }

    /// <summary>The player loses power. They decide what comes next: exile, the successor, or the end.</summary>
    public static void Fall(GameState g, string reason, Character? successor, Random rng)
    {
        var f = g.Fate;
        if (f.Status != "in_power" || !g.Nations.TryGetValue(g.PlayerNation, out var n)) return;
        var me = g.Characters.FirstOrDefault(c => c.Id == g.PlayerCharacterId);
        successor ??= Characters.Holder(g, n.Code, Institutions.LeaderRole(n));
        f.Status = "fallen"; f.Reason = reason; f.Since = g.Turn; f.Falls++;
        f.Fallen = me?.Id ?? ""; f.Successor = successor?.Id ?? ""; f.FallenGovernment = n.Government;
        g.Deposed = ""; // the old one-shot counter-coup is replaced by exile
        var alive = me is { Alive: true };
        var how = reason switch
        {
            "election" => "The voters have spoken: you have lost the election.",
            "impeachment" => "Parliament has voted to remove you from office.",
            "coup" => "The army has seized power. You are no longer in charge.",
            "assassination" => alive ? "You survived the attack, but your government did not." : "An assassin's bullet has ended your rule, and your life.",
            "death" => "You have died in office.",
            "party" => "Your own party has turned on you and chosen a new leader.",
            "resigned" => "You have resigned.",
            _ => "You have lost power.",
        };
        Note(g, $"{how}{(successor != null ? $" {successor.Name} takes over." : "")}");
        var opts = new List<(string, string, string)>();
        if (alive && g.Nations.Values.Any(x => x.Alive && x.Code != n.Code))
        {
            var host = Host(g, n);
            opts.Add(("exile", $"Flee into exile{(host != null ? $" in {host.Name}" : "")}", "Keep playing as yourself from abroad: rally supporters, win foreign backers and try to return to power."));
        }
        if (successor != null && successor.Alive)
            opts.Add(("successor", $"Play on as {successor.Title} {successor.Name}", $"Take over the new government of {n.Name} and carry on."));
        opts.Add(("end", "Step off the stage", "End the game here and read history's verdict on your rule."));
        var ch = Choices.Make(g, "fate_fallen", alive ? "You have fallen from power" : "Your rule is over", how, null, "", opts.ToArray())!;
        ch.Deadline = g.Turn + 6;
        ch.Default = opts.Any(o => o.Item1 == "successor") ? "successor" : "end";
        g.Choices.Add(ch);
        g.PendingNotes.Add($"THE PLAYER HAS FALLEN FROM POWER ({reason}). {how}");
    }

    private static Nation? Host(GameState g, Nation home) =>
        g.Nations.Values.Where(x => x.Alive && x.Code != home.Code)
            .OrderByDescending(x => g.Opinion(x.Code, home.Code) * -0.3 + Math.Log10(x.Gdp + 1) * 10 + (g.HasTreaty("alliance", x.Code, home.Code) ? 20 : 0)
                + (x.Constitution.Elections ? 8 : 0))
            .FirstOrDefault();

    public static string? ApplyChoice(GameState g, Choice ch, string option, Random rng)
    {
        if (!ch.Template.StartsWith("fate_")) return null;
        var f = g.Fate;
        var n = g.Nations[g.PlayerNation];
        switch (ch.Template + ":" + option)
        {
            case "fate_fallen:exile":
            {
                var host = Host(g, n);
                f.Status = "exile"; f.Host = host?.Code ?? ""; f.Since = g.Turn;
                f.Support = Math.Clamp(20 + n.Politics.Approval * 0.2 + (f.Reason is "coup" ? 10 : 0), 10, 45);
                f.Funds = Math.Round(Math.Max(0.05, n.Gdp * 0.0004), 2);
                f.Backers = host != null ? [host.Code] : [];
                if (Characters.Find(g, f.Fallen) is { } me) { me.Active = false; Characters.Remember(g, me, $"Fled into exile{(host != null ? $" in {host.Name}" : "")}."); }
                Note(g, $"Fled into exile{(host != null ? $" in {host.Name}" : "")}. Support at home: {f.Support:0}%.");
                return $"You slip out of the country{(host != null ? $" and land in {host.Name}" : "")}. From here you will rally your supporters and plan your return.";
            }
            case "fate_fallen:successor":
            {
                var s = Characters.Find(g, f.Successor) ?? Characters.Holder(g, n.Code, Institutions.LeaderRole(n));
                if (s == null) return Apply(g, "end", rng);
                g.PlayerCharacterId = s.Id; g.PlayerName = s.Name; s.Loyalty = 100; n.Leader = s.Name;
                f.Status = "in_power"; f.Successor = ""; f.Fallen = "";
                Note(g, $"Play continues as {s.Title} {s.Name}.");
                return $"You now lead {n.Name} as {s.Title} {s.Name}.";
            }
            case "fate_fallen:end": return Apply(g, "end", rng);
            case "fate_impeach:fight":
            {
                var gov = n.Politics.Parties.Where(p => p.InGovernment).Sum(p => p.Seats);
                var odds = Math.Clamp(0.25 + (gov - 40) / 50 + (n.Politics.Approval - 30) / 80, 0.1, 0.9);
                if (rng.NextDouble() < odds)
                {
                    n.Politics.Approval = Math.Min(95, n.Politics.Approval + 4);
                    Note(g, "Survived an impeachment vote.");
                    return "The vote fails. You survive, bloodied but in office.";
                }
                Fall(g, "impeachment", Characters.Holder(g, n.Code, "opposition") is { } opp ? Characters.Appoint(g, n, Institutions.LeaderRole(n), opp.Id, rng, "replaced the impeached leader") : null, rng);
                return "The vote goes against you. You are removed from office.";
            }
            case "fate_impeach:deal":
            {
                var cost = Math.Round(n.Gdp * 0.004, 2);
                n.Treasury -= cost; if (n.Treasury < 0) { n.Debt -= n.Treasury; n.Treasury = 0; }
                n.Politics.Approval = Math.Max(3, n.Politics.Approval - 5);
                if (rng.NextDouble() < 0.8) { Note(g, "Bought off wavering members to survive impeachment."); return $"Promises, posts and {Era.Money(g, cost)} in projects turn enough votes. You survive."; }
                Fall(g, "impeachment", null, rng);
                return "The deal leaked the night before the vote. You are removed from office.";
            }
            case "fate_impeach:resign":
                Note(g, "Resigned rather than face impeachment.");
                Fall(g, "resigned", null, rng);
                return "You resign with a short statement. History may judge you more kindly for it.";
        }
        return null;
    }

    /// <summary>The player's direct exile actions.</summary>
    public static string Command(GameState g, WorldAction a, Random rng)
    {
        var f = g.Fate;
        if (f.Status != "exile") throw new ActionException("You are not in exile.");
        var n = g.Nations[g.PlayerNation];
        var regime = Characters.Holder(g, n.Code, Institutions.LeaderRole(n));
        switch (a.Type)
        {
            case "exile_rally":
            {
                var spend = Math.Round(Math.Clamp(a.Amount <= 0 ? f.Funds * 0.5 : a.Amount, 0, f.Funds), 2);
                if (spend <= 0) throw new ActionException("Your war chest is empty. Win backers first.");
                f.Funds -= spend;
                var gain = Math.Round(Math.Min(15, 3 + spend / Math.Max(0.01, n.Gdp * 0.0002)), 1);
                f.Support = Math.Min(100, f.Support + gain);
                Note(g, $"Funded rallies and networks at home ({Era.Money(g, spend)}): support +{gain:0}.");
                return $"Your people at home organise, print and march. Support for your return rises to {f.Support:0}%.";
            }
            case "exile_appeal":
            {
                var t = g.FindNation(a.Target) ?? throw new ActionException("Name the nation you appeal to.");
                if (t.Code == n.Code) throw new ActionException("Your own country is the problem.");
                if (f.Backers.Contains(t.Code)) throw new ActionException($"{t.Name} already backs you.");
                var odds = Math.Clamp(0.25 - g.Opinion(t.Code, n.Code) / 200.0 + (g.AtWar(t.Code, n.Code) ? 0.4 : 0) + f.Support / 300, 0.05, 0.9);
                if (rng.NextDouble() < odds)
                {
                    f.Backers.Add(t.Code);
                    f.Funds = Math.Round(f.Funds + Math.Max(0.05, t.Gdp * 0.0003), 2);
                    g.AddOpinion(n.Code, t.Code, -15);
                    Note(g, $"{t.Name} agreed to back your return.");
                    return $"{t.Name} will back you: money now, and perhaps more later. The regime in {n.Name} is furious.";
                }
                Note(g, $"{t.Name} turned down your appeal.");
                return $"{t.Name} listens politely and declines. They will not cross the regime in {n.Name}, yet.";
            }
            case "exile_broadcast":
            {
                f.Support = Math.Min(100, f.Support + 4);
                n.Strife.Level = Math.Min(100, n.Strife.Level + 6);
                n.Politics.Approval = Math.Max(3, n.Politics.Approval - 3);
                f.Threat += 0.04;
                Note(g, "Broadcast a call to resistance into the country.");
                return $"Your voice reaches home on smuggled radios and banned channels. The regime{(regime != null ? $" of {regime.Name}" : "")} will want you silenced.";
            }
            case "exile_return":
            {
                if (f.Support < 45) throw new ActionException($"You have only {f.Support:0}% support. Build it to at least 45% before you try to return.");
                if (g.Turn - f.LastAttempt < 3) throw new ActionException("Your last attempt was too recent; regroup first.");
                f.LastAttempt = g.Turn; f.Attempts++;
                var brass = g.Characters.Where(x => x.Nation == n.Code && x.Alive && x.Active && x.Role is "chief_of_staff" or "general" or "defence").ToList();
                var armyLoyal = brass.Count == 0 ? 60 : brass.Average(x => x.Loyalty);
                var odds = Math.Clamp(f.Support / 100 + f.Backers.Count * 0.06 + (n.Strife.Level - 40) / 200 - (armyLoyal - 50) / 150 - 0.2, 0.05, 0.9);
                if (rng.NextDouble() < odds) return Restore(g, n, rng);
                f.Support = Math.Max(0, f.Support - 25);
                if (rng.NextDouble() < 0.15)
                {
                    if (Characters.Find(g, f.Fallen) is { } me) Characters.Retire(g, me, "Killed in a failed attempt to return to power", dies: true);
                    Note(g, "Killed in a failed attempt to return.");
                    Apply(g, "end", rng);
                    return "The return goes wrong at the border. You do not survive it.";
                }
                Note(g, "A return attempt failed.");
                return "The rising fizzles: the army held and your people were rounded up. You escape back across the border, weaker.";
            }
            case "exile_give_up":
                Note(g, "Gave up the struggle in exile.");
                return Apply(g, "end", rng);
        }
        throw new ActionException("Unknown exile action.");
    }

    private static string Restore(GameState g, Nation n, Random rng)
    {
        var f = g.Fate;
        var me = Characters.Find(g, f.Fallen);
        if (me == null || !me.Alive) return Apply(g, "end", rng);
        var old = Characters.Holder(g, n.Code, Institutions.LeaderRole(n));
        if (f.FallenGovernment != "" && !g.IsMedieval() && !n.Government.Equals(f.FallenGovernment, StringComparison.OrdinalIgnoreCase))
            Institutions.ChangeGovernment(g, n, f.FallenGovernment, rng);
        var back = Characters.Appoint(g, n, Institutions.LeaderRole(n), me.Id, rng, "returned from exile");
        if (old != null && old.Id != back.Id && old.Active) Characters.Retire(g, old, $"Overthrown when {back.Name} returned from exile");
        g.PlayerCharacterId = back.Id; g.PlayerName = back.Name; back.Loyalty = 100; n.Leader = back.Name;
        f.Status = "in_power"; f.Comebacks++; f.Host = ""; f.Reason = ""; f.Backers = []; f.Support = 0; f.Funds = 0;
        n.Stability = Math.Max(0, n.Stability - 5);
        n.Strife.Level = Math.Max(0, n.Strife.Level - 20);
        Note(g, "Returned from exile and took power again.");
        Characters.Ensure(g);
        return $"Crowds fill the squares as you return. {(old != null ? $"{old.Name} flees, and " : "")}you are back in power in {n.Name}.";
    }

    /// <summary>Ends the game with a legacy score, a verdict and an epilogue.</summary>
    public static string Apply(GameState g, string what, Random rng)
    {
        if (what != "end") return "";
        var f = g.Fate;
        var n = g.Nations[g.PlayerNation];
        f.Status = "ended";
        var (score, verdict, lines) = Judge(g, n);
        f.Legacy = score; f.Verdict = verdict;
        f.Epilogue = string.Join("\n\n", lines);
        Note(g, $"The game ended. Legacy {score}/100: {verdict}.");
        return $"History's verdict: {verdict} (legacy {score}/100).";
    }

    public static (int Score, string Verdict, List<string> Lines) Judge(GameState g, Nation n)
    {
        var f = g.Fate;
        EnsureBaseline(g);
        var months = Math.Max(1, g.Turn - f.StartTurn);
        var growth = f.StartGdp > 0 ? (n.Gdp / f.StartGdp - 1) * 100 : 0;
        var land = g.ProvincesOf(n.Code).Count() - f.StartProvinces;
        var mine = g.History.SelectMany(r => r.BattleRecords).Where(b => b.Attacker == n.Code || b.Defenders.Contains(n.Code)).ToList();
        var won = mine.Count(b => (b.Attacker == n.Code) == b.AttackerWon);
        var lost = mine.Count - won;
        var score = 50.0;
        score += Math.Clamp(growth / Math.Max(1, months / 12.0) * 3, -20, 20);
        score += Math.Clamp(land * 1.5, -15, 15);
        score += Math.Clamp((n.Stability - 50) / 3, -10, 10);
        score += Math.Clamp((n.Politics.Approval - 45) / 3, -8, 8);
        score += Math.Clamp((won - lost) * 1.5, -10, 10);
        score += Math.Min(10, months / 12.0 * 2);
        score += f.Comebacks * 6 - (f.Reason is "impeachment" ? 6 : 0) + (f.Reason is "resigned" ? 3 : 0);
        var s = (int)Math.Round(Math.Clamp(score, 0, 100));
        var verdict =
            land >= 8 && won > lost * 2 ? "the Conqueror" :
            growth > 25 && n.Stability > 55 ? "the Builder of Prosperity" :
            f.Comebacks > 0 ? "the one who came back" :
            f.Reason == "assassination" ? "the Martyr" :
            f.Reason == "coup" ? "the Overthrown" :
            land <= -5 ? "the one who lost the land" :
            n.Stability < 30 ? "the Ruler of a Broken Country" :
            s >= 70 ? "a great leader" : s >= 55 ? "a capable steward" : s >= 40 ? "a forgettable caretaker" : "a failure";
        var me = Characters.Find(g, f.Fallen) ?? Characters.Find(g, g.PlayerCharacterId);
        var lines = new List<string>
        {
            $"{(me != null ? me.Name : "The leader")} governed {n.Name} for {months} months, from {g.History.FirstOrDefault()?.Date ?? "the start"} to {g.DateLabel}.",
            $"The economy {(growth >= 0 ? "grew" : "shrank")} by {Math.Abs(growth):0.#}%{(land != 0 ? $", and the nation {(land > 0 ? "gained" : "lost")} {Math.Abs(land)} provinces" : "")}. " +
                $"Its armies fought {mine.Count} battles, winning {won}.",
            f.Reason switch
            {
                "election" => "In the end the voters chose someone else.",
                "impeachment" => "Parliament cut the rule short.",
                "coup" => "Soldiers ended it.",
                "assassination" => "It ended in violence.",
                "death" => "It ended with a state funeral.",
                "resigned" => "It ended with a resignation.",
                _ => f.Status == "ended" && f.Reason == "" ? "The leader chose to step away." : "",
            },
            $"History will remember them as {verdict}.",
        };
        lines.RemoveAll(l => l == "");
        return (s, verdict, lines);
    }

    /// <summary>Monthly: assassination attempts, impeachment threats, exile drift and regime hunters.</summary>
    public static void Run(GameState g, TurnReport report, Random rng)
    {
        EnsureBaseline(g);
        var f = g.Fate;
        if (!g.Nations.TryGetValue(g.PlayerNation, out var n) || !n.Alive) return;
        f.Threat = Math.Max(0, f.Threat * 0.85 - 0.002);
        void Event(string title, string text, string kind = "political") => report.Events.Add(new WorldEvent
        {
            Title = title, Description = text, Kind = kind, Nations = [n.Code], Location = n.CapitalProvince ?? "", Province = n.CapitalProvince ?? "",
            Source = "world", Day = rng.Next(4, 26),
        });

        if (f.Status == "in_power")
        {
            var me = g.Characters.FirstOrDefault(c => c.Id == g.PlayerCharacterId && c.Alive);
            if (me == null) return;
            // Assassins: strife, terror, war, enemies' plots; security services and loyal spies protect.
            var war = g.Wars.Any(w => w.Attackers.Contains(n.Code) || w.Defenders.Contains(n.Code));
            var spy = Characters.Holder(g, n.Code, "intelligence");
            var guard = 1 + (spy?.Skill ?? 4) / 10.0 + n.Intel.CounterIntel / 60 + n.Bodies.Count(b => Bodies.Has(b, "security")) * 0.3;
            var risk = (0.003 + n.Strife.Level / 4000 + (war ? 0.004 : 0) + g.TerrorGroups.Count(t => t.Targets.Contains(n.Code)) * 0.004 + f.Threat)
                * Difficulty.Aggression(g) * Realism.Wildness(g) / guard;
            if (g.Turn - f.LastAttempt >= 6 && rng.NextDouble() < risk)
            {
                f.LastAttempt = g.Turn;
                var roll = rng.NextDouble();
                if (roll < 0.62)
                {
                    Note(g, "Survived a foiled assassination plot.");
                    Characters.Remember(g, me, "Survived an assassination plot.");
                    Event($"Plot to kill {me.Name} foiled", $"Security services arrested a cell that planned to assassinate {me.Title} {me.Name}. Sympathy for the leader is running high.");
                    n.Politics.Approval = Math.Min(95, n.Politics.Approval + 3);
                }
                else if (roll < 0.93)
                {
                    Note(g, "Wounded in an assassination attempt.");
                    Characters.Remember(g, me, "Wounded by an assassin.");
                    Event($"{me.Title} {me.Name} wounded in attack", $"Shots were fired at {me.Name}'s motorcade. The leader is wounded but expected to recover. The country holds its breath.");
                    n.Stability = Math.Max(0, n.Stability - 3);
                    n.Politics.Approval = Math.Min(95, n.Politics.Approval + 6);
                }
                else
                {
                    Characters.Retire(g, me, "Assassinated", dies: true);
                    Event($"{me.Title} {me.Name} assassinated", $"{me.Name} was killed in an attack in the capital. The nation is in shock.", "military");
                    n.Stability = Math.Max(0, n.Stability - 8);
                    var heir = Characters.Appoint(g, n, Institutions.LeaderRole(n), null, rng, $"took over after the assassination of {me.Name}");
                    Fall(g, "assassination", heir, rng);
                    return;
                }
            }
            // Impeachment: a modern parliament that despises you.
            if (!g.IsMedieval() && Institutions.HasParliament(n) && n.Politics.Parties.Count > 0 && n.Politics.Approval < 28
                && g.Turn - f.ImpeachmentTurn > 10 && !g.Choices.Any(c => !c.Resolved && c.Template.StartsWith("fate_")) && rng.NextDouble() < 0.12 + (28 - n.Politics.Approval) / 100)
            {
                f.ImpeachmentTurn = g.Turn;
                var gov = n.Politics.Parties.Where(p => p.InGovernment).Sum(p => p.Seats);
                var ch = Choices.Make(g, "fate_impeach", "Parliament moves to impeach you",
                    $"With approval at {n.Politics.Approval:0}%, the opposition has tabled a motion to remove you, and some of your own side are wavering. Your coalition holds {gov:0}% of the seats.",
                    null, "",
                    ("fight", "Fight the vote", $"Rally your side and hope. Odds improve with seats ({gov:0}%) and approval."),
                    ("deal", "Cut deals for votes", $"Costs about {Era.Money(g, n.Gdp * 0.004)} and approval -5; usually works."),
                    ("resign", "Resign with dignity", "Leave on your own terms. History is kinder to those who go quietly."))!;
                ch.Deadline = g.Turn + 1; ch.Default = "fight";
                g.Choices.Add(ch);
                Event("Impeachment motion tabled", $"The opposition says {me.Name} has lost the country. A vote is due within the month.");
            }
            return;
        }

        if (f.Status == "exile")
        {
            var regime = Characters.Holder(g, n.Code, Institutions.LeaderRole(n));
            var drift = -1.2 + (45 - n.Politics.Approval) / 25 + n.Strife.Level / 60 + f.Backers.Count * 0.4;
            f.Support = Math.Clamp(f.Support + drift, 0, 100);
            foreach (var b in f.Backers.ToList())
            {
                if (!g.Nations.TryGetValue(b, out var bn) || !bn.Alive || g.Opinion(b, n.Code) > 40) { f.Backers.Remove(b); Note(g, $"{(bn?.Name ?? b)} withdrew its backing."); continue; }
                f.Funds = Math.Round(f.Funds + Math.Max(0.01, bn.Gdp * 0.00005), 2);
            }
            if (rng.NextDouble() < 0.05 + f.Threat)
            {
                Note(g, "Survived an attempt by the regime's agents.");
                Event($"Regime agents target exiled leader", $"Agents of {(regime != null ? regime.Name + "'s" : "the new")} government tried to silence the exiled leader abroad. The plot failed, and support at home grew.", "political");
                f.Support = Math.Min(100, f.Support + 3);
            }
            if (f.Support >= 60 && g.Turn % 3 == 0)
                g.PendingNotes.Add($"Exile: support for the player's return is at {f.Support:0}%. A return attempt (exile_return) now has a real chance.");
        }
    }

    /// <summary>One line for the game master.</summary>
    public static string Digest(GameState g)
    {
        var f = g.Fate;
        return f.Status switch
        {
            "fallen" => "THE PLAYER HAS JUST LOST POWER and is deciding what to do next. Their orders this month carry no authority over the nation.",
            "exile" => $"THE PLAYER IS IN EXILE{(g.Nations.TryGetValue(f.Host, out var h) ? $" in {h.Name}" : "")}, no longer governing {g.Nations[g.PlayerNation].Name}. " +
                       $"Support at home for their return {f.Support:0}%, backers: {(f.Backers.Count > 0 ? string.Join(", ", f.Backers) : "none")}. " +
                       "Treat their orders as an exile's: rallying, lobbying foreign governments, plotting. The regime at home acts against them.",
            "ended" => "The game has ended.",
            _ => "",
        };
    }
}
