using System.Text;

namespace Worldline.Api.Domain;

/// <summary>The medieval-only actions, and the lines the game master reads about realms each month.</summary>
public static partial class MedievalRules
{
    public static string Apply(GameState g, WorldAction a, Nation n, Random rng)
    {
        Nation Tgt() => g.FindNation(a.Target) ?? throw new ActionException($"unknown realm '{a.Target}'");
        Province Prov() => g.FindProvince(a.Province) ?? throw new ActionException($"unknown province '{a.Province}'");
        if (n == null) throw new ActionException("this action needs an acting realm");
        var r = n.Realm;

        switch (a.Type)
        {
            case "explore":
                return StartExpedition(g, n, a.Text, string.IsNullOrWhiteSpace(a.Province) ? null : Prov(), a.Amount, rng);
            case "found_colony":
                return FoundColony(g, n, Prov(), a.Amount);
            case "abandon_colony":
            {
                var p = Prov();
                var c = g.Colonies.FirstOrDefault(c => c.Province == p.Id && c.Owner == n.Code) ?? throw new ActionException($"{n.Name} has no colony in {p.Name}");
                g.Colonies.Remove(c);
                r.Colonists += c.Settlers * 0.5;
                return $"{n.Name} abandoned {c.Name}; half the settlers came home.";
            }
            case "native_relations":
                return DealWithNatives(g, n, Prov(), a.Text, rng);

            case "vassalize":
            {
                var t = Tgt();
                if (t.Code == n.Code) throw new ActionException("a realm cannot be its own vassal");
                if (t.Code == g.PlayerNation && n.Code != g.PlayerNation && !g.AtWar(n.Code, t.Code) && g.Wars.All(w => !w.Name.Contains(t.Name)))
                    throw new ActionException($"{t.Name} is the player's realm and swears fealty only after defeat");
                if (r.Liege == t.Code) throw new ActionException($"{n.Name} is itself {t.Name}'s vassal");
                var bond = a.Text.Trim().ToLowerInvariant() is "tributary" or "tribute" ? "tributary" : a.Text.Trim().ToLowerInvariant() == "union" ? "union" : "vassal";
                var war = g.WarBetween(n.Code, t.Code);
                if (war != null) { war.Attackers.Remove(t.Code); war.Defenders.Remove(t.Code); if (war.Attackers.Count == 0 || war.Defenders.Count == 0) g.Wars.Remove(war); }
                foreach (var p in g.ProvincesOf(t.Code).Where(p => p.Controller == n.Code)) p.Controller = t.Code;
                t.Realm.Liege = n.Code; t.Realm.Bond = bond; t.Realm.Fealty = 45;
                foreach (var v in VassalsOf(g, t.Code).ToList()) { v.Realm.Liege = n.Code; v.Realm.Fealty = Math.Min(v.Realm.Fealty, 45); }
                r.Prestige = Math.Min(100, r.Prestige + 6);
                return $"{t.Name} swore {(bond == "tributary" ? "to pay tribute to" : "fealty to")} {n.Name}.";
            }
            case "release_vassal":
            {
                var t = Tgt();
                if (t.Realm.Liege != n.Code) throw new ActionException($"{t.Name} is not {n.Name}'s vassal");
                t.Realm.Liege = ""; t.Realm.Bond = "";
                g.AddOpinion(t.Code, n.Code, 30);
                return $"{n.Name} released {t.Name} from its oaths.";
            }
            case "demand_tribute":
            {
                var t = Tgt();
                var amount = Math.Max(0.05, a.Amount);
                var fear = (g.ArmyStrength(n.Code) + 1) / (g.ArmyStrength(t.Code) + 1);
                if (t.Code != g.PlayerNation && fear > 2.5 && t.Realm.Liege == "")
                {
                    t.Realm.Liege = n.Code; t.Realm.Bond = "tributary"; t.Realm.Fealty = 35;
                    g.AddOpinion(t.Code, n.Code, -25);
                    return $"{t.Name} bowed to {n.Name}'s threats and will pay tribute.";
                }
                g.AddOpinion(t.Code, n.Code, -30);
                return t.Code == g.PlayerNation
                    ? $"{n.Name} demands {Era.Money(g.Era, amount)} a year in tribute from {t.Name}. Refusal will be taken as defiance."
                    : $"{t.Name} refused {n.Name}'s demand for tribute.";
            }
            case "grant_title":
            {
                var p = Prov();
                if (p.Owner != n.Code) throw new ActionException($"{p.Name} is not {n.Name}'s to grant");
                if (p.IsCapital) throw new ActionException("the crown will not grant away its capital");
                Nation v;
                if (!string.IsNullOrWhiteSpace(a.Target))
                {
                    v = Tgt();
                    if (v.Realm.Liege != n.Code) throw new ActionException($"{v.Name} is not {n.Name}'s vassal");
                    p.Owner = v.Code; p.Controller = v.Code;
                }
                else
                {
                    var name = string.IsNullOrWhiteSpace(a.Text) ? $"Duchy of {p.Name}" : a.Text.Trim();
                    ActionApplier.Apply(g, new WorldAction { Type = "independence", Actor = n.Code, Province = p.Id, Text = name }, rng);
                    v = g.Nations[p.Owner];
                    v.Realm.Religion = r.Religion; v.Realm.Culture = r.Culture; v.Realm.TechGroup = r.TechGroup; v.Realm.Known = [.. r.Known];
                    v.Realm.Liege = n.Code; v.Realm.Bond = "vassal"; v.Realm.Fealty = 70; v.Realm.Rank = 3; v.Government = "feudal_monarchy";
                    v.Research.Done = [.. n.Research.Done];
                    SeedEstates(v);
                    g.AddOpinion(v.Code, n.Code, 40);
                }
                if (r.Estates.TryGetValue("nobility", out var nob)) nob.Loyalty = Math.Min(100, nob.Loyalty + 6);
                r.Authority = Math.Max(0, r.Authority - 2);
                return $"{n.Name} granted {p.Name} to {v.Name} as a fief.";
            }
            case "arrange_marriage":
            {
                var t = Tgt();
                if (t.Code == n.Code) throw new ActionException("a dynasty cannot marry itself for advantage");
                g.AddOpinion(n.Code, t.Code, 25); g.AddOpinion(t.Code, n.Code, 25);
                if (!g.Treaties.Any(x => x.Type == "royal_marriage" && (x.A == n.Code && x.B == t.Code || x.A == t.Code && x.B == n.Code)))
                    g.Treaties.Add(new Treaty { Type = "royal_marriage", A = n.Code, B = t.Code, StartTurn = g.Turn });
                // A marriage into a weaker house sometimes leaves a claim on its throne.
                var claim = t.Realm.Claimant == "" && rng.NextDouble() < 0.25 && g.ArmyStrength(n.Code) > g.ArmyStrength(t.Code);
                if (claim) t.Realm.Claimant = n.Code;
                return $"The houses of {n.Name} and {t.Name} are joined by marriage{(string.IsNullOrWhiteSpace(a.Text) ? "" : $" ({a.Text.Trim()})")}." +
                       (claim ? $" Through it, {n.Name}'s heirs gain a claim to the throne of {t.Name}." : "");
            }
            case "designate_heir":
            {
                var c = Characters.Find(g, a.Text);
                if (c == null || c.Nation != n.Code || !c.Alive)
                    c = Characters.Create(g, n, "heir", rng, string.IsNullOrWhiteSpace(a.Text) ? RoyalName(g, n, rng, false) : a.Text.Trim());
                if (c.Role == "head_of_state") throw new ActionException($"{c.Name} already rules");
                var old = Characters.Holder(g, n.Code, "heir");
                if (old != null && old.Id != c.Id)
                {
                    old.Role = "courtier"; old.Title = "Disinherited prince"; old.Loyalty = Math.Max(0, old.Loyalty - 50);
                    Characters.Remember(g, old, $"Passed over for the succession in favour of {c.Name}.");
                    r.Legitimacy = Math.Max(0, r.Legitimacy - 5);
                }
                c.Role = "heir"; c.Title = Title(n, "heir"); c.Active = true;
                Characters.Remember(g, c, $"Named heir to the throne of {n.Name}.");
                return $"{n.Name}'s ruler named {c.Name} heir to the throne" + (old != null && old.Id != c.Id ? $", passing over {old.Name}, who will not forget it." : ".");
            }
            case "press_claim":
            {
                var t = Tgt();
                if (t.Code == n.Code) throw new ActionException("a ruler cannot claim their own throne");
                t.Realm.Claimant = n.Code;
                t.Realm.Legitimacy = Math.Max(0, t.Realm.Legitimacy - 8);
                g.AddOpinion(t.Code, n.Code, -35);
                return $"{n.Name} proclaims its ruler the rightful heir to the throne of {t.Name}; {t.Name}'s ruler's legitimacy is shaken.";
            }
            case "convert_province":
            {
                var p = Prov();
                if (p.Owner != n.Code) throw new ActionException($"{p.Name} is not {n.Name}'s");
                if (p.Religion == r.Religion) throw new ActionException($"{p.Name} already follows {r.Religion}");
                var cost = 0.03 + p.Population * 0.02;
                if (n.Treasury < cost) throw new ActionException($"{n.Name} cannot pay {Era.Money(g.Era, cost)} for the mission");
                n.Treasury -= cost;
                p.Unrest = Math.Min(100, p.Unrest + 15);
                var harsh = Policies.Has(n, "inquisition");
                if (rng.NextDouble() < (harsh ? 0.45 : 0.25))
                {
                    p.Religion = r.Religion;
                    return harsh
                        ? $"The inquisitors of {n.Name} forced {p.Name} to the {r.Religion} faith: the stubborn were burned or driven out, and the rest baptised."
                        : $"Missionaries of {n.Name} converted {p.Name} to the {r.Religion} faith.";
                }
                return $"Missionaries of {n.Name} preach in {p.Name}; the people resist ({(harsh ? "the inquisition makes martyrs" : "conversion takes time")}).";
            }
            case "change_religion":
            {
                var faith = a.Text.Trim().ToLowerInvariant();
                if (!Faiths.Contains(faith)) throw new ActionException($"faith must be one of {string.Join(", ", Faiths)}");
                if (faith == r.Religion) throw new ActionException($"{n.Name} already follows {faith}");
                var old = r.Religion;
                r.Religion = faith;
                if (r.Estates.TryGetValue("clergy", out var cl)) { cl.Loyalty = 10; cl.Privileges.Clear(); }
                n.Stability = Math.Max(0, n.Stability - 15);
                r.Legitimacy = Math.Max(0, r.Legitimacy - 15);
                r.Excommunicated = false;
                foreach (var p in g.ProvincesOf(n.Code)) p.Unrest = Math.Min(100, p.Unrest + (p.Religion == old ? 25 : 0));
                foreach (var o in g.Nations.Values.Where(o => o.Alive && o.Code != n.Code))
                    g.AddOpinion(o.Code, n.Code, o.Realm.Religion == faith ? 20 : o.Realm.Religion == old ? -40 : 0);
                return $"{n.Name}'s ruler renounced the {old} faith for {faith}. Priests denounce it from the pulpits and the realm is in uproar.";
            }
            case "call_crusade":
            {
                var t = Tgt();
                if (g.Church.Crusade != null) throw new ActionException("a holy war is already under way");
                var christian = FaithFamily(r.Religion) == "christian";
                if (christian && n.Code != g.Church.Papacy) throw new ActionException("only the Pope can call a crusade");
                if (!christian && (FaithFamily(r.Religion) != "muslim" || r.Rank > 1)) throw new ActionException("only the Pope or a great Muslim ruler can call a holy war");
                if (FaithFamily(t.Realm.Religion) == FaithFamily(r.Religion) && t.Realm.Religion == r.Religion) throw new ActionException($"{t.Name} shares {n.Name}'s faith");
                g.Church.Crusade = new Crusade { Kind = christian ? "crusade" : "jihad", CalledBy = n.Code, Target = t.Code, Religion = r.Religion, StartTurn = g.Turn, EndTurn = g.Turn + 24, Joined = [] };
                g.AddOpinion(t.Code, n.Code, -60);
                return $"{n.Name} proclaimed a {(christian ? "crusade" : "holy war")} against {t.Name}. The faithful are called to take up arms.";
            }
            case "excommunicate":
            {
                var t = Tgt();
                if (n.Code != g.Church.Papacy && n.Code != g.Church.Antipope) throw new ActionException("only the Pope can excommunicate");
                if (t.Realm.Religion != "catholic") throw new ActionException($"{t.Name} is not Catholic");
                if (a.Amount == 0 && t.Realm.Excommunicated) { t.Realm.Excommunicated = false; return $"The Pope lifted the excommunication of {t.Name}'s ruler."; }
                t.Realm.Excommunicated = true;
                t.Realm.Legitimacy = Math.Max(0, t.Realm.Legitimacy - 15);
                foreach (var v in VassalsOf(g, t.Code)) v.Realm.Fealty = Math.Max(0, v.Realm.Fealty - 15);
                return $"The Pope excommunicated the ruler of {t.Name}: the faithful are released from their oaths and the churches closed to them.";
            }
            case "estate_privilege":
            case "revoke_privilege":
            {
                var id = a.Target.Trim().ToLowerInvariant();
                if (!r.Estates.TryGetValue(id, out var e)) throw new ActionException("estate must be nobility, clergy or burghers");
                var priv = string.IsNullOrWhiteSpace(a.Text) ? "ancient liberties" : a.Text.Trim();
                if (a.Type == "estate_privilege")
                {
                    if (e.Privileges.Count >= 4) throw new ActionException($"the {id} already hold four privileges");
                    e.Privileges.Add(priv);
                    e.Loyalty = Math.Min(100, e.Loyalty + 15);
                    r.Authority = Math.Max(0, r.Authority - 6);
                    return $"{n.Name}'s ruler granted the {id} {priv}; their loyalty rises as the crown's power wanes.";
                }
                var match = e.Privileges.FirstOrDefault(x => x.Equals(priv, StringComparison.OrdinalIgnoreCase)) ?? e.Privileges.FirstOrDefault()
                            ?? throw new ActionException($"the {id} hold no privileges to revoke");
                e.Privileges.Remove(match);
                e.Loyalty = Math.Max(0, e.Loyalty - 25);
                r.Authority = Math.Min(100, r.Authority + 8);
                return $"{n.Name}'s ruler revoked the {id}' {match}. The crown is stronger, and the {id} are furious.";
            }
            case "hire_mercenaries":
            {
                var p = Prov();
                if (p.Controller != n.Code) throw new ActionException($"{n.Name} does not hold {p.Name}");
                var men = Math.Clamp(a.Amount <= 0 ? 3 : a.Amount, 0.5, 20);
                var cost = men * 0.05 * Policies.Mult(n, "mercenary_cost");
                if (n.Treasury < cost) throw new ActionException($"{n.Name} cannot pay {Era.Money(g.Era, cost)} for {men:0.#}k mercenaries");
                n.Treasury -= cost;
                var army = g.Armies.FirstOrDefault(x => x.Owner == n.Code && x.Province == p.Id);
                var company = new[] { "the White Company", "the Great Company", "the Company of the Star", "the Company of Saint George", "the Black Band", "the Catalan Company" }[rng.Next(6)];
                if (army == null)
                {
                    army = new Army { Id = $"A{g.NextArmyId++}", Name = $"Free Company ({company.Replace("the ", "")})", Owner = n.Code, Province = p.Id, Strength = 0, Morale = 0.8 };
                    g.Armies.Add(army);
                }
                Military.AddTroops(army, n, "men_at_arms", men);
                army.Experience = Math.Max(army.Experience, 40);
                return $"{n.Name} hired {company}: {men:0.#}k hardened men-at-arms at {p.Name} for {Era.Money(g.Era, cost)}. They fight for pay, and only while it lasts.";
            }
            case "raise_levies":
                return RaiseLevies(g, n, rng);
            case "dismiss_levies":
                return DismissLevies(g, n);
        }
        throw new ActionException($"unknown action '{a.Type}'");
    }

    // ------------------------------------------------------------------ the game master's digest

    public static void DigestPlayer(GameState g, Nation me, StringBuilder sb)
    {
        var r = me.Realm;
        var ruler = Characters.Holder(g, me.Code, "head_of_state");
        var heir = Characters.Holder(g, me.Code, "heir");
        sb.AppendLine($"Realm: {r.Religion}, {r.Culture}, house {r.Dynasty.Or("unknown")}; legitimacy {r.Legitimacy:0}, prestige {r.Prestige:0}, crown authority {r.Authority:0}" +
                      (r.Regency > 0 ? $", REGENCY for {r.Regency} more months" : "") + (r.Excommunicated ? ", ruler EXCOMMUNICATED" : "") +
                      (r.Claimant != "" ? $", throne claimed by {g.Nations.GetValueOrDefault(r.Claimant)?.Name ?? r.Claimant}" : ""));
        sb.AppendLine($"Ruler: {(ruler == null ? "none" : $"{ruler.Name} ({ruler.Title}, {ruler.Age})")}; heir: {(heir == null ? "NONE" : $"{heir.Name} ({heir.Age})")}");
        sb.AppendLine("Estates: " + string.Join("; ", r.Estates.Values.Select(e => $"{e.Id} loyalty {e.Loyalty:0} influence {e.Influence:0}" + (e.Privileges.Count > 0 ? $" [{string.Join(", ", e.Privileges)}]" : ""))));
        sb.AppendLine($"Levies {(r.LeviesRaised ? $"RAISED for {g.Turn - r.LeviesSince} months" : "at home")}; colonists ready {r.Colonists:0.#}k; ocean seafaring {Tech.Ocean(me):0.#}");
        if (r.Liege != "") sb.AppendLine($"Liege: {g.Nations.GetValueOrDefault(r.Liege)?.Name ?? r.Liege} ({r.Bond}, fealty {r.Fealty:0})");
        var vassals = VassalsOf(g, me.Code).ToList();
        if (vassals.Count > 0) sb.AppendLine("Vassals: " + string.Join("; ", vassals.Select(v => $"{v.Code} {v.Name} ({v.Realm.Bond}, fealty {v.Realm.Fealty:0})")));
        sb.AppendLine("Known regions: " + string.Join(", ", r.Known));
        var reachable = Geography.Regions.Where(x => !r.Known.Contains(x.Id) && (CannotReach(g, me, x.Id, true) == null || CannotReach(g, me, x.Id, false) == null)).Select(x => x.Id).ToList();
        if (reachable.Count > 0) sb.AppendLine("Could explore: " + string.Join(", ", reachable));
        foreach (var e in g.Expeditions.Where(e => e.Owner == me.Code).TakeLast(4))
            sb.AppendLine($"Expedition {e.Id} to {Geography.NameOf(e.Target)}: {e.Status}" + (e.Status == "sailing" ? $" ({e.Months} months out)" : $" — {e.Result}"));
        foreach (var c in g.Colonies.Where(c => c.Owner == me.Code))
        {
            var p = g.Provinces[c.Province];
            sb.AppendLine($"Colony {c.Name} in {p.Id} {p.Name}: {c.Settlers:0.#}k settlers, {c.Progress:0}% grown; {p.Natives:0}k {p.NativePeople.Or("natives")} (hostility {p.NativeHostility:0})");
        }
        var open = g.Provinces.Values.Where(p => p.Owner == "" && CannotColonize(g, me, p) == null).OrderBy(p => p.Natives).Take(6).ToList();
        if (open.Count > 0 && r.Colonists >= 0.5)
            sb.AppendLine("Could colonize: " + string.Join("; ", open.Select(p => $"{p.Id} {p.Name} ({p.Natives:0}k {p.NativePeople.Or("natives")})")));
        var foreign = g.ProvincesOf(me.Code).Where(p => p.Religion != "" && p.Religion != r.Religion).Take(6).ToList();
        if (foreign.Count > 0) sb.AppendLine("Provinces of other faiths: " + string.Join(", ", foreign.Select(p => $"{p.Name} ({p.Religion})")));
    }

    public static void DigestWorld(GameState g, Nation me, StringBuilder sb)
    {
        var c = g.Church;
        var parts = new List<string>();
        if (c.Papacy != "") parts.Add($"Pope at {g.Nations.GetValueOrDefault(c.Papacy)?.Name ?? c.Papacy}");
        if (c.Antipope != "") parts.Add($"rival pope backed by {g.Nations.GetValueOrDefault(c.Antipope)?.Name ?? c.Antipope} (Great Schism)");
        if (c.Emperor != "") parts.Add($"Holy Roman Emperor: ruler of {g.Nations.GetValueOrDefault(c.Emperor)?.Name ?? c.Emperor}");
        if (c.Crusade is { } cr) parts.Add($"{cr.Kind} against {g.Nations.GetValueOrDefault(cr.Target)?.Name ?? cr.Target} until turn {cr.EndTurn}, joined by {string.Join(", ", cr.Joined)}");
        if (parts.Count > 0) sb.AppendLine("Christendom and the faiths: " + string.Join("; ", parts));
        if (c.Discoveries.Count > 0)
            sb.AppendLine("Discoveries: " + string.Join("; ", c.Discoveries.TakeLast(8).Select(d => $"{d.Name} by {g.Nations.GetValueOrDefault(d.By)?.Name ?? d.By} ({d.Date})")));
        var foreignCols = g.Colonies.Where(x => x.Owner != me.Code).GroupBy(x => x.Owner).Select(gr => $"{gr.Key} {gr.Count()}").ToList();
        if (foreignCols.Count > 0) sb.AppendLine("Colonies of other realms: " + string.Join(", ", foreignCols));
        var weak = g.Nations.Values.Where(n => n.Alive && (n.Realm.Regency > 0 || n.Realm.Legitimacy < 35 || n.Realm.Claimant != "")).Take(8)
            .Select(n => $"{n.Code} {(n.Realm.Regency > 0 ? "regency" : n.Realm.Claimant != "" ? $"claimed by {n.Realm.Claimant}" : "weak ruler")}").ToList();
        if (weak.Count > 0) sb.AppendLine("Thrones in danger: " + string.Join(", ", weak));
    }
}
