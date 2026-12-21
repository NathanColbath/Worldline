namespace Worldline.Api.Domain;

/// <summary>The 15th-century world director: claims and conquests, sacks and ransoms, usurpers, and a cruel stream of chance.</summary>
public static partial class WorldDirector
{
    private static string MedievalUnit(Nation n, Random rng)
    {
        var tg = n.Realm.TechGroup;
        if (tg is "nomad") return rng.NextDouble() < 0.8 ? "horse_archers" : "levy";
        if (tg is "north_american" or "oceanic" or "andean" or "mesoamerican") return "levy";
        var r = rng.NextDouble();
        return r < 0.45 ? "levy" : r < 0.65 ? "men_at_arms" : r < 0.8 ? (tg == "western" && n.Code is "ENG" or "WAL" ? "archers" : "crossbowmen") : r < 0.92 ? "knights" : tg is "muslim" or "eastern" ? "horse_archers" : "men_at_arms";
    }

    private static void MedievalPeace(Ctx c, War w)
    {
        var g = c.G;
        var a = g.Nations[w.Attackers[0]]; var d = g.Nations[w.Defenders[0]];
        var winner = w.WarScore >= 0 ? a : d;
        var loser = winner == a ? d : a;
        var winners = winner == a ? w.Attackers : w.Defenders;
        var score = Math.Abs(w.WarScore);
        var held = g.Provinces.Values.Where(p => p.Owner == loser.Code && winners.Contains(p.Controller)).OrderByDescending(p => p.Gdp).ToList();
        var loserSize = g.ProvincesOf(loser.Code).Count();
        c.Do(new WorldAction { Type = "make_peace", Actor = a.Code, Target = d.Code });
        string terms;
        // A crushed small realm bends the knee; a beaten large one cedes land and pays a ransom.
        if (score > 55 && loserSize <= 4 && loser.Realm.Liege == "" && loser.Code != g.PlayerNation)
        {
            c.Do(new WorldAction { Type = "vassalize", Actor = winner.Code, Target = loser.Code, Text = "vassal" });
            terms = $"{loser.Name}'s ruler knelt before {winner.Name} and swore fealty";
        }
        else
        {
            var gains = held.Take(score > 60 ? 3 : score > 35 ? 2 : score > 20 ? 1 : 0).ToList();
            foreach (var p in gains) c.Do(new WorldAction { Type = "transfer_province", Actor = loser.Code, Target = winner.Code, Province = p.Id });
            var ransom = Math.Round(Math.Min(loser.Treasury, loser.Gdp * score / 400), 2);
            if (ransom > 0.01) c.Do(new WorldAction { Type = "transfer_money", Actor = loser.Code, Target = winner.Code, Amount = ransom });
            terms = (gains.Count == 0 ? "on the old borders" : $"ceding {string.Join(", ", gains.Select(p => p.Name))} to {winner.Name}")
                    + (ransom > 0.01 ? $", and paid {Era.Money(g.Era, ransom)} in ransom and indemnity" : "");
        }
        g.Treaties.Add(new Treaty { Type = "truce", A = a.Code, B = d.Code, StartTurn = g.Turn });
        winner.Realm.Prestige = Math.Min(100, winner.Realm.Prestige + 8);
        loser.Realm.Prestige = Math.Max(-100, loser.Realm.Prestige - 8);
        loser.Realm.Legitimacy = Math.Max(0, loser.Realm.Legitimacy - 6);
        c.Event("military", $"{w.Name} ends", $"{a.Name} and {d.Name} made peace, {terms}.", held.FirstOrDefault()?.Id ?? Cap(g, loser), a.Code, d.Code);
        Characters.RememberAll(g, winner.Code, $"Won the {w.Name}.", "head_of_state", "heir", "defence", "chief_of_staff");
        Characters.RememberAll(g, loser.Code, $"Lost the {w.Name} to {winner.Name}.", "head_of_state", "heir", "defence", "chief_of_staff");
    }

    private static void MedievalWars(Ctx c)
    {
        var g = c.G;
        foreach (var n in AiNations(g).OrderBy(_ => c.Rng.Next()))
        {
            if (c.NewWars >= 2) break;
            if (n.Stability < 30 || n.WarSupport < 30 || g.Enemies(n.Code).Count() > 1 || n.Realm.Liege != "" && n.Realm.Bond != "tributary") continue;
            if (n.Realm.Regency > 0) continue;
            foreach (var t in Neighbours(g, n.Code).OrderBy(_ => c.Rng.Next()))
            {
                if (!g.Nations.TryGetValue(t, out var target) || !target.Alive || g.AtWar(n.Code, t) || g.Allied(n.Code, t) || g.HasTreaty("truce", n.Code, t)) continue;
                if (target.Realm.Liege == n.Code || n.Realm.Liege == t) continue;
                var claim = target.Realm.Claimant == n.Code;
                var holy = MedievalRules.Faiths.Contains(target.Realm.Religion) && FaithGap(n.Realm.Religion, target.Realm.Religion);
                var weak = target.Realm.Regency > 0 || target.Realm.Legitimacy < 35;
                var hate = g.Opinion(n.Code, t);
                var need = claim ? 0 : holy ? -20 : -35;
                if (hate > need) continue;
                if (BlocPower(g, n.Code) < BlocPower(g, t) * (claim || weak ? 1.0 : 1.35)) continue;
                var chance = (t == g.PlayerNation ? 0.015 * Difficulty.Aggression(g) : 0.04) * (claim ? 3 : 1) * (weak ? 2 : 1) * (holy ? 1.5 : 1);
                if (!c.Chance(chance)) continue;
                var prize = g.ProvincesOf(t).Where(p => p.Neighbors.Any(id => g.Provinces[id].Owner == n.Code)).OrderByDescending(p => p.Gdp).FirstOrDefault();
                var goal = claim ? $"Press {n.Name}'s claim to the throne of {target.Name}" : holy ? $"Holy war against the {target.Realm.Religion} of {target.Name}" : prize != null ? $"Seize {prize.Name}" : $"Plunder {target.Name}";
                var name = claim ? $"War of the {target.Realm.Short.OrEmpty(target.Name)} Succession" : holy ? $"Holy War against {target.Name}" : $"{n.Realm.Short.OrEmpty(n.Name)}–{target.Realm.Short.OrEmpty(target.Name)} War";
                if (!c.Do(new WorldAction { Type = "declare_war", Actor = n.Code, Target = t, Text = name })) continue;
                g.Wars[^1].Goal = goal;
                Characters.RememberAll(g, n.Code, $"Took {n.Name} to war against {target.Name}: {goal}.", "head_of_state", "heir", "defence", "chief_of_staff");
                Characters.RememberAll(g, t, $"{n.Name} attacked us in {g.DateLabel}.", "head_of_state", "heir", "defence", "chief_of_staff", "foreign");
                c.Event("military", $"{n.Name} declares war on {target.Name}!",
                    claim ? $"The ruler of {n.Name} proclaimed himself rightful heir to {target.Name} and crossed the border with banners flying."
                    : holy ? $"Preachers in {n.Name} called the faithful to war against the unbelievers of {target.Name}."
                    : $"{n.Name}'s host crossed into {target.Name}, burning villages as it went. War goal: {goal.ToLowerInvariant()}.",
                    prize?.Id ?? Cap(g, target), n.Code, t);
                c.NewWars++;
                break;
            }
        }
    }

    private static bool FaithGap(string a, string b)
    {
        static string Fam(string r) => r switch
        {
            "catholic" or "orthodox" or "oriental" => "christian", "sunni" or "shia" or "ibadi" => "muslim", _ => r,
        };
        return Fam(a) != Fam(b) && (Fam(a) is "christian" or "muslim") && (Fam(b) is "christian" or "muslim" or "animist" or "hindu" or "tengri");
    }

    private static string OrEmpty(this string s, string fallback) => string.IsNullOrWhiteSpace(s) ? fallback : s;

    // ------------------------------------------------------------------ usurpers, pretenders, breakaways

    private static void MedievalPolitics(Ctx c)
    {
        var g = c.G;
        foreach (var n in g.Nations.Values.Where(n => n.Alive).ToList())
        {
            var r = n.Realm;
            // Provinces in open revolt throw off the crown.
            var rebel = g.ProvincesOf(n.Code).Where(p => p.Unrest > 90 && !p.IsCapital && !p.Neighbors.Any(id => g.Provinces[id].IsCapital)).OrderByDescending(p => p.Unrest).FirstOrDefault();
            if (rebel != null && g.ProvincesOf(n.Code).Count() >= 4 && c.Chance(0.03))
            {
                var name = rebel.Culture != "" && rebel.Culture != r.Culture ? $"Kingdom of {rebel.Name}" : $"Duchy of {rebel.Name}";
                if (c.Do(new WorldAction { Type = "independence", Actor = n.Code, Province = rebel.Id, Text = name }))
                {
                    var free = g.Nations[rebel.Owner];
                    free.Realm.Religion = rebel.Religion.OrEmpty(r.Religion); free.Realm.Culture = rebel.Culture.OrEmpty(r.Culture);
                    free.Realm.TechGroup = r.TechGroup; free.Realm.Known = [.. r.Known]; free.Government = "feudal_monarchy";
                    free.Research.Done = [.. n.Research.Done];
                    c.Event("political", $"{name} throws off {n.Name}'s rule", $"The lords and people of {rebel.Name} rose against {n.Name}, slaughtered the royal garrison and proclaimed their own ruler.", rebel.Id, n.Code);
                }
            }

            if (n.Code == g.PlayerNation) continue;
            // Usurpation: a weak ruler of a troubled realm is overthrown, and rarely survives it.
            if (r.Legitimacy < 30 && n.Stability < 30 && c.Chance(0.04))
            {
                var ruler = Characters.Holder(g, n.Code, "head_of_state");
                var heir = Characters.Holder(g, n.Code, "heir");
                var fate = c.Pick(new[] { "strangled in his chamber", "blinded and shut in a monastery", "beheaded before the assembled lords", "starved to death in a dungeon", "murdered at a feast" });
                if (ruler != null) MedievalRules.Die(g, ruler, $"Overthrown and {fate}.", c.Report, c.Rng);
                if (heir != null && heir.Alive && c.Rng.NextDouble() < 0.6) MedievalRules.Die(g, heir, "Put to death by the usurper.", c.Report, c.Rng);
                var usurper = Characters.Appoint(g, n, "head_of_state", null, c.Rng, "seized the throne");
                r.Dynasty = usurper.Name.Split(' ').Last();
                r.Legitimacy = 30; n.Stability = Math.Max(0, n.Stability - 10);
                c.Event("political", $"Usurpation in {n.Name}", $"{usurper.Name} seized the throne of {n.Name}. The old ruler{(ruler != null ? $", {ruler.Name}," : "")} was {fate}{(heir != null && !heir.Alive ? "; the heir did not live out the week" : "")}.", Cap(g, n), n.Code);
            }
            // A pretender backed by a foreign claimant raises his standard.
            else if (r.Claimant != "" && r.Legitimacy < 45 && c.Chance(0.02))
            {
                var where = g.ProvincesOf(n.Code).Where(p => !p.IsCapital).OrderByDescending(p => p.Unrest).FirstOrDefault();
                if (where != null)
                {
                    where.Unrest = Math.Min(100, where.Unrest + 35);
                    n.Stability = Math.Max(0, n.Stability - 6);
                    c.Event("political", $"A pretender rises in {n.Name}", $"A pretender backed by {g.Nations.GetValueOrDefault(r.Claimant)?.Name ?? "foreign gold"} raised his banner in {where.Name}; lords flock to him and the royal tax-collectors are hanged from the town gates.", where.Id, n.Code, r.Claimant);
                }
            }
        }
    }

    // ------------------------------------------------------------------ the chronicle of chance

    private static readonly EventTemplate[] MedievalTemplates =
    [
        new("disaster", 3, c => Famine(c)),
        new("disaster", 1.5, c => MDisaster(c, ["mountains", "hills"], "Earthquake", p => $"The earth shook in {p.Name}; churches and castle towers fell on those sheltering inside.", 20, 0.01)),
        new("disaster", 2, c => MDisaster(c, ["plains", "jungle", "forest"], "Floods", p => $"Rivers burst their banks across {p.Name}, drowning livestock and sweeping away whole villages.", 12, 0.005)),
        new("disaster", 1.5, c => MDisaster(c, ["plains", "hills", "forest"], "Great fire", p => $"A fire raged through the wooden streets of {p.Name}'s chief town for three days; the poor burned in their houses.", 10, 0.004)),
        new("political", 3, c => PeasantRising(c)),
        new("social", 1.5, c => Pogrom(c)),
        new("social", 1.2, c => Heresy(c)),
        new("military", 2.5, c => Brigands(c)),
        new("military", 2, c => SlaveRaid(c)),
        new("political", 1.5, c => Poisoning(c)),
        new("political", 1, c => HeirVanishes(c)),
        new("social", 1, c => Omen(c)),
        new("social", 1.5, c => Tournament(c)),
        new("economic", 2.5, c => Harvest(c)),
        new("science", 1.2, c => Learning(c)),
        new("military", 2, c => BorderRaid(c)),
        new("social", 0.8, c => WitchHunt(c)),
    ];

    private static Province? OwnedProvince(Ctx c, Func<Province, bool> filter)
    {
        var list = c.G.Provinces.Values.Where(p => p.Owner != "" && c.G.Nations.ContainsKey(p.Owner) && filter(p)).ToList();
        return list.Count == 0 ? null : c.Pick(list);
    }

    private static void Kill(Ctx c, Province p, double share)
    {
        p.Population = Math.Max(0.003, p.Population * (1 - share));
    }

    private static bool MDisaster(Ctx c, string[] terrain, string title, Func<Province, string> text, double devastation, double deaths)
    {
        var p = OwnedProvince(c, p => terrain.Contains(p.Terrain) && p.Population > 0.05);
        if (p == null) return false;
        var n = c.G.Nations[p.Owner];
        c.Do(new WorldAction { Type = "devastate", Province = p.Id, Amount = devastation + c.Rng.Next(0, 10) });
        c.Do(new WorldAction { Type = "adjust_unrest", Province = p.Id, Amount = 8 });
        Kill(c, p, deaths);
        c.Event("disaster", $"{title} in {p.Name}", text(p), p.Id, n.Code);
        return true;
    }

    private static bool Famine(Ctx c)
    {
        var p = OwnedProvince(c, p => p.Terrain is "plains" or "hills" or "desert" && p.Population > 0.1);
        if (p == null) return false;
        var n = c.G.Nations[p.Owner];
        var hit = c.G.Provinces.Values.Where(q => q.Owner == n.Code && (q.Id == p.Id || p.Neighbors.Contains(q.Id))).ToList();
        var share = 0.03 + c.Rng.NextDouble() * 0.07;
        foreach (var q in hit) { Kill(c, q, share); q.Unrest = Math.Min(100, q.Unrest + 15); }
        n.Stability = Math.Max(0, n.Stability - 4);
        c.Do(new WorldAction { Type = "adjust_economy", Actor = n.Code, Amount = -2 });
        var horror = c.Pick(new[] { "Men ate grass and bark; there were whispers of worse.", "Mothers sold their children for bread, and the roads filled with the dying.", "Mobs broke open the granaries of the monasteries and lords; the lords hanged them.", "The dead lay unburied in the lanes, for there was no one strong enough to dig." });
        c.Event("disaster", $"Famine in {n.Name}", $"The harvest failed around {p.Name}; perhaps one in {(int)Math.Round(1 / share)} has starved. {horror}", p.Id, n.Code);
        return true;
    }

    private static bool PeasantRising(Ctx c)
    {
        var n = WeightedNation(c, n => n.TaxRate > 0.11 || n.Stability < 40);
        if (n == null) return false;
        var p = c.G.ProvincesOf(n.Code).Where(q => !q.IsCapital).OrderByDescending(q => q.Unrest + c.Rng.NextDouble() * 30).FirstOrDefault();
        if (p == null) return false;
        p.Unrest = Math.Min(100, p.Unrest + 30);
        c.Do(new WorldAction { Type = "devastate", Province = p.Id, Amount = 15 + c.Rng.Next(0, 15) });
        n.Stability = Math.Max(0, n.Stability - 5);
        var crushed = c.Rng.NextDouble() < 0.6;
        if (crushed) { Kill(c, p, 0.02); p.Unrest = Math.Max(0, p.Unrest - 20); }
        c.Event("political", $"Peasant rising in {p.Name}", crushed
            ? $"Peasants of {p.Name}, driven past bearing by taxes and the lords' dues, burned manors and murdered a bishop. The knights of {n.Name} rode them down; the ringleaders were broken on the wheel and the villages burned."
            : $"Peasants of {p.Name} rose against their lords, stormed the castles and put the nobles' families to the sword. The rising spreads, and {n.Name}'s officers dare not enter the countryside.", p.Id, n.Code);
        if (n.Realm.Estates.TryGetValue("nobility", out var nob)) nob.Loyalty = Math.Max(0, nob.Loyalty - 4);
        return true;
    }

    private static bool Pogrom(Ctx c)
    {
        var n = WeightedNation(c, n => n.Realm.Religion is "catholic" or "orthodox" && n.Stability < 60);
        if (n == null) return false;
        var p = c.G.ProvincesOf(n.Code).OrderByDescending(q => q.Development + c.Rng.NextDouble() * 3).FirstOrDefault();
        if (p == null) return false;
        var expel = c.Rng.NextDouble() < 0.4;
        c.Do(new WorldAction { Type = "adjust_economy", Actor = n.Code, Amount = expel ? -2.5 : -1 });
        p.Unrest = Math.Min(100, p.Unrest + 6);
        c.Event("social", expel ? $"{n.Name} expels its Jews" : $"Massacre of the Jews of {p.Name}", expel
            ? $"By royal decree the Jews of {n.Name} must convert or leave within three months, abandoning their houses and debts owed to them. Many die on the roads; the crown seizes what they leave behind."
            : $"A preacher's sermon and a rumour of poisoned wells set the mob of {p.Name} loose on the Jewish quarter. Hundreds were slaughtered and the debt registers burned; no one was punished.", p.Id, n.Code);
        return true;
    }

    private static bool Heresy(Ctx c)
    {
        var n = WeightedNation(c, n => n.Realm.Religion is "catholic" or "orthodox" or "sunni");
        if (n == null) return false;
        var p = c.G.ProvincesOf(n.Code).OrderByDescending(q => q.Development + c.Rng.NextDouble() * 4).FirstOrDefault();
        if (p == null) return false;
        p.Unrest = Math.Min(100, p.Unrest + 15);
        if (n.Realm.Estates.TryGetValue("clergy", out var cl)) cl.Loyalty = Math.Max(0, cl.Loyalty - 5);
        var burned = c.Rng.NextDouble() < 0.6;
        c.Event("social", $"Heresy spreads in {p.Name}", burned
            ? $"Followers of a wandering preacher in {p.Name} denounced the wealth of the Church. Their leader was tried and burned at the stake; his ashes were thrown in the river, but his followers only multiply."
            : $"A heretical sect is preaching in the towns of {p.Name}, rejecting the priests and their sacraments. The bishops demand that the crown root it out with fire.", p.Id, n.Code);
        return true;
    }

    private static bool Brigands(Ctx c)
    {
        var w = c.G.Wars.Count > 0 ? c.Pick(c.G.Wars) : null;
        var p = w != null
            ? OwnedProvince(c, q => (w.Attackers.Contains(q.Owner) || w.Defenders.Contains(q.Owner)) && q.Population > 0.05)
            : OwnedProvince(c, q => q.Unrest > 20);
        if (p == null) return false;
        var n = c.G.Nations[p.Owner];
        c.Do(new WorldAction { Type = "devastate", Province = p.Id, Amount = 15 + c.Rng.Next(0, 20) });
        Kill(c, p, 0.01);
        c.Event("military", $"Free company ravages {p.Name}", $"Unpaid soldiers turned brigand roam {p.Name}, holding villages to ransom, torturing peasants for hidden coin and burning what they cannot carry.", p.Id, n.Code);
        return true;
    }

    private static bool SlaveRaid(Ctx c)
    {
        var g = c.G;
        var raider = WeightedNation(c, n => n.Realm.TechGroup is "nomad" || n.Realm.Religion is "sunni" && g.ProvincesOf(n.Code).Any(p => p.Coastal && p.Lat is > 28 and < 38 && p.Lon is > -10 and < 20));
        if (raider == null) return false;
        var victimProv = OwnedProvince(c, p => p.Owner != raider.Code && p.Population > 0.05
            && (raider.Realm.TechGroup == "nomad" ? p.Neighbors.Any(id => g.Provinces[id].Owner == raider.Code) : p.Coastal && p.Lat is > 30 and < 46 && p.Lon is > -10 and < 30 && g.Nations[p.Owner].Realm.Religion != raider.Realm.Religion));
        if (victimProv == null) return false;
        var victim = g.Nations[victimProv.Owner];
        var taken = Math.Round(victimProv.Population * 1000 * (0.005 + c.Rng.NextDouble() * 0.015), 1);
        Kill(c, victimProv, taken / 1000 / Math.Max(victimProv.Population, 0.001));
        victimProv.Unrest = Math.Min(100, victimProv.Unrest + 10);
        g.AddOpinion(victim.Code, raider.Code, -15);
        c.Event("military", raider.Realm.TechGroup == "nomad" ? $"Tatar raid on {victimProv.Name}" : $"Corsairs raid {victimProv.Name}",
            raider.Realm.TechGroup == "nomad"
                ? $"Horsemen of {raider.Name} swept through {victimProv.Name}, burning villages and driving some {taken:0}k captives south in chains to the slave markets."
                : $"Galleys of {raider.Name} fell on the coast of {victimProv.Name} at dawn. Some {taken:0}k men, women and children were carried off to be sold in the slave markets of the south.",
            victimProv.Id, victim.Code, raider.Code);
        return true;
    }

    private static bool Poisoning(Ctx c)
    {
        var n = WeightedNation(c, n => n.Realm.Legitimacy < 70);
        if (n == null) return false;
        var role = c.Rng.NextDouble() < 0.4 ? "head_of_state" : c.Pick(new[] { "head_of_government", "heir", "defence", "finance" });
        var victim = Characters.Holder(c.G, n.Code, role);
        if (victim == null) return false;
        var dies = c.Rng.NextDouble() < (role == "head_of_state" ? 0.35 : 0.55);
        var how = c.Pick(new[] { "poisoned at table", "stabbed on the stairs of the cathedral", "smothered in bed", "shot with a crossbow while hunting" });
        if (dies) MedievalRules.Die(c.G, victim, $"Murdered: {how}.", c.Report, c.Rng);
        else Characters.Remember(c.G, victim, $"Survived an attempt on my life ({how}).");
        c.Event("political", dies ? $"{victim.Title} {victim.Name} of {n.Name} murdered" : $"Attempt on the life of {victim.Name}",
            dies ? $"{victim.Name} was {how}. Rumour blames {c.Pick(new[] { "the queen's faction", "a rival lord", "foreign gold", "the heir's friends", "the Church" })}; the court is a nest of suspicion."
                 : $"{victim.Name} of {n.Name} survived being {how}. Servants were tortured for names; three were hanged.", Cap(c.G, n), n.Code);
        return true;
    }

    private static bool HeirVanishes(Ctx c)
    {
        var n = WeightedNation(c, n => n.Realm.Regency > 0 || n.Realm.Legitimacy < 50);
        if (n == null) return false;
        var heir = Characters.Holder(c.G, n.Code, "heir") ?? (n.Realm.Regency > 0 ? Characters.Holder(c.G, n.Code, "head_of_state") : null);
        if (heir == null || heir.Age > 20) return false;
        MedievalRules.Die(c.G, heir, "Disappeared in the keep; never seen again.", c.Report, c.Rng);
        n.Realm.Legitimacy = Math.Max(0, n.Realm.Legitimacy - 10);
        c.Event("political", $"The young {heir.Name} vanishes", $"{heir.Name}, {heir.Age}, was lodged in the great tower 'for safety' and has not been seen since. Few doubt what became of the child, or who profits.", Cap(c.G, n), n.Code);
        return true;
    }

    private static bool Omen(Ctx c)
    {
        var n = WeightedNation(c);
        if (n == null) return false;
        n.Stability = Math.Max(0, n.Stability - 2);
        c.Event("social", c.Pick(new[] { "A comet blazes in the sky", "Blood-red rain falls", "A two-headed calf is born" }) + $" over {n.Name}",
            $"Preachers in {n.Name} call it a sign of God's wrath; flagellants whip themselves bloody through the streets and the people wait for disaster.", Cap(c.G, n), n.Code);
        return true;
    }

    private static bool Tournament(Ctx c)
    {
        var n = WeightedNation(c, n => n.Realm.TechGroup is "western" or "eastern" && !c.G.Enemies(n.Code).Any());
        if (n == null) return false;
        n.Realm.Prestige = Math.Min(100, n.Realm.Prestige + 3);
        if (n.Realm.Estates.TryGetValue("nobility", out var nob)) nob.Loyalty = Math.Min(100, nob.Loyalty + 3);
        var dead = c.Rng.NextDouble() < 0.3;
        c.Event("social", $"Great tournament at the court of {n.Name}", $"Knights from across Christendom jousted for three days before the court of {n.Name}." + (dead ? " A lance through the visor killed a young lord in the lists; his family swears it was no accident." : ""), Cap(c.G, n), n.Code);
        return true;
    }

    private static bool Harvest(Ctx c)
    {
        var n = WeightedNation(c);
        if (n == null) return false;
        c.Do(new WorldAction { Type = "adjust_economy", Actor = n.Code, Amount = 1.5 });
        c.Event("economic", $"Bountiful harvest in {n.Name}", $"Granaries in {n.Name} are full for the first time in years; grain prices fall and the villages celebrate.", Cap(c.G, n), n.Code);
        return true;
    }

    private static bool Learning(Ctx c)
    {
        var n = WeightedNation(c, n => n.Realm.TechGroup is "western" or "muslim" or "chinese" or "indian");
        if (n == null) return false;
        n.Research.Points += 15;
        var what = n.Realm.TechGroup switch
        {
            "western" => "a new university is chartered and scholars flock to it",
            "muslim" => "astronomers at a new observatory compile tables of the stars",
            "chinese" => "the court commissions a vast encyclopedia of all knowledge",
            _ => "a great temple school draws scholars from far and wide",
        };
        c.Event("science", $"Learning flourishes in {n.Name}", $"In {n.Name}, {what}.", Cap(c.G, n), n.Code);
        return true;
    }

    private static bool BorderRaid(Ctx c)
    {
        var g = c.G;
        var n = WeightedNation(c, n => Neighbours(g, n.Code).Any(t => g.Opinion(n.Code, t) < -30));
        if (n == null) return false;
        var t = Neighbours(g, n.Code).Where(x => g.Opinion(n.Code, x) < -30).OrderBy(_ => c.Rng.Next()).First();
        var p = g.ProvincesOf(t).Where(q => q.Neighbors.Any(id => g.Provinces[id].Owner == n.Code)).OrderBy(_ => c.Rng.Next()).FirstOrDefault();
        if (p == null) return false;
        c.Do(new WorldAction { Type = "devastate", Province = p.Id, Amount = 8 + c.Rng.Next(0, 10) });
        g.AddOpinion(t, n.Code, -8);
        c.Event("military", $"Border raid into {p.Name}", $"Riders from {g.Nations[n.Code].Name} crossed into {p.Name}, stole cattle, burned a church with the villagers inside and rode home before {g.Nations[t].Name}'s men could catch them.", p.Id, n.Code, t);
        return true;
    }

    private static bool WitchHunt(Ctx c)
    {
        var n = WeightedNation(c, n => n.Realm.Religion is "catholic" && n.Stability < 55);
        if (n == null) return false;
        var p = c.G.ProvincesOf(n.Code).OrderByDescending(q => q.Unrest + c.Rng.NextDouble() * 20).FirstOrDefault();
        if (p == null) return false;
        p.Unrest = Math.Min(100, p.Unrest + 5);
        c.Event("social", $"Witch burnings in {p.Name}", $"After a hailstorm destroyed the vines, the people of {p.Name} accused a dozen women of witchcraft. Under torture they confessed to everything; they were burned in the market square.", p.Id, n.Code);
        return true;
    }
}
