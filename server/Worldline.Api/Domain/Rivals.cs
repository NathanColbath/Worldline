namespace Worldline.Api.Domain;

/// <summary>
/// People who take the player personally: a nemesis among foreign leaders who holds grudges, taunts, plots and sometimes
/// deals; enemy generals who build a reputation against the player's armies; and friends whose loyalty can sour into betrayal.
/// </summary>
public sealed class Rival
{
    public string Id { get; set; } = "";
    public string CharacterId { get; set; } = "";
    public string Nation { get; set; } = "";
    /// <summary>nemesis | general | friend | betrayer</summary>
    public string Kind { get; set; } = "nemesis";
    /// <summary>-100 (hatred) .. 100 (devotion).</summary>
    public double Feeling { get; set; }
    public double Peak { get; set; }
    public string Epithet { get; set; } = "";
    public int Since { get; set; }
    public int LastMove { get; set; } = -99;
    /// <summary>Generals: battles against the player won and lost.</summary>
    public int Wins { get; set; }
    public int Losses { get; set; }
    /// <summary>active | gone | reconciled</summary>
    public string Status { get; set; } = "active";
    public List<FateEntry> History { get; set; } = [];
}

public static class Rivals
{
    private static void Log(GameState g, Rival r, string text)
    {
        r.History.Add(new FateEntry { Turn = g.Turn, Date = g.DateLabel, Text = text });
        if (r.History.Count > 16) r.History.RemoveAt(0);
    }

    private static Rival Add(GameState g, Character c, string kind, double feeling, string epithet)
    {
        var r = new Rival { Id = $"R{g.Rivals.Count + 1}", CharacterId = c.Id, Nation = c.Nation, Kind = kind, Feeling = feeling, Peak = feeling, Epithet = epithet, Since = g.Turn };
        g.Rivals.Add(r);
        return r;
    }

    private static readonly string[] NemesisEpithets = ["the Iron Hand", "the Fox", "the Old Wolf", "the Hawk", "the Unforgiving", "the Schemer", "the Stone Face", "the Patient"];
    private static readonly string[] FriendEpithets = ["the Steadfast", "the Old Friend", "the Ally", "the Broker", "the Generous"];

    public static void Run(GameState g, TurnReport report, Random rng)
    {
        if (!g.Nations.TryGetValue(g.PlayerNation, out var me) || !me.Alive || g.Fate.Status == "ended") return;
        var you = g.Characters.FirstOrDefault(c => c.Id == g.PlayerCharacterId);
        void Event(string title, string text, string kind, params string[] nations) => report.Events.Add(new WorldEvent
        {
            Title = title, Description = text, Kind = kind, Nations = [.. nations], Source = "world", Day = rng.Next(3, 27),
            Location = g.Nations.TryGetValue(nations[0], out var n0) ? n0.CapitalProvince ?? "" : "",
        });

        // Keep feelings in step with the nations' opinions; drop those who left the stage.
        foreach (var r in g.Rivals.Where(r => r.Status == "active").ToList())
        {
            var c = Characters.Find(g, r.CharacterId);
            if (c == null || !c.Alive || !c.Active)
            {
                r.Status = "gone";
                Log(g, r, c is { Alive: false } ? "Died." : "Left the stage.");
                if (r.Kind == "nemesis" && c != null)
                    Event($"Your nemesis {c.Name} is gone", $"{c.Name}{(r.Epithet != "" ? $", {r.Epithet}," : "")} {(c.Alive ? "is out of power" : "is dead")}. Whoever comes next may not hate you as much.", "political", r.Nation, me.Code);
                continue;
            }
            if (r.Kind == "general") continue;
            var op = g.Opinion(r.Nation, me.Code);
            r.Feeling = Math.Round(Math.Clamp(r.Feeling + (op - r.Feeling) * 0.15, -100, 100), 1);
            r.Peak = r.Kind == "friend" ? Math.Max(r.Peak, r.Feeling) : Math.Min(r.Peak, r.Feeling);
            if (r.Kind == "nemesis" && r.Feeling > 15)
            {
                r.Status = "reconciled"; Log(g, r, "Buried the hatchet.");
                Characters.Remember(g, c, $"Made peace with {you?.Name ?? me.Name}, after years of enmity.");
                Event($"{c.Name} and {(you?.Name ?? me.Name)} bury the hatchet", $"After years of bitter rivalry, {c.Title} {c.Name} of {g.Nations[r.Nation].Name} speaks warmly of your government.", "diplomatic", r.Nation, me.Code);
            }
            // Friendship soured: a betrayal.
            if (r.Kind == "friend" && (r.Feeling < r.Peak - 45 || g.AtWar(r.Nation, me.Code) || g.Treaties.Any(t => t.Type == "sanctions" && t.A == r.Nation && t.B == me.Code)))
            {
                r.Kind = "betrayer"; r.Feeling = Math.Min(r.Feeling, -40);
                Log(g, r, "Turned against you.");
                Characters.Remember(g, c, $"Broke with {you?.Name ?? me.Name}.");
                if (you != null) Characters.Remember(g, you, $"Betrayed by {c.Name} of {g.Nations[r.Nation].Name}.");
                Event($"Betrayal: {c.Name} turns on {me.Name}", $"{c.Title} {c.Name}, once your closest friend abroad, has turned against you. Old confidences may now be used against you.", "diplomatic", r.Nation, me.Code);
            }
        }

        // A nemesis: the foreign leader who hates you most, if anyone hates you enough.
        if (!g.Rivals.Any(r => r.Status == "active" && r.Kind is "nemesis" or "betrayer"))
        {
            var cand = g.Nations.Values.Where(n => n.Alive && n.Code != me.Code && g.Opinion(n.Code, me.Code) <= -45 && (g.AtWar(n.Code, me.Code) || Diplomacy.IsNeighbour(g, n.Code, me.Code) || n.Gdp > me.Gdp * 0.3))
                .Select(n => (N: n, C: Characters.Holder(g, n.Code, Institutions.LeaderRole(n))))
                .Where(x => x.C != null && !g.Rivals.Any(r => r.CharacterId == x.C!.Id && r.Status != "active"))
                .OrderBy(x => g.Opinion(x.N.Code, me.Code) - Math.Log10(x.N.Gdp + 1) * 5)
                .FirstOrDefault();
            if (cand.C != null && rng.NextDouble() < 0.5)
            {
                var r = Add(g, cand.C, "nemesis", g.Opinion(cand.N.Code, me.Code), NemesisEpithets[rng.Next(NemesisEpithets.Length)]);
                Log(g, r, "Made it personal.");
                Characters.Remember(g, cand.C, $"Swore that {you?.Name ?? me.Name} would pay.");
                Event($"{cand.C.Name} makes it personal", $"{cand.C.Title} {cand.C.Name} of {cand.N.Name}, known as {r.Epithet}, now speaks of you by name. Expect insults, intrigue, and the occasional offer you cannot trust.", "diplomatic", cand.N.Code, me.Code);
            }
        }

        // Friends: up to three warm leaders.
        if (g.Rivals.Count(r => r.Status == "active" && r.Kind == "friend") < 3 && rng.NextDouble() < 0.3)
        {
            var f = g.Nations.Values.Where(n => n.Alive && n.Code != me.Code && g.Opinion(n.Code, me.Code) >= 60)
                .Select(n => Characters.Holder(g, n.Code, Institutions.LeaderRole(n))).Where(c => c != null && !g.Rivals.Any(r => r.CharacterId == c.Id))
                .OrderByDescending(c => g.Opinion(c!.Nation, me.Code)).FirstOrDefault();
            if (f != null)
            {
                var r = Add(g, f, "friend", g.Opinion(f.Nation, me.Code), FriendEpithets[rng.Next(FriendEpithets.Length)]);
                Log(g, r, "Became a friend.");
                Characters.Remember(g, f, $"Counts {you?.Name ?? me.Name} as a friend.");
            }
        }

        // Moves.
        foreach (var r in g.Rivals.Where(r => r.Status == "active" && r.Kind is "nemesis" or "betrayer" or "friend").ToList())
        {
            var c = Characters.Find(g, r.CharacterId)!;
            if (g.Turn - r.LastMove < 2 || rng.NextDouble() > (r.Kind == "friend" ? 0.15 : 0.4)) continue;
            r.LastMove = g.Turn;
            var them = g.Nations[r.Nation];
            if (r.Kind == "friend")
            {
                Message(g, c, "A word from a friend", FriendLine(g, c, me, rng));
                g.AddOpinion(r.Nation, me.Code, 2);
                continue;
            }
            var losing = g.AtWar(r.Nation, me.Code) && g.ArmyStrength(r.Nation) < g.ArmyStrength(me.Code) * 0.7;
            var roll = rng.NextDouble();
            if (losing && roll < 0.35)
            {
                Message(g, c, "An offer, between us", $"You and I will never be friends, {you?.Name ?? "my enemy"}. But this war is bleeding us both. Name your terms, and I will consider them. Once.");
                Log(g, r, "Sent feelers for a truce.");
            }
            else if (roll < 0.35)
            {
                Message(g, c, "A message for you", Taunt(g, c, me, you, rng));
                Log(g, r, "Sent a taunt.");
            }
            else if (roll < 0.6)
            {
                me.Strife.Level = Math.Min(100, me.Strife.Level + rng.Next(3, 8));
                var known = Espionage.Network(me, r.Nation) > 30;
                Log(g, r, "Funded your opposition.");
                Event(known ? $"{them.Name} money behind protests in {me.Name}" : $"Mysterious money fuels protests in {me.Name}",
                    known ? $"Our agents trace payments to protest groups back to {c.Name}'s people." : "Protest groups are suddenly well funded. Nobody admits to paying.", "political", me.Code);
            }
            else if (roll < 0.78)
            {
                me.Politics.Approval = Math.Max(3, me.Politics.Approval - 2.5);
                Log(g, r, "Leaked a damaging dossier.");
                Event($"Leaked dossier embarrasses {me.Name}'s government", $"A file of private cables appeared overnight. Insiders blame {(Espionage.Network(me, r.Nation) > 30 ? c.Name : "a foreign service")}.", "political", me.Code);
            }
            else if (roll < 0.9)
            {
                g.Fate.Threat += 0.02;
                Log(g, r, "Plotted against your life.");
                if (Espionage.Network(me, r.Nation) > 45)
                    Event($"Agents warn of a plot from {them.Name}", $"Our sources inside {them.Name} say {c.Name} has approved an operation against {you?.Name ?? "our leader"}. Security has been tightened.", "political", me.Code, r.Nation);
            }
            else
            {
                me.Productivity *= 0.997;
                Log(g, r, "Ordered sabotage.");
                Event($"Sabotage hits {me.Name}'s industry", "Fires at two plants and a cyberattack on a port. Investigators suspect a foreign hand.", "economic", me.Code);
            }
            Characters.Remember(g, c, $"Moved against {you?.Name ?? me.Name} again.");
        }

        // Enemy generals who keep meeting the player's armies.
        foreach (var b in report.BattleRecords.Where(b => b.Attacker == me.Code || b.Defenders.Contains(me.Code)))
        {
            var playerAttacked = b.Attacker == me.Code;
            var playerWon = playerAttacked == b.AttackerWon;
            foreach (var cid in (playerAttacked ? b.DefenderCommanders : [b.AttackerCommander]).Where(x => !string.IsNullOrEmpty(x)))
            {
                var c = Characters.Find(g, cid);
                if (c == null || c.Nation == me.Code) continue;
                var r = g.Rivals.FirstOrDefault(x => x.CharacterId == c.Id && x.Kind == "general");
                if (r == null)
                {
                    r = new Rival { Id = $"R{g.Rivals.Count + 1}", CharacterId = c.Id, Nation = c.Nation, Kind = "general", Since = g.Turn, Status = "pending" };
                    g.Rivals.Add(r);
                }
                if (playerWon) r.Losses++; else r.Wins++;
                Log(g, r, $"{(playerWon ? "Beaten" : "Won")} at {g.Provinces[b.Province].Name}.");
                var defending = !playerAttacked;
                if (r.Status == "pending" && r.Wins + r.Losses >= 2)
                {
                    r.Status = "active";
                    r.Epithet = r.Losses == 0 && defending ? "has never lost a defence against you"
                        : r.Losses == 0 ? "has never lost to you"
                        : r.Wins == 0 ? "keeps coming back for more"
                        : $"has met your armies {r.Wins + r.Losses} times";
                    Event($"General {c.Name}: a name to fear", $"{c.Name} of {g.Nations[c.Nation].Name} {r.Epithet}. Your officers have started to talk about this commander.", "military", c.Nation, me.Code);
                }
                else if (r.Status == "active")
                    r.Epithet = r.Losses == 0 ? (defending ? "has never lost a defence against you" : "has never lost to you") : $"{r.Wins} wins and {r.Losses} defeats against you";
            }
        }
    }

    private static void Message(GameState g, Character c, string subject, string text)
    {
        var conv = Diplomacy.Open(g, c, incoming: true, subject);
        conv.Incoming = true; conv.Unread = true;
        Diplomacy.Say(g, conv, "them", c.Name, text, c.Id);
    }

    private static string Taunt(GameState g, Character c, Nation me, Character? you, Random rng)
    {
        var name = you?.Name ?? "the leader of " + me.Name;
        var grudge = c.Memories.LastOrDefault(m => m.Text.Contains(me.Name) || (you != null && m.Text.Contains(you.Name)))?.Text;
        string[] lines =
        [
            $"I read your speeches, {name}. My staff laugh at them. History will not even remember your name.",
            $"Enjoy your little parades, {name}. My patience is longer than your time in office.",
            $"Your approval is at {me.Politics.Approval:0}%, I hear. Mine would not survive that. Neither will yours.",
            $"Every month you weaken, {name}. I only have to wait.",
            me.Strife.Level > 40 ? $"Trouble in your streets, {name}? Such a pity. I hope it is nothing serious." : $"Your country is quiet. For now.",
        ];
        var t = lines[rng.Next(lines.Length)];
        return grudge != null && rng.NextDouble() < 0.5 ? $"{t} I have not forgotten: {grudge.TrimEnd('.').ToLowerInvariant()}." : t;
    }

    private static string FriendLine(GameState g, Character c, Nation me, Random rng)
    {
        string[] lines =
        [
            "Whatever the papers say, you can count on us. Call me if you need anything.",
            $"My cabinet is nervous about the news from your region. I told them {me.Name} keeps its word.",
            "A quiet word: watch your neighbours this winter. My people hear things.",
            "Let us meet soon. There is more we can do together.",
        ];
        return lines[rng.Next(lines.Length)];
    }

    public static string Digest(GameState g)
    {
        var act = g.Rivals.Where(r => r.Status == "active").ToList();
        if (act.Count == 0) return "";
        return "Personal rivalries and friendships (use them in the story; nemeses act against the player): " + string.Join("; ", act.Select(r =>
        {
            var c = Characters.Find(g, r.CharacterId);
            return $"{r.Kind} {c?.Name} of {r.Nation}{(r.Epithet != "" ? $" ({r.Epithet})" : "")}, feeling {r.Feeling:0}";
        }));
    }
}
