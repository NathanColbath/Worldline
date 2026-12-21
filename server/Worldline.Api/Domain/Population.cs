namespace Worldline.Api.Domain;

public sealed class Demography
{
    /// <summary>People (millions) who arrived minus those who left last month.</summary>
    public double NetMigration { get; set; }
    /// <summary>Refugees hosted (millions).</summary>
    public double Refugees { get; set; }
    /// <summary>People who fled abroad (millions), running total.</summary>
    public double Fled { get; set; }
}

public static class Population
{
    /// <summary>Regional and ethnic movements matched by province name.</summary>
    private static readonly (string Match, string Group)[] Movements =
    [
        ("catal", "Catalan"), ("basque", "Basque"), ("país vasco", "Basque"), ("euskadi", "Basque"), ("scotland", "Scottish"), ("northern ireland", "Irish republican"),
        ("flanders", "Flemish"), ("vlaanderen", "Flemish"), ("québec", "Québécois"), ("quebec", "Québécois"), ("corse", "Corsican"), ("corsica", "Corsican"),
        ("tibet", "Tibetan"), ("xizang", "Tibetan"), ("xinjiang", "Uyghur"), ("chechn", "Chechen"), ("tatarstan", "Tatar"), ("dagestan", "Dagestani"),
        ("crimea", "Crimean"), ("kashmir", "Kashmiri"), ("balochistan", "Baloch"), ("papua", "Papuan"), ("aceh", "Acehnese"), ("mindanao", "Moro"),
        ("diyarbak", "Kurdish"), ("hakkari", "Kurdish"), ("şırnak", "Kurdish"), ("sirnak", "Kurdish"), ("erbil", "Kurdish"), ("arbil", "Kurdish"),
        ("sulaymaniyah", "Kurdish"), ("as-sulaymaniyah", "Kurdish"), ("duhok", "Kurdish"), ("dahuk", "Kurdish"), ("kordestan", "Kurdish"), ("kurdistan", "Kurdish"),
        ("abkhaz", "Abkhaz"), ("south ossetia", "Ossetian"), ("shida kartli", "Ossetian"), ("sardinia", "Sardinian"), ("sardegna", "Sardinian"),
        ("bavaria", "Bavarian"), ("wales", "Welsh"), ("greenland", "Greenlandic"), ("tigray", "Tigrayan"), ("oromia", "Oromo"), ("somaliland", "Somalilander"),
        ("zanzibar", "Zanzibari"), ("cabinda", "Cabindan"), ("puntland", "Puntlander"), ("darfur", "Darfuri"), ("hong kong", "Hong Konger"),
    ];

    public static void Seed(GameState g)
    {
        if (g.IsMedieval()) return; // the movements of 1400 are the estates and the faiths, not modern nationalisms
        foreach (var p in g.Provinces.Values.Where(p => p.Minority == ""))
        {
            var name = p.Name.ToLowerInvariant();
            var m = Movements.FirstOrDefault(x => name.Contains(x.Match));
            if (m.Group == null) continue;
            p.Minority = m.Group;
            p.Separatism = m.Group is "Bavarian" or "Welsh" or "Sardinian" ? 12 : m.Group is "Kurdish" or "Tibetan" or "Uyghur" or "Catalan" or "Crimean" ? 45 : 28;
        }
    }

    public static void Run(GameState g, TurnReport report, Random rng)
    {
        foreach (var n in g.Nations.Values) { n.Demography.NetMigration = 0; }
        Refugees(g, report);
        Economic(g);
        if (!g.IsMedieval()) Separatism(g, report, rng);
    }

    /// <summary>People flee provinces at war to the nearest safe neighbours.</summary>
    private static void Refugees(GameState g, TurnReport report)
    {
        foreach (var p in g.Provinces.Values)
        {
            var fighting = p.Controller != p.Owner || p.SiegeBy != "" || p.Devastation > 30;
            if (!fighting || p.Population < 0.05 || p.Owner == "") continue;
            var leaving = p.Population * (0.004 + p.Devastation / 10000);
            var from = g.Nations[p.Owner];
            var havens = p.Neighbors.Select(id => g.Provinces.GetValueOrDefault(id)).Where(q => q != null && q.Owner != "" && q.Owner != p.Owner && !g.AtWar(q.Owner, p.Owner) && q.Devastation < 20)
                .Select(q => q!.Owner).Distinct().ToList();
            if (havens.Count == 0)
                havens = g.ProvincesOf(p.Owner).Where(q => q.Controller == q.Owner && q.Devastation < 20).Take(1).Select(q => q.Owner).ToList();
            if (havens.Count == 0) continue;
            p.Population = Math.Round(p.Population - leaving, 4);
            foreach (var h in havens)
            {
                var share = leaving / havens.Count;
                var host = g.Nations[h];
                var dest = g.ProvincesOf(h).Where(q => q.Controller == h).OrderByDescending(q => q.Neighbors.Count(id => id == p.Id) * 10 + q.Population).FirstOrDefault();
                if (dest == null) continue;
                dest.Population = Math.Round(dest.Population + share, 4);
                if (h != p.Owner)
                {
                    host.Demography.Refugees = Math.Round(host.Demography.Refugees + share, 3);
                    host.Demography.NetMigration += share;
                    from.Demography.NetMigration -= share;
                    from.Demography.Fled = Math.Round(from.Demography.Fled + share, 3);
                    if (host.Demography.Refugees > host.Population * 0.01) host.Stability = Math.Max(0, host.Stability - 0.3);
                }
            }
        }
    }

    /// <summary>Slow economic migration from poor or unstable countries to rich, stable, open ones.</summary>
    private static void Economic(GameState g)
    {
        var alive = g.Nations.Values.Where(n => n.Alive && n.Population > 0.5).ToList();
        var pulls = alive.ToDictionary(n => n.Code, n => Math.Max(0, Math.Log10(Engine.GdpPerCapita(n) + 1) * 30 + n.Stability / 2 - 40) * (Policies.Has(n, "open_immigration") ? 2.2 : 1));
        var totalPull = pulls.Values.Sum();
        if (totalPull <= 0) return;
        double pool = 0;
        foreach (var n in alive)
        {
            var push = Math.Max(0, 60 - n.Stability) / 60 + Engine.Shortfall(n, "food") * 2 + (Engine.GdpPerCapita(n) < 5 ? 0.3 : 0);
            if (push <= 0.05) continue;
            var leaving = n.Population * 0.00015 * push;
            Move(g, n, -leaving);
            pool += leaving;
        }
        foreach (var n in alive)
        {
            var arrive = pool * pulls[n.Code] / totalPull;
            if (arrive > 0) Move(g, n, arrive);
        }
    }

    private static void Move(GameState g, Nation n, double millions)
    {
        var dest = g.ProvincesOf(n.Code).Where(p => p.Controller == n.Code).OrderByDescending(p => p.Development * p.Population).Take(3).ToList();
        if (dest.Count == 0) return;
        foreach (var p in dest) p.Population = Math.Round(Math.Max(0.001, p.Population + millions / dest.Count), 4);
        n.Demography.NetMigration += millions;
    }

    private static void Separatism(GameState g, TurnReport report, Random rng)
    {
        foreach (var p in g.Provinces.Values.Where(p => p.Minority != ""))
        {
            if (!g.Nations.TryGetValue(p.Owner, out var n)) continue;
            var drift = (p.Unrest > 40 ? 0.6 : -0.2) + (n.Stability < 40 ? 1.2 : 0) + (p.Controller != p.Owner ? 1.5 : 0) + (p.Autonomy ? -0.8 : 0.1)
                        + (Policies.Has(n, "state_media") ? -0.3 : 0) + (rng.NextDouble() - 0.5);
            p.Separatism = Math.Round(Math.Clamp(p.Separatism + drift, 0, 100), 1);
            if (p.Separatism > 60) p.Unrest = Math.Min(100, p.Unrest + 0.8);
            if (p.Separatism >= 92 && n.Code != g.PlayerNation && rng.NextDouble() < 0.08)
            {
                try
                {
                    var line = ActionApplier.Apply(g, new WorldAction { Type = "independence", Actor = n.Code, Province = p.Id, Text = $"Free {p.Minority} Republic" }, rng);
                    report.Events.Add(new WorldEvent { Title = $"{p.Minority} independence declared", Description = line, Kind = "political", Nations = [n.Code], Location = p.Id, Province = p.Id, Source = "world", Day = rng.Next(2, 27) });
                }
                catch (ActionException) { }
            }
        }
    }

    // ---------------- player levers ----------------

    public static string Autonomy(GameState g, Nation n, Province p)
    {
        Own(n, p);
        if (p.Autonomy) return $"{p.Name} already has autonomy.";
        p.Autonomy = true;
        p.Separatism = Math.Max(0, p.Separatism - 15);
        p.Unrest = Math.Max(0, p.Unrest - 10);
        n.Stability = Math.Max(0, n.Stability - 1);
        if (n.Politics.Parties.Count > 0) n.Politics.Approval = Math.Max(0, n.Politics.Approval - 2);
        return $"{n.Name} granted autonomy to {p.Name}.";
    }

    public static string Crackdown(GameState g, Nation n, Province p)
    {
        Own(n, p);
        p.Separatism = Math.Max(0, p.Separatism - 12);
        p.Unrest = Math.Min(100, p.Unrest + 15);
        p.Autonomy = false;
        foreach (var o in g.Nations.Values.Where(o => o.Alive && Politics.Democratic(o) && o.Gdp > 300 && o.Code != n.Code)) g.AddOpinion(n.Code, o.Code, -3);
        return $"{n.Name} cracked down on {p.Minority} activists in {p.Name}.";
    }

    public static string Referendum(GameState g, Nation n, Province p, Random rng)
    {
        Own(n, p);
        var yes = Math.Clamp(p.Separatism * 0.8 + (rng.NextDouble() - 0.5) * 20, 3, 97);
        if (yes > 50)
        {
            var line = ActionApplier.Apply(g, new WorldAction { Type = "independence", Actor = n.Code, Province = p.Id, Text = $"{p.Minority} Republic" }, rng);
            n.Stability = Math.Min(100, n.Stability + 2);
            return $"{p.Name} voted {yes:0}% for independence. {line}";
        }
        p.Separatism = Math.Max(0, p.Separatism - 30);
        return $"{p.Name} voted to stay ({100 - yes:0}% against independence). The movement is set back for years.";
    }

    private static void Own(Nation n, Province p)
    {
        if (p.Owner != n.Code) throw new ActionException($"{p.Name} is not part of {n.Name}");
        if (p.Minority == "") throw new ActionException($"{p.Name} has no separatist movement");
    }
}
