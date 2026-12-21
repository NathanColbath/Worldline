namespace Worldline.Api.Domain;

/// <summary>An army group (a front): several armies under one senior commander.</summary>
public sealed class ArmyGroup
{
    public string Id { get; set; } = "";
    public string Owner { get; set; } = "";
    public string Name { get; set; } = "";
    public string? CommanderId { get; set; }
    public int Created { get; set; }
}

/// <summary>
/// Ranks and the chain of command: high command, army groups, armies and their formations, each with a commander
/// whose rank must be senior enough for the post. Group and division commanders add a little to an army's fighting power.
/// Division commanders are kept for the player's nation only (they would swell every prompt otherwise).
/// </summary>
public static class OrderOfBattle
{
    public static readonly string[] LandRanks = ["", "Colonel", "Brigadier General", "Major General", "Lieutenant General", "General", "Field Marshal"];
    public static readonly string[] NavalRanks = ["", "Captain", "Commodore", "Rear Admiral", "Vice Admiral", "Admiral", "Fleet Admiral"];
    public static readonly string[] MedievalRanks = ["", "Knight", "Knight Banneret", "Captain", "Marshal", "Lord Marshal", "Constable"];
    public const int ArmyRank = 4, GroupRank = 5, TopRank = 6, MaxTopRank = 2;

    public static bool IsOfficer(Character c) => c.Role is "general" or "chief_of_staff" or "admiral";
    public static bool Naval(Character c) => c.Role == "admiral";

    public static string RankName(GameState g, Character c, int? rank = null)
    {
        var r = Math.Clamp(rank ?? c.Rank, 0, TopRank);
        return g.IsMedieval() ? MedievalRanks[r] : Naval(c) ? NavalRanks[r] : LandRanks[r];
    }

    /// <summary>Lowest rank that may command a formation: a colonel takes a brigade or wing, a division needs a brigadier.</summary>
    public static int Required(string formation) =>
        formation.Contains("Division", StringComparison.OrdinalIgnoreCase) || formation.Contains("Corps", StringComparison.OrdinalIgnoreCase) ? 2 : 1;

    public static string DivPost(string armyId, string formation) => $"div:{armyId}:{formation}";
    public static string GroupPost(string groupId) => $"grp:{groupId}";

    public static ArmyGroup? FindGroup(GameState g, string owner, string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;
        key = key.Trim();
        return g.ArmyGroups.FirstOrDefault(x => x.Owner == owner && (x.Id.Equals(key, StringComparison.OrdinalIgnoreCase) || x.Name.Equals(key, StringComparison.OrdinalIgnoreCase)));
    }

    private static Character? Live(GameState g, string? id) => id == null ? null : g.Characters.FirstOrDefault(c => c.Id == id && c.Alive && c.Active);

    /// <summary>Starting rank from the post and skill.</summary>
    private static int SeedRank(GameState g, Character c)
    {
        if (c.Role is "chief_of_staff") return c.Skill >= 7 ? 6 : 5;
        if (c.Role is "admiral") return c.Skill >= 7 ? 6 : 5;
        if (c.Post?.StartsWith("grp:") == true) return 5;
        if (c.Post?.StartsWith("div:") == true) return Math.Min(3, Required(c.Post) + (c.Skill >= 7 ? 1 : 0));
        if (g.Armies.Any(a => a.CommanderId == c.Id)) return c.Skill >= 7 ? 5 : 4;
        return 3;
    }

    /// <summary>
    /// Heals the chain of command (posts left by splits, merges, deaths and lent armies), gives everyone a rank,
    /// fills vacant posts in the player's forces, and organises big computer-run armies into groups.
    /// </summary>
    public static void Ensure(GameState g, Random rng)
    {
        g.ArmyGroups.RemoveAll(x => !g.Nations.TryGetValue(x.Owner, out var n) || !n.Alive);
        var groups = g.ArmyGroups.ToDictionary(x => x.Id);
        foreach (var a in g.Armies)
            if (a.GroupId != null && (!groups.TryGetValue(a.GroupId, out var grp) || grp.Owner != a.Owner)) a.GroupId = null;

        // Valid posts: the record on the unit must match the record on the person.
        var valid = new HashSet<string>();
        foreach (var grp in g.ArmyGroups)
        {
            var c = Live(g, grp.CommanderId);
            if (c == null || c.Nation != grp.Owner || c.Post != GroupPost(grp.Id)) grp.CommanderId = null;
            else valid.Add(c.Id);
        }
        foreach (var a in g.Armies)
            foreach (var f in a.Formations)
            {
                if (f.CommanderId == null) continue;
                var c = Live(g, f.CommanderId);
                if (c == null || c.Post != DivPost(a.Id, f.Name) || valid.Contains(c.Id)) f.CommanderId = null;
                else valid.Add(c.Id);
            }
        foreach (var c in g.Characters.Where(c => c.Post != null && !valid.Contains(c.Id))) c.Post = null;

        // Computer-run nations with four or more armies keep them in an army group.
        foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Code != g.PlayerNation))
        {
            var mine = g.Armies.Where(a => a.Owner == n.Code && a.LentBy == null).ToList();
            var first = g.ArmyGroups.FirstOrDefault(x => x.Owner == n.Code);
            if (first == null && mine.Count >= 4) first = NewGroup(g, n, null);
            if (first != null) foreach (var a in mine.Where(a => a.GroupId == null)) a.GroupId = first.Id;
        }

        // Vacant group commands; division commands only in the player's own forces.
        foreach (var grp in g.ArmyGroups.Where(x => x.CommanderId == null))
        {
            var n = g.Nations[grp.Owner];
            var c = Characters.Create(g, n, "general", rng);
            c.Post = GroupPost(grp.Id); c.Rank = GroupRank;
            grp.CommanderId = c.Id;
            Characters.Remember(g, c, $"Given command of the {grp.Name}.");
        }
        foreach (var a in g.Armies.Where(a => (a.LentBy ?? a.Owner) == g.PlayerNation && g.Nations.ContainsKey(a.LentBy ?? a.Owner)))
        {
            var n = g.Nations[a.LentBy ?? a.Owner];
            foreach (var f in a.Formations.Where(f => f.CommanderId == null))
            {
                var c = Characters.Create(g, n, "general", rng);
                c.Post = DivPost(a.Id, f.Name);
                c.Rank = Math.Min(3, Required(f.Name) + (c.Skill >= 7 ? 1 : 0));
                f.CommanderId = c.Id;
            }
        }

        foreach (var c in g.Characters.Where(c => c.Alive && c.Rank == 0 && IsOfficer(c))) c.Rank = SeedRank(g, c);
        // A general's title is their rank.
        foreach (var c in g.Characters.Where(c => c.Alive && c.Active && c.Role == "general" && c.Rank > 0)) c.Title = RankName(g, c);
        // Computer-run nations never leave someone in a post above their rank.
        foreach (var a in g.Armies.Where(a => a.Owner != g.PlayerNation && a.CommanderId != null))
            if (Live(g, a.CommanderId) is { } c && c.Rank < ArmyRank) c.Rank = ArmyRank;
    }

    private static ArmyGroup NewGroup(GameState g, Nation n, string? name)
    {
        var count = g.ArmyGroups.Count(x => x.Owner == n.Code);
        var id = $"G{g.ArmyGroups.Count + 1}";
        while (g.ArmyGroups.Any(x => x.Id == id)) id = $"G{int.Parse(id[1..]) + 1}";
        var grp = new ArmyGroup
        {
            Id = id, Owner = n.Code, Created = g.Turn,
            Name = string.IsNullOrWhiteSpace(name) ? (g.IsMedieval() ? $"{World.Ordinal(count + 1)} Battle" : $"{World.Ordinal(count + 1)} Army Group") : name.Trim()[..Math.Min(50, name.Trim().Length)],
        };
        g.ArmyGroups.Add(grp);
        return grp;
    }

    /// <summary>Fighting power from the chain of command above and below the army commander.</summary>
    public static double Bonus(GameState g, Army a)
    {
        var b = 1.0;
        if (a.GroupId != null && g.ArmyGroups.FirstOrDefault(x => x.Id == a.GroupId) is { CommanderId: { } gid } && Live(g, gid) is { } gc)
            b += (gc.Skill - 5) * 0.015 + (gc.Traits.Contains("Brilliant strategist") ? 0.03 : 0);
        double share = 0, skill = 0;
        foreach (var f in a.Formations)
            if (f.CommanderId != null && Live(g, f.CommanderId) is { } fc) { share += f.Share; skill += f.Share * fc.Skill; }
        if (share > 0) b += (skill / share - 5) * 0.02 * share;
        return Math.Clamp(b, 0.85, 1.2);
    }

    /// <summary>Moves a formation's commander along with it to another army.</summary>
    public static void Rehome(GameState g, Formation f, string armyId)
    {
        if (f.CommanderId != null && g.Characters.FirstOrDefault(c => c.Id == f.CommanderId) is { } c) c.Post = DivPost(armyId, f.Name);
    }

    // ---- Orders ----

    public static string Promote(GameState g, Nation n, string who, string how)
    {
        var c = Characters.Find(g, who) ?? throw new ActionException($"unknown officer '{who}'");
        if (c.Nation != n.Code || !c.Alive || !c.Active) throw new ActionException($"{c.Name} does not serve {n.Name}");
        if (!IsOfficer(c)) throw new ActionException($"{c.Name} is not a military officer");
        if (c.Rank == 0) c.Rank = SeedRank(g, c);
        var h = how.Trim().ToLowerInvariant();
        var to = h is "" or "up" or "promote" ? c.Rank + 1 : h is "down" or "demote" ? c.Rank - 1
            : Enumerable.Range(1, TopRank).FirstOrDefault(r => RankName(g, c, r).Equals(how.Trim(), StringComparison.OrdinalIgnoreCase));
        if (to == 0 && int.TryParse(h, out var num)) to = num;
        if (to < 1 || to > TopRank) throw new ActionException(to > TopRank ? $"{c.Name} already holds the highest rank" : to == 0 ? $"unknown rank '{how}'" : $"{c.Name} cannot be demoted further");
        if (to == c.Rank) return $"{c.Name} is already {RankName(g, c)}.";
        var old = RankName(g, c);
        if (to > c.Rank)
        {
            if (to == TopRank && g.Characters.Count(x => x.Nation == n.Code && x.Alive && x.Active && x.Rank == TopRank && Naval(x) == Naval(c)) >= MaxTopRank)
                throw new ActionException($"{n.Name} already has {MaxTopRank} officers of the highest rank; demote or retire one first");
            var passed = g.Characters.Where(x => x != c && x.Nation == n.Code && x.Alive && x.Active && IsOfficer(x) && x.Rank == c.Rank && x.Skill > c.Skill && Naval(x) == Naval(c)).ToList();
            c.Rank = to;
            c.Loyalty = Math.Min(100, c.Loyalty + 8);
            Characters.Remember(g, c, $"Promoted from {old} to {RankName(g, c)}.");
            foreach (var x in passed)
            {
                x.Loyalty = Math.Max(0, x.Loyalty - 5);
                Characters.Remember(g, x, $"Passed over when the less able {c.Name} was made {RankName(g, c)}.");
            }
            return $"{n.Name} promotes {c.Name} to {RankName(g, c)}{(passed.Count > 0 ? $"; {passed.Count} more senior-minded officer{(passed.Count == 1 ? " resents" : "s resent")} being passed over" : "")}.";
        }
        c.Rank = to;
        c.Loyalty = Math.Max(0, c.Loyalty - 20);
        Characters.Remember(g, c, $"Demoted from {old} to {RankName(g, c)}.");
        var relieved = "";
        if (to < ArmyRank && g.Armies.FirstOrDefault(a => a.CommanderId == c.Id) is { } army)
        {
            army.CommanderId = null; c.ArmyId = null; relieved = $" and relieved of the {army.Name}";
        }
        if (to < GroupRank && c.Post?.StartsWith("grp:") == true) { c.Post = null; relieved = " and relieved of the army group"; }
        if (c.Post?.StartsWith("div:") == true && to < Required(c.Post)) { c.Post = null; relieved = " and relieved of the division"; }
        return $"{n.Name} demotes {c.Name} to {RankName(g, c)}{relieved}.";
    }

    /// <summary>Checks seniority for a post: the player is refused; anyone else's officer is quietly promoted.</summary>
    private static void Senior(GameState g, Character c, int need, string post, bool player)
    {
        if (c.Rank == 0) c.Rank = SeedRank(g, c);
        if (c.Rank >= need) return;
        if (player) throw new ActionException($"{c.Name} is a {RankName(g, c)}; {post} needs at least a {RankName(g, c, need)}. Promote them first.");
        c.Rank = need;
    }

    /// <summary>Clears someone from whatever they commanded before taking a new post.</summary>
    public static void Vacate(GameState g, Character c)
    {
        if (c.ArmyId != null && g.Armies.FirstOrDefault(a => a.Id == c.ArmyId) is { } prev && prev.CommanderId == c.Id) prev.CommanderId = null;
        c.ArmyId = null;
        c.Post = null; // the unit's link is cleared by Ensure
        foreach (var grp in g.ArmyGroups.Where(x => x.CommanderId == c.Id)) grp.CommanderId = null;
        foreach (var f in g.Armies.SelectMany(a => a.Formations).Where(f => f.CommanderId == c.Id)) f.CommanderId = null;
    }

    public static void CheckArmyCommand(GameState g, Character c, bool player) => Senior(g, c, ArmyRank, "an army", player);

    public static string AssignGroup(GameState g, Nation n, ArmyGroup grp, Character c, bool player)
    {
        if (c.Nation != n.Code || !c.Alive) throw new ActionException($"{c.Name} cannot command {n.Name}'s forces");
        if (c.Role != "general") throw new ActionException($"{c.Name} is not a general");
        Senior(g, c, GroupRank, "an army group", player);
        if (Live(g, grp.CommanderId) is { } old && old != c) { old.Post = null; Characters.Remember(g, old, $"Replaced at the head of the {grp.Name} by {c.Name}."); }
        Vacate(g, c);
        c.Post = GroupPost(grp.Id); c.Active = true;
        grp.CommanderId = c.Id;
        Characters.Remember(g, c, $"Given command of the {grp.Name}.");
        return $"{c.Name} now commands {n.Name}'s {grp.Name}.";
    }

    public static string AssignFormation(GameState g, Nation n, Army a, string formation, Character c, bool player)
    {
        var f = a.Formations.FirstOrDefault(x => x.Name.Equals(formation.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? throw new ActionException($"{a.Name} has no formation '{formation}'");
        if (c.Nation != (a.LentBy ?? a.Owner) || !c.Alive) throw new ActionException($"{c.Name} cannot command that formation");
        if (c.Role != "general") throw new ActionException($"{c.Name} is not a general");
        Senior(g, c, Required(f.Name), $"the {f.Name}", player);
        if (Live(g, f.CommanderId) is { } old && old != c) { old.Post = null; Characters.Remember(g, old, $"Replaced at the head of the {f.Name} by {c.Name}."); }
        Vacate(g, c);
        c.Post = DivPost(a.Id, f.Name); c.Active = true;
        f.CommanderId = c.Id;
        Characters.Remember(g, c, $"Given command of the {f.Name} in the {a.Name}.");
        return $"{c.Name} now commands the {f.Name} ({a.Name}).";
    }

    public static string FormGroup(GameState g, Nation n, string? name, string? armies)
    {
        if (g.ArmyGroups.Count(x => x.Owner == n.Code) >= 6) throw new ActionException($"{n.Name} already has six army groups");
        var grp = NewGroup(g, n, name);
        var ids = (armies ?? "").Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var joined = new List<string>();
        foreach (var id in ids)
            if (g.FindArmy(n.Code, id) is { } a) { a.GroupId = grp.Id; joined.Add(a.Name); }
        return $"{n.Name} forms the {grp.Name}{(joined.Count > 0 ? $" from the {string.Join(", ", joined)}" : "")}.";
    }

    public static string SetGroup(GameState g, Nation n, string armyKey, string? groupKey)
    {
        var a = g.FindArmy(n.Code, armyKey) ?? throw new ActionException($"{n.Name} has no army '{armyKey}'");
        if (string.IsNullOrWhiteSpace(groupKey) || groupKey.Trim().ToLowerInvariant() is "none" or "independent")
        {
            a.GroupId = null;
            return $"The {a.Name} now answers directly to the high command.";
        }
        var grp = FindGroup(g, n.Code, groupKey) ?? throw new ActionException($"{n.Name} has no army group '{groupKey}'");
        a.GroupId = grp.Id;
        return $"The {a.Name} joins the {grp.Name}.";
    }

    public static string DisbandGroup(GameState g, Nation n, string key)
    {
        var grp = FindGroup(g, n.Code, key) ?? throw new ActionException($"{n.Name} has no army group '{key}'");
        foreach (var a in g.Armies.Where(a => a.GroupId == grp.Id)) a.GroupId = null;
        if (Live(g, grp.CommanderId) is { } c) { c.Post = null; Characters.Remember(g, c, $"The {grp.Name} was disbanded."); }
        g.ArmyGroups.Remove(grp);
        return $"{n.Name} disbands the {grp.Name}; its armies answer directly to the high command.";
    }

    public static string RenameGroup(GameState g, Nation n, string key, string name)
    {
        var grp = FindGroup(g, n.Code, key) ?? throw new ActionException($"{n.Name} has no army group '{key}'");
        name = name.Trim();
        if (name.Length == 0) throw new ActionException("give the army group a name");
        var old = grp.Name;
        grp.Name = name[..Math.Min(50, name.Length)];
        return $"The {old} is renamed the {grp.Name}.";
    }

    /// <summary>Moves one formation (with its commander) between two armies standing in the same province.</summary>
    public static string Transfer(GameState g, Nation n, string fromKey, string toKey, string formation)
    {
        var from = g.FindArmy(n.Code, fromKey) ?? throw new ActionException($"{n.Name} has no army '{fromKey}'");
        var to = g.FindArmy(n.Code, toKey) ?? throw new ActionException($"{n.Name} has no army '{toKey}'");
        if (from == to) throw new ActionException("that formation is already in this army");
        if (from.Province != to.Province) throw new ActionException($"the {from.Name} and the {to.Name} must stand in the same province");
        if (from.LentBy != to.LentBy) throw new ActionException("lent troops cannot be moved to another command");
        var f = from.Formations.FirstOrDefault(x => x.Name.Equals(formation.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? throw new ActionException($"{from.Name} has no formation '{formation}'");
        if (from.Formations.Count == 1) return Warfare.Merge(g, n, to.Id, from.Id);
        var men = from.Strength * f.Share;
        var total = to.Strength + men;
        foreach (var x in to.Formations) x.Share = x.Share * to.Strength / total;
        to.Formations.Add(new Formation { Name = f.Name, Type = f.Type, Share = men / total, CommanderId = f.CommanderId });
        Rehome(g, f, to.Id);
        to.Morale = (to.Morale * to.Strength + from.Morale * men) / total;
        to.Strength = Math.Round(total, 1);
        from.Formations.Remove(f);
        from.Strength = Math.Round(from.Strength - men, 1);
        Military.Normalize(from); Military.Normalize(to);
        return $"The {f.Name} ({men:0.#}k) moves from the {from.Name} to the {to.Name}.";
    }

    /// <summary>One line per group and a count of division commanders, for the game master.</summary>
    public static string Digest(GameState g, Nation me)
    {
        var parts = new List<string>();
        foreach (var grp in g.ArmyGroups.Where(x => x.Owner == me.Code))
        {
            var c = Live(g, grp.CommanderId);
            var armies = g.Armies.Where(a => a.GroupId == grp.Id).Select(a => a.Id);
            parts.Add($"{grp.Id} \"{grp.Name}\" under {(c != null ? $"{RankName(g, c)} {c.Name}" : "nobody")}: {string.Join(", ", armies)}");
        }
        var divs = g.Characters.Count(c => c.Nation == me.Code && c.Alive && c.Active && c.Post?.StartsWith("div:") == true);
        return (parts.Count > 0 ? "Army groups: " + string.Join("; ", parts) + ". " : "") + (divs > 0 ? $"{divs} division and brigade commanders (not listed)." : "");
    }
}
