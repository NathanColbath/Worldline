namespace Worldline.Api.Domain;

/// <summary>The world as it stood in January 1400: rulers and heirs, alliances, feuds and the wars already burning.</summary>
public static class MedievalStart
{
    public static void Seed(GameState g, ScenarioFile s, Random rng)
    {
        foreach (var sn in s.Nations)
        {
            if (!g.Nations.TryGetValue(sn.Code, out var n)) continue;
            if (sn.Ruler is { Name: not "" } ruler)
            {
                var c = Characters.Create(g, n, "head_of_state", rng, ruler.Name);
                c.Age = ruler.Born > 0 ? Math.Max(1, g.Year - ruler.Born) : rng.Next(25, 60);
                c.Female = ruler.Female || c.Female;
                c.Title = string.IsNullOrWhiteSpace(ruler.Title) ? MedievalRules.Gendered(MedievalRules.Title(n, "head_of_state"), c.Female) : ruler.Title;
                c.Loyalty = 100;
                n.Leader = c.Name;
                if (c.Age < 16) n.Realm.Regency = (16 - c.Age) * 12;
            }
            if (sn.Heir is { Name: not "" } heir)
            {
                var c = Characters.Create(g, n, "heir", rng, heir.Name);
                c.Age = heir.Born > 0 ? Math.Max(0, g.Year - heir.Born) : rng.Next(0, 20);
                c.Female = heir.Female || c.Female;
                c.Title = string.IsNullOrWhiteSpace(heir.Relation) ? MedievalRules.Title(n, "heir") : $"Heir ({heir.Relation})";
            }
            // Vassals whose liege is missing from the map stand alone.
            if (n.Realm.Liege != "" && !g.Nations.ContainsKey(n.Realm.Liege)) n.Realm.Liege = "";
            if (n.Realm.Liege != "" && n.Government is "personal_union" or "union") n.Realm.Bond = "union";
        }
        if (!string.IsNullOrEmpty(s.Emperor)) g.Church.Emperor = s.Emperor;

        void Ally(string a, string b)
        {
            if (a == b || !g.Nations.ContainsKey(a) || !g.Nations.ContainsKey(b) || g.HasTreaty("alliance", a, b)) return;
            g.Treaties.Add(new Treaty { Type = "alliance", A = a, B = b });
            g.AddOpinion(a, b, 50); g.AddOpinion(b, a, 50);
        }
        void Feud(string a, string b, int v)
        {
            if (!g.Nations.ContainsKey(a) || !g.Nations.ContainsKey(b)) return;
            g.AddOpinion(a, b, v); g.AddOpinion(b, a, v);
        }
        void War(string name, string[] att, string[] def, string goal, double score = 0)
        {
            var a = att.Where(g.Nations.ContainsKey).ToList();
            var d = def.Where(g.Nations.ContainsKey).ToList();
            if (a.Count == 0 || d.Count == 0) return;
            g.Wars.Add(new War { Id = $"W{g.NextWarId++}", Name = name, Attackers = a, Defenders = d, StartTurn = 0, Goal = goal, WarScore = score });
            foreach (var x in a) foreach (var y in d) { g.AddOpinion(x, y, -70); g.AddOpinion(y, x, -70); }
        }
        void Trade(string a, string b)
        {
            if (a == b || !g.Nations.ContainsKey(a) || !g.Nations.ContainsKey(b) || g.HasTreaty("trade", a, b)) return;
            g.Treaties.Add(new Treaty { Type = "trade", A = a, B = b, Value = 0.4 });
        }

        // Alliances of 1400.
        Ally("FRA", "SCO");   // the Auld Alliance
        Ally("ENG", "POR");   // Treaty of Windsor, 1386
        Ally("CAS", "FRA");
        Ally("POL", "LIT");   // the Union of Krewo
        Ally("BYZ", "VEN");
        Ally("MAM", "BYZ");
        Ally("DEN", "SWE");   // the Kalmar Union, where its realms appear separately
        Ally("DEN", "NOR");
        Ally("HUN", "BOS");

        // The wars burning in January 1400.
        War("Ottoman Blockade of Constantinople", ["OTT"], ["BYZ"], "starve Constantinople into surrender", 25);
        War("Timur's Western Campaign", ["TIM"], ["OTT", "MAM"], "humble Bayezid and the Mamluk sultan, plunder Syria and Anatolia", 10);
        War("The Ming Succession War (Jingnan)", ["YAN"], ["MNG"], "the Prince of Yan seizes the Dragon Throne", 0);
        War("Granadan Border Raids", ["CAS"], ["GRA"], "push the frontier toward Granada", 0);

        // Old hatreds.
        Feud("ENG", "FRA", -55);   // the Hundred Years' War, in uneasy truce since 1396
        Feud("ENG", "SCO", -50);
        Feud("POL", "TEU", -55); Feud("LIT", "TEU", -45);
        Feud("VEN", "GEN", -45); Feud("VEN", "MIL", -30);
        Feud("FLO", "MIL", -45);
        Feud("HUN", "OTT", -60); Feud("WAL", "OTT", -50); Feud("SER", "OTT", -10);
        Feud("ARA", "CAS", -15); Feud("NAV", "CAS", -10);
        Feud("MAM", "TIM", -60); Feud("GOL", "TIM", -70); Feud("MOS", "GOL", -40);
        Feud("JOS", "SHO", -20); Feud("VIJ", "BAH", -70); Feud("DLH", "TIM", -60);
        Feud("AYU", "KHM", -40); Feud("DAI", "CHA", -60);

        // The great trade ties.
        foreach (var (a, b) in new[] { ("VEN", "MAM"), ("GEN", "BYZ"), ("VEN", "BYZ"), ("GEN", "CAS"), ("BUR", "ENG"), ("LUB", "NOR"),
                     ("LUB", "ENG"), ("LUB", "NOV"), ("FLO", "ENG"), ("MLC", "MNG"), ("GUJ", "MAM"), ("KIL", "GUJ"), ("MLC", "GUJ"), ("MAL", "ZAY") })
            Trade(a, b);

        // A good marriage ties houses together.
        foreach (var (a, b) in new[] { ("ENG", "POR"), ("FRA", "ENG"), ("POL", "LIT"), ("CAS", "ENG"), ("BUR", "BAV") })
            if (g.Nations.ContainsKey(a) && g.Nations.ContainsKey(b))
                g.Treaties.Add(new Treaty { Type = "royal_marriage", A = a, B = b });

        foreach (var n in g.Nations.Values.Where(n => string.IsNullOrWhiteSpace(n.Goals)))
            n.Goals = n.Realm.Rank == 1 ? "Expand the realm, humble rivals and secure the dynasty." : "Survive among stronger neighbours and keep the crown in the family.";
    }
}
