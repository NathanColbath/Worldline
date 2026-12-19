using System.Globalization;

namespace Worldline.Api.Domain;

/// <summary>
/// One structured change to the world. The AI returns a list of these each turn, and the player's
/// direct commands (move army, set tax, recruit...) use the same shape. Unused fields are "" or 0.
/// </summary>
public sealed class WorldAction
{
    public string Type { get; set; } = "";
    public string Actor { get; set; } = "";
    public string Target { get; set; } = "";
    public string Province { get; set; } = "";
    public string Army { get; set; } = "";
    public double Amount { get; set; }
    public string Text { get; set; } = "";

    public override string ToString() =>
        $"{Type}({string.Join(", ", new[] { Actor, Target, Province, Army, Amount != 0 ? Amount.ToString(CultureInfo.InvariantCulture) : "", Text }.Where(s => !string.IsNullOrEmpty(s)))})";
}

public static class ActionTypes
{
    /// <summary>Action catalogue shown to the AI. Keep in sync with <see cref="ActionApplier"/>.</summary>
    public static readonly (string Type, string Help)[] Catalogue =
    [
        ("declare_war", "actor declares war on target. text = war goal. Target's allies join automatically."),
        ("make_peace", "actor and target end their war. Occupied land returns to owners unless transfer_province follows."),
        ("transfer_province", "province changes hands to target (peace terms, sales, cessions). actor = current owner."),
        ("annex", "actor absorbs the whole target nation (capitulation or voluntary union)."),
        ("independence", "province (one id or comma-separated ids) breaks away from actor as a new nation named in text."),
        ("form_alliance", "actor and target sign a defensive alliance."),
        ("break_alliance", "actor ends its alliance with target."),
        ("trade_deal", "actor and target sign a trade agreement. amount = size 0.1-2."),
        ("cancel_trade", "actor ends its trade agreement with target."),
        ("sanction", "actor imposes sanctions on target."),
        ("lift_sanctions", "actor lifts its sanctions on target."),
        ("military_access", "actor grants target's armies passage through its territory."),
        ("non_aggression", "actor and target sign a non-aggression pact."),
        ("change_opinion", "opinion between actor and target shifts by amount (-30..30)."),
        ("transfer_money", "actor sends amount (USD bn) of aid or loans to target."),
        ("move_army", "actor's army (id or name) marches toward province (id or name). Engine resolves movement and battles."),
        ("recruit", "actor raises amount thousand troops in its own province. text = infantry | mechanized | armour | artillery | airborne | marines | air."),
        ("assign_commander", "actor puts general text (character id or name) in command of army."),
        ("appoint", "actor appoints text (a new name, or an existing character id) to role target: head_of_state | head_of_government | foreign | finance | defence | intelligence | chief_of_staff | admiral | general."),
        ("dismiss", "actor removes character target (id or name) from office; a successor is found automatically."),
        ("remember", "character target (id or name) will remember text. Use for grudges, promises, triumphs and humiliations."),
        ("character_dies", "character target dies; text = cause. A successor takes over."),
        ("disband", "actor demobilises army."),
        ("set_tax", "actor sets tax rate to amount (0.05-0.6 share of GDP)."),
        ("set_spending", "actor sets civil spending to amount (0.05-0.5 share of GDP)."),
        ("invest", "actor starts a construction project costing amount (USD bn) in province; text = development | industry | fort | depot | shipyard | factory goods | factory tech (chip fab) | factory arms | mine metals | mine rare_earths | field energy | farm. Projects take months."),
        ("build_ship", "actor lays down amount hulls (1-6) of ship design text (a design name or hull: patrol, corvette, frigate, destroyer, cruiser, carrier, submarine, amphibious) at shipyard province."),
        ("move_fleet", "actor's fleet (army = fleet name or id) sails to sea text: Atlantic, Baltic, Mediterranean, Black Sea, Red Sea, Persian Gulf, Indian Ocean, Western Pacific, Eastern Pacific."),
        ("fleet_mission", "actor's fleet (army = fleet) takes mission text = patrol | blockade (cut enemy trade and landings) | raid (submarine war on shipping) | escort (protect own trade)."),
        ("enact_policy", "actor enacts policy text (conscription, professional_army, war_economy, naval_expansion, industrial_subsidies, research_program, stimulus, austerity, anti_corruption, free_trade, protectionism, rationing, green_transition, reserve_mandate, state_media, open_immigration, nuclear_program)."),
        ("repeal_policy", "actor repeals policy text."),
        ("build_network", "actor spends amount (USD bn) growing its spy network in target."),
        ("counter_intel", "actor spends amount (USD bn) on counter-intelligence."),
        ("spy_op", "actor runs covert operation text (steal_tech | sabotage | incite | election | smear) against target, optionally in province."),
        ("counter_terror", "actor spends amount (USD bn) on counter-terrorism forces."),
        ("raid_group", "actor raids or strikes the militant group text (name or id), at home or abroad."),
        ("set_command", "actor hands area text (army | navy | air) to high command (target = on) or takes it back (target = off); text = posture with target = defensive | balanced | aggressive."),
        ("assign_admiral", "actor puts officer text (character id or name) in command of fleet (army)."),
        ("rename_fleet", "actor renames fleet (army) to text."),
        ("transfer_ships", "actor moves amount ships of class text from fleet (army) to fleet target in the same sea (target empty = a new task force)."),
        ("refit_fleet", "actor repairs fleet (army) at a shipyard on its sea."),
        ("scrap_ships", "actor decommissions amount ships of class text from fleet (army)."),
        ("build_squadron", "actor orders a squadron of aircraft design text (name or frame: light_fighter, multirole, heavy_fighter, stealth_fighter, strike, bomber, drone, awacs) at airbase province."),
        ("rebase_squadron", "actor moves squadron (army = squadron name or id) to airbase province."),
        ("squadron_mission", "actor sets squadron (army) mission text = air_superiority | strike | support | patrol | reserve."),
        ("disband_squadron", "actor stands down squadron (army)."),
        ("buy_air", "actor orders amount units of text = fighters | strike | drones | missiles | air_defense."),
        ("air_strike", "actor bombs enemy province: text = industry | army | depot | infrastructure; amount = strike wings (0 = all available)."),
        ("missile_strike", "actor fires amount missile salvos at enemy province: text = industry | army | depot | infrastructure."),
        ("nuclear_alert", "actor sets its nuclear alert to amount (0-3). Deters enemies, alarms everyone."),
        ("nuclear_threat", "actor threatens target with nuclear weapons. May force concessions; always costs goodwill."),
        ("research", "actor researches technology text."),
        ("research_spending", "actor sets research spending to amount (share of GDP, 0-0.04)."),
        ("join_bloc", "actor applies to join trade bloc text (EU, ASEAN, MERCOSUR, USMCA, EAEU, GCC, AFCFTA)."),
        ("leave_bloc", "actor leaves its trade bloc."),
        ("propose_resolution", "actor tables a World Assembly resolution: text = condemn | sanctions | ceasefire | arms_embargo | climate, target = nation (or a war party for ceasefire)."),
        ("vote_resolution", "actor votes text = yes | no | abstain on resolution target (its id)."),
        ("grant_autonomy", "actor grants autonomy to province (calms separatists)."),
        ("crackdown", "actor cracks down on separatists in province."),
        ("referendum", "actor holds an independence referendum in province."),
        ("set_tariff", "actor sets its import tariff to amount (0-0.4)."),
        ("export_ban", "actor bans (amount 1) or allows (amount 0) exports of good text = food | energy | metals | rare_earths | goods | tech | arms."),
        ("stockpile", "actor builds a strategic reserve of good text worth amount months of consumption (0 = stop)."),
        ("close_strait", "actor closes (amount 1) or reopens (amount 0) the chokepoint named in text (hormuz, malacca, suez, bab, bosporus, gibraltar, panama, danish, sunda). Actor must control its shore."),
        ("supply_shock", "world supply of good text changes by amount percent (-40..40): cartel cuts, strikes, disasters, gluts, new fields."),
        ("adjust_stability", "actor's stability shifts by amount (-25..25) because of events."),
        ("adjust_economy", "actor's economic output shifts by amount percent (-15..15): booms, crashes, disasters."),
        ("adjust_unrest", "province unrest shifts by amount (-40..40)."),
        ("devastate", "province suffers amount (0-60) devastation: disasters, bombing, sabotage."),
        ("set_leader", "actor's head of government becomes text."),
        ("set_government", "actor's form of government becomes text."),
        ("set_goals", "record actor's strategic goals in text (memory for future turns)."),
    ];

    public static readonly string[] All = Catalogue.Select(c => c.Type).ToArray();
}

public static class ActionApplier
{
    /// <summary>Applies one action. Returns a human-readable result, or throws <see cref="ActionException"/>.</summary>
    public static string Apply(GameState g, WorldAction a, Random rng)
    {
        var actor = Need(g.FindNation(a.Actor), "actor", a.Actor, requireForAll: a.Type is not ("adjust_unrest" or "devastate" or "remember" or "character_dies" or "supply_shock"));
        if (a.Type == "set_command" && actor != null) return HighCommand.Set(g, actor, a.Text, a.Target);
        Nation? Tgt() => Need(g.FindNation(a.Target), "target", a.Target);
        Province Prov() => g.FindProvince(a.Province) ?? throw new ActionException($"unknown province '{a.Province}'");

        switch (a.Type)
        {
            case "declare_war":
            {
                var t = Tgt()!;
                if (t.Code == actor!.Code) throw new ActionException("a nation cannot declare war on itself");
                if (g.AtWar(actor.Code, t.Code)) throw new ActionException($"{actor.Name} is already at war with {t.Name}");
                g.Treaties.RemoveAll(x => (x.Type is "alliance" or "non_aggression" or "military_access" or "trade") &&
                    ((x.A == actor.Code && x.B == t.Code) || (x.A == t.Code && x.B == actor.Code)));
                var war = new War
                {
                    Id = $"W{g.NextWarId++}",
                    Name = string.IsNullOrWhiteSpace(a.Text) || a.Text.Length > 60 ? $"{actor.Name}–{t.Name} War" : a.Text,
                    Attackers = [actor.Code], Defenders = [t.Code], StartTurn = g.Turn, Goal = a.Text,
                };
                var joined = new List<string>();
                foreach (var tr in g.Treaties.Where(x => x.Type == "alliance" && (x.A == t.Code || x.B == t.Code)).ToList())
                {
                    var ally = tr.A == t.Code ? tr.B : tr.A;
                    if (ally == actor.Code || g.Allied(ally, actor.Code) || war.Defenders.Contains(ally)) continue;
                    war.Defenders.Add(ally);
                    joined.Add(g.Nations[ally].Name);
                }
                g.Wars.Add(war);
                g.AddOpinion(actor.Code, t.Code, -60);
                actor.Stability = Math.Max(0, actor.Stability - 3);
                t.WarSupport = Math.Min(100, t.WarSupport + 25);
                return $"{actor.Name} declared war on {t.Name}" + (joined.Count > 0 ? $"; allies joining: {string.Join(", ", joined)}" : "") + ".";
            }
            case "make_peace":
            {
                var t = Tgt()!;
                var war = g.WarBetween(actor!.Code, t.Code) ?? throw new ActionException($"{actor.Name} and {t.Name} are not at war");
                var sideA = war.Attackers.Contains(actor.Code) ? war.Attackers : war.Defenders;
                var sideB = sideA == war.Attackers ? war.Defenders : war.Attackers;
                var leaders = sideA[0] == actor.Code && sideB[0] == t.Code;
                var ending = leaders ? sideA.Concat(sideB).ToList() : [actor.Code, t.Code];
                if (leaders) g.Wars.Remove(war);
                else
                {
                    // A minor participant leaves the war separately.
                    var leaver = sideA[0] == actor.Code ? t.Code : actor.Code;
                    war.Attackers.Remove(leaver); war.Defenders.Remove(leaver);
                    if (war.Attackers.Count == 0 || war.Defenders.Count == 0) g.Wars.Remove(war);
                }
                foreach (var p in g.Provinces.Values.Where(p => ending.Contains(p.Owner) && ending.Contains(p.Controller) && p.Owner != p.Controller && !g.AtWar(p.Owner, p.Controller)))
                    p.Controller = p.Owner;
                foreach (var army in g.Armies.Where(x => ending.Contains(x.Owner)))
                {
                    var here = g.Provinces[army.Province];
                    if (!g.CanEnter(army.Owner, here.Controller) && g.Nations[army.Owner].CapitalProvince is { } cap)
                    { army.Province = cap; army.Target = null; army.Path.Clear(); }
                }
                g.AddOpinion(actor.Code, t.Code, 15);
                if (!g.HasTreaty("truce", actor.Code, t.Code))
                    g.Treaties.Add(new Treaty { Type = "truce", A = actor.Code, B = t.Code, StartTurn = g.Turn });
                return $"Peace between {actor.Name} and {t.Name}" + (leaders ? $"; the {war.Name} is over." : ".");
            }
            case "transfer_province":
            {
                var t = Tgt()!;
                var names = new List<string>();
                foreach (var key in SplitIds(a.Province))
                {
                    var p = g.FindProvince(key) ?? throw new ActionException($"unknown province '{key}'");
                    var from = g.Nations[p.Owner];
                    p.Owner = t.Code; p.Controller = t.Code;
                    if (p.IsCapital) { p.IsCapital = false; ReassignCapital(g, from); }
                    p.Unrest = Math.Min(100, p.Unrest + 15);
                    foreach (var army in g.Armies.Where(x => x.Province == p.Id && !g.CanEnter(x.Owner, t.Code)))
                        if (g.Nations[army.Owner].CapitalProvince is { } cap) army.Province = cap;
                    names.Add($"{p.Name} ({from.Name} → {t.Name})");
                }
                return "Territory changed hands: " + string.Join("; ", names) + ".";
            }
            case "annex":
            {
                var t = Tgt()!;
                if (t.Code == actor!.Code) throw new ActionException("cannot annex itself");
                foreach (var p in g.ProvincesOf(t.Code).ToList()) { p.Owner = actor.Code; p.Controller = actor.Code; p.IsCapital = false; p.Unrest = Math.Min(100, p.Unrest + 20); }
                foreach (var army in g.Armies.Where(x => x.Owner == t.Code)) army.Owner = actor.Code;
                actor.Productivity = (actor.Productivity + t.Productivity) / 2;
                t.Alive = false;
                g.Treaties.RemoveAll(x => x.A == t.Code || x.B == t.Code);
                foreach (var w in g.Wars) { w.Attackers.Remove(t.Code); w.Defenders.Remove(t.Code); }
                g.Wars.RemoveAll(w => w.Attackers.Count == 0 || w.Defenders.Count == 0);
                return $"{actor.Name} annexed {t.Name}.";
            }
            case "independence":
            {
                var ids = SplitIds(a.Province).Select(k => g.FindProvince(k) ?? throw new ActionException($"unknown province '{k}'")).ToList();
                if (ids.Count == 0) throw new ActionException("no provinces given");
                var name = string.IsNullOrWhiteSpace(a.Text) ? $"Free {ids[0].Name}" : a.Text.Trim();
                var code = NewCode(g, name);
                var parent = g.Nations[ids[0].Owner];
                var n = new Nation
                {
                    Code = code, Name = name, Color = $"hsl({rng.Next(0, 360)}, {45 + rng.Next(0, 20)}%, {45 + rng.Next(0, 15)}%)",
                    Government = "Provisional government", Stability = 40, WarSupport = 60, TaxRate = 0.2, CivilSpending = 0.17,
                    Productivity = parent.Productivity, MilitaryQuality = Math.Max(0.5, parent.MilitaryQuality - 0.2),
                    CapitalProvince = ids[0].Id, Goals = "Secure independence and recognition.",
                };
                foreach (var p in ids) { p.Owner = code; p.Controller = code; if (p.IsCapital) { p.IsCapital = false; ReassignCapital(g, parent); } }
                ids[0].IsCapital = true;
                n.Population = ids.Sum(p => p.Population);
                n.ManpowerCap = n.Population * 1000 * 0.012;
                n.Manpower = n.ManpowerCap * 0.5;
                g.Nations[code] = n;
                g.Armies.Add(new Army { Id = $"A{g.NextArmyId++}", Name = "Militia", Owner = code, Province = ids[0].Id, Strength = Math.Round(Math.Max(3, n.Population * 4), 1), Morale = 0.8 });
                foreach (var army in g.Armies.Where(x => ids.Any(p => p.Id == x.Province) && x.Owner == parent.Code))
                    if (parent.CapitalProvince is { } cap) army.Province = cap;
                g.AddOpinion(code, parent.Code, -50);
                return $"{name} declared independence from {parent.Name} ({string.Join(", ", ids.Select(p => p.Name))}).";
            }
            case "form_alliance":
            {
                var t = Tgt()!;
                if (g.AtWar(actor!.Code, t.Code)) throw new ActionException("cannot ally an enemy at war");
                if (g.HasTreaty("alliance", actor.Code, t.Code)) throw new ActionException("already allied");
                g.Treaties.Add(new Treaty { Type = "alliance", A = actor.Code, B = t.Code, StartTurn = g.Turn });
                g.AddOpinion(actor.Code, t.Code, 25);
                return $"{actor.Name} and {t.Name} formed an alliance.";
            }
            case "break_alliance": return RemoveTreaty(g, "alliance", actor!, Tgt()!, -25, "ended their alliance");
            case "trade_deal":
            {
                var t = Tgt()!;
                if (g.HasTreaty("trade", actor!.Code, t.Code)) throw new ActionException("trade deal already exists");
                g.Treaties.Add(new Treaty { Type = "trade", A = actor.Code, B = t.Code, StartTurn = g.Turn, Value = Math.Clamp(a.Amount <= 0 ? 0.5 : a.Amount, 0.1, 2) });
                g.AddOpinion(actor.Code, t.Code, 10);
                return $"{actor.Name} and {t.Name} signed a trade agreement.";
            }
            case "cancel_trade": return RemoveTreaty(g, "trade", actor!, Tgt()!, -10, "cancelled their trade agreement");
            case "sanction":
            {
                var t = Tgt()!;
                if (g.Treaties.Any(x => x.Type == "sanctions" && x.A == actor!.Code && x.B == t.Code)) throw new ActionException("sanctions already in place");
                g.Treaties.Add(new Treaty { Type = "sanctions", A = actor!.Code, B = t.Code, StartTurn = g.Turn });
                g.Treaties.RemoveAll(x => x.Type == "trade" && ((x.A == actor.Code && x.B == t.Code) || (x.A == t.Code && x.B == actor.Code)));
                g.AddOpinion(actor.Code, t.Code, -20);
                return $"{actor.Name} imposed sanctions on {t.Name}.";
            }
            case "lift_sanctions":
            {
                var t = Tgt()!;
                var n = g.Treaties.RemoveAll(x => x.Type == "sanctions" && x.A == actor!.Code && x.B == t.Code);
                if (n == 0) throw new ActionException("no sanctions to lift");
                g.AddOpinion(actor!.Code, t.Code, 10);
                return $"{actor.Name} lifted sanctions on {t.Name}.";
            }
            case "military_access":
            {
                var t = Tgt()!;
                if (g.HasTreaty("military_access", actor!.Code, t.Code)) throw new ActionException("access already granted");
                g.Treaties.Add(new Treaty { Type = "military_access", A = actor.Code, B = t.Code, StartTurn = g.Turn });
                return $"{actor.Name} granted military access to {t.Name}.";
            }
            case "non_aggression":
            {
                var t = Tgt()!;
                if (g.AtWar(actor!.Code, t.Code)) throw new ActionException("they are at war");
                if (g.HasTreaty("non_aggression", actor.Code, t.Code)) throw new ActionException("pact already exists");
                g.Treaties.Add(new Treaty { Type = "non_aggression", A = actor.Code, B = t.Code, StartTurn = g.Turn });
                g.AddOpinion(actor.Code, t.Code, 10);
                return $"{actor.Name} and {t.Name} signed a non-aggression pact.";
            }
            case "change_opinion":
            {
                var t = Tgt()!;
                var d = (int)Math.Clamp(a.Amount, -30, 30);
                g.AddOpinion(actor!.Code, t.Code, d);
                return $"Relations {actor.Name}–{t.Name} {(d >= 0 ? "+" : "")}{d}.";
            }
            case "transfer_money":
            {
                var t = Tgt()!;
                var amt = Math.Clamp(a.Amount, 0, Math.Max(0, actor!.Gdp * 0.05));
                if (amt <= 0) throw new ActionException("amount must be positive");
                actor.Treasury -= amt;
                if (actor.Treasury < 0) { actor.Debt -= actor.Treasury; actor.Treasury = 0; }
                t.Treasury += amt;
                g.AddOpinion(actor.Code, t.Code, (int)Math.Min(20, 3 + amt));
                return $"{actor.Name} sent ${amt:0.#}bn to {t.Name}.";
            }
            case "move_army":
            {
                var army = g.FindArmy(actor!.Code, a.Army) ?? throw new ActionException($"{actor.Name} has no army '{a.Army}'");
                var p = Prov();
                if (p.Id == army.Province) { army.Target = null; army.Path.Clear(); return $"{actor.Name} {army.Name} holds at {p.Name}."; }
                var route = Engine.FindPath(g, army.Province, p.Id, actor.Code);
                if (route.Count == 0)
                    throw new ActionException($"{army.Name} has no route to {p.Name}: armies may only enter their own, allied, enemy (at war) or military-access territory");
                army.Target = p.Id;
                army.Path = route;
                var op = string.IsNullOrWhiteSpace(a.Text) ? "" : $" ({a.Text})";
                return $"{actor.Name} {army.Name} ordered toward {p.Name}{op}.";
            }
            case "recruit":
            {
                var p = Prov();
                if (p.Owner != actor!.Code || p.Controller != actor.Code) throw new ActionException($"{p.Name} is not held by {actor.Name}");
                var amt = Math.Round(Math.Clamp(a.Amount, 1, Math.Max(1, actor.Manpower)), 1);
                if (actor.Manpower < 1) throw new ActionException($"{actor.Name} has no manpower left");
                var type = Military.Types.Contains(a.Text.Trim().ToLowerInvariant()) ? a.Text.Trim().ToLowerInvariant() : "infantry";
                if (type == "marines" && !p.Coastal) throw new ActionException("marines must be raised in a coastal province");
                var cost = amt * Engine.UpkeepPerThousand(actor) * 4 * Military.CostFactor(type);
                actor.Manpower -= amt;
                actor.Treasury -= cost;
                if (actor.Treasury < 0) { actor.Debt -= actor.Treasury; actor.Treasury = 0; }
                var existing = g.Armies.FirstOrDefault(x => x.Owner == actor.Code && x.Province == p.Id);
                if (existing != null) { Military.AddTroops(existing, actor, type, amt); existing.Morale = Math.Max(0.5, existing.Morale - 0.1); }
                else
                {
                    var count = g.Armies.Count(x => x.Owner == actor.Code);
                    var army = new Army { Id = $"A{g.NextArmyId++}", Name = $"{World.Ordinal(count + 1)} Army", Owner = actor.Code, Province = p.Id, Strength = 0, Morale = 0.6 };
                    Military.AddTroops(army, actor, type, amt);
                    g.Armies.Add(army);
                }
                return $"{actor.Name} raised {amt:0.#}k {type} troops in {p.Name} (${cost:0.##}bn).";
            }
            case "disband":
            {
                var army = g.FindArmy(actor!.Code, a.Army) ?? throw new ActionException($"{actor.Name} has no army '{a.Army}'");
                g.Armies.Remove(army);
                actor.Manpower = Math.Min(actor.ManpowerCap, actor.Manpower + army.Strength * 0.8);
                return $"{actor.Name} disbanded {army.Name}.";
            }
            case "assign_commander":
            {
                var army = g.FindArmy(actor!.Code, a.Army) ?? throw new ActionException($"{actor.Name} has no army '{a.Army}'");
                var c = Characters.Find(g, a.Text) ?? throw new ActionException($"unknown character '{a.Text}'");
                if (c.Nation != actor.Code || !c.Alive) throw new ActionException($"{c.Name} cannot command {actor.Name}'s forces");
                if (c.Role is not ("general" or "chief_of_staff" or "admiral")) throw new ActionException($"{c.Name} is not a military officer");
                var old = army.CommanderId != null ? g.Characters.FirstOrDefault(x => x.Id == army.CommanderId) : null;
                if (old != null) { old.ArmyId = null; Characters.Remember(g, old, $"Replaced as commander of the {army.Name} by {c.Name}."); }
                if (c.ArmyId != null) { var prev = g.Armies.FirstOrDefault(x => x.Id == c.ArmyId); if (prev != null) prev.CommanderId = null; }
                c.ArmyId = army.Id; c.Active = true;
                army.CommanderId = c.Id;
                Characters.Remember(g, c, $"Given command of the {army.Name}.");
                return $"{c.Name} now commands {actor.Name}'s {army.Name}.";
            }
            case "appoint":
            {
                var role = a.Target.Trim().ToLowerInvariant();
                string[] roles = [.. Characters.CivilRoles, "chief_of_staff", "admiral", "general"];
                if (!roles.Contains(role)) throw new ActionException($"unknown role '{a.Target}'");
                if (role == "general")
                {
                    var gen = Characters.Create(g, actor!, "general", rng, string.IsNullOrWhiteSpace(a.Text) ? null : a.Text);
                    Characters.Remember(g, gen, "Promoted to general.");
                    return $"{actor.Name} promoted {gen.Name} to general.";
                }
                var c = Characters.Appoint(g, actor!, role, a.Text, rng, "appointed by the government");
                return $"{actor.Name} appointed {c.Name} as {c.Title}.";
            }
            case "dismiss":
            {
                var c = Characters.Find(g, string.IsNullOrWhiteSpace(a.Target) ? a.Text : a.Target) ?? throw new ActionException($"unknown character '{a.Target}'");
                if (c.Nation != actor!.Code) throw new ActionException($"{c.Name} does not serve {actor.Name}");
                var role = c.Role;
                Characters.Retire(g, c, $"Dismissed from office by the government of {actor.Name}.");
                if (role != "general") Characters.Appoint(g, actor, role, null, rng, $"replacing {c.Name}");
                return $"{actor.Name} dismissed {c.Name} ({c.Title}).";
            }
            case "remember":
            {
                var c = Characters.Find(g, a.Target) ?? throw new ActionException($"unknown character '{a.Target}'");
                Characters.Remember(g, c, a.Text);
                return $"{c.Name} will remember this.";
            }
            case "character_dies":
            {
                var c = Characters.Find(g, a.Target) ?? throw new ActionException($"unknown character '{a.Target}'");
                if (!c.Alive) throw new ActionException($"{c.Name} is already dead");
                var role = c.Role;
                Characters.Retire(g, c, string.IsNullOrWhiteSpace(a.Text) ? "Died." : $"Died: {a.Text}", dies: true);
                if (role != "general" && g.Nations.TryGetValue(c.Nation, out var cn)) Characters.Appoint(g, cn, role, null, rng, $"succeeding the late {c.Name}");
                return $"{c.Name} has died.";
            }
            case "set_tax":
                actor!.TaxRate = Math.Round(Math.Clamp(a.Amount, 0.05, 0.6), 3);
                return $"{actor.Name} set taxes to {actor.TaxRate:P0} of GDP.";
            case "set_spending":
                actor!.CivilSpending = Math.Round(Math.Clamp(a.Amount, 0.05, 0.5), 3);
                return $"{actor.Name} set civil spending to {actor.CivilSpending:P0} of GDP.";
            case "invest":
            {
                var p = Prov();
                return Construction.Start(g, actor!, p, a.Text, a.Amount);
            }
            case "build_ship": return Navy.Build(g, actor!, Prov(), a.Text, (int)Math.Max(1, a.Amount));
            case "move_fleet": return Navy.Move(g, actor!, a.Army, a.Text);
            case "fleet_mission": return Navy.SetMission(g, actor!, a.Army, a.Text);
            case "enact_policy":
            {
                var pol = Policies.Find(a.Text) ?? throw new ActionException($"unknown policy '{a.Text}'");
                if (actor!.Code == g.PlayerNation && actor.Politics.Parties.Count > 0 && !actor.Policies.Contains(pol.Id))
                {
                    var support = Politics.Support(actor, pol.Id);
                    if (support < 50 && a.Amount < 0.5)
                        throw new ActionException($"Parliament blocked {pol.Name}: only {support:0}% support. You can enact it by decree (approval -8, stability -3).");
                    if (support < 50) { actor.Politics.Approval = Math.Max(0, actor.Politics.Approval - 8); actor.Stability = Math.Max(0, actor.Stability - 3); return Policies.Enact(g, actor, pol.Id, $"by decree over parliament ({support:0}% support)"); }
                    return Policies.Enact(g, actor, pol.Id, $"passed by parliament ({support:0}%)");
                }
                return Policies.Enact(g, actor, pol.Id, "government decision");
            }
            case "repeal_policy": return Policies.Repeal(g, actor!, a.Text, "government decision");
            case "build_network": return Espionage.BuildNetwork(g, actor!, Tgt()!, a.Amount);
            case "counter_intel": return Espionage.CounterIntel(g, actor!, a.Amount);
            case "spy_op": return Espionage.Plan(g, actor!, Tgt()!, a.Text, a.Province);
            case "buy_air": return Strategic.Order(g, actor!, a.Text, a.Amount);
            case "build_squadron": return AirUnits.Build(g, actor!, Prov(), a.Text);
            case "set_command": return HighCommand.Set(g, actor!, a.Text, a.Target);
            case "counter_terror": return Terrorism.Invest(g, actor!, a.Amount);
            case "raid_group": return Terrorism.Raid(g, actor!, a.Text, rng);
            case "assign_admiral": return Navy.AssignAdmiral(g, actor!, a.Army, a.Text);
            case "rename_fleet": return Navy.Rename(g, actor!, a.Army, a.Text);
            case "transfer_ships": return Navy.Transfer(g, actor!, a.Army, a.Text, (int)Math.Max(1, a.Amount), a.Target);
            case "refit_fleet": return Navy.Refit(g, actor!, a.Army);
            case "scrap_ships": return Navy.Scrap(g, actor!, a.Army, a.Text, (int)Math.Max(1, a.Amount));
            case "rebase_squadron": return AirUnits.Rebase(g, actor!, a.Army, Prov());
            case "squadron_mission": return AirUnits.SetMission(g, actor!, a.Army, a.Text);
            case "disband_squadron": return AirUnits.Disband(g, actor!, a.Army);
            case "air_strike": return Strategic.Strike(g, actor!, Prov(), a.Text, a.Amount, false, rng);
            case "missile_strike": return Strategic.Strike(g, actor!, Prov(), a.Text, a.Amount, true, rng);
            case "nuclear_alert": return Strategic.SetAlert(g, actor!, (int)a.Amount);
            case "nuclear_threat": return Strategic.Threaten(g, actor!, Tgt()!, rng);
            case "nuclear_strike": return Strategic.NuclearStrike(g, actor!, Prov(), null, rng);
            case "research": return Tech.Choose(actor!, a.Text);
            case "research_spending": return Tech.SetSpending(actor!, a.Amount);
            case "join_bloc": return Assembly.Join(g, actor!, a.Text);
            case "leave_bloc": return Assembly.Leave(g, actor!);
            case "propose_resolution": return Assembly.Propose(g, actor!, a.Text, a.Target);
            case "vote_resolution": return Assembly.Vote(g, actor!, a.Target, a.Text);
            case "grant_autonomy": return Population.Autonomy(g, actor!, Prov());
            case "crackdown": return Population.Crackdown(g, actor!, Prov());
            case "referendum": return Population.Referendum(g, actor!, Prov(), rng);
            case "set_tariff": return Trade.SetTariff(g, actor!, a.Amount);
            case "export_ban": return Trade.ExportBan(g, actor!, a.Text, a.Amount >= 0.5);
            case "stockpile": return Trade.Stockpile(g, actor!, a.Text, a.Amount);
            case "close_strait": return Trade.SetStrait(g, actor!, a.Text, a.Amount >= 0.5);
            case "supply_shock": return Trade.Shock(g, a.Text, a.Amount);
            case "adjust_stability":
                actor!.Stability = Math.Clamp(actor.Stability + Math.Clamp(a.Amount, -25, 25), 0, 100);
                return $"{actor.Name} stability {(a.Amount >= 0 ? "+" : "")}{Math.Clamp(a.Amount, -25, 25):0}.";
            case "adjust_economy":
                actor!.Productivity *= 1 + Math.Clamp(a.Amount, -15, 15) / 100;
                return $"{actor.Name} economy {(a.Amount >= 0 ? "+" : "")}{Math.Clamp(a.Amount, -15, 15):0.#}%.";
            case "adjust_unrest":
            {
                var p = Prov();
                p.Unrest = Math.Clamp(p.Unrest + Math.Clamp(a.Amount, -40, 40), 0, 100);
                return $"Unrest in {p.Name} {(a.Amount >= 0 ? "+" : "")}{Math.Clamp(a.Amount, -40, 40):0}.";
            }
            case "devastate":
            {
                var p = Prov();
                p.Devastation = Math.Clamp(p.Devastation + Math.Clamp(a.Amount, 0, 60), 0, 100);
                return $"{p.Name} devastated (+{Math.Clamp(a.Amount, 0, 60):0}).";
            }
            case "set_leader":
                if (string.IsNullOrWhiteSpace(a.Text)) throw new ActionException("leader name required");
                Characters.Appoint(g, actor!, "head_of_government", a.Text.Trim(), rng, "took power");
                return $"{actor.Name} is now led by {actor.Leader}.";
            case "set_government":
                if (string.IsNullOrWhiteSpace(a.Text)) throw new ActionException("government required");
                actor!.Government = a.Text.Trim();
                return $"{actor.Name} government: {actor.Government}.";
            case "set_goals":
                actor!.Goals = a.Text.Trim();
                return $"{actor.Name} goals updated.";
            default:
                throw new ActionException($"unknown action type '{a.Type}'");
        }
    }

    private static Nation? Need(Nation? n, string role, string raw, bool requireForAll = true)
    {
        if (n == null && requireForAll) throw new ActionException($"unknown {role} '{raw}'");
        if (n is { Alive: false }) throw new ActionException($"{n.Name} no longer exists");
        return n;
    }

    private static string RemoveTreaty(GameState g, string type, Nation a, Nation b, int opinion, string verb)
    {
        var n = g.Treaties.RemoveAll(x => x.Type == type && ((x.A == a.Code && x.B == b.Code) || (x.A == b.Code && x.B == a.Code)));
        if (n == 0) throw new ActionException($"no {type} treaty between {a.Name} and {b.Name}");
        g.AddOpinion(a.Code, b.Code, opinion);
        return $"{a.Name} and {b.Name} {verb}.";
    }

    private static IEnumerable<string> SplitIds(string s) =>
        s.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static void ReassignCapital(GameState g, Nation n)
    {
        var next = g.ProvincesOf(n.Code).Where(p => p.Controller == n.Code).OrderByDescending(p => p.Gdp).FirstOrDefault()
            ?? g.ProvincesOf(n.Code).FirstOrDefault();
        n.CapitalProvince = next?.Id;
        if (next != null) next.IsCapital = true;
    }

    private static string NewCode(GameState g, string name)
    {
        var letters = new string(name.Where(char.IsLetter).Select(char.ToUpperInvariant).ToArray());
        var baseCode = (letters + "XXX")[..3];
        var code = baseCode;
        for (var i = 0; g.Nations.ContainsKey(code); i++) code = baseCode[..2] + (char)('A' + i % 26) + (i >= 26 ? (i / 26).ToString() : "");
        return code;
    }
}

public sealed class ActionException(string message) : Exception(message);
