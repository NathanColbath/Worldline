namespace Worldline.Api.Domain;

/// <summary>Expeditions into the unknown, colonies, the native peoples, and how knowledge of the world spreads.</summary>
public static partial class MedievalRules
{
    public static bool Knows(Nation n, string region) => n.Realm.Known.Contains(region);

    /// <summary>Why an expedition to this region cannot sail, or null if it can.</summary>
    public static string? CannotReach(GameState g, Nation n, string target, bool bySea)
    {
        var reg = Geography.Find(target);
        if (reg == null) return $"'{target}' is not a known world region";
        if (Knows(n, target)) return $"{n.Name} already knows {reg.Name}";
        var known = n.Realm.Known.Select(Geography.Find).Where(r => r != null).ToList();
        var adjacent = known.Any(r => r!.Neighbors.Contains(target));
        var ocean = Tech.Ocean(n);
        if (!bySea)
            return adjacent && reg.World == "old" ? null : $"{reg.Name} cannot be reached overland from lands {n.Name} knows";
        // Sea voyages need a shared sea with a known region, and ocean-going ships for the open ocean.
        var shareSea = known.Any(r => r!.Seas.Intersect(reg.Seas).Any());
        if (!shareSea && !adjacent) return $"no sea {n.Name} knows leads toward {reg.Name}";
        if (reg.World == "new" && ocean < 2) return "crossing the Ocean Sea needs caravels and the art of navigating by the stars (ocean-going ships)";
        if (reg.World == "far" && ocean < 3) return "the far southern ocean needs carracks and long-range navigation";
        if (target is "southern_africa" && ocean < 1.5) return "rounding Africa needs better ships and pilots";
        return null;
    }

    public static string StartExpedition(GameState g, Nation n, string target, Province? from, double funding, Random rng)
    {
        target = target.Trim().ToLowerInvariant().Replace(' ', '_');
        if (Geography.Find(target) == null)
            target = Geography.Regions.FirstOrDefault(r => r.Name.Contains(target.Replace('_', ' '), StringComparison.OrdinalIgnoreCase))?.Id ?? target;
        var bySea = from != null ? from.Coastal : true;
        if (from != null && from.Owner != n.Code) throw new ActionException($"{from.Name} does not belong to {n.Name}");
        from ??= g.ProvincesOf(n.Code).Where(p => p.Coastal).OrderByDescending(p => p.Development).FirstOrDefault()
                 ?? g.ProvincesOf(n.Code).FirstOrDefault();
        if (from == null) throw new ActionException($"{n.Name} has nowhere to send an expedition from");
        bySea = from.Coastal;
        var why = CannotReach(g, n, target, bySea);
        if (why != null && bySea) { var land = CannotReach(g, n, target, false); if (land == null) { bySea = false; why = null; } }
        if (why != null) throw new ActionException(why);
        if (g.Expeditions.Count(e => e.Owner == n.Code && e.Status == "sailing") >= 3) throw new ActionException($"{n.Name} already has three expeditions abroad");
        funding = Math.Clamp(funding <= 0 ? 0.2 : funding, 0.05, 2);
        if (n.Treasury < funding) throw new ActionException($"{n.Name} cannot pay {Era.Money(g.Era, funding)} for the voyage");
        n.Treasury -= funding;
        var reg = Geography.Find(target)!;
        var far = reg.World != "old" ? 1 : 0;
        var needed = (bySea ? 3 + far * 3 : 4) + rng.Next(0, 4) - (int)Math.Min(2, Tech.Ocean(n));
        var leader = Characters.Create(g, n, "explorer", rng, NewName(g, n, rng));
        leader.Title = Title(n, "explorer");
        var e = new Expedition
        {
            Id = $"X{g.NextExpeditionId++}", Owner = n.Code, Leader = leader.Id, Target = target, From = from.Id, BySea = bySea,
            Ships = bySea ? Math.Max(1, (int)Math.Round(funding * 4)) : 0, Men = Math.Round(0.05 + funding * 0.2, 2), Funding = funding,
            Needed = Math.Max(2, needed), StartTurn = g.Turn,
        };
        g.Expeditions.Add(e);
        Characters.Remember(g, leader, $"Set out from {from.Name} to find {reg.Name}.");
        return $"{n.Name} sent {leader.Name} from {from.Name} toward {reg.Name} ({(bySea ? $"{e.Ships} ships" : "overland")}, {Era.Money(g.Era, funding)}).";
    }

    private static void Expeditions(GameState g, TurnReport report, Random rng)
    {
        foreach (var e in g.Expeditions.Where(e => e.Status == "sailing").ToList())
        {
            if (!g.Nations.TryGetValue(e.Owner, out var n) || !n.Alive) { e.Status = "lost"; continue; }
            e.Months++;
            var reg = Geography.Find(e.Target)!;
            var leader = g.Characters.FirstOrDefault(c => c.Id == e.Leader);
            var skill = leader?.Skill ?? 5;
            // Storms, scurvy, mutiny, hostile shores.
            var risk = (e.BySea ? 0.035 : 0.025) * (reg.World == "old" ? 0.6 : 1.4) * (1.3 - skill * 0.06) / (1 + Tech.Ocean(n) * 0.2);
            if (rng.NextDouble() < risk)
            {
                e.Status = "lost";
                var fate = e.BySea
                    ? new[] { "Storms scattered the fleet and no ship came home.", "The crews died of scurvy and thirst far from any shore.", "The men mutinied, murdered their captain and were never heard of again.", "The ships were wrecked on an unknown coast; a single survivor later told of cannibal shores." }[rng.Next(4)]
                    : new[] { "Bandits fell on the caravan in the mountains and none survived.", "The party vanished in the desert.", "A local lord seized the travellers as spies and had them killed." }[rng.Next(3)];
                e.Result = fate;
                if (leader != null) Die(g, leader, fate, report, rng);
                if (n.Code == g.PlayerNation || reg.World != "old")
                    report.Events.Add(Event(g, "disaster", $"{n.Name}'s expedition to {reg.Name} is lost", fate, e.From, rng, n.Code));
                continue;
            }
            if (e.Months < e.Needed) continue;
            // Arrival: the region becomes known; first discoverers are remembered and may open ocean routes.
            e.Status = "found";
            n.Realm.Known.Add(e.Target);
            n.Realm.Known.Sort(StringComparer.Ordinal);
            var first = !g.Nations.Values.Any(o => o.Code != n.Code && o.Realm.Known.Contains(e.Target) && Geography.Find(e.Target)!.World != "old")
                        && !g.Church.Discoveries.Any(d => d.Id == e.Target);
            var news = new List<string>();
            if (first && reg.World != "old")
            {
                g.Church.Discoveries.Add(new Discovery { Id = e.Target, Name = reg.Name, By = n.Code, Turn = g.Turn, Date = g.DateLabel });
                n.Realm.Prestige = Math.Min(100, n.Realm.Prestige + 15);
            }
            if (e.BySea)
            {
                var from = g.Provinces.GetValueOrDefault(e.From);
                var fromReg = Geography.Find(from?.Region ?? "");
                string? route = e.Target is "southern_africa" or "east_africa" or "india_south" or "india_north" && fromReg?.Seas.Contains("ATL") == true && !fromReg.Seas.Contains("INDIAN") ? "cape_route"
                    : reg.World == "new" && fromReg?.World == "old" ? "atlantic_crossing"
                    : (reg.World == "far" || e.Target == "oceania") && fromReg?.World == "new" || reg.World == "new" && fromReg?.World == "far" ? "pacific_crossing" : null;
                if (route != null && !g.Church.Discoveries.Any(d => d.Id == route))
                {
                    var name = Geography.OceanRoutes.First(r => r.Id == route).Name;
                    g.Church.Discoveries.Add(new Discovery { Id = route, Name = name, By = n.Code, Turn = g.Turn, Date = g.DateLabel });
                    n.Realm.Prestige = Math.Min(100, n.Realm.Prestige + 20);
                    news.Add($"The voyage has opened {name}: ships may now trade along it.");
                }
            }
            var peoples = g.Provinces.Values.Where(p => p.Region == e.Target && p.Owner == "" && p.NativePeople != "").Select(p => p.NativePeople).Distinct().Take(3).ToList();
            var realms = g.Provinces.Values.Where(p => p.Region == e.Target && p.Owner != "" && p.Owner != n.Code).Select(p => g.Nations[p.Owner].Name).Distinct().Take(3).ToList();
            var saw = realms.Count > 0 ? $"They found the realms of {string.Join(", ", realms)}" : peoples.Count > 0 ? $"They found lands peopled by the {string.Join(", ", peoples)}" : "They found empty lands";
            e.Result = $"{saw}. {string.Join(" ", news)}".Trim();
            if (leader != null)
            {
                Characters.Remember(g, leader, $"Reached {reg.Name}. {e.Result}");
                leader.Active = false;
            }
            report.Events.Add(Event(g, "science", $"{(first && reg.World != "old" ? "Discovery" : "Expedition")}: {n.Name} reaches {reg.Name}",
                $"{leader?.Name ?? "The expedition"} returned after {e.Months} months. {e.Result}", e.From, rng, n.Code));
        }
        g.Expeditions.RemoveAll(e => e.Status != "sailing" && g.Turn - e.StartTurn > 36);
    }

    private static void AiExplore(GameState g, TurnReport report, Random rng)
    {
        if (rng.NextDouble() > 0.25) return;
        var n = g.Nations.Values.Where(n => n.Alive && n.Code != g.PlayerNation && n.Treasury > 0.4 && n.Realm.Rank <= 2
                                            && g.ProvincesOf(n.Code).Any(p => p.Coastal) && Tech.Ocean(n) >= 1)
            .OrderBy(_ => rng.Next()).FirstOrDefault();
        if (n == null || g.Expeditions.Any(e => e.Owner == n.Code && e.Status == "sailing")) return;
        var targets = Geography.Regions.Where(r => CannotReach(g, n, r.Id, true) == null || CannotReach(g, n, r.Id, false) == null)
            .OrderByDescending(r => r.World == "old" ? 0 : 1).ThenBy(_ => rng.Next()).ToList();
        if (targets.Count == 0) return;
        try { report.Applied.Add(StartExpedition(g, n, targets[0].Id, null, Math.Min(0.6, n.Treasury * 0.2), rng)); }
        catch (ActionException) { }
    }

    // ------------------------------------------------------------------ colonies

    public static string? CannotColonize(GameState g, Nation n, Province p)
    {
        if (p.Owner != "") return $"{p.Name} already belongs to {g.Nations.GetValueOrDefault(p.Owner)?.Name ?? p.Owner}";
        if (g.Colonies.Any(c => c.Province == p.Id)) return $"{p.Name} already has a colony";
        if (!Knows(n, p.Region)) return $"{n.Name} does not know {Geography.NameOf(p.Region)}";
        var nearOwn = p.Neighbors.Any(id => g.Provinces.TryGetValue(id, out var q) && (q.Owner == n.Code || g.Colonies.Any(c => c.Province == id && c.Owner == n.Code)));
        if (!nearOwn && !p.Coastal) return $"{p.Name} is inland and not next to any land of {n.Name}";
        if (!nearOwn && Tech.Ocean(n) < 1) return $"{n.Name} lacks the ships to carry settlers overseas";
        return null;
    }

    public static string FoundColony(GameState g, Nation n, Province p, double settlers)
    {
        var why = CannotColonize(g, n, p);
        if (why != null) throw new ActionException(why);
        settlers = Math.Round(Math.Clamp(settlers <= 0 ? 1 : settlers, 0.5, 5), 1);
        if (n.Realm.Colonists < settlers) throw new ActionException($"{n.Name} has only {n.Realm.Colonists:0.#}k colonists ready");
        var cost = 0.05 * settlers;
        if (n.Treasury < cost) throw new ActionException($"{n.Name} cannot pay {Era.Money(g.Era, cost)} to ship and supply the settlers");
        n.Treasury -= cost;
        n.Realm.Colonists -= settlers;
        g.Colonies.Add(new Colony { Province = p.Id, Owner = n.Code, Settlers = settlers, Progress = 5, FoundedTurn = g.Turn, Name = $"New {p.Name}" });
        p.NativeHostility = Math.Min(100, p.NativeHostility + 15);
        return $"{n.Name} founded a colony of {settlers:0.#}k settlers in {p.Name}" + (p.Natives > 0 ? $", among {p.Natives:0}k {p.NativePeople.Or("natives")}." : ".");
    }

    private static void Colonies(GameState g, TurnReport report, Random rng)
    {
        foreach (var c in g.Colonies.ToList())
        {
            if (!g.Nations.TryGetValue(c.Owner, out var n) || !n.Alive || !g.Provinces.TryGetValue(c.Province, out var p))
            {
                g.Colonies.Remove(c);
                continue;
            }
            // Settlers grow by births and new arrivals; the crown's colonists top it up.
            var reinforce = Math.Min(n.Realm.Colonists, 0.1);
            n.Realm.Colonists -= reinforce;
            var climate = p.Terrain switch { "desert" or "tundra" or "arctic" => 0.4, "jungle" or "swamp" => 0.6, "mountains" => 0.7, _ => 1.0 };
            c.Settlers += reinforce + c.Settlers * 0.01 * climate;
            c.Progress += (1.2 + c.Settlers * 0.4) * climate * Policies.Mult(n, "colonists") / (1 + p.Natives / 40);
            // Disease runs ahead of the settlers: the natives die in their thousands.
            if (p.Natives > 0) p.Natives = Math.Max(0, p.Natives * (1 - 0.01 - rng.NextDouble() * 0.02));
            if (c.Progress < 100) continue;
            g.Colonies.Remove(c);
            p.Owner = n.Code;
            p.Controller = n.Code;
            p.Religion = n.Realm.Religion;
            p.Culture = n.Realm.Culture;
            p.Population = Math.Max(p.Population, (c.Settlers + p.Natives * 0.3) / 1000);
            p.Development = Math.Max(p.Development, 1.5);
            p.Unrest = Math.Min(100, p.Unrest + p.NativeHostility / 4);
            n.Realm.Prestige = Math.Min(100, n.Realm.Prestige + 2);
            report.Events.Add(Event(g, "political", $"{c.Name} becomes a province of {n.Name}", $"The settlement in {p.Name} has grown into a self-sufficient province, with {c.Settlers:0.#}k colonists" + (p.Natives > 1 ? $" and {p.Natives:0}k surviving {p.NativePeople.Or("natives")} around it." : "."), p.Id, rng, n.Code));
        }
    }

    private static void AiColonize(GameState g, Random rng)
    {
        if (rng.NextDouble() > 0.3) return;
        foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Code != g.PlayerNation && n.Realm.Colonists >= 1.5).OrderBy(_ => rng.Next()).Take(2))
        {
            if (g.Colonies.Count(c => c.Owner == n.Code) >= 3) continue;
            var target = g.Provinces.Values.Where(p => p.Owner == "" && CannotColonize(g, n, p) == null)
                .OrderBy(p => p.Natives).ThenByDescending(p => p.Coastal).ThenBy(_ => rng.Next()).FirstOrDefault();
            if (target == null) continue;
            try { FoundColony(g, n, target, Math.Min(2, n.Realm.Colonists)); } catch (ActionException) { }
        }
    }

    // ------------------------------------------------------------------ natives

    private static void Natives(GameState g, TurnReport report, Random rng)
    {
        foreach (var c in g.Colonies.ToList())
        {
            if (!g.Provinces.TryGetValue(c.Province, out var p) || p.Natives < 2) continue;
            var raid = p.NativeHostility / 100 * Math.Min(1, p.Natives / 20) * 0.12;
            if (rng.NextDouble() > raid) continue;
            var killed = Math.Round(Math.Min(c.Settlers * 0.9, c.Settlers * (0.15 + rng.NextDouble() * 0.4)), 2);
            c.Settlers -= killed;
            c.Progress = Math.Max(0, c.Progress - 15);
            p.NativeHostility = Math.Max(0, p.NativeHostility - 10);
            var owner = g.Nations.GetValueOrDefault(c.Owner);
            if (c.Settlers < 0.15)
            {
                g.Colonies.Remove(c);
                report.Events.Add(Event(g, "military", $"{c.Name} is wiped out", $"The {p.NativePeople.Or("natives")} fell on the settlement in {p.Name} at night and burned it to the ground. None of the colonists of {owner?.Name ?? c.Owner} survived.", p.Id, rng, c.Owner));
            }
            else report.Events.Add(Event(g, "military", $"Raid on {c.Name}", $"Warriors of the {p.NativePeople.Or("natives")} attacked the colonists of {owner?.Name ?? c.Owner} in {p.Name}; {killed * 1000:0} settlers were killed and the fields burned.", p.Id, rng, c.Owner));
        }
        // Hostility cools slowly where no one provokes it.
        foreach (var p in g.Provinces.Values.Where(p => p.NativeHostility > 0 && p.Owner == "" && !g.Colonies.Any(c => c.Province == p.Id)))
            p.NativeHostility = Math.Max(0, p.NativeHostility - 0.3);
    }

    public static string DealWithNatives(GameState g, Nation n, Province p, string how, Random rng)
    {
        var colony = g.Colonies.FirstOrDefault(c => c.Province == p.Id && c.Owner == n.Code);
        if (colony == null && p.Owner != n.Code) throw new ActionException($"{n.Name} has no colony or land in {p.Name}");
        if (p.Natives < 0.5) throw new ActionException($"there are no natives left in {p.Name}");
        var people = p.NativePeople.Or("natives");
        switch (how.Trim().ToLowerInvariant())
        {
            case "trade":
                var gain = Math.Round(p.Natives * 0.002, 3);
                n.Treasury += gain;
                p.NativeHostility = Math.Max(0, p.NativeHostility - 5);
                return $"{n.Name} traded with the {people} of {p.Name} for furs, hides and gold worth {Era.Money(g.Era, gain)}.";
            case "gifts":
                if (n.Treasury < 0.05) throw new ActionException($"{n.Name} cannot afford gifts");
                n.Treasury -= 0.05;
                p.NativeHostility = Math.Max(0, p.NativeHostility - 15);
                return $"{n.Name} sent gifts to the chiefs of the {people}; their hostility eases.";
            case "treaty":
                p.NativeHostility = Math.Max(0, p.NativeHostility - 25);
                if (colony != null) colony.Progress = Math.Max(0, colony.Progress - 5);
                return $"{n.Name} signed a treaty with the {people} of {p.Name}, sharing the land for now.";
            case "convert":
                p.NativeHostility = Math.Min(100, p.NativeHostility + 5);
                if (rng.NextDouble() < 0.3) p.Religion = n.Realm.Religion;
                return $"Missionaries of {n.Name} preach among the {people} of {p.Name}.";
            case "drive_out":
            case "war":
                var killed = Math.Round(p.Natives * (0.3 + rng.NextDouble() * 0.3), 1);
                p.Natives = Math.Max(0, p.Natives - killed);
                p.NativeHostility = Math.Min(100, p.NativeHostility + 35);
                if (colony != null) colony.Progress += 10;
                foreach (var q in p.Neighbors.Select(id => g.Provinces.GetValueOrDefault(id)).Where(q => q != null && q.Owner == "")) q!.NativeHostility = Math.Min(100, q.NativeHostility + 15);
                return $"Soldiers of {n.Name} drove the {people} from {p.Name}, burning villages and killing perhaps {killed:0}k. The survivors flee inland, swearing vengeance.";
            default:
                throw new ActionException("native_relations text must be trade, gifts, treaty, convert or drive_out");
        }
    }

    // ------------------------------------------------------------------ knowledge

    private static void ShareMaps(GameState g, Random rng)
    {
        // Merchants, pilgrims and envoys carry knowledge of the Old World; secrets of the oceans travel more slowly.
        foreach (var n in g.Nations.Values.Where(n => n.Alive))
        {
            if (rng.NextDouble() > 0.04) continue;
            var friend = Neighbours(g, n.Code).Concat(g.Treaties.Where(t => t.A == n.Code || t.B == n.Code).Select(t => t.A == n.Code ? t.B : t.A))
                .Distinct().Select(c => g.Nations.GetValueOrDefault(c)).Where(o => o != null && o.Alive).OrderBy(_ => rng.Next()).FirstOrDefault();
            if (friend == null) continue;
            var news = friend.Realm.Known.Except(n.Realm.Known).Select(Geography.Find).Where(r => r != null)
                .Where(r => r!.World == "old" || rng.NextDouble() < 0.25).Select(r => r!.Id).FirstOrDefault();
            if (news == null) continue;
            n.Realm.Known.Add(news);
            n.Realm.Known.Sort(StringComparer.Ordinal);
        }
    }
}
