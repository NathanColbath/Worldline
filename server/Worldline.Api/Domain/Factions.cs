namespace Worldline.Api.Domain;

/// <summary>A faction around the player's own cabinet table: hawks, doves, reformers... It has members, a leader, a mood, and demands.</summary>
public sealed class Faction
{
    public string Id { get; set; } = "";
    /// <summary>hawks | doves | reformers | technocrats | populists | nationalists | liberals | old_guard</summary>
    public string Kind { get; set; } = "";
    public string Name { get; set; } = "";
    public string Leader { get; set; } = "";
    public List<string> Members { get; set; } = [];
    /// <summary>0-100: weight inside the government.</summary>
    public double Strength { get; set; }
    /// <summary>0-100: how happy it is with the leader.</summary>
    public double Satisfaction { get; set; } = 55;
    public string Demand { get; set; } = "";
    public int LastDemand { get; set; } = -99;
    public int LastThreat { get; set; } = -99;
    public List<FateEntry> Log { get; set; } = [];
}

/// <summary>
/// Factions inside the player's government. Their mood follows what the player does; unhappy factions make demands,
/// leak, resign together, and at the worst topple the leader in a party revolt or back a coup.
/// </summary>
public static class Factions
{
    public static readonly (string Kind, string Name, string Trait, string Wants)[] Kinds =
    [
        ("hawks", "The Hawks", "Hawk", "a strong military and a hard line abroad"),
        ("doves", "The Doves", "Dove", "peace, diplomacy and less military spending"),
        ("reformers", "The Reformers", "Reformer", "clean government, rights and reform"),
        ("technocrats", "The Technocrats", "Technocrat", "growth, balanced books and research"),
        ("populists", "The Populists", "Populist", "low taxes, welfare and popularity"),
        ("nationalists", "The Nationalists", "Nationalist", "national pride, borders and territory"),
        ("liberals", "The Internationalists", "Internationalist", "trade, alliances and open borders"),
        ("old_guard", "The Old Guard", "Corrupt", "stability, patronage and no surprises"),
    ];

    private static readonly string[] Roles = ["head_of_government", "foreign", "finance", "defence", "intelligence", "chief_of_staff"];

    public static void Ensure(GameState g)
    {
        if (g.IsMedieval() || !g.Nations.TryGetValue(g.PlayerNation, out var n)) return;
        var cast = g.Characters.Where(c => c.Nation == n.Code && c.Alive && c.Active && c.Id != g.PlayerCharacterId
            && (Roles.Contains(c.Role) || c.Role.StartsWith("office_") || c.Role == "admiral")).ToList();
        foreach (var c in cast.Where(c => !g.Factions.Any(f => f.Members.Contains(c.Id))))
        {
            var kind = Kinds.FirstOrDefault(k => c.Traits.Contains(k.Trait)).Kind
                ?? (c.Role is "admiral" or "chief_of_staff" or "defence" ? "hawks" : c.Role == "finance" ? "technocrats" : c.Role == "foreign" ? "liberals" : Kinds[Math.Abs(c.Id.GetHashCode()) % 4 + 2].Kind);
            var f = g.Factions.FirstOrDefault(x => x.Kind == kind);
            if (f == null)
            {
                var k = Kinds.First(x => x.Kind == kind);
                f = new Faction { Id = $"F{g.Factions.Count + 1}", Kind = kind, Name = k.Name, Satisfaction = 55 };
                g.Factions.Add(f);
            }
            f.Members.Add(c.Id);
        }
        foreach (var f in g.Factions.ToList())
        {
            f.Members.RemoveAll(id => Characters.Find(g, id) is not { Alive: true, Active: true } c || c.Nation != n.Code || c.Role == "general");
            if (f.Members.Count == 0) { g.Factions.Remove(f); continue; }
            if (!f.Members.Contains(f.Leader)) f.Leader = f.Members.OrderByDescending(id => Weight(Characters.Find(g, id)!)).First();
        }
        var total = g.Factions.Sum(f => f.Members.Sum(id => Weight(Characters.Find(g, id)!)));
        foreach (var f in g.Factions) f.Strength = Math.Round(100.0 * f.Members.Sum(id => Weight(Characters.Find(g, id)!)) / Math.Max(1, total), 1);
    }

    private static double Weight(Character c) => c.Role switch
    {
        "head_of_government" => 5, "finance" or "foreign" or "defence" => 3, "chief_of_staff" or "intelligence" => 2.5, "general" => 1, _ => 1.5,
    } * (0.6 + c.Skill / 10.0);

    private static double Target(GameState g, Nation n, string kind)
    {
        var war = g.Wars.Any(w => w.Attackers.Contains(n.Code) || w.Defenders.Contains(n.Code));
        var mil = n.LastBudget.Military / Math.Max(0.001, n.Gdp / 12) * 100; // % of GDP
        var deficit = n.LastBudget.Net < 0;
        bool P(string id) => n.Policies.Contains(id);
        var t = 55.0;
        switch (kind)
        {
            case "hawks": t += (mil - 2) * 6 + (war ? 8 : -4) + (P("conscription") ? 6 : 0) - (P("austerity") ? 6 : 0) + (n.WarSupport - 50) / 5; break;
            case "doves": t += -(mil - 2) * 5 + (war ? -18 : 6) + (g.Treaties.Count(x => x.Type is "alliance" or "non_aggression" && (x.A == n.Code || x.B == n.Code)) * 1.5); break;
            case "reformers": t += (P("anti_corruption") ? 15 : -4) - (P("state_media") ? 12 : 0) - (Institutions.HasElections(n) ? 0 : 20) - n.Corruption / 5 - (n.Strife.Stage == "crisis" ? 5 : 0); break;
            case "technocrats": t += n.AnnualGrowth * 4 - (deficit ? 8 : 0) + (P("research_program") ? 8 : 0) - Math.Max(0, n.Currency.Inflation - 4) * 2 - n.Bank.Panic * 20; break;
            case "populists": t += (n.Politics.Approval - 50) / 2.5 - (n.TaxRate - 0.25) * 100 - (P("austerity") ? 15 : 0) + (P("stimulus") ? 8 : 0); break;
            case "nationalists": t += (g.ProvincesOf(n.Code).Count() - g.Fate.StartProvinces) * 3 + (P("protectionism") ? 8 : 0) - g.Bases.Count(b => b.Host == n.Code) * 5 - (P("open_immigration") ? 12 : 0); break;
            case "liberals": t += (P("free_trade") ? 12 : 0) - (P("protectionism") ? 10 : 0) - g.Treaties.Count(x => x.Type == "sanctions" && x.A == n.Code) * 3 + g.Treaties.Count(x => x.Type == "trade" && (x.A == n.Code || x.B == n.Code)) * 1.5; break;
            case "old_guard": t += (n.Stability - 50) / 2 - (P("anti_corruption") ? 20 : 0) + n.Corruption / 6; break;
        }
        return Math.Clamp(t, 0, 100);
    }

    private static (string Text, string Detail) DemandOf(GameState g, Nation n, Faction f) => f.Kind switch
    {
        "hawks" => ("raise military spending and recruit 30k troops", "manpower is drafted and the army grows"),
        "doves" => g.Wars.Any(w => w.Attackers.Contains(n.Code) || w.Defenders.Contains(n.Code)) ? ("open peace talks", "war support falls; peace becomes likelier") : ("cut the military budget", "military quality slips a little; money saved"),
        "reformers" => n.Policies.Contains("anti_corruption") ? ("restore full civil liberties", "state media control ends; approval of reformers rises") : ("launch an anti-corruption drive", "the anti-corruption drive is enacted"),
        "technocrats" => ("bring the deficit down", "civil spending is trimmed by 1% of GDP"),
        "populists" => ("cut taxes for ordinary people", "taxes fall by 2 points"),
        "nationalists" => ("raise tariffs to protect our industry", "tariffs rise by 5 points"),
        "liberals" => ("lower tariffs and open up trade", "tariffs fall by 5 points"),
        _ => ("guarantee their posts and contracts", "corruption grows; the old guard is calm"),
    };

    public static void Run(GameState g, TurnReport report, Random rng)
    {
        if (g.IsMedieval() || !Fate.InPower(g) || !g.Nations.TryGetValue(g.PlayerNation, out var n)) return;
        Ensure(g);
        var you = Characters.Find(g, g.PlayerCharacterId);
        foreach (var f in g.Factions)
        {
            f.Satisfaction = Math.Round(f.Satisfaction + (Target(g, n, f.Kind) - f.Satisfaction) * 0.12, 1);
            var leader = Characters.Find(g, f.Leader);
            foreach (var id in f.Members) if (Characters.Find(g, id) is { } c) c.Loyalty = (int)Math.Clamp(c.Loyalty + (f.Satisfaction - 50) / 25, 0, 100);
            // Unhappy: a demand, at most every five months.
            if (f.Satisfaction < 40 && g.Turn - f.LastDemand >= 5 && !g.Choices.Any(x => !x.Resolved && x.Template.StartsWith("faction_")))
            {
                f.LastDemand = g.Turn;
                var (text, detail) = DemandOf(g, n, f);
                f.Demand = text;
                var ch = Choices.Make(g, "faction_" + f.Id, $"{f.Name} make a demand",
                    $"{(leader != null ? $"{leader.Title} {leader.Name}" : "Their leader")} speaks for {f.Members.Count} of your people ({f.Strength:0}% of the government's weight): they want you to {text}.",
                    null, "",
                    ("concede", "Give them what they want", $"{char.ToUpperInvariant(detail[0])}{detail[1..]}. They are pleased; rival factions are not."),
                    ("promise", "Promise to consider it", "Buys a little time; they will be back."),
                    ("refuse", "Refuse", "Their mood sours."),
                    ("sack", $"Sack {(leader != null ? leader.Name : "their leader")}", "The faction is weakened, and its leader becomes your enemy."))!;
                ch.Character = f.Leader; ch.Deadline = g.Turn + 2; ch.Default = "promise";
                g.Choices.Add(ch);
                Log(g, f, $"Demanded that you {text}.");
            }
            // Desperate and strong: they act.
            if (f.Satisfaction < 22 && f.Strength > 20 && g.Turn - f.LastThreat >= 4 && rng.NextDouble() < 0.25)
            {
                f.LastThreat = g.Turn;
                var roll = rng.NextDouble();
                if (roll < 0.4)
                {
                    n.Politics.Approval = Math.Max(3, n.Politics.Approval - 3);
                    Ev(report, n, rng, $"{f.Name} leak against the government", $"Cabinet papers leaked by {f.Name} paint a government in disarray.");
                    Log(g, f, "Leaked cabinet papers.");
                }
                else if (roll < 0.7)
                {
                    var quit = f.Members.Where(id => id != f.Leader).Take(2).Select(id => Characters.Find(g, id)).Where(c => c != null).ToList();
                    foreach (var c in quit) Characters.Retire(g, c!, $"Resigned with {f.Name} in protest");
                    Characters.Ensure(g);
                    n.Stability = Math.Max(0, n.Stability - 2);
                    Ev(report, n, rng, $"Walkout: {f.Name} resign", $"{(quit.Count > 0 ? string.Join(" and ", quit.Select(c => c!.Name)) : "Several ministers")} resigned in protest at your leadership.");
                    Log(g, f, "Resigned in protest.");
                }
                else if (f.Kind is "hawks" or "nationalists" or "old_guard" && n.Strife.Stage is "movement" or "crisis")
                {
                    g.Fate.Threat += 0.03;
                    n.Strife.Level = Math.Min(100, n.Strife.Level + 8);
                    Ev(report, n, rng, $"{f.Name} plot with the generals", "Your intelligence chief reports meetings between faction members and senior officers.");
                    Log(g, f, "Plotted with the army.");
                }
                else if (Institutions.HasParliament(n) && f.Strength > 30 && f.Satisfaction < 15 && leader != null && rng.NextDouble() < 0.4)
                {
                    Ev(report, n, rng, $"Party revolt: {leader.Name} topples {you?.Name ?? "the leader"}", $"{f.Name} turned the party against you. {leader.Name} is the new leader.");
                    Log(g, f, "Toppled the leader in a party revolt.");
                    var heir = Characters.Appoint(g, n, Institutions.LeaderRole(n), leader.Id, rng, "won a party revolt");
                    Fate.Fall(g, "party", heir, rng);
                    return;
                }
            }
        }
    }

    private static void Log(GameState g, Faction f, string t)
    {
        f.Log.Add(new FateEntry { Turn = g.Turn, Date = g.DateLabel, Text = t });
        if (f.Log.Count > 12) f.Log.RemoveAt(0);
    }

    private static void Ev(TurnReport report, Nation n, Random rng, string title, string text) => report.Events.Add(new WorldEvent
    {
        Kind = "political", Title = title, Description = text, Nations = [n.Code], Location = n.CapitalProvince ?? "", Province = n.CapitalProvince ?? "", Source = "world", Day = rng.Next(3, 27),
    });

    public static string? ApplyChoice(GameState g, Choice ch, string option, Random rng)
    {
        if (!ch.Template.StartsWith("faction_")) return null;
        var f = g.Factions.FirstOrDefault(x => x.Id == ch.Template[8..]);
        if (f == null) return "The faction has dissolved.";
        var n = g.Nations[g.PlayerNation];
        switch (option)
        {
            case "concede":
                Concede(g, n, f);
                f.Satisfaction = Math.Min(100, f.Satisfaction + 25);
                foreach (var o in g.Factions.Where(o => o != f && Opposed(o.Kind, f.Kind))) o.Satisfaction = Math.Max(0, o.Satisfaction - 10);
                Log(g, f, "Got what they wanted.");
                return $"You give {f.Name} what they asked for. Their rivals mutter.";
            case "promise": f.Satisfaction = Math.Min(100, f.Satisfaction + 4); Log(g, f, "Were promised a hearing."); return "A promise, for now.";
            case "refuse": f.Satisfaction = Math.Max(0, f.Satisfaction - 10); Log(g, f, "Were refused."); return $"{f.Name} take it badly.";
            case "sack":
                if (Characters.Find(g, f.Leader) is { } l)
                {
                    Characters.Retire(g, l, $"Sacked as leader of {f.Name}");
                    Characters.Ensure(g);
                    l.Loyalty = 0;
                }
                f.Satisfaction = Math.Max(0, f.Satisfaction - 20);
                Ensure(g);
                Log(g, f, "Their leader was sacked.");
                return $"The leader of {f.Name} is out. The faction is weaker, and angrier.";
        }
        return null;
    }

    private static bool Opposed(string a, string b) => (a, b) switch
    {
        ("hawks", "doves") or ("doves", "hawks") or ("reformers", "old_guard") or ("old_guard", "reformers") or ("nationalists", "liberals") or ("liberals", "nationalists") or ("technocrats", "populists") or ("populists", "technocrats") => true,
        _ => false,
    };

    private static void Concede(GameState g, Nation n, Faction f)
    {
        void Pay(double v) { n.Treasury -= v; if (n.Treasury < 0) { n.Debt -= n.Treasury; n.Treasury = 0; } }
        switch (f.Kind)
        {
            case "hawks": var draft = Math.Min(30, n.Manpower); n.Manpower -= draft; if (g.Armies.FirstOrDefault(a => a.Owner == n.Code) is { } army) army.Strength += draft; Pay(n.Gdp * 0.001); break;
            case "doves": n.WarSupport = Math.Max(0, n.WarSupport - 10); n.MilitaryQuality = Math.Max(0.3, n.MilitaryQuality * 0.99); break;
            case "reformers": if (n.Policies.Contains("state_media")) Policies.Repeal(g, n, "state_media", "faction demand"); else Policies.Enact(g, n, "anti_corruption", "faction demand"); n.Corruption = Math.Max(0, n.Corruption - 10); break;
            case "technocrats": n.CivilSpending = Math.Max(0.06, n.CivilSpending - 0.01); break;
            case "populists": n.TaxRate = Math.Max(0.03, n.TaxRate - 0.02); break;
            case "nationalists": n.Trade.Tariff = Math.Min(0.6, n.Trade.Tariff + 0.05); break;
            case "liberals": n.Trade.Tariff = Math.Max(0, n.Trade.Tariff - 0.05); break;
            default: n.Corruption = Math.Min(100, n.Corruption + 8); break;
        }
    }

    public static string Digest(GameState g) => g.Factions.Count == 0 ? "" :
        "Factions inside the player's government (they react to the player's choices): " + string.Join("; ", g.Factions.Select(f => $"{f.Name} (strength {f.Strength:0}, satisfaction {f.Satisfaction:0}, led by {Characters.Find(g, f.Leader)?.Name})"));
}
