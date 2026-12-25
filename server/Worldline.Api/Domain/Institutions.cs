namespace Worldline.Api.Domain;

/// <summary>
/// How a nation is governed: whether it has a parliament and elections, which offices exist and what they are called.
/// Derived from the form of government, then changed by set_government or set_institutions (abolish parliament,
/// crown a king, scrap the prime minister...). The government and policy panels show only what exists.
/// </summary>
public sealed class Constitution
{
    /// <summary>False until first derived (old saves).</summary>
    public bool Set { get; set; }
    public bool Parliament { get; set; } = true;
    public bool Elections { get; set; } = true;
    /// <summary>Name of the legislature ("Parliament", "Royal Council", "People's Congress", or "" for none).</summary>
    public string Legislature { get; set; } = "Parliament";
    /// <summary>Custom titles by role (head_of_state = "King", head_of_government = "Grand Vizier"...).</summary>
    public Dictionary<string, string> Titles { get; set; } = [];
    /// <summary>Civil offices that do not exist (head_of_government, foreign, finance, defence, intelligence, opposition).</summary>
    public List<string> Abolished { get; set; } = [];
    /// <summary>Offices the nation created itself (a Minister of Propaganda, a Grand Vizier...). The holder's role is the office id.</summary>
    public List<Office> Offices { get; set; } = [];
}

/// <summary>A government position created by the nation. Its portfolio decides what the holder does each month.</summary>
public sealed class Office
{
    /// <summary>"office_N"; also the holder's Character.Role.</summary>
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    /// <summary>economy | revenue | security | propaganda | welfare | military | science | diplomacy | special</summary>
    public string Portfolio { get; set; } = "special";
    public int Created { get; set; }
}

/// <summary>The human player as a person: their name, and the office they hold in their nation.</summary>
public static class Player
{
    /// <summary>Puts the player's named character in the seat of power, creating or renaming it.</summary>
    public static void Claim(GameState g, string name)
    {
        name = name.Trim();
        if (name.Length == 0) return;
        if (name.Length > 60) name = name[..60];
        var n = g.Nations[g.PlayerNation];
        var role = Institutions.LeaderRole(n);
        var c = Characters.Holder(g, n.Code, role) ?? Characters.Appoint(g, n, role, null, new Random(g.Turn), "took office");
        c.Name = name;
        c.Loyalty = 100;
        if (n.IsMedieval()) c.Female = MedievalRules.IsFemaleName(name) || c.Female;
        g.PlayerName = name;
        g.PlayerCharacterId = c.Id;
        n.Leader = name;
    }

    /// <summary>After a change of government the player keeps ruling: their character moves to whatever office now leads.</summary>
    public static void EnsureSeat(GameState g)
    {
        if (!g.Nations.TryGetValue(g.PlayerNation, out var n)) return;
        if (!Fate.InPower(g)) return; // fallen, in exile or finished: nobody keeps the seat warm for the player
        var role = Institutions.LeaderRole(n);
        var me = g.Characters.FirstOrDefault(c => c.Id == g.PlayerCharacterId);
        if (me == null || g.PlayerCharacterId == "")
        {
            if (Characters.Holder(g, n.Code, role) is { } h) n.Leader = h.Name;
            return;
        }
        if (!me.Alive)
        {
            // The player's character died (a medieval ruler, or a game-master assassination): the player plays on as the successor.
            var heir = Characters.Holder(g, n.Code, role) ?? Characters.Appoint(g, n, role, null, new Random(g.Turn), "succeeded on the leader's death");
            Fate.Fall(g, "death", heir, new Random(g.Turn));
            return;
        }
        if (me.Role != role || !me.Active)
        {
            Characters.Appoint(g, n, role, me.Id, new Random(g.Turn), "kept power under the new order");
            Characters.Ensure(g); // refill the office the player left
        }
        me.Loyalty = 100;
        n.Leader = me.Name;
    }

    public static bool Is(GameState g, Character? c) => c != null && c.Id == g.PlayerCharacterId && g.PlayerCharacterId != "";
}

public static class Institutions
{
    public static readonly string[] Offices = ["head_of_government", "foreign", "finance", "defence", "intelligence", "opposition"];

    /// <summary>What a created office can do, with the effect its holder has each month (scaled by skill and loyalty).</summary>
    public static readonly (string Id, string Label, string Effect)[] Portfolios =
    [
        ("economy", "Economy", "raises productivity, so growth"),
        ("revenue", "Revenue", "collects more tax each month"),
        ("security", "Internal security", "suppresses unrest and plots, at some cost to approval"),
        ("propaganda", "Propaganda", "raises approval and war support"),
        ("welfare", "Welfare", "raises stability"),
        ("military", "Military", "trains troops: better quality and manpower"),
        ("science", "Science", "speeds research"),
        ("diplomacy", "Diplomacy", "improves relations abroad"),
        ("special", "Special", "no fixed effect; the game master decides what it does"),
    ];
    public const int MaxCreatedOffices = 8;

    public static bool IsCreated(string role) => role.StartsWith("office_", StringComparison.Ordinal);
    public static Office? CreatedOffice(Nation n, string role) => n.Constitution.Offices.FirstOrDefault(o => o.Id == role);

    private static string ParsePortfolio(string s)
    {
        var p = s.Trim().ToLowerInvariant();
        foreach (var x in Portfolios) if (p == x.Id || p == x.Label.ToLowerInvariant()) return x.Id;
        return p switch
        {
            "growth" or "industry" or "trade" or "commerce" or "infrastructure" or "development" => "economy",
            "tax" or "taxes" or "taxation" or "treasury" or "finance" => "revenue",
            "police" or "interior" or "order" or "secret_police" or "secret police" or "internal security" or "counterintelligence" => "security",
            "information" or "media" or "culture" or "truth" or "morale" => "propaganda",
            "health" or "education" or "labour" or "labor" or "housing" or "social" => "welfare",
            "war" or "army" or "defence" or "defense" or "veterans" or "mobilisation" or "mobilization" => "military",
            "research" or "technology" or "space" or "ai" or "innovation" => "science",
            "foreign" or "relations" or "diplomatic" or "envoy" => "diplomacy",
            _ => "special",
        };
    }

    /// <summary>Creates a new office. spec = "Title" or "Title:portfolio".</summary>
    public static string CreateOffice(GameState g, Nation n, string spec, Random rng)
    {
        var parts = spec.Split(':', 2, StringSplitOptions.TrimEntries);
        var title = parts[0].Trim();
        if (title.Length == 0) throw new ActionException("the new office needs a title");
        if (title.Length > 50) title = title[..50];
        var c = Of(n);
        if (c.Offices.Count >= MaxCreatedOffices) throw new ActionException($"{n.Name} already has {MaxCreatedOffices} created offices; remove one first");
        if (c.Offices.Any(o => o.Title.Equals(title, StringComparison.OrdinalIgnoreCase))) throw new ActionException($"{n.Name} already has a {title}");
        var portfolio = parts.Length > 1 ? ParsePortfolio(parts[1]) : ParsePortfolio(GuessPortfolio(title));
        var id = "office_1";
        for (var i = 1; c.Offices.Any(o => o.Id == id) || g.Characters.Any(x => x.Nation == n.Code && x.Role == id && x.Alive && x.Active); i++) id = $"office_{i}";
        c.Offices.Add(new Office { Id = id, Title = title, Portfolio = portfolio, Created = g.Turn });
        var holder = Characters.Create(g, n, id, rng);
        Characters.Remember(g, holder, $"Appointed the first {title}.");
        return $"{n.Name} creates the office of {title} ({Portfolios.First(p => p.Id == portfolio).Label.ToLowerInvariant()}); {holder.Name} is the first to hold it.";
    }

    /// <summary>Guesses a portfolio from words in the title ("Minister of Propaganda" -> propaganda).</summary>
    private static string GuessPortfolio(string title)
    {
        var t = title.ToLowerInvariant();
        (string Word, string P)[] words =
        [
            ("propaganda", "propaganda"), ("information", "propaganda"), ("truth", "propaganda"), ("media", "propaganda"), ("culture", "propaganda"),
            ("police", "security"), ("security", "security"), ("interior", "security"), ("order", "security"), ("homeland", "security"),
            ("economy", "economy"), ("economic", "economy"), ("industry", "economy"), ("trade", "economy"), ("commerce", "economy"), ("infrastructure", "economy"), ("transport", "economy"), ("energy", "economy"),
            ("tax", "revenue"), ("revenue", "revenue"), ("treasury", "revenue"), ("exchequer", "revenue"), ("budget", "revenue"),
            ("health", "welfare"), ("education", "welfare"), ("welfare", "welfare"), ("labour", "welfare"), ("labor", "welfare"), ("housing", "welfare"), ("social", "welfare"),
            ("war", "military"), ("army", "military"), ("veteran", "military"), ("mobili", "military"), ("armament", "military"),
            ("science", "science"), ("research", "science"), ("technology", "science"), ("space", "science"), ("digital", "science"), ("artificial", "science"),
            ("foreign", "diplomacy"), ("diplomac", "diplomacy"), ("envoy", "diplomacy"), ("ambassador", "diplomacy"), ("relations", "diplomacy"),
        ];
        foreach (var (w, p) in words) if (t.Contains(w)) return p;
        return "special";
    }

    /// <summary>Removes a created office (by id or title); its holder leaves government.</summary>
    public static string RemoveOffice(GameState g, Nation n, string key)
    {
        var c = Of(n);
        var o = c.Offices.FirstOrDefault(x => x.Id.Equals(key.Trim(), StringComparison.OrdinalIgnoreCase) || x.Title.Equals(key.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? throw new ActionException($"{n.Name} has no created office '{key}'");
        c.Offices.Remove(o);
        if (Characters.Holder(g, n.Code, o.Id) is { } holder) Characters.Retire(g, holder, $"The office of {o.Title} was abolished.");
        return $"{n.Name} abolishes the office of {o.Title}.";
    }

    /// <summary>Monthly work of every created office. Effect = skill and loyalty of the holder; an empty or disloyal office does little.</summary>
    public static void RunOffices(GameState g, Random rng)
    {
        foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Constitution.Offices.Count > 0))
        {
            foreach (var o in n.Constitution.Offices.ToList())
            {
                var h = Characters.Holder(g, n.Code, o.Id);
                if (h == null) continue;
                var eff = Math.Clamp((h.Skill - 2) / 6.0, 0.1, 1.4) * Math.Clamp(0.4 + h.Loyalty / 100.0, 0.4, 1.3);
                // Each office has staff and a budget: about 0.02% of annual GDP a month, at least a token sum.
                var cost = Math.Max(0.01, n.Gdp * 0.0002);
                n.Treasury -= cost;
                switch (o.Portfolio)
                {
                    case "economy": n.Productivity *= 1 + 0.0003 * eff; break;
                    case "revenue": n.Treasury += n.Gdp * n.TaxRate / 12 * 0.012 * eff; break;
                    case "security":
                        n.Strife.Level = Math.Max(0, n.Strife.Level - 1.2 * eff);
                        n.Politics.Approval = Math.Max(3, n.Politics.Approval - 0.1);
                        break;
                    case "propaganda":
                        n.Politics.Approval = Math.Min(92, n.Politics.Approval + 0.35 * eff);
                        n.WarSupport = Math.Min(95, n.WarSupport + 0.3 * eff);
                        break;
                    case "welfare":
                        if (n.Stability < 85) n.Stability = Math.Min(85, n.Stability + 0.15 * eff);
                        n.Treasury -= cost;
                        break;
                    case "military":
                        n.MilitaryQuality = Math.Min(2.5, n.MilitaryQuality * (1 + 0.0005 * eff));
                        n.Manpower = Math.Min(n.ManpowerCap, n.Manpower + n.ManpowerCap * 0.002 * eff);
                        break;
                    case "science": n.Research.Points += Math.Max(0.2, n.Research.Rate) * 0.08 * eff; break;
                    case "diplomacy":
                        var others = g.Nations.Values.Where(x => x.Alive && x.Code != n.Code && !g.AtWar(n.Code, x.Code)).ToList();
                        if (others.Count > 0 && rng.NextDouble() < 0.6 * eff) g.AddOpinion(n.Code, others[rng.Next(others.Count)].Code, 2);
                        break;
                }
                if (n.Treasury < 0) { n.Debt -= n.Treasury; n.Treasury = 0; }
            }
            // A bloated state: more than four created offices start to drag on stability.
            var extra = n.Constitution.Offices.Count - 4;
            if (extra > 0) n.Stability = Math.Max(0, n.Stability - 0.05 * extra);
        }
    }

    public static Constitution Derive(string government)
    {
        var gov = government.ToLowerInvariant();
        bool Has(params string[] w) => w.Any(gov.Contains);
        var c = new Constitution { Set = true };
        var monarchy = Has("monarch", "kingdom", "sultanate", "emirate", "empire");
        var limited = Has("constitutional", "parliamentary", "democra");
        if (monarchy && !limited)
        {
            // Absolute monarchy: the crown rules alone with a handful of ministers.
            c.Parliament = false; c.Elections = false; c.Legislature = "";
            c.Abolished = ["head_of_government", "opposition"];
            c.Titles["head_of_state"] = gov.Contains("sultan") ? "Sultan" : gov.Contains("emir") ? "Emir" : gov.Contains("empire") || gov.Contains("imperial") ? "Emperor" : "Monarch";
        }
        else if (Has("junta", "military"))
        {
            c.Parliament = false; c.Elections = false; c.Legislature = "";
            c.Abolished = ["head_of_government", "opposition"];
        }
        else if (Has("one-party", "one party", "communist", "socialist republic", "people's republic"))
        {
            c.Parliament = false; c.Elections = false; c.Legislature = "People's Congress";
            c.Abolished = ["opposition"];
            c.Titles["head_of_government"] = "Premier";
        }
        else if (Has("theocra", "islamic republic", "caliphate"))
        {
            c.Parliament = false; c.Elections = false; c.Legislature = "Council of Guardians";
            c.Abolished = ["opposition"];
        }
        else if (Has("dictator", "authoritarian", "autocra", "personalist", "fascis", "totalitar"))
        {
            c.Parliament = false; c.Elections = false; c.Legislature = "";
            c.Abolished = ["opposition"];
        }
        else if (Has("provisional", "transitional"))
        {
            c.Parliament = false; c.Elections = false; c.Legislature = "Transitional Council";
            c.Abolished = ["opposition"];
        }
        else if (Has("anarch", "commune", "direct democracy"))
        {
            c.Parliament = false; c.Elections = true; c.Legislature = "People's Assembly";
            c.Abolished = ["head_of_government", "opposition"];
        }
        return c;
    }

    /// <summary>Old saves and new games: derive every nation's institutions once and bring its cabinet and parliament in line.</summary>
    public static void Settle(GameState g)
    {
        if (g.IsMedieval()) return;
        var rng = new Random(g.Turn);
        foreach (var n in g.Nations.Values.Where(n => n.Alive && !n.Constitution.Set))
        {
            var derived = Derive(n.Government);
            derived.Offices = n.Constitution.Offices;
            // A brand-new game: politics are seeded later from these institutions, nothing to reconcile.
            var before = n.Politics.NextElection == 0 ? Clone(derived)
                : new Constitution { Set = true, Parliament = n.Politics.Parties.Count > 0, Elections = true, Legislature = "Parliament" };
            n.Constitution = derived;
            Reconcile(g, n, before, rng, cost: false);
        }
    }

    public static Constitution Of(Nation n)
    {
        if (!n.Constitution.Set) n.Constitution = Derive(n.Government);
        return n.Constitution;
    }

    public static bool HasParliament(Nation n) => !n.IsMedieval() && Of(n).Parliament;
    public static bool HasElections(Nation n) => !n.IsMedieval() && Of(n).Elections;
    public static bool HasOffice(Nation n, string role) => n.IsMedieval() || !Of(n).Abolished.Contains(role);

    /// <summary>The office whose holder leads the country day to day.</summary>
    /// <remarks>Without a parliament the head of state rules (a monarch, junta chief or party leader keeps any premier beneath them).</remarks>
    public static string LeaderRole(Nation n) =>
        n.IsMedieval() || !HasOffice(n, "head_of_government") || !Of(n).Parliament || n.Government.Contains("presidential", StringComparison.OrdinalIgnoreCase)
            ? "head_of_state" : "head_of_government";

    /// <summary>A new form of government: re-derive the institutions and bring the cabinet and parliament in line.</summary>
    public static string ChangeGovernment(GameState g, Nation n, string government, Random rng)
    {
        n.Government = government.Trim();
        if (n.IsMedieval()) return $"{n.Name} government: {n.Government}.";
        var before = Of(n);
        var after = Derive(n.Government);
        // Created offices survive a change of regime (the new rulers keep the Ministry of Propaganda).
        after.Offices = before.Offices;
        n.Constitution = after;
        var changes = Reconcile(g, n, before, rng);
        return $"{n.Name} government: {n.Government}.{(changes.Count > 0 ? " " + string.Join(" ", changes) : "")}";
    }

    /// <summary>
    /// Changes parts of the state. text = semicolon or comma separated settings: parliament=on|off, elections=on|off,
    /// legislature=Name, abolish=role, restore=role, title:role=Title (e.g. title:head_of_state=King).
    /// </summary>
    public static string Change(GameState g, Nation n, string text, Random rng)
    {
        // Creating and removing offices works in every era; the rest is for modern states.
        var parts = text.Split([';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length > 0 && parts.All(p => p.StartsWith("create=", StringComparison.OrdinalIgnoreCase) || p.StartsWith("remove=", StringComparison.OrdinalIgnoreCase)))
        {
            var said = new List<string>();
            foreach (var p in parts)
            {
                var v = p[(p.IndexOf('=') + 1)..].Trim();
                said.Add(p.StartsWith("create=", StringComparison.OrdinalIgnoreCase) ? CreateOffice(g, n, v, rng) : RemoveOffice(g, n, v));
            }
            return string.Join(" ", said);
        }
        if (n.IsMedieval()) throw new ActionException("1400 realms keep their courts; use set_government (create= and remove= work for new court offices)");
        var before = Clone(Of(n));
        var c = n.Constitution;
        var done = new List<string>();
        foreach (var raw in text.Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (raw.StartsWith("create=", StringComparison.OrdinalIgnoreCase)) { done.Add(CreateOffice(g, n, raw[7..], rng)); continue; }
            if (raw.StartsWith("remove=", StringComparison.OrdinalIgnoreCase)) { done.Add(RemoveOffice(g, n, raw[7..])); continue; }
            var kv = raw.Split('=', 2, StringSplitOptions.TrimEntries);
            if (kv.Length != 2) throw new ActionException($"expected key=value, got '{raw}'");
            var key = kv[0].ToLowerInvariant().Replace(' ', '_');
            var val = kv[1];
            bool On() => val.ToLowerInvariant() is "on" or "true" or "yes" or "restore" or "1";
            var role = Role(val);
            switch (key)
            {
                case "parliament": c.Parliament = On(); if (c.Parliament && c.Legislature == "") c.Legislature = "Parliament"; if (!c.Parliament) c.Elections = c.Elections && false; break;
                case "elections": c.Elections = On(); break;
                case "legislature": c.Legislature = val.Equals("none", StringComparison.OrdinalIgnoreCase) ? "" : val; if (c.Legislature == "") c.Parliament = false; break;
                case "abolish" when IsCreated(role) || c.Offices.Any(o => o.Title.Equals(val, StringComparison.OrdinalIgnoreCase)):
                    done.Add(RemoveOffice(g, n, val)); continue;
                case "abolish":
                    if (role == "head_of_state") throw new ActionException("the head of state cannot be abolished; change the government instead");
                    if (!Offices.Contains(role)) throw new ActionException($"unknown office '{val}'");
                    if (!c.Abolished.Contains(role)) c.Abolished.Add(role);
                    break;
                case "restore":
                    if (!Offices.Contains(role)) throw new ActionException($"unknown office '{val}'");
                    c.Abolished.Remove(role);
                    break;
                default:
                    if (!key.StartsWith("title:")) throw new ActionException($"unknown setting '{kv[0]}'");
                    var r = Role(key[6..]);
                    if (r != "head_of_state" && !Offices.Contains(r)) throw new ActionException($"unknown office '{key[6..]}'");
                    if (val.Length > 40) val = val[..40];
                    c.Titles[r] = val;
                    break;
            }
            done.Add(raw);
        }
        if (done.Count == 0) throw new ActionException("no changes given");
        var changes = Reconcile(g, n, before, rng);
        return $"{n.Name} changes its institutions ({string.Join("; ", done)}).{(changes.Count > 0 ? " " + string.Join(" ", changes) : "")}";
    }

    private static string Role(string s) => s.Trim().ToLowerInvariant().Replace(' ', '_') switch
    {
        "pm" or "prime_minister" or "premier" or "chancellor" or "government" => "head_of_government",
        "president" or "monarch" or "king" or "queen" or "leader" => "head_of_state",
        "foreign_minister" or "foreign_ministry" => "foreign",
        "finance_minister" or "treasury" => "finance",
        "defence_minister" or "defense" or "defense_minister" => "defence",
        "intelligence_chief" or "spy_chief" => "intelligence",
        "opposition_leader" => "opposition",
        var x => x,
    };

    private static Constitution Clone(Constitution c) => new()
    {
        Set = c.Set, Parliament = c.Parliament, Elections = c.Elections, Legislature = c.Legislature,
        Titles = new(c.Titles), Abolished = [.. c.Abolished],
        Offices = c.Offices.Select(o => new Office { Id = o.Id, Title = o.Title, Portfolio = o.Portfolio, Created = o.Created }).ToList(),
    };

    /// <summary>Applies the difference: dissolve or restore parliament, retire holders of abolished offices, fill restored ones, retitle.</summary>
    private static List<string> Reconcile(GameState g, Nation n, Constitution before, Random rng, bool cost = true)
    {
        var c = n.Constitution;
        var notes = new List<string>();
        var dp = n.Politics;
        if (!c.Parliament && dp.Parties.Count > 0)
        {
            dp.Dissolved = dp.Parties;
            dp.Parties = [];
            notes.Add(before.Parliament ? $"{(before.Legislature == "" ? "Parliament" : before.Legislature)} is dissolved." : "");
            if (cost && n.Code == g.PlayerNation && before.Parliament) { n.Stability = Math.Max(0, n.Stability - 4); dp.Approval = Math.Max(3, dp.Approval - 8); }
        }
        else if (c.Parliament && dp.Parties.Count == 0 && dp.NextElection != 0)
        {
            if (dp.Dissolved.Count > 0) { dp.Parties = dp.Dissolved; dp.Dissolved = []; }
            else Politics.SeedParties(n, rng);
            if (dp.NextElection <= g.Turn) dp.NextElection = g.Turn + 12;
            notes.Add($"A {c.Legislature} sits again.");
        }
        if (!c.Parliament && !c.Abolished.Contains("opposition")) c.Abolished.Add("opposition");
        if (c.Parliament && before.Abolished.Contains("opposition") && c.Abolished.Contains("opposition") && !before.Parliament) c.Abolished.Remove("opposition");

        foreach (var role in c.Abolished)
            if (Characters.Holder(g, n.Code, role) is { } holder)
            {
                Characters.Retire(g, holder, $"The office of {holder.Title} was abolished.");
                if (role != "opposition") notes.Add($"The office of {holder.Title} is abolished.");
            }
        // Retitle everyone in office; restored offices are filled by Characters.Ensure.
        foreach (var ch in g.Characters.Where(x => x.Nation == n.Code && x.Alive && x.Active && x.Role is "head_of_state" or "head_of_government" or "foreign" or "finance" or "defence" or "intelligence" or "opposition"))
            ch.Title = Characters.TitleFor(n, ch.Role);
        Characters.Ensure(g);
        if (n.Code == g.PlayerNation) Player.EnsureSeat(g);
        else if (Characters.Holder(g, n.Code, LeaderRole(n)) is { } leader) n.Leader = leader.Name;
        notes.RemoveAll(s => s == "");
        return notes;
    }
}
