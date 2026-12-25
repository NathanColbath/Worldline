namespace Worldline.Api.Domain;

/// <summary>What the player knows about another nation: a level, and estimates that can be wrong.</summary>
public sealed class IntelView
{
    /// <summary>0-100.</summary>
    public int Level { get; set; }
    /// <summary>good | partial | poor</summary>
    public string Quality { get; set; } = "poor";
    public double Troops { get; set; }
    public double Stability { get; set; }
    public double WarSupport { get; set; }
    public double Approval { get; set; }
    public string Sources { get; set; } = "";
}

public sealed class IntelReport
{
    public int Turn { get; set; }
    public string Date { get; set; } = "";
    public string Nation { get; set; } = "";
    public string Text { get; set; } = "";
    /// <summary>low | medium | high</summary>
    public string Confidence { get; set; } = "low";
}

/// <summary>
/// Fog of war. The player sees other nations through their intelligence: spy networks, alliances, trade and shared
/// borders. Below good intelligence, numbers are estimates that can be off; foreign armies far from the player's
/// forces are hidden; secret alliances stay secret. Applied to the client's copy of the state; the engine and game
/// master still see the truth.
/// </summary>
public static class Fog
{
    public static int Level(GameState g, Nation me, Nation n)
    {
        if (n.Code == me.Code) return 100;
        var l = 8.0 + Espionage.Network(me, n.Code) * 0.7;
        if (g.HasTreaty("alliance", me.Code, n.Code)) l += 40;
        if (g.HasTreaty("trade", me.Code, n.Code)) l += 10;
        if (Diplomacy.IsNeighbour(g, me.Code, n.Code)) l += 15;
        if (g.AtWar(me.Code, n.Code)) l += 8;
        if (g.Opinion(n.Code, me.Code) > -50 && !g.AtWar(me.Code, n.Code)) l += 8; // an embassy still open
        if (n.Gdp > 2000) l += 5; // big countries are watched by everyone
        l -= n.Intel.CounterIntel * 0.25;
        l += Math.Min(20, me.Forces.Satellites * 0.6); // eyes in orbit
        return (int)Math.Clamp(Math.Round(l), 5, 100);
    }

    /// <summary>Deterministic noise in -1..1 that changes every two months.</summary>
    private static double Noise(GameState g, string code, string what) =>
        new Random(HashCode.Combine(g.Id, code, what, g.Turn / 2)).NextDouble() * 2 - 1;

    private static double Estimate(GameState g, string code, string what, double truth, int level) =>
        what == "troops" ? Math.Round(truth * (1 + Noise(g, code, what) * (1 - level / 100.0) * 0.55), 1)
            : Math.Round(truth + Noise(g, code, what) * (1 - level / 100.0) * 22, 1); // percentages: off by up to about 20 points

    /// <summary>Refreshes the player's picture of the world.</summary>
    public static void Refresh(GameState g)
    {
        g.Intel.Clear(); g.HiddenArmies.Clear(); g.HiddenTreaties.Clear();
        if (!g.Fog || !g.Nations.TryGetValue(g.PlayerNation, out var me)) return;
        foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Code != me.Code))
        {
            var lv = Level(g, me, n);
            var src = new List<string>();
            if (Espionage.Network(me, n.Code) > 5) src.Add("spies");
            if (g.HasTreaty("alliance", me.Code, n.Code)) src.Add("ally");
            if (Diplomacy.IsNeighbour(g, me.Code, n.Code)) src.Add("border");
            if (g.HasTreaty("trade", me.Code, n.Code)) src.Add("trade");
            g.Intel[n.Code] = new IntelView
            {
                Level = lv, Quality = lv >= 70 ? "good" : lv >= 40 ? "partial" : "poor", Sources = string.Join(", ", src),
                Troops = Estimate(g, n.Code, "troops", g.ArmyStrength(n.Code), lv),
                Stability = Math.Clamp(Estimate(g, n.Code, "stab", n.Stability, lv), 0, 100),
                WarSupport = Math.Clamp(Estimate(g, n.Code, "war", n.WarSupport, lv), 0, 100),
                Approval = Math.Clamp(Estimate(g, n.Code, "appr", n.Politics.Approval, lv), 0, 100),
            };
        }
        // What the player can see on the ground: anything near their own or allied land and armies, or where intelligence is good.
        bool Friendly(string code) => code == me.Code || g.Allied(code, me.Code);
        var watched = new HashSet<string>();
        foreach (var p in g.Provinces.Values.Where(p => Friendly(p.Controller != "" ? p.Controller : p.Owner)))
        {
            watched.Add(p.Id);
            foreach (var x in p.Neighbors) watched.Add(x);
        }
        foreach (var a in g.Armies.Where(a => Friendly(a.Owner)))
            if (g.Provinces.TryGetValue(a.Province, out var ap)) { watched.Add(ap.Id); foreach (var x in ap.Neighbors) watched.Add(x); }
        foreach (var a in g.Armies.Where(a => !Friendly(a.Owner)))
        {
            if (watched.Contains(a.Province)) continue;
            if (g.Intel.TryGetValue(a.Owner, out var iv) && iv.Level >= 65) continue;
            g.HiddenArmies.Add(a.Id);
        }
        foreach (var t in g.Treaties.Where(t => t.Secret && t.A != me.Code && t.B != me.Code))
        {
            var known = new[] { t.A, t.B }.Any(c => g.Intel.TryGetValue(c, out var iv) && iv.Level >= 55);
            if (!known) g.HiddenTreaties.Add($"{t.Type}:{t.A}:{t.B}");
        }
    }

    /// <summary>Monthly intelligence reports: some true, some not, each with a confidence.</summary>
    public static void Reports(GameState g, TurnReport report, Random rng)
    {
        if (!g.Fog || !g.Nations.TryGetValue(g.PlayerNation, out var me) || g.IsMedieval()) return;
        var watch = g.Nations.Values.Where(n => n.Alive && n.Code != me.Code && (g.Opinion(n.Code, me.Code) < -30 || Diplomacy.IsNeighbour(g, n.Code, me.Code) || g.AtWar(n.Code, me.Code)))
            .OrderBy(_ => rng.Next()).Take(2).ToList();
        foreach (var n in watch)
        {
            var lv = Level(g, me, n);
            var truthful = rng.NextDouble() < 0.45 + lv / 200.0;
            var hostile = g.Opinion(n.Code, me.Code) < -40 && n.WarSupport > 55;
            var secret = g.Treaties.FirstOrDefault(t => t.Secret && (t.A == n.Code || t.B == n.Code));
            string text;
            var kind = rng.Next(3);
            if (kind == 0)
            {
                var says = truthful ? hostile : !hostile;
                text = says ? $"Sources say {n.Name} is quietly preparing its army for war, possibly against us." : $"Sources report no unusual military activity in {n.Name}.";
            }
            else if (kind == 1)
            {
                var weak = n.Stability < 40;
                var says = truthful ? weak : !weak;
                text = says ? $"The government of {n.Name} is in deeper trouble than it admits; elites are said to be restless." : $"{n.Name}'s government appears firmly in control.";
            }
            else
            {
                var has = secret != null;
                var says = truthful ? has : !has && rng.NextDouble() < 0.5;
                var partner = secret != null ? (secret.A == n.Code ? secret.B : secret.A) : g.Nations.Values.Where(x => x.Alive && x.Code != n.Code && x.Code != me.Code).OrderBy(_ => rng.Next()).First().Code;
                text = says ? $"An intercepted cable hints at a secret pact between {n.Name} and {g.Nations[partner].Name}." : $"No sign that {n.Name} has made secret commitments.";
                if (says && secret != null && lv >= 45) secret.Secret = false;
            }
            g.IntelReports.Add(new IntelReport { Turn = g.Turn, Date = g.DateLabel, Nation = n.Code, Text = text, Confidence = lv >= 65 ? "high" : lv >= 35 ? "medium" : "low" });
        }
        if (g.IntelReports.Count > 24) g.IntelReports.RemoveRange(0, g.IntelReports.Count - 24);
    }

    public static string Digest(GameState g)
    {
        if (!g.Fog || !g.Nations.TryGetValue(g.PlayerNation, out _)) return "";
        var poor = g.Intel.Where(kv => kv.Value.Level < 40).Select(kv => kv.Key).Take(12).ToList();
        return "Fog of war is on: the player sees other nations only through their intelligence. Do not reveal hidden plans, secret pacts or exact enemy strength in the narrative unless the player's intelligence would know it" +
               (poor.Count > 0 ? $" (poor intelligence on {string.Join(", ", poor)})." : ".");
    }
}
