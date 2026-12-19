namespace Worldline.Api.Domain;

/// <summary>A fictional militant or terrorist organisation.</summary>
public sealed class TerrorGroup
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>religious | separatist | far_right | far_left | criminal</summary>
    public string Kind { get; set; } = "";
    /// <summary>Nation where it hides and recruits.</summary>
    public string Base { get; set; } = "";
    public string BaseProvince { get; set; } = "";
    /// <summary>0-100.</summary>
    public double Strength { get; set; }
    public List<string> Targets { get; set; } = [];
    /// <summary>Governments secretly funding it.</summary>
    public List<string> Sponsors { get; set; } = [];
    public int Attacks { get; set; }
    public int LastAttack { get; set; } = -99;
    public bool Destroyed { get; set; }
}

public static class Terrorism
{
    private static readonly string[] Adjectives = ["Crimson", "Black", "Silent", "Burning", "Iron", "Northern", "Free", "Eternal", "Righteous", "Shadow", "Red", "Final"];
    private static readonly string[] Nouns = ["Dawn", "Banner", "Hand", "Path", "Covenant", "Brigade", "Front", "Vanguard", "Circle", "Storm", "Sword", "Legion"];

    private static string Name(Random rng, string kind, string region) => kind switch
    {
        "separatist" => $"{region} Liberation {(rng.NextDouble() < 0.5 ? "Army" : "Front")}",
        "criminal" => $"{Adjectives[rng.Next(Adjectives.Length)]} {(rng.NextDouble() < 0.5 ? "Cartel" : "Syndicate")}",
        _ => $"{Adjectives[rng.Next(Adjectives.Length)]} {Nouns[rng.Next(Nouns.Length)]}",
    };

    public static void Seed(GameState g)
    {
        if (g.TerrorGroups.Count > 0) return;
        var rng = new Random(11);
        // Groups take root where the state is weak.
        var weak = g.Nations.Values.Where(n => n.Alive && n.Population > 5 && n.Stability < 62).OrderBy(n => n.Stability).Take(6).ToList();
        var rich = g.Nations.Values.Where(n => n.Alive && n.Gdp > 1000).Select(n => n.Code).ToList();
        foreach (var n in weak)
        {
            var p = g.ProvincesOf(n.Code).OrderByDescending(x => x.Unrest + x.Devastation + (x.Terrain is "mountains" or "jungle" or "desert" ? 20 : 0)).First();
            var kind = rng.NextDouble() < 0.55 ? "religious" : rng.NextDouble() < 0.5 ? "criminal" : "far_left";
            Add(g, kind, n, p, rng, rng.Next(20, 50),
                kind == "criminal" ? [n.Code] : new[] { n.Code }.Concat(rich.OrderBy(_ => rng.Next()).Take(2)).ToList());
        }
        // Separatist wings of strong regional movements.
        foreach (var p in g.Provinces.Values.Where(p => p.Minority != "" && p.Separatism >= 45).OrderByDescending(p => p.Separatism).Take(4))
            Add(g, "separatist", g.Nations[p.Owner], p, rng, rng.Next(10, 30), [p.Owner]);
        // Domestic extremists in a couple of large democracies.
        foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Gdp > 1500 && Politics.Democratic(n)).OrderBy(_ => rng.Next()).Take(2))
            Add(g, "far_right", n, g.ProvincesOf(n.Code).OrderBy(_ => rng.Next()).First(), rng, rng.Next(5, 15), [n.Code]);
    }

    private static void Add(GameState g, string kind, Nation n, Province p, Random rng, double strength, List<string> targets)
    {
        var region = p.Minority != "" ? p.Minority : p.Name.Split(' ', ',')[0];
        g.TerrorGroups.Add(new TerrorGroup
        {
            Id = $"T{g.TerrorGroups.Count + 1}", Name = Name(rng, kind, region), Kind = kind, Base = n.Code, BaseProvince = p.Id,
            Strength = strength, Targets = targets.Distinct().ToList(),
        });
    }

    public static string Invest(GameState g, Nation n, double amount)
    {
        amount = Math.Clamp(amount, 0.05, Math.Max(0.05, n.Gdp * 0.005));
        n.Treasury -= amount;
        if (n.Treasury < 0) { n.Debt -= n.Treasury; n.Treasury = 0; }
        n.LastBudget.Investment += amount;
        n.CounterTerror = Math.Round(Math.Min(100, n.CounterTerror + amount / Math.Max(0.05, n.Gdp * 0.0004 + 0.05) * 6), 1);
        return $"{n.Name} expanded its counter-terrorism forces (now {n.CounterTerror:0}/100).";
    }

    /// <summary>Raid or strike a group's base. Abroad it angers the host unless they are allied or failing.</summary>
    public static string Raid(GameState g, Nation n, string groupKey, Random rng)
    {
        var t = g.TerrorGroups.FirstOrDefault(x => !x.Destroyed && (x.Id == groupKey || x.Name.Equals(groupKey, StringComparison.OrdinalIgnoreCase)))
                ?? throw new ActionException($"no active group '{groupKey}'");
        var host = g.Nations[t.Base];
        var abroad = host.Code != n.Code;
        var power = n.CounterTerror * 0.6 + AirUnits.AirPower(g, n) * 0.2 + (Characters.Holder(g, n.Code, "intelligence")?.Skill ?? 5) * 2 + n.Intel.Networks.GetValueOrDefault(host.Code) * 0.3;
        var hit = Math.Clamp(power / (power + t.Strength * 1.5 + 20), 0.1, 0.85);
        var success = rng.NextDouble() < hit;
        var damage = success ? 20 + rng.NextDouble() * 25 : 4;
        t.Strength = Math.Max(0, Math.Round(t.Strength - damage, 1));
        if (abroad && !g.Allied(n.Code, host.Code) && host.Stability > 30) g.AddOpinion(n.Code, host.Code, -12);
        if (t.Strength < 3) t.Destroyed = true;
        var line = success
            ? $"{n.Name} {(abroad ? $"struck the {t.Name} in {host.Name}" : $"raided the {t.Name}")}: leaders killed, strength now {t.Strength:0}."
            : $"{n.Name}'s operation against the {t.Name} found mostly empty camps.";
        if (t.Destroyed) line += " The group has been dismantled.";
        HighCommand.Log(g, n, "army", line);
        return line;
    }

    public static void Run(GameState g, TurnReport report, Random rng)
    {
        foreach (var t in g.TerrorGroups.Where(t => !t.Destroyed).ToList())
        {
            if (!g.Nations.TryGetValue(t.Base, out var host) || !host.Alive) { t.Destroyed = true; continue; }
            var baseP = g.Provinces.GetValueOrDefault(t.BaseProvince);
            // Growth: weak states, unrest, war and foreign money feed it; the host's police and stability starve it.
            var growth = (50 - host.Stability) * 0.04 + (baseP?.Unrest ?? 0) * 0.02 + (g.Enemies(host.Code).Any() ? 0.8 : 0) + t.Sponsors.Count * 0.9
                         + (t.Kind == "separatist" && baseP != null ? (baseP.Separatism - 50) * 0.03 : 0)
                         - host.CounterTerror * 0.03 - (Policies.Has(host, "state_media") ? 0.3 : 0) + (rng.NextDouble() - 0.5);
            t.Strength = Math.Round(Math.Clamp(t.Strength + growth, 0, 100), 1);
            if (t.Strength < 2) { t.Destroyed = true; continue; }

            if (rng.NextDouble() > t.Strength / 160 || g.Turn - t.LastAttack < 2) continue;
            var targetCode = t.Targets[rng.Next(t.Targets.Count)];
            if (!g.Nations.TryGetValue(targetCode, out var target) || !target.Alive) continue;
            // Security services foil some plots.
            var foil = target.CounterTerror / 140 + target.Intel.CounterIntel / 400;
            var where = targetCode == host.Code && baseP != null && rng.NextDouble() < 0.6 ? baseP
                : g.ProvincesOf(targetCode).Where(p => p.Controller == targetCode).OrderByDescending(p => p.Population * (p.IsCapital ? 3 : 1) * rng.NextDouble()).FirstOrDefault();
            if (where == null) continue;
            t.LastAttack = g.Turn;
            if (rng.NextDouble() < foil)
            {
                target.CounterTerror = Math.Min(100, target.CounterTerror + 1);
                if (targetCode == g.PlayerNation || target.Gdp > 1000)
                    report.Events.Add(new WorldEvent { Title = $"Plot foiled in {where.Name}", Kind = "political", Nations = [targetCode], Location = where.Id, Province = where.Id, Source = "world", Day = rng.Next(2, 27),
                        Description = $"{target.Name}'s security services arrested a {Kind(t)} cell linked to the {t.Name} before it could strike." });
                continue;
            }
            var size = t.Strength / 100 * (0.6 + rng.NextDouble() * 0.8);
            var killed = (int)Math.Round(5 + size * 180 * rng.NextDouble());
            where.Devastation = Math.Min(100, where.Devastation + size * 6);
            where.Unrest = Math.Min(100, where.Unrest + size * 15);
            target.Stability = Math.Max(0, target.Stability - size * 4);
            target.WarSupport = Math.Min(100, target.WarSupport + size * 6);
            if (size > 0.5) target.Productivity *= 1 - size * 0.003;
            t.Attacks++;
            Characters.RememberAll(g, targetCode, $"The {t.Name} attack in {where.Name} killed {killed}", "head_of_government", "intelligence");
            report.Events.Add(new WorldEvent
            {
                Title = size > 0.6 ? $"Deadly attack in {where.Name}" : $"Bombing in {where.Name}",
                Description = $"The {t.Name}, a {Kind(t)} group based in {host.Name}, claimed an attack that killed {killed} people." +
                              (t.Sponsors.Count > 0 && rng.NextDouble() < 0.3 ? $" Investigators suspect support from {g.Nations[t.Sponsors[0]].Name}." : ""),
                Kind = "disaster", Nations = new[] { targetCode, host.Code }.Distinct().ToList(), Location = where.Id, Province = where.Id, Source = "world", Day = rng.Next(2, 27),
            });
        }

        // AI governments sponsor groups that hurt their rivals, and hunt the ones that hurt them.
        foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Code != g.PlayerNation && n.Gdp > 100))
        {
            if (rng.NextDouble() > 0.03) continue;
            var threat = g.TerrorGroups.Where(t => !t.Destroyed && t.Targets.Contains(n.Code)).OrderByDescending(t => t.Strength).FirstOrDefault();
            if (threat != null && threat.Strength > 25) { try { Raid(g, n, threat.Id, rng); } catch (ActionException) { } continue; }
            var tool = g.TerrorGroups.Where(t => !t.Destroyed && !t.Sponsors.Contains(n.Code) && t.Base != n.Code && t.Targets.Any(x => g.Opinion(n.Code, x) < -50)).OrderBy(_ => rng.Next()).FirstOrDefault();
            if (tool != null && !Politics.Democratic(n)) tool.Sponsors.Add(n.Code);
        }
        foreach (var n in g.Nations.Values) n.CounterTerror = Math.Round(n.CounterTerror * 0.99, 1);

        // New groups occasionally emerge from collapse.
        if (rng.NextDouble() < 0.05)
        {
            var failing = g.Nations.Values.Where(n => n.Alive && n.Stability < 25 && g.TerrorGroups.Count(t => !t.Destroyed && t.Base == n.Code) == 0).OrderBy(n => n.Stability).FirstOrDefault();
            if (failing != null)
            {
                var p = g.ProvincesOf(failing.Code).OrderByDescending(x => x.Unrest).First();
                Add(g, rng.NextDouble() < 0.5 ? "religious" : "criminal", failing, p, rng, 15, [failing.Code]);
                var t = g.TerrorGroups[^1];
                report.Events.Add(new WorldEvent { Title = $"New militant group in {failing.Name}", Kind = "political", Nations = [failing.Code], Location = p.Id, Province = p.Id, Source = "world", Day = rng.Next(2, 27),
                    Description = $"The {t.Name} has emerged in {p.Name} amid the collapse of state authority." });
            }
        }
    }

    public static string Kind(TerrorGroup t) => t.Kind switch
    {
        "religious" => "religious extremist", "separatist" => "separatist", "far_right" => "far-right", "far_left" => "far-left", "criminal" => "criminal", _ => "militant",
    };
}
