namespace Worldline.Api.Domain;

/// <summary>Vassals and lieges, tribute, holy-war joining, and the Holy Roman Empire.</summary>
public static partial class MedievalRules
{
    public static IEnumerable<Nation> VassalsOf(GameState g, string liege) =>
        g.Nations.Values.Where(n => n.Alive && n.Realm.Liege == liege);

    private static void Feudal(GameState g, TurnReport report, Random rng)
    {
        foreach (var v in g.Nations.Values.Where(n => n.Alive && n.Realm.Liege != "").ToList())
        {
            var r = v.Realm;
            if (!g.Nations.TryGetValue(r.Liege, out var liege) || !liege.Alive || liege.Realm.Liege == v.Code)
            {
                r.Liege = ""; r.Bond = "";
                continue;
            }
            // Fealty drifts with the balance of power, the liege's standing and how the two get on.
            var ratio = (g.ArmyStrength(liege.Code) + 1) / (g.ArmyStrength(v.Code) + 1);
            var target = 35 + Math.Clamp(Math.Log(ratio) * 12, -25, 30) + g.Opinion(v.Code, liege.Code) / 5.0
                         + liege.Realm.Prestige / 8 + (liege.Realm.Legitimacy - 60) / 6
                         + (r.Bond == "union" ? 15 : r.Bond == "tributary" ? -5 : 0)
                         + (liege.Realm.Religion != r.Religion ? -10 : 0)
                         + (g.Enemies(liege.Code).Any() && g.Enemies(liege.Code).All(e => !g.AtWar(v.Code, e)) ? -5 : 0);
            r.Fealty = Math.Clamp(r.Fealty + (target - r.Fealty) * 0.05 + (rng.NextDouble() - 0.5) * 2, 0, 100);

            // Tribute and dues: vassals pay a tenth of their revenue, tributaries a twentieth.
            var share = r.Bond switch { "vassal" => 0.1, "tributary" => 0.05, _ => 0.0 };
            var due = Math.Max(0, v.LastBudget.Revenue) * share;
            if (due > 0)
            {
                v.Treasury -= due;
                if (v.Treasury < 0) { v.Debt -= v.Treasury; v.Treasury = 0; }
                liege.Treasury += due;
            }

            // Vassals answer their liege's call to war.
            foreach (var w in g.Wars)
            {
                if (w.Attackers.Contains(v.Code) || w.Defenders.Contains(v.Code)) continue;
                var side = w.Attackers.Contains(liege.Code) ? w.Attackers : w.Defenders.Contains(liege.Code) ? w.Defenders : null;
                if (side == null || r.Fealty < 30 || r.Bond == "tributary" && side == w.Attackers) continue;
                var other = side == w.Attackers ? w.Defenders : w.Attackers;
                if (other.Any(o => g.Allied(o, v.Code))) continue;
                side.Add(v.Code);
                report.Applied.Add($"{v.Name} answered {liege.Name}'s summons to the {w.Name}.");
            }

            // Disloyal vassals break away, by war if the liege can fight, by simple refusal if not.
            if (r.Fealty < 18 && rng.NextDouble() < 0.06 && !g.AtWar(v.Code, liege.Code))
            {
                var title = $"{v.Name} renounces its fealty to {liege.Name}";
                r.Liege = ""; r.Bond = ""; r.Fealty = 50;
                g.AddOpinion(v.Code, liege.Code, -40);
                var strongEnough = g.ArmyStrength(liege.Code) > g.ArmyStrength(v.Code) * 1.3 && liege.Code != g.PlayerNation;
                if (strongEnough)
                {
                    g.Wars.Add(new War
                    {
                        Id = $"W{g.NextWarId++}", Name = $"{liege.Realm.Short.Or(liege.Name)}–{v.Realm.Short.Or(v.Name)} War of Submission",
                        Attackers = [liege.Code], Defenders = [v.Code], StartTurn = g.Turn, Goal = $"bring {v.Name} back to obedience",
                    });
                    report.Events.Add(Event(g, "military", title, $"The lords of {v.Name} threw off their oath. {liege.Name} has taken up arms to bring them back to heel.", Cap(v), rng, v.Code, liege.Code));
                }
                else report.Events.Add(Event(g, "political", title, $"{v.Name} no longer acknowledges {liege.Name} as its overlord, and {liege.Name} cannot stop it.", Cap(v), rng, v.Code, liege.Code));
            }
            // Loyal, long-held vassals are sometimes absorbed outright (not the player's, and not unions).
            else if (r.Bond == "vassal" && r.Fealty > 85 && v.Code != g.PlayerNation && liege.Code != g.PlayerNation
                     && g.ProvincesOf(v.Code).Count() <= 3 && rng.NextDouble() < 0.003)
            {
                foreach (var p in g.ProvincesOf(v.Code).ToList()) { p.Owner = liege.Code; p.Controller = liege.Code; p.IsCapital = false; }
                foreach (var a in g.Armies.Where(a => a.Owner == v.Code)) a.Owner = liege.Code;
                v.Alive = false;
                report.Events.Add(Event(g, "political", $"{liege.Name} absorbs {v.Name}", $"The last lord of {v.Name} died without a strong heir and the fief passed to the crown of {liege.Name}.", Cap(liege), rng, liege.Code, v.Code));
            }
        }

        // The steppe and great empires demand tribute from weak neighbours now and then (AI only).
        if (rng.NextDouble() < 0.04)
        {
            var bully = g.Nations.Values.Where(n => n.Alive && n.Code != g.PlayerNation && n.Realm.Rank == 1 && n.Realm.Liege == "")
                .OrderBy(_ => rng.Next()).FirstOrDefault();
            if (bully != null)
            {
                var victim = Neighbours(g, bully.Code).Select(c => g.Nations[c])
                    .Where(n => n.Alive && n.Realm.Liege == "" && n.Code != g.PlayerNation && n.Realm.Rank == 3 && !g.AtWar(n.Code, bully.Code)
                                && g.ArmyStrength(n.Code) * 3 < g.ArmyStrength(bully.Code))
                    .OrderBy(_ => rng.Next()).FirstOrDefault();
                if (victim != null)
                {
                    victim.Realm.Liege = bully.Code; victim.Realm.Bond = "tributary"; victim.Realm.Fealty = 40;
                    g.AddOpinion(victim.Code, bully.Code, -15);
                    report.Events.Add(Event(g, "diplomatic", $"{victim.Name} submits to {bully.Name}", $"Facing the power of {bully.Name}, the ruler of {victim.Name} agreed to pay yearly tribute rather than see the land put to the torch.", Cap(victim), rng, victim.Code, bully.Code));
                }
            }
        }

        // The Holy Roman Emperor: if the imperial realm falls, the electors choose anew from the strongest member.
        if (g.Church.Emperor != "" && (!g.Nations.TryGetValue(g.Church.Emperor, out var emp) || !emp.Alive || !emp.Realm.Hre))
        {
            var next = g.Nations.Values.Where(n => n.Alive && n.Realm.Hre)
                .OrderByDescending(n => n.Realm.Prestige + g.ArmyStrength(n.Code) / 5 + n.Gdp).FirstOrDefault();
            g.Church.Emperor = next?.Code ?? "";
            if (next != null)
                report.Events.Add(Event(g, "political", $"The electors choose {next.Name} for the imperial crown", $"With the old imperial house fallen, the prince-electors met at Frankfurt and chose the ruler of {next.Name} as King of the Romans.", Cap(next), rng, next.Code));
        }
    }

    /// <summary>Realms sharing a land border with this one.</summary>
    public static IEnumerable<string> Neighbours(GameState g, string code) =>
        g.ProvincesOf(code).SelectMany(p => p.Neighbors).Select(id => g.Provinces.TryGetValue(id, out var q) ? q.Owner : "")
            .Where(o => o != "" && o != code).Distinct();

    private static string Or(this string s, string fallback) => string.IsNullOrWhiteSpace(s) ? fallback : s;
}
