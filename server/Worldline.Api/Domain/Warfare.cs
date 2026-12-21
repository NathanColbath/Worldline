namespace Worldline.Api.Domain;

/// <summary>A military base one nation keeps on another's soil (or a fortified hub on its own).</summary>
public sealed class Base
{
    public string Id { get; set; } = "";
    public string Owner { get; set; } = "";
    public string Host { get; set; } = "";
    public string Province { get; set; } = "";
    /// <summary>land | naval | air.</summary>
    public string Kind { get; set; } = "land";
    /// <summary>Paid by the owner to the host each month.</summary>
    public double Rent { get; set; }
    public int StartTurn { get; set; }
    /// <summary>offered (waiting for the player's answer) | active.</summary>
    public string Status { get; set; } = "active";
}

/// <summary>A named military operation: armies working toward one objective until it succeeds, fails or is called off.</summary>
public sealed class Operation
{
    public string Id { get; set; } = "";
    public string Owner { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>offensive | siege | landing | raid | defend | withdraw.</summary>
    public string Kind { get; set; } = "offensive";
    public List<string> Armies { get; set; } = [];
    public string Target { get; set; } = "";
    /// <summary>Where a raid returns to.</summary>
    public string Origin { get; set; } = "";
    public int StartTurn { get; set; }
    public int EndTurn { get; set; }
    /// <summary>active | succeeded | failed | cancelled.</summary>
    public string Status { get; set; } = "active";
    public string Progress { get; set; } = "";
    public double Odds { get; set; }
    public bool Looted { get; set; }
    public List<string> Log { get; set; } = [];
}

/// <summary>Bases, army stances, troops lent between nations and named operations.</summary>
public static class Warfare
{
    public static readonly string[] BaseKinds = ["land", "naval", "air"];
    /// <summary>"" = free (the high command or AI may move it), hold = garrison in place, defend = stay on home ground, raid = plunder enemy land.</summary>
    public static readonly string[] Stances = ["", "hold", "defend", "raid"];
    public static readonly string[] OperationKinds = ["offensive", "siege", "landing", "raid", "defend", "withdraw"];

    // ------------------------------------------------------------------ bases

    public static bool HasBase(this GameState g, string owner, string host) =>
        owner != host && g.Bases.Any(b => b.Status == "active" && b.Owner == owner && b.Host == host);

    public static Base? BaseAt(this GameState g, string owner, string province) =>
        g.Bases.FirstOrDefault(b => b.Status == "active" && b.Owner == owner && b.Province == province);

    public static string BaseLabel(GameState g, string kind) => g.IsMedieval()
        ? kind switch { "naval" => "harbour", "air" => "watch-fort", _ => "garrison" }
        : kind switch { "naval" => "naval base", "air" => "air base", _ => "army base" };

    private static double DefaultRent(GameState g, Nation host) =>
        Math.Round(Math.Max(g.IsMedieval() ? 0.0005 : 0.01, host.Gdp * 0.0001), g.IsMedieval() ? 4 : 3);

    private static double BuildCost(GameState g, string kind) =>
        g.IsMedieval() ? (kind == "naval" ? 0.04 : 0.025) : kind switch { "naval" => 2.5, "air" => 2.0, _ => 1.2 };

    /// <summary>Would an AI host let <paramref name="owner"/> build here?</summary>
    public static bool AcceptsBase(GameState g, string host, string owner)
    {
        if (g.AtWar(host, owner)) return false;
        var op = g.Opinion(host, owner);
        if (g.Allied(host, owner)) return op > -20;
        if (g.HasTreaty("military_access", owner, host)) return op > 15;
        return op > 40;
    }

    /// <summary>The best spot for a base the host did not pick: coastal for navies, developed, close to the owner.</summary>
    private static Province? PickSite(GameState g, string host, string owner, string kind)
    {
        var mine = g.Nations.TryGetValue(owner, out var o) && o.CapitalProvince != null && g.Provinces.TryGetValue(o.CapitalProvince, out var cap) ? cap : null;
        return g.ProvincesOf(host).Where(p => p.Controller == host && (kind != "naval" || p.Coastal) && g.BaseAt(owner, p.Id) == null)
            .OrderByDescending(p => p.Development + (p.Coastal ? 2 : 0) + p.Airbase + p.Shipyard
                - (mine == null ? 0 : Math.Sqrt(Math.Pow(p.Lat - mine.Lat, 2) + Math.Pow(p.Lon - mine.Lon, 2)) / 20))
            .FirstOrDefault();
    }

    /// <summary>Owner asks to build a base. <paramref name="granted"/> means the host already agreed (a signed deal or the host's own grant).</summary>
    public static string EstablishBase(GameState g, Nation owner, Nation host, Province? site, string kindText, double rent, bool granted)
    {
        var kind = BaseKinds.FirstOrDefault(k => kindText.Contains(k, StringComparison.OrdinalIgnoreCase))
            ?? (kindText.Contains("harbour", StringComparison.OrdinalIgnoreCase) || kindText.Contains("port", StringComparison.OrdinalIgnoreCase) ? "naval" : "land");
        site ??= PickSite(g, host.Code, owner.Code, kind) ?? throw new ActionException($"{host.Name} has no suitable site for a {BaseLabel(g, kind)}");
        if (site.Owner != host.Code || site.Controller != host.Code) throw new ActionException($"{site.Name} is not held by {host.Name}");
        if (kind == "naval" && !site.Coastal) throw new ActionException($"{site.Name} has no coast for a {BaseLabel(g, kind)}");
        if (g.BaseAt(owner.Code, site.Id) is { } have) throw new ActionException($"{owner.Name} already has a {BaseLabel(g, have.Kind)} at {site.Name}");
        if (g.AtWar(owner.Code, host.Code)) throw new ActionException($"{owner.Name} is at war with {host.Name}");
        var own = owner.Code == host.Code;
        if (own) rent = 0;
        else if (rent <= 0) rent = DefaultRent(g, host);
        var label = BaseLabel(g, kind);
        var b = new Base { Id = $"B{g.NextBaseId++}", Owner = owner.Code, Host = host.Code, Province = site.Id, Kind = kind, Rent = Math.Round(rent, g.IsMedieval() ? 4 : 3), StartTurn = g.Turn };

        if (!own && !granted)
        {
            if (host.Code == g.PlayerNation)
            {
                b.Status = "offered";
                g.Bases.Add(b);
                return $"{owner.Name} asks to open a {label} at {site.Name}, paying {Era.Money(g, b.Rent)} a month. Awaiting {host.Name}'s answer.";
            }
            if (!AcceptsBase(g, host.Code, owner.Code)) throw new ActionException($"{host.Name} refuses a {owner.Name} {label} on its soil");
        }
        Pay(owner, BuildCost(g, kind));
        if (kind == "air") site.Airbase = Math.Max(site.Airbase, 1);
        if (kind == "naval") site.Shipyard = Math.Max(site.Shipyard, 1);
        if (kind == "land") site.Depot = Math.Max(site.Depot, 1);
        g.Bases.Add(b);
        if (!own) g.AddOpinion(owner.Code, host.Code, 4);
        return own
            ? $"{owner.Name} fortifies a {label} at {site.Name}."
            : $"{owner.Name} opens {(label[0] is 'a' or 'e' or 'i' or 'o' or 'u' ? "an" : "a")} {label} at {site.Name}, {host.Name} ({Era.Money(g, b.Rent)} a month in rent).";
    }

    public static string CloseBase(GameState g, Nation actor, string key)
    {
        var b = g.Bases.FirstOrDefault(x => (x.Id == key || string.Equals(g.Provinces.GetValueOrDefault(x.Province)?.Name, key, StringComparison.OrdinalIgnoreCase))
                    && (x.Owner == actor.Code || x.Host == actor.Code))
            ?? throw new ActionException($"no base '{key}' involving {actor.Name}");
        return RemoveBase(g, b, evicted: b.Host == actor.Code && b.Owner != actor.Code);
    }

    private static string RemoveBase(GameState g, Base b, bool evicted)
    {
        g.Bases.Remove(b);
        var p = g.Provinces[b.Province];
        var owner = g.Nations[b.Owner];
        var host = g.Nations[b.Host];
        if (b.Status == "offered") return $"{host.Name} turns down {owner.Name}'s request for a base at {p.Name}.";
        if (evicted)
        {
            g.AddOpinion(owner.Code, host.Code, -15);
            // Troops stationed there with no other right to stay go home.
            foreach (var a in g.Armies.Where(a => a.Owner == owner.Code && g.Provinces[a.Province].Controller == host.Code && !g.CanEnter(owner.Code, host.Code)))
            { a.Target = owner.CapitalProvince; a.Stance = ""; a.OperationId = null; }
            return $"{host.Name} evicts {owner.Name} from its {BaseLabel(g, b.Kind)} at {p.Name}.";
        }
        return $"{owner.Name} closes its {BaseLabel(g, b.Kind)} at {p.Name}.";
    }

    /// <summary>The player's answer to a foreign request (a base or a concession).</summary>
    public static string Answer(GameState g, Nation actor, string id, bool accept)
    {
        if (g.Bases.FirstOrDefault(b => b.Id == id && b.Status == "offered" && b.Host == actor.Code) is { } b)
        {
            if (!accept) { g.AddOpinion(b.Owner, b.Host, -5); return RemoveBase(g, b, false); }
            g.Bases.Remove(b);
            g.NextBaseId--; // reuse the id
            return EstablishBase(g, g.Nations[b.Owner], actor, g.Provinces[b.Province], b.Kind, b.Rent, granted: true);
        }
        if (g.Concessions.FirstOrDefault(c => c.Id == id && c.Status == "offered" && c.Host == actor.Code) is { } c)
            return Concessions.Answer(g, c, accept);
        throw new ActionException($"no open request '{id}' for {actor.Name}");
    }

    // ------------------------------------------------------------------ stances, lending

    public static string SetStance(GameState g, Nation actor, string armyKey, string text)
    {
        var a = g.FindArmy(actor.Code, armyKey) ?? throw new ActionException($"{actor.Name} has no army '{armyKey}'");
        var t = text.Trim().ToLowerInvariant();
        var stance = t switch
        {
            "" or "free" or "none" or "normal" or "release" => "",
            _ when t.Contains("hold") || t.Contains("garrison") || t.Contains("station") => "hold",
            _ when t.Contains("defend") || t.Contains("guard") || t.Contains("border") => "defend",
            _ when t.Contains("raid") || t.Contains("chevauch") || t.Contains("plunder") => "raid",
            _ => throw new ActionException("stance must be hold, defend, raid or free"),
        };
        if (stance == "raid" && !g.Enemies(actor.Code).Any()) throw new ActionException($"{actor.Name} is not at war: there is nobody to raid");
        if (a.OperationId != null) EndOperation(g, a.OperationId, "cancelled", $"{a.Name} was given new orders.");
        a.Stance = stance;
        if (stance == "hold") { a.Target = null; a.Path.Clear(); }
        var here = g.Provinces[a.Province].Name;
        return stance switch
        {
            "hold" => $"{actor.Name} {a.Name} digs in to hold {here}.",
            "defend" => $"{actor.Name} {a.Name} will defend {actor.Name}'s own ground.",
            "raid" => $"{actor.Name} {a.Name} is sent to raid enemy country.",
            _ => $"{actor.Name} {a.Name} is released to the high command.",
        };
    }

    private static string ForceName(GameState g, Nation n) => g.IsMedieval() ? $"{n.Name}'s Free Company" : $"{n.Name} Expeditionary Force";

    /// <summary>Whether an AI nation takes another's troops under its command.</summary>
    private static bool AcceptsTroops(GameState g, string receiver, string lender) =>
        receiver == g.PlayerNation || (!g.AtWar(receiver, lender) && (g.Enemies(receiver).Any() || g.Opinion(receiver, lender) > 10));

    /// <summary>Hands a whole army to another nation's command. The lender keeps paying for it and can recall it.</summary>
    public static string LendArmy(GameState g, Nation lender, string armyKey, Nation receiver, bool granted)
    {
        var a = g.FindArmy(lender.Code, armyKey) ?? throw new ActionException($"{lender.Name} has no army '{armyKey}'");
        if (a.LentBy != null) throw new ActionException($"{a.Name} is itself on loan from {g.Nations[a.LentBy].Name}");
        if (receiver.Code == lender.Code) throw new ActionException("an army cannot be lent to its own nation");
        if (g.AtWar(lender.Code, receiver.Code)) throw new ActionException($"{lender.Name} is at war with {receiver.Name}");
        if (!granted && !AcceptsTroops(g, receiver.Code, lender.Code)) throw new ActionException($"{receiver.Name} declines {lender.Name}'s troops");
        if (a.OperationId != null) EndOperation(g, a.OperationId, "cancelled", $"{a.Name} was handed to {receiver.Name}.");
        Hand(g, a, lender, receiver);
        return $"{lender.Name} places {a.Name} ({a.Strength:0}k) under {receiver.Name}'s command at {g.Provinces[a.Province].Name}.";
    }

    /// <summary>
    /// Splits an army in two where it stands. Either moves the named formations (text = "1st Armoured, 3rd Infantry")
    /// or a share of every formation (amount = thousands of troops, default half).
    /// </summary>
    public static string Split(GameState g, Nation n, string armyKey, double amount, string? formations)
    {
        var a = g.FindArmy(n.Code, armyKey) ?? throw new ActionException($"{n.Name} has no army '{armyKey}'");
        if (a.Strength < 1) throw new ActionException($"{a.Name} is too small to split");
        if (a.Formations.Count == 0) Military.SeedFormations(a, n, new Random(g.Turn));
        var names = (formations ?? "").Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        List<Formation> moved;
        double amt;
        if (names.Length > 0)
        {
            var pick = a.Formations.Where(f => names.Any(x => x.Equals(f.Name, StringComparison.OrdinalIgnoreCase))).ToList();
            if (pick.Count == 0) throw new ActionException($"{a.Name} has no formation named {string.Join(" or ", names)}");
            if (pick.Count == a.Formations.Count) throw new ActionException("leave at least one formation behind (or just move the army)");
            var share = pick.Sum(f => f.Share);
            amt = Math.Round(a.Strength * share, 1);
            moved = pick.Select(f => new Formation { Name = f.Name, Type = f.Type, Share = f.Share / share, CommanderId = f.CommanderId }).ToList();
            foreach (var f in pick) a.Formations.Remove(f);
            var left = a.Formations.Sum(f => f.Share);
            foreach (var f in a.Formations) f.Share /= left;
        }
        else
        {
            amt = Math.Round(amount <= 0 ? a.Strength / 2 : amount, 1);
            if (amt < 0.5 || amt > a.Strength - 0.5) throw new ActionException($"split off between 0.5k and {a.Strength - 0.5:0.#}k from {a.Name}");
            // Same mix of formations in both halves.
            moved = a.Formations.Select(f => new Formation { Name = f.Name, Type = f.Type, Share = f.Share }).ToList();
        }
        if (amt < 0.5) throw new ActionException("those formations are too small to stand alone");
        a.Strength = Math.Round(a.Strength - amt, 1);
        var count = g.Armies.Count(x => x.Owner == n.Code);
        var p = g.Provinces[a.Province];
        var b = new Army
        {
            Id = $"A{g.NextArmyId++}", Owner = n.Code, Province = a.Province, Strength = amt,
            Name = g.IsMedieval() ? MedievalRules.HostName(g, n, p) : NextArmyName(g, n),
            Morale = a.Morale, Experience = a.Experience, Supply = a.Supply, SupplyState = a.SupplyState, Encircled = a.Encircled,
            LentBy = a.LentBy, Formations = moved,
        };
        g.Armies.Add(b);
        b.GroupId = a.GroupId;
        foreach (var f in b.Formations) OrderOfBattle.Rehome(g, f, b.Id);
        Characters.Ensure(g); // the new army gets a general
        return $"{n.Name} splits {a.Name}: {b.Name} ({amt:0.#}k) forms at {p.Name}, {a.Strength:0.#}k stay with {a.Name}.";
    }

    private static string NextArmyName(GameState g, Nation n)
    {
        for (var i = 1; ; i++)
        {
            var name = $"{World.Ordinal(i)} Army";
            if (!g.Armies.Any(x => x.Owner == n.Code && x.Name == name)) return name;
        }
    }

    /// <summary>Merges army <paramref name="otherKey"/> into <paramref name="armyKey"/>; both must stand in the same province.</summary>
    public static string Merge(GameState g, Nation n, string armyKey, string otherKey)
    {
        var a = g.FindArmy(n.Code, armyKey) ?? throw new ActionException($"{n.Name} has no army '{armyKey}'");
        var b = g.FindArmy(n.Code, otherKey) ?? throw new ActionException($"{n.Name} has no army '{otherKey}'");
        if (a == b) throw new ActionException("an army cannot merge with itself");
        if (a.Province != b.Province) throw new ActionException($"{a.Name} and {b.Name} must stand in the same province to merge");
        if (a.LentBy != b.LentBy) throw new ActionException("troops lent by another nation cannot merge with a different command");
        var total = a.Strength + b.Strength;
        if (total <= 0) total = 1;
        double W(double x, double y) => (x * a.Strength + y * b.Strength) / total;
        a.Morale = W(a.Morale, b.Morale);
        a.Experience = W(a.Experience, b.Experience);
        a.Supply = W(a.Supply, b.Supply);
        foreach (var f in a.Formations) f.Share = f.Share * a.Strength / total;
        foreach (var f in b.Formations)
        {
            var same = a.Formations.FirstOrDefault(x => x.Name == f.Name && x.Type == f.Type);
            if (same != null) same.Share += f.Share * b.Strength / total;
            else { a.Formations.Add(new Formation { Name = f.Name, Type = f.Type, Share = f.Share * b.Strength / total, CommanderId = f.CommanderId }); OrderOfBattle.Rehome(g, f, a.Id); }
        }
        a.Strength = Math.Round(a.Strength + b.Strength, 1);
        Military.Normalize(a);
        if (b.OperationId != null && g.Operations.FirstOrDefault(o => o.Id == b.OperationId) is { } op) op.Armies.Remove(b.Id);
        if (b.CommanderId != null && g.Characters.FirstOrDefault(c => c.Id == b.CommanderId) is { } gen) gen.ArmyId = null;
        g.Armies.Remove(b);
        return $"{n.Name} merges {b.Name} into {a.Name} at {g.Provinces[a.Province].Name} ({a.Strength:0.#}k).";
    }

    /// <summary>Sends a detachment of <paramref name="amount"/>k men to fight for another nation. They arrive at the receiver's province (its capital by default).</summary>
    public static string SendTroops(GameState g, Nation lender, Nation receiver, double amount, string? provinceKey, bool granted)
    {
        if (receiver.Code == lender.Code) throw new ActionException("troops cannot be sent to their own nation");
        if (g.AtWar(lender.Code, receiver.Code)) throw new ActionException($"{lender.Name} is at war with {receiver.Name}");
        if (!granted && !AcceptsTroops(g, receiver.Code, lender.Code)) throw new ActionException($"{receiver.Name} declines {lender.Name}'s troops");
        var pool = g.Armies.Where(a => a.Owner == lender.Code && a.LentBy == null && a.OperationId == null).OrderByDescending(a => a.Strength).FirstOrDefault()
            ?? throw new ActionException($"{lender.Name} has no army free to send");
        var amt = Math.Round(Math.Clamp(amount <= 0 ? pool.Strength * 0.25 : amount, 0.5, pool.Strength * 0.6), 1);
        if (amt < 0.5) throw new ActionException($"{lender.Name}'s armies are too small to spare men");
        var dest = (provinceKey != null ? g.FindProvince(provinceKey) : null) ?? (receiver.CapitalProvince != null ? g.Provinces[receiver.CapitalProvince] : null)
            ?? g.ProvincesOf(receiver.Code).FirstOrDefault() ?? throw new ActionException($"{receiver.Name} holds no land");
        if (dest.Controller != receiver.Code && !g.Allied(dest.Controller, receiver.Code)) dest = g.Provinces[receiver.CapitalProvince ?? dest.Id];

        pool.Strength = Math.Round(pool.Strength - amt, 1);
        var force = new Army
        {
            Id = $"A{g.NextArmyId++}", Name = ForceName(g, lender), Owner = lender.Code, Province = dest.Id, Strength = amt,
            Morale = Math.Max(0.6, pool.Morale - 0.1), Experience = pool.Experience, Supply = 1,
            Formations = pool.Formations.Select(f => new Formation { Name = f.Name, Type = f.Type, Share = f.Share }).ToList(),
        };
        if (force.Formations.Count == 0) Military.SeedFormations(force, lender, new Random(g.Turn));
        g.Armies.Add(force);
        if (pool.Strength < 0.5) g.Armies.Remove(pool);
        Hand(g, force, lender, receiver);
        return $"{lender.Name} sends {amt:0.#}k troops ({force.Name}) to {receiver.Name}; they arrive at {dest.Name} under {receiver.Name}'s command.";
    }

    private static void Hand(GameState g, Army a, Nation lender, Nation receiver)
    {
        a.LentBy = lender.Code;
        a.Owner = receiver.Code;
        a.Target = null; a.Path.Clear(); a.Stance = ""; a.OperationId = null;
        g.AddOpinion(lender.Code, receiver.Code, 8);
        foreach (var e in g.Enemies(receiver.Code)) g.AddOpinion(lender.Code, e, -10);
    }

    /// <summary>The lender recalls its troops, or the receiver sends them home.</summary>
    public static string Recall(GameState g, Nation actor, string armyKey)
    {
        var a = g.Armies.FirstOrDefault(x => x.LentBy != null && (x.LentBy == actor.Code || x.Owner == actor.Code)
                    && (x.Id == armyKey || string.Equals(x.Name, armyKey, StringComparison.OrdinalIgnoreCase)))
            ?? throw new ActionException($"no lent army '{armyKey}' involving {actor.Name}");
        var lender = g.Nations[a.LentBy!];
        var receiver = g.Nations[a.Owner];
        if (a.OperationId != null) EndOperation(g, a.OperationId, "cancelled", $"{a.Name} was recalled.");
        ReturnHome(g, a);
        if (actor.Code == lender.Code)
        {
            g.AddOpinion(lender.Code, receiver.Code, g.Enemies(receiver.Code).Any() ? -10 : -3);
            return $"{lender.Name} recalls {a.Name} from {receiver.Name}.";
        }
        return $"{receiver.Name} sends {a.Name} home to {lender.Name} with thanks.";
    }

    private static void ReturnHome(GameState g, Army a)
    {
        var lender = a.LentBy!;
        a.Owner = lender;
        a.LentBy = null;
        a.Stance = ""; a.OperationId = null; a.Path.Clear();
        a.Target = g.Nations.TryGetValue(lender, out var n) ? n.CapitalProvince : null;
        // Stranded in land it may no longer enter: shipped home.
        if (a.Target != null && Engine.FindPath(g, a.Province, a.Target, lender).Count == 0) { a.Province = a.Target; a.Target = null; }
    }

    /// <summary>Monthly troop strength a nation pays for: its own armies and those it has lent out.</summary>
    public static double PaidStrength(this GameState g, string code) =>
        g.Armies.Where(a => (a.LentBy ?? a.Owner) == code).Sum(a => a.Strength);

    private static void Pay(Nation n, double cost)
    {
        n.Treasury -= cost;
        if (n.Treasury < 0) { n.Debt -= n.Treasury; n.Treasury = 0; }
    }

    // ------------------------------------------------------------------ operations

    private static readonly string[] OpFirst = ["Iron", "Northern", "Silent", "Red", "Granite", "Thunder", "Winter", "Crimson", "Steel", "Black", "Eagle", "Storm", "Burning", "Hidden", "Long"];
    private static readonly string[] OpSecond = ["Gate", "Hammer", "Lance", "Tide", "Anvil", "Spear", "Shield", "Harvest", "Arrow", "Wolf", "Dawn", "Fist", "Horizon", "Bridge", "Crown"];

    private static string OpName(GameState g, string kind, Province target, Random rng)
    {
        if (g.IsMedieval())
            return kind switch
            {
                "raid" => $"The {target.Name} chevauchée",
                "siege" => $"The siege of {target.Name}",
                "defend" => $"The defence of {target.Name}",
                "withdraw" => $"The march back to {target.Name}",
                "landing" => $"The {target.Name} crossing",
                _ => $"The {target.Name} campaign",
            };
        return $"Operation {OpFirst[rng.Next(OpFirst.Length)]} {OpSecond[rng.Next(OpSecond.Length)]}";
    }

    public static string Launch(GameState g, Nation owner, string armyKeys, Province target, string text, Random rng)
    {
        var t = text.Trim().ToLowerInvariant();
        var kind = OperationKinds.FirstOrDefault(k => t.StartsWith(k)) ?? (t.Contains("chevauch") || t.Contains("plunder") ? "raid" : t.Contains("retreat") ? "withdraw" : "offensive");
        var name = text.Contains(':') ? text[(text.IndexOf(':') + 1)..].Trim() : "";

        var armies = armyKeys.Split(',', ';').Select(k => k.Trim()).Where(k => k != "")
            .Select(k => g.FindArmy(owner.Code, k) ?? throw new ActionException($"{owner.Name} has no army '{k}'")).Distinct().ToList();
        if (armies.Count == 0) throw new ActionException("an operation needs at least one army (army = id or several ids separated by commas)");

        var hostile = g.AtWar(owner.Code, target.Controller) || (target.Owner == owner.Code && target.Controller != owner.Code);
        var friendly = target.Controller == owner.Code || g.Allied(owner.Code, target.Controller) || g.HasBase(owner.Code, target.Controller);
        if (kind is "offensive" or "siege" or "landing" or "raid" && !hostile)
            throw new ActionException($"{target.Name} is not enemy-held: declare war on {g.Nations[target.Controller].Name} first");
        if (kind is "defend" or "withdraw" && !friendly)
            throw new ActionException($"{target.Name} is not held by {owner.Name} or a friend");
        var reachable = armies.Where(a => a.Province == target.Id || Engine.FindPath(g, a.Province, target.Id, owner.Code).Count > 0).ToList();
        if (reachable.Count == 0) throw new ActionException($"no army has a route to {target.Name}");

        foreach (var a in armies.Where(a => a.OperationId != null).ToList()) EndOperation(g, a.OperationId!, "cancelled", $"{a.Name} was reassigned.");
        var plan = Planner.Plan(g, owner.Code, reachable.Select(a => a.Id).ToList(), target);
        var op = new Operation
        {
            Id = $"O{g.NextOperationId++}", Owner = owner.Code, Kind = kind, Target = target.Id, Origin = reachable[0].Province,
            Name = name != "" ? name : OpName(g, kind, target, rng), Armies = reachable.Select(a => a.Id).ToList(), StartTurn = g.Turn,
            Odds = Math.Round(plan.Odds, 2), Progress = "Forces moving out.",
        };
        op.Log.Add($"{g.DateLabel}: launched with {reachable.Count} {(reachable.Count == 1 ? "army" : "armies")} ({reachable.Sum(a => a.Strength):0}k).");
        foreach (var a in reachable) { a.OperationId = op.Id; a.Stance = kind == "defend" ? "hold" : ""; a.Target = a.Province == target.Id ? null : target.Id; }
        g.Operations.Add(op);
        var left = armies.Count - reachable.Count;
        return $"{owner.Name} launches {op.Name}: {KindVerb(kind)} {target.Name} with {reachable.Sum(a => a.Strength):0}k troops (odds {op.Odds:P0}).{(left > 0 ? $" {left} army(ies) had no route and stay behind." : "")}";
    }

    private static string KindVerb(string kind) => kind switch
    {
        "siege" => "besiege", "landing" => "land at", "raid" => "raid", "defend" => "hold", "withdraw" => "fall back to", _ => "take",
    };

    public static string Cancel(GameState g, Nation owner, string key)
    {
        var op = g.Operations.FirstOrDefault(o => o.Status == "active" && o.Owner == owner.Code && (o.Id == key || string.Equals(o.Name, key, StringComparison.OrdinalIgnoreCase)))
            ?? throw new ActionException($"{owner.Name} has no active operation '{key}'");
        EndOperation(g, op.Id, "cancelled", "Called off by command.");
        return $"{owner.Name} calls off {op.Name}.";
    }

    private static void EndOperation(GameState g, string id, string status, string note)
    {
        var op = g.Operations.FirstOrDefault(o => o.Id == id);
        if (op == null || op.Status != "active") return;
        op.Status = status;
        op.EndTurn = g.Turn;
        op.Progress = note;
        op.Log.Add($"{g.DateLabel}: {note}");
        foreach (var a in g.Armies.Where(a => a.OperationId == id)) a.OperationId = null;
    }

    /// <summary>Monthly: steers armies in operations and raids, and reports progress. Runs before movement.</summary>
    public static void RunOperations(GameState g, TurnReport report, Random rng)
    {
        foreach (var op in g.Operations.Where(o => o.Status == "active").ToList())
        {
            if (!g.Nations.TryGetValue(op.Owner, out var owner) || !owner.Alive) { EndOperation(g, op.Id, "failed", "The nation fell."); continue; }
            var armies = g.Armies.Where(a => a.OperationId == op.Id && a.Owner == op.Owner).ToList();
            var target = g.Provinces[op.Target];
            var months = g.Turn - op.StartTurn;
            string? end = null, status = null;
            if (armies.Count == 0) { end = "Every army in it was destroyed, lent away or withdrawn."; status = "failed"; }
            else switch (op.Kind)
            {
                case "offensive": case "siege": case "landing":
                    if (target.Controller == op.Owner || (target.Owner != op.Owner && g.Allied(op.Owner, target.Controller)))
                    { end = $"{target.Name} is taken."; status = "succeeded"; foreach (var a in armies) a.Stance = "hold"; }
                    else if (!g.AtWar(op.Owner, target.Controller)) { end = "The war there is over."; status = "cancelled"; }
                    else if (months > 12) { end = $"Bogged down before {target.Name} after a year."; status = "failed"; }
                    else
                    {
                        foreach (var a in armies.Where(a => a.Province != target.Id)) a.Target = target.Id;
                        var at = armies.Count(a => a.Province == target.Id);
                        op.Progress = target.SiegeBy == op.Owner
                            ? $"Siege of {target.Name}: {target.SiegeProgress}/{target.Fort} months."
                            : at > 0 ? $"{at} of {armies.Count} armies at {target.Name}." : $"{armies.Sum(a => a.Strength):0}k troops advancing on {target.Name}.";
                    }
                    break;
                case "raid":
                    if (!op.Looted)
                    {
                        var there = armies.Where(a => a.Province == target.Id || (g.Provinces[a.Province].Neighbors.Contains(target.Id) && g.AtWar(op.Owner, g.Provinces[a.Province].Controller))).ToList();
                        if (there.Count > 0)
                        {
                            var take = Loot(g, owner, target, there.Sum(a => a.Strength), report);
                            foreach (var nb in target.Neighbors.Select(id => g.Provinces[id]).Where(p => g.AtWar(op.Owner, p.Controller)).Take(2))
                                take += Loot(g, owner, nb, there.Sum(a => a.Strength) * 0.5, report);
                            op.Looted = true;
                            op.Progress = $"Plundered {target.Name} and the country around it for {Era.Money(g, take)}; heading home.";
                            op.Log.Add($"{g.DateLabel}: {op.Progress}");
                            foreach (var a in armies) a.Target = op.Origin;
                        }
                        else if (months > 6) { end = $"Never reached {target.Name}."; status = "failed"; }
                        else { foreach (var a in armies) a.Target = target.Id; op.Progress = $"Riding for {target.Name}."; }
                    }
                    else if (armies.All(a => g.Provinces[a.Province].Controller == op.Owner || g.Allied(op.Owner, g.Provinces[a.Province].Controller)))
                    { end = "The raiders are home with their spoils."; status = "succeeded"; }
                    else { foreach (var a in armies) a.Target = op.Origin; op.Progress = "Returning with the spoils."; }
                    break;
                case "defend":
                    foreach (var a in armies) { if (a.Province != target.Id) a.Target = target.Id; else a.Stance = "hold"; }
                    op.Progress = target.Controller != op.Owner && !g.Allied(op.Owner, target.Controller)
                        ? $"{target.Name} has fallen; retaking it." : $"{armies.Count(a => a.Province == target.Id)} of {armies.Count} armies holding {target.Name}.";
                    if (target.Controller != op.Owner && g.AtWar(op.Owner, target.Controller)) foreach (var a in armies) a.Stance = "";
                    break;
                case "withdraw":
                    if (armies.All(a => a.Province == target.Id)) { end = $"All forces are back at {target.Name}."; status = "succeeded"; }
                    else
                    {
                        foreach (var a in armies.Where(a => a.Province != target.Id)) { a.Target = target.Id; a.Morale = Math.Min(1, a.Morale + 0.05); }
                        op.Progress = $"Falling back on {target.Name}.";
                    }
                    break;
            }
            if (end != null) EndOperation(g, op.Id, status!, end);
            var line = $"{op.Name}: {(end ?? op.Progress)}";
            if (op.Owner == g.PlayerNation) report.Battles.Add(line);
            else if (status == "succeeded" && op.Kind is "offensive" or "siege" or "landing" or "raid" && (owner.Gdp > 150 || g.IsMedieval()))
                report.Events.Add(new WorldEvent
                {
                    Kind = "battle", Title = $"{owner.Name}: {op.Name} succeeds", Description = end!, Province = target.Id, Location = target.Id,
                    Nations = [owner.Code, target.Owner], Source = "world", Day = rng.Next(5, 28),
                });
        }
        // Keep finished operations a year for the record.
        g.Operations.RemoveAll(o => o.Status != "active" && g.Turn - o.EndTurn > 12);
    }

    /// <summary>Plunders a province: devastation and unrest for the victim, coin for the raider.</summary>
    public static double Loot(GameState g, Nation raider, Province p, double strength, TurnReport report)
    {
        var victim = g.Nations.GetValueOrDefault(p.Owner);
        var take = p.Gdp / 12 * 0.2 * Math.Min(1, strength / (g.IsMedieval() ? 6 : 30));
        if (victim != null) { var paid = Math.Min(victim.Treasury, take * 0.5); victim.Treasury -= paid; victim.Stability = Math.Max(0, victim.Stability - 0.5); }
        raider.Treasury += take;
        p.Devastation = Math.Min(100, p.Devastation + 12);
        p.Unrest = Math.Min(100, p.Unrest + 6);
        report.Battles.Add($"{raider.Name}'s raiders plunder {p.Name}, carrying off {Era.Money(g, take)}.");
        return take;
    }

    /// <summary>Monthly: armies on raid stance pick the richest nearby enemy country, loot it, and turn for home when supply runs low.</summary>
    public static void RunStances(GameState g, TurnReport report)
    {
        foreach (var a in g.Armies.Where(a => a.Stance == "raid" && a.OperationId == null).ToList())
        {
            var n = g.Nations[a.Owner];
            var here = g.Provinces[a.Province];
            if (!g.Enemies(a.Owner).Any()) { a.Stance = ""; a.Target = n.CapitalProvince; continue; }
            if (g.AtWar(a.Owner, here.Controller) && here.Devastation < 60) Loot(g, n, here, a.Strength, report);
            if (a.Supply < 0.4)
            {
                var back = Engine.Distances(g, a.Province, a.Owner, 6);
                a.Target = back.Keys.Where(id => g.Provinces[id].Controller == a.Owner).OrderBy(id => back[id]).FirstOrDefault() ?? n.CapitalProvince;
                continue;
            }
            a.Target = here.Neighbors.Concat([here.Id]).Select(id => g.Provinces[id])
                .Where(p => g.AtWar(a.Owner, p.Controller) && p.Devastation < 60)
                .OrderByDescending(p => p.Gdp - g.Armies.Where(x => x.Province == p.Id && g.AtWar(x.Owner, a.Owner)).Sum(x => x.Strength) * 2)
                .Select(p => p.Id).FirstOrDefault(id => id != a.Province) ?? a.Target;
        }
    }

    /// <summary>Monthly upkeep of bases and lent armies: rent, sites lost to conquest, troops caught on the wrong side of a new war.</summary>
    public static void Upkeep(GameState g, TurnReport report)
    {
        foreach (var b in g.Bases.ToList())
        {
            if (!g.Nations.TryGetValue(b.Owner, out var owner) || !g.Nations.TryGetValue(b.Host, out var host) || !owner.Alive || !host.Alive)
            { g.Bases.Remove(b); continue; }
            if (b.Status != "active") { if (g.Turn - b.StartTurn > 3) g.Bases.Remove(b); continue; } // unanswered requests lapse
            var p = g.Provinces[b.Province];
            if (p.Owner != b.Host)
            {
                g.Bases.Remove(b);
                if (b.Owner == g.PlayerNation || b.Host == g.PlayerNation)
                    report.Battles.Add($"{owner.Name}'s {BaseLabel(g, b.Kind)} at {p.Name} is lost: the province changed hands.");
                continue;
            }
            if (g.AtWar(b.Owner, b.Host))
            {
                g.Bases.Remove(b);
                report.Events.Add(new WorldEvent
                {
                    Kind = "military", Title = $"{host.Name} seizes {owner.Name}'s {BaseLabel(g, b.Kind)} at {p.Name}",
                    Description = $"With war declared, {host.Name}'s forces stormed the gates and took the base and its stores.",
                    Province = p.Id, Location = p.Id, Nations = [owner.Code, host.Code], Source = "world", Day = 3,
                });
                continue;
            }
            if (b.Rent > 0)
            {
                Pay(owner, b.Rent);
                host.Treasury += b.Rent;
            }
        }
        foreach (var a in g.Armies.Where(a => a.LentBy != null).ToList())
        {
            if (!g.Nations.TryGetValue(a.LentBy!, out var lender) || !lender.Alive) { a.LentBy = null; continue; }
            if (g.AtWar(a.LentBy!, a.Owner))
            {
                var receiver = g.Nations[a.Owner];
                ReturnHome(g, a);
                a.Morale = 0.4;
                a.Strength = Math.Round(a.Strength * 0.7, 1);
                report.Events.Add(new WorldEvent
                {
                    Kind = "military", Title = $"{lender.Name}'s troops in {receiver.Name} are disarmed",
                    Description = $"The war between them caught {a.Name} on the wrong side of the line; what was left of it was marched to the border and sent home.",
                    Nations = [lender.Code, receiver.Code], Source = "world", Day = 4,
                });
            }
        }
    }

    // ------------------------------------------------------------------ AI

    /// <summary>Should the army planner leave this army alone?</summary>
    public static bool Committed(Army a) => a.OperationId != null || a.Stance is "hold" or "raid";

    /// <summary>A short line for the game master digest.</summary>
    public static string Digest(GameState g)
    {
        var p = g.PlayerNation;
        var parts = new List<string>();
        var bases = g.Bases.Where(b => b.Status == "active" && b.Owner != b.Host).ToList();
        var mine = bases.Where(b => b.Owner == p).Select(b => $"{BaseLabel(g, b.Kind)} at {g.Provinces[b.Province].Name} ({g.Nations[b.Host].Name})").ToList();
        var hosted = bases.Where(b => b.Host == p).Select(b => $"{g.Nations[b.Owner].Name} {BaseLabel(g, b.Kind)} at {g.Provinces[b.Province].Name}").ToList();
        if (mine.Count > 0) parts.Add("Player bases abroad: " + string.Join("; ", mine));
        if (hosted.Count > 0) parts.Add("Foreign bases on player soil: " + string.Join("; ", hosted));
        var lent = g.Armies.Where(a => a.LentBy == p).Select(a => $"{a.Name} {a.Strength:0}k serving {g.Nations[a.Owner].Name}").ToList();
        var got = g.Armies.Where(a => a.Owner == p && a.LentBy != null).Select(a => $"{a.Name} {a.Strength:0}k from {g.Nations[a.LentBy!].Name}").ToList();
        if (lent.Count > 0) parts.Add("Player troops lent out: " + string.Join("; ", lent));
        if (got.Count > 0) parts.Add("Foreign troops under player command: " + string.Join("; ", got));
        var ops = g.Operations.Where(o => o.Status == "active").OrderByDescending(o => o.Owner == p).Take(10)
            .Select(o => $"{g.Nations[o.Owner].Name} {o.Name} ({o.Kind} {g.Provinces[o.Target].Name}: {o.Progress})").ToList();
        if (ops.Count > 0) parts.Add("Operations under way: " + string.Join("; ", ops));
        var big = bases.Where(b => b.Owner != p && b.Host != p).GroupBy(b => b.Owner).OrderByDescending(x => x.Count()).Take(4)
            .Select(x => $"{g.Nations[x.Key].Name} {x.Count()} in {string.Join("/", x.Select(b => g.Nations[b.Host].Name).Distinct().Take(4))}").ToList();
        if (big.Count > 0) parts.Add("Foreign basing networks: " + string.Join("; ", big));
        return string.Join("\n", parts);
    }
}
