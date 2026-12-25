namespace Worldline.Api.Domain;

/// <summary>A named person: a leader, minister, general or admiral who remembers what happened to them.</summary>
public sealed class Character
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Nation { get; set; } = "";
    /// <summary>head_of_state | head_of_government | foreign | finance | defence | intelligence | opposition | chief_of_staff | general | admiral</summary>
    public string Role { get; set; } = "";
    public string Title { get; set; } = "";
    public int Age { get; set; }
    public List<string> Traits { get; set; } = [];
    /// <summary>1-10 competence.</summary>
    public int Skill { get; set; } = 5;
    /// <summary>0-100 loyalty to the current government.</summary>
    public int Loyalty { get; set; } = 70;
    public bool Alive { get; set; } = true;
    public bool Active { get; set; } = true;
    public string? ArmyId { get; set; }
    public int Battles { get; set; }
    public int Victories { get; set; }
    public List<Memory> Memories { get; set; } = [];
    /// <summary>Hue for the portrait badge.</summary>
    public int Hue { get; set; }
    public bool Female { get; set; }
    /// <summary>Military rank 1-6 (see OrderOfBattle.Ranks); 0 for civilians.</summary>
    public int Rank { get; set; }
    /// <summary>A post below army level: "div:ArmyId:Formation name" or "grp:GroupId".</summary>
    public string? Post { get; set; }
}

public sealed class Memory
{
    public int Turn { get; set; }
    public string Date { get; set; } = "";
    public string Text { get; set; } = "";
}

public static class Characters
{
    public static readonly string[] CivilRoles = ["head_of_state", "head_of_government", "foreign", "finance", "defence", "intelligence", "opposition"];

    private static readonly string[] PoliticalTraits = ["Hawk", "Dove", "Reformer", "Populist", "Technocrat", "Pragmatist", "Ideologue", "Corrupt", "Charismatic", "Cautious", "Ambitious", "Nationalist", "Internationalist", "Stubborn"];
    private static readonly string[] MilitaryTraits = ["Aggressive", "Defensive expert", "Logistician", "Armour specialist", "Artillery expert", "Amphibious specialist", "Reckless", "Cautious", "Inspiring", "Veteran", "Political officer", "Brilliant strategist"];

    // ---------------------------------------------------------------- name banks (fictional people)
    private static readonly Dictionary<string, (string[] First, string[] Last)> Banks = new()
    {
        ["anglo"] = (["James", "Eleanor", "Thomas", "Margaret", "William", "Charlotte", "Henry", "Victoria", "Edward", "Alice", "Robert", "Harriet", "Daniel", "Grace"],
                     ["Ashworth", "Pembroke", "Hale", "Whitmore", "Calloway", "Hargreaves", "Fairfax", "Sinclair", "Blackwood", "Redmond", "Thornton", "Avery", "Langley", "Mercer"]),
        ["french"] = (["Étienne", "Camille", "Laurent", "Claire", "Mathieu", "Hélène", "Julien", "Isabelle", "Olivier", "Sophie", "Antoine", "Margaux"],
                      ["Delacroix", "Marchand", "Lefèvre", "Rousseau", "Beaumont", "Fontaine", "Girard", "Moreau", "Duval", "Chevalier", "Laurent", "Garnier"]),
        ["german"] = (["Friedrich", "Katrin", "Matthias", "Annelie", "Johannes", "Ulrike", "Stefan", "Birgit", "Klaus", "Sabine", "Lukas", "Henrike"],
                      ["Brandt", "Vogel", "Hartmann", "Krüger", "Lindner", "Albrecht", "Neumann", "Schäfer", "Winter", "Ostermann", "Falk", "Keller"]),
        ["slavic"] = (["Aleksei", "Natalia", "Dmitri", "Irina", "Pavel", "Olena", "Bogdan", "Svetlana", "Mikhail", "Katarzyna", "Tomasz", "Vera", "Andrzej", "Yulia"],
                      ["Volkov", "Kovalenko", "Petrenko", "Sokolov", "Nowak", "Kowalski", "Morozov", "Lysenko", "Orlov", "Zielinski", "Bondar", "Melnyk", "Kuznetsov", "Wiśniewski"]),
        ["latin"] = (["Alejandro", "Lucía", "Mateo", "Valentina", "Rafael", "Camila", "Diego", "Isabel", "Tomás", "Mariana", "João", "Beatriz", "Sebastián", "Ana"],
                     ["Herrera", "Castillo", "Morales", "Vargas", "Rojas", "Mendoza", "Silva", "Ferreira", "Navarro", "Cabrera", "Santos", "Ortega", "Ribeiro", "Salazar"]),
        ["italian"] = (["Lorenzo", "Giulia", "Marco", "Francesca", "Alessandro", "Chiara", "Matteo", "Elena", "Davide", "Sara"],
                       ["Ferraro", "Conti", "Marchetti", "Bianchi", "Rinaldi", "Lombardi", "Galli", "Moretti", "Fontana", "Caruso"]),
        ["nordic"] = (["Erik", "Ingrid", "Lars", "Astrid", "Magnus", "Sigrid", "Henrik", "Freya", "Anders", "Liv"],
                      ["Lindqvist", "Halvorsen", "Nyström", "Bergström", "Eriksen", "Dahl", "Lund", "Holm", "Strand", "Virtanen"]),
        ["arabic"] = (["Omar", "Layla", "Khalid", "Amira", "Tariq", "Nour", "Faisal", "Yasmin", "Hassan", "Rania", "Karim", "Salma"],
                      ["Al-Rashid", "Haddad", "Mansour", "Nasser", "Khoury", "Al-Amin", "Saleh", "Farouk", "Qasim", "Darwish", "Hamdan", "Aziz"]),
        ["persian"] = (["Dariush", "Shirin", "Kian", "Parisa", "Reza", "Leila", "Arash", "Mina"], ["Tehrani", "Farahani", "Rostami", "Kazemi", "Moradi", "Ahmadi", "Jafari", "Sadeghi"]),
        ["turkic"] = (["Emre", "Elif", "Murat", "Zeynep", "Kerem", "Ayşe", "Arman", "Aigerim", "Timur", "Dilnoza"],
                      ["Yılmaz", "Demir", "Kaya", "Aydın", "Nurlanov", "Sultanov", "Karimov", "Öztürk", "Bekov", "Arslan"]),
        ["chinese"] = (["Wei", "Lin", "Jun", "Mei", "Hao", "Xia", "Chen", "Yan", "Bo", "Ling", "Zhen", "Qing"],
                       ["Zhao", "Wang", "Liu", "Chen", "Huang", "Zhou", "Xu", "Sun", "Ma", "Guo", "Lin", "He"]),
        ["japanese"] = (["Haruto", "Yuki", "Kenji", "Aiko", "Takeshi", "Emi", "Hiroshi", "Naomi"], ["Takeda", "Morimoto", "Ishikawa", "Fujiwara", "Sakamoto", "Hayashi", "Kondo", "Nakamura"]),
        ["korean"] = (["Min-jun", "Seo-yeon", "Ji-ho", "Ha-eun", "Dong-hyun", "Su-bin"], ["Kim", "Park", "Choi", "Jung", "Kang", "Yoon"]),
        ["indian"] = (["Arjun", "Priya", "Vikram", "Ananya", "Rohan", "Kavya", "Sanjay", "Meera", "Imran", "Ayesha", "Rahul", "Nisha"],
                      ["Sharma", "Iyer", "Reddy", "Kapoor", "Nair", "Chatterjee", "Malik", "Qureshi", "Rao", "Mehta", "Siddiqui", "Bose"]),
        ["seasian"] = (["Anh", "Budi", "Siti", "Somchai", "Maria", "Rizal", "Nguyen", "Dewi", "Arif", "Lan"],
                       ["Tran", "Santoso", "Wijaya", "Phan", "Reyes", "Rahman", "Chaiyaporn", "Hidayat", "Le", "Cruz"]),
        ["african"] = (["Kwame", "Amara", "Tendai", "Ngozi", "Kofi", "Zainab", "Jabari", "Folake", "Sipho", "Wanjiru", "Moussa", "Aisha", "Thabo", "Chiamaka"],
                       ["Mensah", "Okafor", "Mwangi", "Diallo", "Nkosi", "Adeyemi", "Kamara", "Banda", "Traoré", "Achebe", "Moyo", "Otieno", "Keita", "Ndlovu"]),
    };

    private static readonly Dictionary<string, string> NationRegion = new()
    {
        ["USA"] = "anglo", ["GBR"] = "anglo", ["CAN"] = "anglo", ["AUS"] = "anglo", ["NZL"] = "anglo", ["IRL"] = "anglo",
        ["FRA"] = "french", ["BEL"] = "french", ["CHE"] = "german", ["DEU"] = "german", ["AUT"] = "german", ["NLD"] = "german", ["LUX"] = "german",
        ["RUS"] = "slavic", ["UKR"] = "slavic", ["POL"] = "slavic", ["BLR"] = "slavic", ["CZE"] = "slavic", ["SVK"] = "slavic", ["SRB"] = "slavic",
        ["HRV"] = "slavic", ["BGR"] = "slavic", ["SVN"] = "slavic", ["BIH"] = "slavic", ["MNE"] = "slavic", ["LTU"] = "slavic", ["LVA"] = "slavic",
        ["ITA"] = "italian", ["ESP"] = "latin", ["PRT"] = "latin", ["ROU"] = "italian", ["GRC"] = "italian", ["HUN"] = "german",
        ["SWE"] = "nordic", ["NOR"] = "nordic", ["DNK"] = "nordic", ["FIN"] = "nordic", ["ISL"] = "nordic", ["EST"] = "nordic",
        ["TUR"] = "turkic", ["KAZ"] = "turkic", ["UZB"] = "turkic", ["TKM"] = "turkic", ["AZE"] = "turkic", ["KGZ"] = "turkic", ["TJK"] = "persian",
        ["IRN"] = "persian", ["AFG"] = "persian", ["CHN"] = "chinese", ["TWN"] = "chinese", ["MNG"] = "chinese", ["SGP"] = "chinese",
        ["JPN"] = "japanese", ["KOR"] = "korean", ["PRK"] = "korean", ["IND"] = "indian", ["PAK"] = "indian", ["BGD"] = "indian", ["NPL"] = "indian", ["LKA"] = "indian",
        ["ISR"] = "anglo", ["ARM"] = "slavic", ["GEO"] = "slavic", ["PHL"] = "seasian", ["VNM"] = "seasian", ["IDN"] = "seasian", ["THA"] = "seasian",
        ["MYS"] = "seasian", ["MMR"] = "seasian", ["KHM"] = "seasian", ["LAO"] = "seasian", ["BRA"] = "latin", ["MEX"] = "latin", ["ARG"] = "latin",
    };

    private static string RegionFor(GameState g, Nation n)
    {
        if (NationRegion.TryGetValue(n.Code, out var r)) return r;
        var cap = n.CapitalProvince != null && g.Provinces.TryGetValue(n.CapitalProvince, out var p) ? p : null;
        if (cap == null) return "anglo";
        var (lon, lat) = (cap.Lon, cap.Lat);
        if (lon < -30) return "latin";
        if (lat > 35 && lon < 40) return lon < 15 ? "german" : "slavic";
        if (lon >= -20 && lon <= 60 && lat >= 12 && lat <= 42) return "arabic";
        if (lat < 15 && lon >= -20 && lon <= 52) return "african";
        if (lon > 60 && lon <= 92 && lat < 38) return "indian";
        if (lon > 92 && lat < 25) return "seasian";
        if (lon > 92) return "chinese";
        return "turkic";
    }

    private static string NewName(GameState g, Nation n, Random rng)
    {
        if (n.IsMedieval()) return MedievalRules.NewName(g, n, rng, rng.NextDouble() < 0.08);
        var (first, last) = Banks[RegionFor(g, n)];
        var taken = g.Characters.Where(c => c.Nation == n.Code).Select(c => c.Name).ToHashSet();
        for (var i = 0; i < 20; i++)
        {
            var name = $"{first[rng.Next(first.Length)]} {last[rng.Next(last.Length)]}";
            if (!taken.Contains(name)) return name;
        }
        return $"{first[rng.Next(first.Length)]} {last[rng.Next(last.Length)]} {(char)('A' + rng.Next(26))}.";
    }

    // ---------------------------------------------------------------- generation

    public static string TitleFor(Nation n, string role) => Institutions.CreatedOffice(n, role) is { } office ? office.Title
        : role.StartsWith("body_", StringComparison.Ordinal) && Bodies.Find(n, role) is { } body ? body.ChairTitle
        : n.IsMedieval() ? MedievalRules.Title(n, role)
        : n.Constitution.Titles.TryGetValue(role, out var custom) ? custom : role switch
    {
        "head_of_state" => n.Government.Contains("monarchy", StringComparison.OrdinalIgnoreCase) ? "Monarch"
            : n.Government.Contains("theocratic", StringComparison.OrdinalIgnoreCase) ? "Supreme Leader"
            : n.Government.Contains("junta", StringComparison.OrdinalIgnoreCase) ? "Chairman of the Military Council"
            : n.Government.Contains("One-party", StringComparison.OrdinalIgnoreCase) ? "General Secretary" : "President",
        "head_of_government" => n.Government.Contains("presidential", StringComparison.OrdinalIgnoreCase) && !n.Government.Contains("semi-presidential", StringComparison.OrdinalIgnoreCase) ? "Vice President"
            : n.Code is "DEU" or "AUT" ? "Chancellor" : "Prime Minister",
        "foreign" => "Foreign Minister", "finance" => "Finance Minister", "defence" => "Defence Minister",
        "intelligence" => "Intelligence Chief", "opposition" => "Leader of the Opposition",
        "chief_of_staff" => "Chief of the General Staff", "admiral" => "Chief of Naval Operations", "general" => "General",
        _ => role,
    };

    public static Character Create(GameState g, Nation n, string role, Random rng, string? name = null)
    {
        var military = role is "chief_of_staff" or "general" or "admiral" or "explorer";
        var bank = n.IsMedieval() ? (military ? MedievalRules.MedievalMilitaryTraits : MedievalRules.MedievalPoliticalTraits) : military ? MilitaryTraits : PoliticalTraits;
        var traits = new List<string>();
        string[][] clashes = [["Hawk", "Dove"], ["Cautious", "Aggressive"], ["Cautious", "Reckless"], ["Nationalist", "Internationalist"],
            ["Technocrat", "Populist"], ["Reformer", "Corrupt"], ["Defensive expert", "Reckless"], ["Brave", "Craven"], ["Cruel", "Just"], ["Greedy", "Generous"], ["Chivalrous", "Butcher"]];
        while (traits.Count < 2)
        {
            var t = bank[rng.Next(bank.Length)];
            if (traits.Contains(t) || traits.Any(o => clashes.Any(p => p.Contains(o) && p.Contains(t)))) continue;
            traits.Add(t);
        }
        var c = new Character
        {
            Id = $"C{g.NextCharacterId++}",
            Name = string.IsNullOrWhiteSpace(name) ? NewName(g, n, rng) : name.Trim(),
            Nation = n.Code, Role = role, Title = TitleFor(n, role),
            Age = military ? rng.Next(48, 66) : rng.Next(42, 74),
            Traits = traits, Skill = Math.Clamp((int)Math.Round(5 + (rng.NextDouble() - 0.5) * 6), 1, 10),
            Loyalty = role == "opposition" ? 20 + rng.Next(0, 30) : 55 + rng.Next(0, 40),
            Hue = rng.Next(0, 360),
        };
        if (n.IsMedieval()) { c.Female = MedievalRules.IsFemaleName(c.Name); c.Title = MedievalRules.Gendered(c.Title, c.Female); }
        g.Characters.Add(c);
        return c;
    }

    /// <summary>Gives every nation a government and high command, and every army a commander. Safe to call repeatedly.</summary>
    public static void Ensure(GameState g)
    {
        var rng = new Random(HashCode.Combine(g.Id, g.Characters.Count));
        foreach (var n in g.Nations.Values.Where(n => string.IsNullOrEmpty(n.Flag)))
        {
            n.Flag = Flags.Initial(n);
            n.FlagSource = n.Flag == Flags.Generated(n.Code, n.Government, 0) ? "generated" : "real";
        }
        foreach (var n in g.Nations.Values.Where(n => n.Alive))
        {
            var mine = g.Characters.Where(c => c.Nation == n.Code && c.Alive && c.Active).ToList();
            var roles = g.IsMedieval()
                ? (n.Realm.Rank <= 2 || n.Code == g.PlayerNation ? ["head_of_state", "head_of_government", "foreign", "finance", "defence", "intelligence"] : new[] { "head_of_state", "head_of_government" })
                : (n.Gdp > 30 || n.Code == g.PlayerNation ? CivilRoles : ["head_of_state", "head_of_government", "foreign"])
                    .Where(r => Institutions.HasOffice(n, r)).ToArray();
            foreach (var role in roles.Concat(n.Constitution.Offices.Select(o => o.Id)).Concat(n.Bodies.Where(b => b.Status == "active").Select(b => b.Id)))
                if (!mine.Any(c => c.Role == role))
                {
                    var created = Create(g, n, role, rng);
                    if (role == Institutions.LeaderRole(n) && string.IsNullOrWhiteSpace(n.Leader)) n.Leader = created.Name;
                }
            var hasArmy = g.Armies.Any(a => a.Owner == n.Code);
            if (hasArmy && !mine.Any(c => c.Role == "chief_of_staff")) Create(g, n, "chief_of_staff", rng);
            if (g.ProvincesOf(n.Code).Any(p => p.Coastal) && (g.IsMedieval() ? n.Realm.Rank <= 2 : n.Gdp > 50) && !mine.Any(c => c.Role == "admiral")) Create(g, n, "admiral", rng);
        }
        foreach (var a in g.Armies)
        {
            if (a.CommanderId != null && g.Characters.Any(c => c.Id == a.CommanderId && c.Alive && c.Active)) continue;
            var gen = Create(g, g.Nations[a.Owner], "general", rng);
            gen.ArmyId = a.Id;
            a.CommanderId = gen.Id;
        }
        foreach (var a in g.Armies) if (a.Formations.Count == 0) Military.SeedFormations(a, g.Nations[a.Owner], rng);
        OrderOfBattle.Ensure(g, rng);
        Currency.Ensure(g);
    }

    public static Character? Find(GameState g, string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;
        key = key.Trim();
        return g.Characters.FirstOrDefault(c => c.Id == key)
            ?? g.Characters.FirstOrDefault(c => c.Alive && string.Equals(c.Name, key, StringComparison.OrdinalIgnoreCase));
    }

    public static Character? Holder(GameState g, string nation, string role) =>
        g.Characters.FirstOrDefault(c => c.Nation == nation && c.Role == role && c.Alive && c.Active);

    public static void Remember(GameState g, Character? c, string text)
    {
        if (c == null || string.IsNullOrWhiteSpace(text)) return;
        c.Memories.Add(new Memory { Turn = g.Turn, Date = g.DateLabel, Text = text.Trim() });
        if (c.Memories.Count > 14) c.Memories.RemoveAt(0);
    }

    public static void RememberAll(GameState g, string nation, string text, params string[] roles)
    {
        foreach (var c in g.Characters.Where(c => c.Nation == nation && c.Alive && c.Active && (roles.Length == 0 || roles.Contains(c.Role))))
            Remember(g, c, text);
    }

    /// <summary>Remove someone from office (or the living), with a final memory.</summary>
    public static void Retire(GameState g, Character c, string why, bool dies = false)
    {
        Remember(g, c, why);
        c.Active = false;
        if (dies) c.Alive = false;
        if (c.ArmyId != null)
        {
            var army = g.Armies.FirstOrDefault(a => a.Id == c.ArmyId);
            if (army != null && army.CommanderId == c.Id) army.CommanderId = null;
            c.ArmyId = null;
        }
    }

    /// <summary>Install a new office holder, retiring the old one.</summary>
    public static Character Appoint(GameState g, Nation n, string role, string? name, Random rng, string reason)
    {
        var old = Holder(g, n.Code, role);
        if (old != null) Retire(g, old, $"Left office as {old.Title}: {reason}");
        var existing = Find(g, name);
        Character c;
        if (existing != null && existing.Nation == n.Code && existing.Alive)
        {
            if (existing.ArmyId != null) { var a = g.Armies.FirstOrDefault(x => x.Id == existing.ArmyId); if (a != null) a.CommanderId = null; existing.ArmyId = null; }
            existing.Role = role; existing.Title = n.IsMedieval() ? MedievalRules.Gendered(TitleFor(n, role), existing.Female) : TitleFor(n, role); existing.Active = true; c = existing;
        }
        else c = Create(g, n, role, rng, name);
        Remember(g, c, $"Appointed {c.Title}: {reason}");
        if (role == Institutions.LeaderRole(n)) n.Leader = c.Name;
        return c;
    }

    /// <summary>A one-line profile for prompts.</summary>
    public static string Profile(Character c) =>
        $"{c.Id} {c.Name} ({c.Title}, {c.Age}, skill {c.Skill}, loyalty {c.Loyalty}, {string.Join("/", c.Traits)})" +
        (c.Memories.Count > 0 ? $" remembers: {string.Join(" | ", c.Memories.TakeLast(3).Select(m => $"{m.Date}: {m.Text}"))}" : "");
}
