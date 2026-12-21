namespace Worldline.Api.Domain;

/// <summary>Discontent inside a computer-run nation, building from grumbling to an organised movement to a crisis that
/// ends in a coup, a civil war or reforms.</summary>
public sealed class Strife
{
    /// <summary>0-100.</summary>
    public double Level { get; set; }
    /// <summary>calm | unrest | movement | crisis | civil_war.</summary>
    public string Stage { get; set; } = "calm";
    /// <summary>The opposition's name once it organises.</summary>
    public string Movement { get; set; } = "";
    public int Since { get; set; }
    /// <summary>The breakaway nation fighting the civil war.</summary>
    public string Rebels { get; set; } = "";
    /// <summary>What drives it, for the news and the game master.</summary>
    public string Cause { get; set; } = "";
    /// <summary>When the last upheaval ended; exhaustion holds strife down for two years after.</summary>
    public int Calmed { get; set; } = -100;
}

public static partial class WorldDirector
{
    private static readonly string[] ModernMovements =
        ["National Salvation Front", "Popular Front", "Liberation Council", "Patriotic Union", "Freedom Coalition", "Movement for Renewal",
         "Committee of Public Safety", "People's Resistance", "Officers' Union", "Democratic Alliance", "Workers' and Farmers' Front", "New Dawn"];
    private static readonly string[] MedievalMovements =
        ["League of the Barons", "Party of the Pretender", "Brotherhood of the Poor", "Leaguers of the Common Weal", "Faction of the Queen Mother",
         "Sworn Commune", "Party of the Old Blood", "Brethren of the Free Spirit"];

    /// <summary>What is pushing a nation toward trouble this month, and why.</summary>
    private static (double Pressure, string Cause) StrifePressure(GameState g, Nation n)
    {
        var p = (45 - n.Stability) / 15.0;
        var causes = new List<(double, string)>();
        if (n.AnnualGrowth < 0) causes.Add((1.0, g.IsMedieval() ? "hunger and hard times" : "a shrinking economy"));
        if (n.Debt > n.Gdp * (g.IsMedieval() ? 0.6 : 1.0) && n.LastBudget.Net < 0) causes.Add((0.6, g.IsMedieval() ? "a bankrupt crown" : "austerity and debt"));
        if (g.Enemies(n.Code).Any() && n.WarSupport < 40) causes.Add((1.5, "an unpopular war"));
        if (!g.IsMedieval() && !Institutions.HasElections(n)) causes.Add((0.4, "repression"));
        if (g.IsMedieval() && n.Realm.Legitimacy < 40) causes.Add((0.6, "a ruler of doubtful right"));
        if (g.IsMedieval()) p -= 0.4; // a hard age, but people expect less of their rulers
        var provinces = g.ProvincesOf(n.Code).ToList();
        var unrest = provinces.Count == 0 ? 0 : provinces.Average(x => x.Unrest);
        if (unrest > 15) causes.Add((unrest / 25, "unrest in the provinces"));
        if (n.TaxRate > (g.IsMedieval() ? 0.2 : 0.45)) causes.Add((0.6, "crushing taxes"));
        if (n.Finance.Recession) causes.Add((0.3 + Math.Min(0.5, n.Finance.RecessionMonths / 24.0), g.IsMedieval() ? "hard times" : "the recession"));
        if (!g.IsMedieval() && n.Finance.Unemployment > 12) causes.Add(((n.Finance.Unemployment - 12) / 8, "mass unemployment"));
        if (n.Finance.Defaulted) causes.Add((0.8, g.IsMedieval() ? "a bankrupt crown" : "the debt default"));
        p += causes.Sum(x => x.Item1);
        var cause = causes.OrderByDescending(x => x.Item1).Select(x => x.Item2).FirstOrDefault() ?? (n.Stability < 45 ? "a weak government" : "");
        return (p, cause);
    }

    private static void RunStrife(Ctx c)
    {
        var g = c.G;
        foreach (var n in AiNations(g))
        {
            var s = n.Strife;
            if (s.Stage == "civil_war") { CivilWarTick(c, n); continue; }
            var (pressure, cause) = StrifePressure(g, n);
            // After an upheaval, exhaustion: people rebuild before they rise again, and order slowly returns.
            var recent = g.Turn - s.Calmed < 24 && s.Stage is "unrest" or "calm";
            if (recent) pressure = Math.Min(pressure, 0.3) - 0.5;
            if (s.Stage is "calm" or "unrest" && n.Stability < 55 && !g.Enemies(n.Code).Any()) n.Stability = Math.Min(55, n.Stability + 0.3);
            // Calm nations drift calmer; troubled ones slide, with luck either way.
            var swing = pressure * 1.6 + (c.Rng.NextDouble() * 3 - 1.2) * Realism.Wildness(g);
            s.Level = Math.Clamp(s.Level + swing, 0, 100);
            if (cause != "") s.Cause = cause;
            var big = n.Gdp > 120 || g.IsMedieval() || c.Rng.NextDouble() < 0.3;

            switch (s.Stage)
            {
                case "calm" when s.Level >= 35:
                    s.Stage = "unrest"; s.Since = g.Turn;
                    n.Stability = Math.Max(0, n.Stability - 1);
                    if (big) c.Event("politics", g.IsMedieval() ? $"Grumbling in {n.Name}" : $"Discontent spreads in {n.Name}",
                        g.IsMedieval() ? $"Taverns and chapter houses across {n.Name} complain of {s.Cause}. The court does not listen."
                            : $"Polls, strikes and street protests show anger at {s.Cause}. {LeaderOf(n)} insists the situation is under control.",
                        Cap(g, n), n.Code);
                    break;
                case "unrest" when s.Level >= 55:
                    s.Stage = "movement"; s.Since = g.Turn;
                    var names = g.IsMedieval() ? MedievalMovements : ModernMovements;
                    s.Movement = names[c.Rng.Next(names.Length)];
                    n.Stability = Math.Max(0, n.Stability - 2);
                    foreach (var pr in g.ProvincesOf(n.Code).Where(x => !x.IsCapital).OrderBy(_ => c.Rng.Next()).Take(3)) pr.Unrest = Math.Min(100, pr.Unrest + 8);
                    c.Event("politics", g.IsMedieval() ? $"The {s.Movement} defies {LeaderOf(n)}" : $"The {s.Movement} rises against {n.Name}'s government",
                        g.IsMedieval() ? $"Lords and commons angry at {s.Cause} have sworn oaths to one another. They are raising men."
                            : $"An organised opposition, the {s.Movement}, has formed over {s.Cause}. It is holding mass rallies and courting the army.",
                        Cap(g, n), n.Code);
                    break;
                case "movement" when s.Level >= 75:
                    s.Stage = "crisis"; s.Since = g.Turn;
                    c.Event("politics", $"{n.Name} on the brink",
                        g.IsMedieval() ? $"The {s.Movement} openly defies the crown. Something must give." : $"Barricades in the capital, defections in the ranks: the {s.Movement} demands {LeaderOf(n)} go.",
                        Cap(g, n), n.Code);
                    break;
                case "crisis" when c.Rng.NextDouble() < (g.IsMedieval() ? 0.18 : 0.35):
                    ResolveCrisis(c, n);
                    break;
                case "unrest" or "movement" or "crisis" when s.Level < 25:
                    var had = s.Movement;
                    s.Stage = "calm"; s.Movement = ""; s.Since = g.Turn;
                    if (had != "" && big) c.Event("politics", $"The {had} fades in {n.Name}", $"Better times and a few concessions have taken the heat out of {n.Name}'s opposition.", Cap(g, n), n.Code);
                    break;
            }
        }
    }

    private static void ResolveCrisis(Ctx c, Nation n)
    {
        var g = c.G;
        var s = n.Strife;
        var med = g.IsMedieval();
        var provinces = g.ProvincesOf(n.Code).ToList();
        var democratic = !med && Institutions.HasElections(n);
        var wCoup = med ? 0.25 : democratic ? 0.1 : 0.5;
        var wWar = provinces.Count >= 4 ? (med ? 0.45 : 0.3) : 0;
        var wReform = med ? 0.5 : democratic ? 0.55 : 0.2;
        var roll = c.Rng.NextDouble() * (wCoup + wWar + wReform);

        if (roll < wCoup)
        {
            var ousted = g.Characters.FirstOrDefault(x => x.Nation == n.Code && x.Alive && x.Active && x.Role == "head_of_state");
            var plotter = g.Characters.Where(x => x.Nation == n.Code && x.Alive && x.Active && x.Role is "chief_of_staff" or "general" or "defence" or "intelligence")
                .OrderBy(x => x.Loyalty).FirstOrDefault();
            if (c.Rng.NextDouble() < 0.6)
            {
                var leader = Characters.Appoint(g, n, "head_of_state", plotter?.Id, c.Rng, med ? "seized the throne" : "seized power in a coup");
                if (ousted != null && ousted.Id != leader.Id) Characters.Remember(g, ousted, med ? $"Deposed by {leader.Name}." : $"Overthrown by {leader.Name} in a coup.");
                if (!med) Institutions.ChangeGovernment(g, n, plotter?.Role is "intelligence" ? "Security state" : "Military junta", c.Rng);
                else n.Realm.Legitimacy = Math.Max(10, n.Realm.Legitimacy - 25);
                n.Leader = leader.Name;
                n.Stability = Math.Max(0, n.Stability - 6);
                s.Level = 30; s.Stage = "unrest"; s.Since = g.Turn; s.Calmed = g.Turn;
                c.Event("politics", med ? $"Usurpation in {n.Name}: {leader.Name} takes the crown" : $"Coup in {n.Name}: {leader.Name} seizes power",
                    med ? $"With the {s.Movement} behind him, {leader.Name} burst into the palace. {(ousted != null ? ousted.Name + " is a prisoner, or worse." : "")}"
                        : $"Troops seized the broadcaster and the presidential palace overnight. {leader.Name} has suspended the constitution{(ousted != null ? $"; {ousted.Name} is under arrest" : "")}.",
                    Cap(g, n), n.Code);
            }
            else
            {
                if (plotter != null) Characters.Retire(g, plotter, "Executed after a failed coup", dies: med || c.Rng.NextDouble() < 0.4);
                Characters.Ensure(g);
                n.Stability = Math.Max(0, n.Stability - 3);
                s.Level -= 25; s.Stage = "movement"; s.Since = g.Turn; s.Calmed = g.Turn;
                c.Event("politics", med ? $"Plot against {LeaderOf(n)} foiled" : $"Coup attempt crushed in {n.Name}",
                    med ? $"Conspirators of the {s.Movement} were betrayed before they could strike. Heads are on the city gates."
                        : $"Loyal units put down a mutiny{(plotter != null ? $" led by {plotter.Name}" : "")}. Mass arrests of {s.Movement} members followed.",
                    Cap(g, n), n.Code);
            }
            return;
        }
        if (roll < wCoup + wWar && StartCivilWar(c, n)) return;

        // Reforms: the government bends.
        n.Stability = Math.Min(100, n.Stability + 5);
        s.Level = Math.Max(0, s.Level - 35); s.Stage = "unrest"; s.Since = g.Turn; s.Calmed = g.Turn;
        if (!med && g.Characters.FirstOrDefault(x => x.Nation == n.Code && x.Alive && x.Active && x.Role == "head_of_government") is { } pm && c.Rng.NextDouble() < 0.6)
        {
            Characters.Retire(g, pm, "Resigned to end the crisis");
            Characters.Ensure(g);
        }
        c.Event("politics", med ? $"{LeaderOf(n)} yields to the {s.Movement}" : $"{n.Name}'s government gives way",
            med ? $"A charter of liberties, sworn on relics, has bought peace from the {s.Movement}, for now."
                : $"Faced with the {s.Movement}, the government conceded reforms and a reshuffle. The streets are quieter.",
            Cap(g, n), n.Code);
    }

    private static bool StartCivilWar(Ctx c, Nation n)
    {
        var g = c.G;
        var s = n.Strife;
        var capital = n.CapitalProvince != null ? g.Provinces[n.CapitalProvince] : null;
        var mine = g.ProvincesOf(n.Code).Where(p => p.Controller == n.Code && !p.IsCapital).ToList();
        if (capital == null || mine.Count < 3) return false;
        // The rebels hold the country farthest from the capital and the land around it.
        var seed = mine.OrderByDescending(p => Math.Pow(p.Lat - capital.Lat, 2) + Math.Pow(p.Lon - capital.Lon, 2) + p.Unrest).First();
        var want = Math.Max(1, (int)Math.Round(mine.Count * (0.25 + c.Rng.NextDouble() * 0.15)));
        var take = new List<Province> { seed };
        var queue = new Queue<Province>([seed]);
        while (queue.Count > 0 && take.Count < want)
            foreach (var nb in queue.Dequeue().Neighbors.Select(id => g.Provinces[id]).Where(p => p.Owner == n.Code && p.Controller == n.Code && !p.IsCapital && !take.Contains(p)))
            {
                if (take.Count >= want) break;
                take.Add(nb); queue.Enqueue(nb);
            }
        var name = g.IsMedieval() ? $"{n.Name} ({s.Movement})" : $"{s.Movement} of {n.Name}";
        if (!c.Do(new WorldAction { Type = "independence", Actor = n.Code, Province = string.Join(",", take.Select(p => p.Id)), Text = name })) return false;
        var rebel = g.Nations.Values.FirstOrDefault(x => x.Name == name && x.Alive);
        if (rebel == null) return false;
        rebel.Goals = g.IsMedieval() ? $"Overthrow {LeaderOf(n)} and take the realm." : $"Overthrow the government of {n.Name}.";
        rebel.Government = g.IsMedieval() ? rebel.Government : "Revolutionary council";
        // Part of the army defects.
        var defect = g.Armies.Where(a => a.Owner == n.Code && a.LentBy == null).OrderByDescending(a => a.Strength).FirstOrDefault();
        var men = defect == null ? 0 : Math.Round(defect.Strength * (0.2 + c.Rng.NextDouble() * 0.2), 1);
        if (defect != null && men >= 0.5)
        {
            defect.Strength = Math.Round(defect.Strength - men, 1);
            g.Armies.Add(new Army
            {
                Id = $"A{g.NextArmyId++}", Name = g.IsMedieval() ? "Rebel host" : "Revolutionary Army", Owner = rebel.Code, Province = take[0].Id,
                Strength = men, Morale = 0.9, Experience = defect.Experience,
                Formations = defect.Formations.Select(f => new Formation { Name = f.Name, Type = f.Type, Share = f.Share }).ToList(),
            });
        }
        c.Do(new WorldAction { Type = "declare_war", Actor = rebel.Code, Target = n.Code, Text = "civil war" });
        g.AddOpinion(rebel.Code, n.Code, -80);
        s.Stage = "civil_war"; s.Rebels = rebel.Code; s.Since = g.Turn; s.Level = 60;
        n.Stability = Math.Max(0, n.Stability - 8);
        c.Event("war", $"Civil war in {n.Name}",
            g.IsMedieval()
                ? $"The {s.Movement} has raised its banners in {take[0].Name} and {take.Count - 1} other lands, and {men:0}k men have gone over to them. The realm is at war with itself."
                : $"The {s.Movement} has seized {take[0].Name} and {take.Count - 1} other provinces; {men:0}k troops have defected. Fighting has broken out across {n.Name}.",
            take[0].Id, n.Code, rebel.Code);
        return true;
    }

    private static void CivilWarTick(Ctx c, Nation n)
    {
        var g = c.G;
        var s = n.Strife;
        if (!g.Nations.TryGetValue(s.Rebels, out var rebel) || !rebel.Alive || !g.AtWar(n.Code, rebel.Code))
        {
            var won = g.Nations.TryGetValue(s.Rebels, out var r) && r.Alive;
            c.Event("politics", won ? $"{n.Name}'s civil war ends in a split" : $"{n.Name}'s civil war is over",
                won ? $"Neither side could finish the other: the {s.Movement} holds its lands as a separate state."
                    : $"The government has crushed the {s.Movement}. Its leaders are dead or fled.",
                Cap(g, n), n.Code);
            s.Stage = "unrest"; s.Level = won ? 35 : 25; s.Rebels = ""; s.Movement = won ? "" : s.Movement; s.Since = g.Turn; s.Calmed = g.Turn;
            return;
        }
        // The rebels are fed by the same discontent.
        rebel.Stability = Math.Clamp(rebel.Stability + (n.Stability < 40 ? 1 : -1), 10, 80);
    }

    /// <summary>Turmoil lines for the game master digest.</summary>
    public static string TurmoilDigest(GameState g) => string.Join("\n",
        g.Nations.Values.Where(n => n.Alive && n.Code != g.PlayerNation && n.Strife.Stage != "calm")
            .OrderByDescending(n => n.Strife.Level).Take(10)
            .Select(n => $"- {n.Code} {n.Name}: {n.Strife.Stage.Replace('_', ' ')} ({n.Strife.Level:0}/100){(n.Strife.Movement != "" ? $", {n.Strife.Movement}" : "")}{(n.Strife.Cause != "" ? $", over {n.Strife.Cause}" : "")}"));
}
