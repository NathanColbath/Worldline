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
        ("sanction", "actor imposes sanctions on target: text = measures separated by , (trade, finance, arms, travel) or empty for all. Repeat to widen them."),
        ("lift_sanctions", "actor lifts its sanctions on target: text = measures to lift, or empty for all."),
        ("set_currency", "actor changes its currency: text = settings separated by ; name=, code=, symbol=, devalue=PERCENT, revalue=PERCENT, peg=USD|EUR|CODE|float, union=EUR or union=leave, print=AMOUNT (USD billions of new money: fills the treasury, feeds inflation)."),
        ("call_sanctions", "actor asks its allies and friends to join its sanctions on target; each decides for itself."),
        ("ultimatum", "actor issues an ultimatum to target: text = demands separated by ; (pay=AMOUNT, cede=PROVINCE_ID, lift_sanctions, break_alliance=CODE, access, peace, withdraw, custom=WORDS), province = consequence (war | sanctions | none), amount = months to answer (1-6). The target accepts or refuses; refusal leaves the actor to make good on the threat or lose credibility."),
        ("military_access", "actor grants target's armies passage through its territory."),
        ("non_aggression", "actor and target sign a non-aggression pact."),
        ("change_opinion", "opinion between actor and target shifts by amount (-30..30)."),
        ("transfer_money", "actor gives amount (USD bn) to target as a grant, aid, bribe or payment that is never repaid."),
        ("loan", "actor lends amount (USD bn) to target, repaid monthly with interest; text = terms such as \"36 months at 6%\" (default 24 months, 5%). Use this, not transfer_money, for any credit line or loan. army = months to draw it down for a credit line (money arrives monthly, repayment starts after)."),
        ("repudiate_loan", "actor (the borrower) stops paying its loans from target."),
        ("effect", "catch-all for anything no other action covers: changes actor's stat target by amount, once or every month. target = treasury (money, USD bn) | debt | economy (% output) | growth (pts/yr) | stability | war_support | manpower (k) | quality | research | opinion | tariff | population (%) | unrest, development, devastation (need province) | legitimacy, prestige (1400). army = months to repeat (0 or empty = once). text = reason; add \"from:CODE\" to name the other side (the payer of a treasury flow, the other nation for opinion). Example: 12 months of Chinese aid at 2bn a month = effect(actor=player, target=treasury, amount=2, army=12, text=\"Chinese aid from:CHN\"). Repayable credit is a loan instead."),
        ("invest_abroad", "actor's state or companies invest amount (USD bn) in target's economy, optionally in province: target's output rises, relations improve."),
        ("share_tech", "actor shares technology with target: amount = months of actor's research handed over (default 6); text = field or technology name."),
        ("arms_sale", "actor sells weapons worth amount (USD bn) to target, who pays for them: target's forces improve. text = what (fighters, missiles, air defence, drones, tanks...)."),
        ("move_army", "actor's army (id or name) marches toward province (id or name). Engine resolves movement and battles."),
        ("set_stance", "actor's army takes a standing order: text = hold (garrison where it stands, +20% defence, the high command leaves it alone) | defend (only fights on actor's own soil) | raid (plunders nearby enemy land, at war only) | free."),
        ("launch_operation", "actor launches a named operation: army = one or more army ids separated by commas; province = objective; text = offensive | siege | landing | raid | defend | withdraw, optionally followed by \":Name\". The armies work toward it month after month and progress is reported."),
        ("cancel_operation", "actor calls off operation text (id or name)."),
        ("establish_base", "actor asks target for a base: text = land | naval | air; province = site in target (optional); amount = monthly rent (optional). target may refuse; a base gives supply, passage through target's land and somewhere to station troops. target = actor builds a fortified hub at home."),
        ("grant_base", "actor (the host) lets target open a base on actor's soil: text = land | naval | air; province optional; amount = monthly rent. Use for basing agreements already agreed."),
        ("close_base", "actor closes its base (or, as host, evicts the foreign base) text = base id or province name."),
        ("lend_army", "actor puts its army under target's command (an expeditionary force): target moves and fights with it, actor still pays for it and can recall it."),
        ("send_troops", "actor sends amount thousand troops from its armies to target as an expeditionary force; they arrive at province (target's capital if empty) under target's command."),
        ("recall_army", "actor recalls its lent army (or, as the receiver, sends it home) text or army = army id or name."),
        ("buy_concession", "actor buys a resource concession (RGO) in a foreign province: amount = extraction levels (1-5, default 1). Output there rises and actor takes half the extra every month. The host may refuse."),
        ("grant_concession", "actor (the host) grants target a resource concession in province (actor picks the best if empty): amount = levels. target pays for the works."),
        ("nationalize", "actor seizes a foreign concession on its soil: text = concession id or province; amount = compensation paid (0 = none). The investor will be angry."),
        ("answer_request", "actor answers a pending foreign request (base or concession): text = request id; amount = 1 to accept, 0 to refuse."),
        ("recruit", "actor raises amount thousand troops in its own province. text = infantry | mechanized | armour | artillery | airborne | marines | air."),
        ("assign_commander", "actor puts general text (character id or name) in command of army (an army id, or an army group id). With target = a formation name, commands that formation of the army. Seniority: brigade needs Colonel+, division Brigadier+, army Lieutenant General+, army group General+."),
        ("promote_officer", "actor promotes (text = up, or a rank name) or demotes (text = down) officer target (character id). Ranks: Colonel, Brigadier General, Major General, Lieutenant General, General, Field Marshal (navy: Captain to Fleet Admiral). At most 2 of the top rank. Passed-over officers resent it."),
        ("form_army_group", "actor forms an army group: text = name (optional), army = army ids separated by , (optional)."),
        ("set_army_group", "actor moves army into army group target (id or name), or target = none to answer to the high command directly."),
        ("disband_army_group", "actor disbands army group target."),
        ("rename_army_group", "actor renames army group target to text."),
        ("transfer_formation", "actor moves formation text from army to army target; both armies in the same province."),
        ("appoint", "actor appoints text (a new name, or an existing character id) to role target: head_of_state | head_of_government | foreign | finance | defence | intelligence | chief_of_staff | admiral | general."),
        ("dismiss", "actor removes character target (id or name) from office; a successor is found automatically."),
        ("remember", "character target (id or name) will remember text. Use for grudges, promises, triumphs and humiliations."),
        ("character_dies", "character target dies; text = cause. A successor takes over."),
        ("disband", "actor demobilises army."),
        ("set_tax", "actor sets tax rate to amount (0.05-0.6 share of GDP)."),
        ("set_spending", "actor sets civil spending to amount (0.05-0.5 share of GDP)."),
        ("invest", "actor starts a construction project costing amount (USD bn) in province; text = extraction (expands the province's resource output one level; instant) | development | industry | fort | depot | shipyard | factory goods | factory tech (chip fab) | factory arms | mine metals | mine rare_earths | field energy | farm. Projects take months."),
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
        ("market_shock", "financial markets move: actor = the nation (leave empty for the whole world); amount = -1 (crash, bank run, panic) to 1 (rally, bubble); text = why. Feeds confidence, growth and recessions for months."),
        ("stimulus", "actor's government spends amount (default 2% of output) to revive confidence and growth for six months; it adds to debt."),
        ("adjust_stability", "actor's stability shifts by amount (-25..25) because of events."),
        ("adjust_economy", "actor's economic output shifts by amount percent (-15..15): booms, crashes, disasters."),
        ("adjust_unrest", "province unrest shifts by amount (-40..40)."),
        ("devastate", "province suffers amount (0-60) devastation: disasters, bombing, sabotage."),
        ("set_leader", "actor's head of government becomes text."),
        ("set_government", "actor's form of government becomes text (e.g. absolute monarchy, military junta, one-party state, parliamentary republic). Parliament, elections and offices follow it automatically."),
        ("set_rate", "actor's central bank sets its policy rate to amount (% a year). Only works if the government controls the bank."),
        ("central_bank", "actor's central bank: text = control (the government takes over rate setting) or independent."),
        ("fund_deposit", "actor moves amount (USD bn) from the treasury into its sovereign wealth fund; fund_withdraw takes it back."),
        ("fund_withdraw", "actor takes amount (USD bn) out of its sovereign wealth fund into the treasury."),
        ("request_bailout", "actor asks the international lender for an emergency bailout (only in a debt crisis or with a junk rating); conditions apply."),
        ("nationalize_corp", "actor nationalises company target (id or name) based in it; break_up_corp splits it; court_corp spends to win it over."),
        ("break_up_corp", "actor breaks up company target (antitrust)."),
        ("court_corp", "actor courts company target with contracts and favours."),
        ("occupation_policy", "actor's occupation policy: text = lenient or harsh. Harsh suppresses but breeds partisans and war crimes."),
        ("prisoner_policy", "actor's treatment of prisoners of war: text = geneva or harsh."),
        ("exchange_prisoners", "actor and enemy target exchange prisoners of war."),
        ("install_puppet", "actor installs a puppet government in target, whose capital it holds; ends their war."),
        ("peace_conference", "actor proposes peace terms to enemy target: text = \"cede=prov1,prov2; reparations=20; prisoners\". Accepted or refused on war score, exhaustion and strength."),
        ("build_production", "actor opens amount new production lines; text = ammo or fuel (stockpiles run down in war)."),
        ("build_rail", "actor extends its military railways (faster resupply at home)."),
        ("cyber_invest", "actor invests in cyber: text = offense or defense."),
        ("cyber_attack", "actor hacks target: text = grid | banks | military | elections | ports. May be traced back."),
        ("buy_drones", "actor buys amount hundred combat drones."),
        ("drone_strike", "actor's drones strike enemy army (army = id or name)."),
        ("launch_satellites", "actor launches amount satellites (better intelligence and targeting)."),
        ("build_asat", "actor builds an anti-satellite missile."),
        ("asat_strike", "actor shoots down target's satellites (world outrage, debris)."),
        ("hire_pmc", "actor hires amount thousand contractors from private military company target, deployed to province."),
        ("proxy_war", "actor secretly funds one side in target's conflicts: text = rebels or government, amount = USD bn a month."),
        ("end_proxy", "actor stops funding its side in target."),
        ("create_institution", "actor founds an institution: a council, guild, court, assembly, board... target = its name; text = settings separated by ; " +
            "e.g. \"template=council; powers=planning,oversight,veto_policy; seats=15; voting=majority; independence=45; chair=President of the Council; purpose=...; rule=Meets monthly in closed session.; rule=...\". " +
            "templates council|guild|court|assembly|board|war_council; powers planning|revenue|trade|oversight|security|tribunal|propaganda|welfare|public_voice|military|science|diplomacy|veto_policy|war_consent|special (max 5); " +
            "voting majority|supermajority|unanimity|chair. veto_policy and war_consent bind the government: the engine holds a vote."),
        ("change_institution", "actor reshapes institution target (id or name). text = settings separated by ;: name=, kind=, purpose=, chair=(person), chair_title=, powers=a,b, add_power=, remove_power=, rule= (adds one), drop_rule=N, seats=, voting=, independence=0-100, budget=USD bn a month, pack=N (adds loyalists), purge=N (expels opponents), suspend, restore."),
        ("institution_act", "institution target (id or name) of actor takes a decision or acts: text = what it did, in one sentence (start with \"Refused\" if it refuses). Use it to answer the player's instruction to an institution; pair it with effect for any change in numbers."),
        ("dissolve_institution", "actor abolishes institution target (id or name); its chair leaves office."),
        ("set_institutions", "actor changes parts of its state: text = settings separated by ; e.g. \"parliament=off; elections=off; abolish=head_of_government; title:head_of_state=King; legislature=Royal Council; restore=foreign\". Offices: head_of_government, foreign, finance, defence, intelligence, opposition. New offices: \"create=Minister of Propaganda:propaganda\" (portfolio economy|revenue|security|propaganda|welfare|military|science|diplomacy|special), remove them with \"remove=Minister of Propaganda\"."),
        ("split_army", "actor splits army (id) in two where it stands: amount = thousands of troops for the new army (default half), or text = formation names separated by , to move exactly those formations."),
        ("merge_armies", "actor merges army target (id) into army (id); both must stand in the same province."),
        ("set_goals", "record actor's strategic goals in text (memory for future turns)."),
        ("set_ambition", "give actor (not the player) a concrete ambition it will chase: text = kind | title, kind = conquer (target + province ids) | alliance (target) | subvert (target) | custom (anything, however bold); amount = months to achieve it (default 36)."),
        ("start_scheme", "actor begins a grand scheme: an extraordinary project that takes months (moon base, wonder weapon, mega-canal, cloning lab...). text = name, target = payoff kind (economy | stability | research | military | prestige | dread), amount = total cost (USD bn; 0 = about 8% of GDP), province = where. It is billed monthly and pays off when complete."),
        ("cancel_scheme", "actor abandons its grand scheme text (name or id)."),
    ];

    /// <summary>Medieval-only actions, and medieval wording for shared ones.</summary>
    public static readonly (string Type, string Help)[] MedievalCatalogue =
    [
        ("transfer_money", "actor pays amount (millions of ducats) to target: gift, dowry, ransom, subsidy or bribe that is never repaid."),
        ("loan", "actor lends amount (millions of ducats) to target, repaid monthly with interest; text = terms such as \"36 months at 12%\" (default 24 months, 10%). Use this for any loan or credit from bankers or princes. army = months to draw it down (a line of credit)."),
        ("invest_abroad", "actor's merchants and bankers invest amount (millions of ducats) in target's lands, optionally in province: target's wealth grows."),
        ("share_tech", "actor shares learning or craft with target (masons, shipwrights, gunfounders, scholars): amount = months of learning handed over; text = what."),
        ("arms_sale", "actor sells arms, armour, horses or guns worth amount (millions of ducats) to target, who pays: target's host improves. text = what."),
        ("establish_base", "actor asks target for a garrison: text = land (castle garrison) | naval (harbour); province = site in target (optional); amount = yearly fee. target may refuse."),
        ("grant_base", "actor (the host) lets target keep a garrison or harbour on actor's soil: text = land | naval; province optional; amount = fee."),
        ("send_troops", "actor sends amount thousand men (a free company or royal contingent) to fight for target; they arrive at province (target's capital if empty) under target's command."),
        ("buy_concession", "actor's merchants buy a charter (mines, salt pans, alum, spice gardens) in a foreign province: amount = levels (1-5). Output rises and actor takes half the extra. The host may refuse."),
        ("grant_concession", "actor (the host) grants target a trading or mining charter in province: amount = levels; target pays."),
        ("nationalize", "actor seizes a foreign charter on its soil: text = charter id or province; amount = compensation."),
        ("recruit", "actor raises amount thousand troops in its own province. text = levy | men_at_arms | knights | archers | crossbowmen | horse_archers | bombards."),
        ("appoint", "actor appoints text (a new name, or an existing character id) to role target: head_of_state (the ruler) | head_of_government (chancellor) | foreign (envoy) | finance (steward) | defence (marshal) | intelligence (spymaster) | chief_of_staff (constable) | admiral | general."),
        ("set_tax", "actor sets the tax burden to amount (0.03-0.3 share of the realm's wealth). High taxes anger the estates."),
        ("set_spending", "actor sets court and administration spending to amount (0.03-0.3 share of the realm's wealth)."),
        ("invest", "actor starts a work costing amount (millions of ducats) in province; text = development (roads, markets, mills) | industry (guild workshops) | fort (castle walls) | depot (granary and arsenal) | shipyard | factory goods (cloth and craft workshops) | factory arms (armoury) | factory tech (scriptorium and school) | mine metals | mine rare_earths (spice or luxury plantation) | field energy (timber and charcoal) | farm (drainage, new fields) | cathedral | university. Works take months."),
        ("build_ship", "actor lays down amount hulls (1-6) of type text (cog, galley, great_galley, carrack, caravel, war_galley, or a design name) at shipyard province."),
        ("enact_policy", "actor adopts policy text (" + string.Join(", ", Policies.For(Domain.Era.Medieval).Select(p => p.Id)) + ")."),
        ("build_network", "actor spends amount (M ducats) on agents, informers and envoys in target."),
        ("counter_intel", "actor spends amount (M ducats) rooting out foreign agents."),
        ("spy_op", "actor runs a covert scheme text (steal_tech | sabotage | incite | smear) against target, optionally in province."),
        ("set_command", "actor hands area text (army | navy) to its marshal (target = on) or takes it back (target = off); text = posture with target = defensive | balanced | aggressive."),
        ("research", "actor pursues advance text."),
        ("research_spending", "actor sets spending on learning and invention to amount (share of wealth, 0-0.04)."),
        ("export_ban", "actor bans (amount 1) or allows (amount 0) exports of good text = food (grain) | energy (timber and fuel) | metals (iron and copper) | rare_earths (spices and silk) | goods (cloth and crafts) | tech (books and instruments) | arms (arms and armour)."),
        ("stockpile", "actor fills its granaries and stores with good text worth amount months of need (0 = stop)."),
        ("close_strait", "actor closes (amount 1) or reopens (amount 0) a strait it holds: bosporus, gibraltar, danish (Øresund), hormuz, malacca, bab, alexandria (the Egyptian spice portage)."),
        ("start_scheme", "actor begins a grand work that takes months (a cathedral, a great wall, an alchemists' tower, a treasure fleet...). text = name, target = payoff kind (economy | stability | research | military | prestige | dread), amount = total cost (M ducats; 0 = about 8% of the realm's wealth), province = where. It is billed monthly and pays off when complete."),
        ("set_leader", "actor's ruler is replaced by text (usurpation or deposition; succession by death is automatic)."),
        ("set_government", "actor's form of rule becomes text (feudal monarchy, merchant republic, theocracy…)."),
        ("explore", "actor sends an expedition toward world region text (a region id from the digest) from province (a port for sea voyages); amount = funding in M ducats (0.05-2). Ocean voyages need the right ships and navigation. The engine decides what they find."),
        ("found_colony", "actor sends amount thousand settlers (from its colonists) to found a colony in province (unowned land in a region the actor knows)."),
        ("abandon_colony", "actor abandons its colony in province."),
        ("native_relations", "actor deals with the natives of province: text = trade | gifts | treaty | drive_out (war on them) | convert."),
        ("vassalize", "target swears fealty to actor (after defeat or by agreement). text = vassal | tributary."),
        ("release_vassal", "actor frees vassal target from fealty."),
        ("demand_tribute", "actor demands amount (M ducats) of yearly tribute from target, who pays or refuses (refusal is grounds for war)."),
        ("grant_title", "actor grants province to its vassal target (or creates a new vassal named in text if target is empty)."),
        ("arrange_marriage", "actor's dynasty marries into target's: relations improve and a claim may arise. text = who marries whom."),
        ("designate_heir", "actor names text (character id or name) as heir to the throne."),
        ("press_claim", "actor declares a dynastic claim to target's throne (grounds for war; target's legitimacy suffers)."),
        ("convert_province", "actor sends missionaries to convert province to the actor's faith (takes months, raises unrest)."),
        ("change_religion", "actor's realm adopts faith text (a dramatic act: the estates and neighbours react)."),
        ("call_crusade", "actor (the Papacy for a crusade, a great Muslim ruler for a jihad) calls a holy war against target; faithful realms may join."),
        ("excommunicate", "the Pope (actor) excommunicates target's ruler (Catholic realms only), or lifts it with amount 0."),
        ("estate_privilege", "actor grants privilege text to estate target (nobility | clergy | burghers): loyalty rises, crown authority falls."),
        ("revoke_privilege", "actor revokes privilege text from estate target: authority rises, that estate's loyalty falls."),
        ("hire_mercenaries", "actor hires amount thousand mercenaries (a free company or condottieri) to appear in province; costly upkeep."),
        ("raise_levies", "actor calls its vassals' and peasants' levies to arms: manpower and troops surge, harvest and treasury suffer."),
        ("dismiss_levies", "actor sends its levies home."),
    ];

    private static readonly Dictionary<string, string> MedievalHelp = MedievalCatalogue.ToDictionary(c => c.Type, c => c.Help);

    /// <summary>The catalogue an era's game master sees: its own actions, with its own wording.</summary>
    public static IEnumerable<(string Type, string Help)> For(string era)
    {
        if (era != Domain.Era.Medieval) return Catalogue.Where(c => Domain.Era.Allows(era, c.Type));
        var shared = Catalogue.Where(c => Domain.Era.Allows(era, c.Type)).Select(c => (c.Type, MedievalHelp.GetValueOrDefault(c.Type, c.Help)));
        var own = MedievalCatalogue.Where(c => Catalogue.All(x => x.Type != c.Type));
        return shared.Concat(own).ToList();
    }

    public static readonly string[] All = Catalogue.Select(c => c.Type).Concat(MedievalCatalogue.Select(c => c.Type)).Distinct().ToArray();
}

public static class ActionApplier
{
    /// <summary>Applies one action. Returns a human-readable result, or throws <see cref="ActionException"/>.</summary>
    public static string Apply(GameState g, WorldAction a, Random rng)
    {
        if (!Era.Allows(g.Era, a.Type)) throw new ActionException($"'{a.Type}' does not exist in this era");
        var actor = Need(g.FindNation(a.Actor), "actor", a.Actor, requireForAll: a.Type is not ("effect" or "market_shock" or "adjust_unrest" or "devastate" or "remember" or "character_dies" or "supply_shock"));
        if (Era.IsMedievalAction(a.Type)) return MedievalRules.Apply(g, a, actor!, rng);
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
                if (Bodies.Consent(g, actor, "war_consent", $"war on {t.Name}", (actor.WarSupport - 50) / 50) is { } nay)
                    throw new ActionException($"The {nay.Body.Name} refused to consent to war on {t.Name} ({nay.Vote.Yes}\u2013{nay.Vote.No}). Win it over, pack it with loyalists, strip its war consent or suspend it first.");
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
                    joined.Add(g.Nations[ally].Name + (tr.Secret ? " (a secret ally until now)" : ""));
                    tr.Secret = false;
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
                    if (p.Owner == "") throw new ActionException($"{p.Name} belongs to no realm; found a colony there instead");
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
                if (g.IsMedieval())
                {
                    n.Era = g.Era; n.Government = "feudal_monarchy"; n.TaxRate = 0.1; n.CivilSpending = 0.08; n.ManpowerCap = n.Population * 1000 * 0.01;
                    n.Goals = "Hold what was won and keep the old masters out.";
                    n.Realm = new RealmState
                    {
                        Religion = ids[0].Religion != "" ? ids[0].Religion : parent.Realm.Religion, Culture = ids[0].Culture != "" ? ids[0].Culture : parent.Realm.Culture,
                        TechGroup = parent.Realm.TechGroup, Known = [.. parent.Realm.Known], Dynasty = name.Split(' ').Last(), Legitimacy = 40, Rank = 3,
                    };
                    n.Research.Done = [.. parent.Research.Done];
                    n.Trade.FoodNeed = parent.Trade.FoodNeed;
                    MedievalRules.SeedRealm(n);
                }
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
                // Computer-run nations sometimes keep a pact secret, for the player's intelligence to uncover.
                var secret = actor.Code != g.PlayerNation && t.Code != g.PlayerNation && rng.NextDouble() < 0.3;
                g.Treaties.Add(new Treaty { Type = "alliance", A = actor.Code, B = t.Code, StartTurn = g.Turn, Secret = secret });
                g.AddOpinion(actor.Code, t.Code, 25);
                if (secret) return $"{actor.Name} and {t.Name} formed a secret alliance.";
                return $"{actor.Name} and {t.Name} formed an alliance.";
            }
            case "break_alliance": return RemoveTreaty(g, "alliance", actor!, Tgt()!, -25, "ended their alliance");
            case "trade_deal":
            {
                var t = Tgt()!;
                if (g.HasTreaty("trade", actor!.Code, t.Code)) throw new ActionException("trade deal already exists");
                var other = actor.Code == g.PlayerNation ? t.Code : t.Code == g.PlayerNation ? actor.Code : null;
                g.Treaties.Add(new Treaty { Type = "trade", A = actor.Code, B = t.Code, StartTurn = g.Turn, Value = Math.Clamp(a.Amount <= 0 ? 0.5 : a.Amount, 0.1, 2),
                    FlowAtStart = other != null ? g.Nations[g.PlayerNation].Trade.Partners.GetValueOrDefault(other) : -1 });
                g.AddOpinion(actor.Code, t.Code, 10);
                return $"{actor.Name} and {t.Name} signed a trade agreement.";
            }
            case "cancel_trade": return RemoveTreaty(g, "trade", actor!, Tgt()!, -10, "cancelled their trade agreement");
            case "sanction": return Sanctions.Impose(g, actor!, Tgt()!, a.Text);
            case "lift_sanctions": return Sanctions.Lift(g, actor!, Tgt()!, a.Text);
            case "set_currency": return Currency.Set(g, actor!, a.Text);
            case "call_sanctions": return Sanctions.CallCoalition(g, actor!, Tgt()!, rng);
            case "ultimatum": return Sanctions.Issue(g, actor!, Tgt()!, a.Text, a.Province, (int)a.Amount);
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
                var d = (int)Math.Clamp(a.Amount, -30 * Realism.Scale(g), 30 * Realism.Scale(g));
                g.AddOpinion(actor!.Code, t.Code, d);
                return $"Relations {actor.Name}–{t.Name} {(d >= 0 ? "+" : "")}{d}.";
            }
            case "transfer_money":
            {
                var t = Tgt()!;
                var amt = Math.Clamp(a.Amount, 0, Math.Max(0, actor!.Gdp * 0.05 * Realism.Scale(g)));
                if (amt <= 0) throw new ActionException("amount must be positive");
                actor.Treasury -= amt;
                if (actor.Treasury < 0) { actor.Debt -= actor.Treasury; actor.Treasury = 0; }
                t.Treasury += amt;
                g.AddOpinion(actor.Code, t.Code, (int)Math.Min(20, 3 + amt));
                return $"{actor.Name} sent {Era.Money(g, amt)} to {t.Name}.";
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
                var type = Military.ParseType(g.Era, a.Text);
                if (type == "bombards" && !actor.Research.Done.Contains("bombards")) throw new ActionException($"{actor.Name} cannot cast great bombards yet");
                if (type == "knights" && actor.Realm.TechGroup is "mesoamerican" or "andean" or "north_american" or "oceanic") throw new ActionException("there are no horses here");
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
                    var army = new Army { Id = $"A{g.NextArmyId++}", Name = g.IsMedieval() ? MedievalRules.HostName(g, actor, p) : $"{World.Ordinal(count + 1)} Army", Owner = actor.Code, Province = p.Id, Strength = 0, Morale = 0.6 };
                    Military.AddTroops(army, actor, type, amt);
                    g.Armies.Add(army);
                }
                return $"{actor.Name} raised {amt:0.#}k {type.Replace('_', ' ')} in {p.Name} ({Era.Money(g, cost)}).";
            }
            case "split_army": return Warfare.Split(g, actor!, a.Army, a.Amount, a.Text);
            case "merge_armies": return Warfare.Merge(g, actor!, a.Army, a.Target);
            case "disband":
            {
                var army = g.FindArmy(actor!.Code, a.Army) ?? throw new ActionException($"{actor.Name} has no army '{a.Army}'");
                g.Armies.Remove(army);
                actor.Manpower = Math.Min(actor.ManpowerCap, actor.Manpower + army.Strength * 0.8);
                return $"{actor.Name} disbanded {army.Name}.";
            }
            case "assign_commander" when OrderOfBattle.FindGroup(g, actor!.Code, a.Army) is { } grp:
                return OrderOfBattle.AssignGroup(g, actor, grp, Characters.Find(g, a.Text) ?? throw new ActionException($"unknown character '{a.Text}'"), actor.Code == g.PlayerNation);
            case "assign_commander" when !string.IsNullOrWhiteSpace(a.Target):
                return OrderOfBattle.AssignFormation(g, actor!, g.FindArmy(actor!.Code, a.Army) ?? throw new ActionException($"{actor.Name} has no army '{a.Army}'"), a.Target,
                    Characters.Find(g, a.Text) ?? throw new ActionException($"unknown character '{a.Text}'"), actor.Code == g.PlayerNation);
            case "promote_officer": return OrderOfBattle.Promote(g, actor!, a.Target, a.Text);
            case "form_army_group": return OrderOfBattle.FormGroup(g, actor!, a.Text, a.Army);
            case "set_army_group": return OrderOfBattle.SetGroup(g, actor!, a.Army, a.Target);
            case "disband_army_group": return OrderOfBattle.DisbandGroup(g, actor!, string.IsNullOrWhiteSpace(a.Target) ? a.Army : a.Target);
            case "rename_army_group": return OrderOfBattle.RenameGroup(g, actor!, string.IsNullOrWhiteSpace(a.Target) ? a.Army : a.Target, a.Text);
            case "transfer_formation": return OrderOfBattle.Transfer(g, actor!, a.Army, a.Target, a.Text);
            case "assign_commander":
            {
                var army = g.FindArmy(actor!.Code, a.Army) ?? throw new ActionException($"{actor.Name} has no army '{a.Army}'");
                var c = Characters.Find(g, a.Text) ?? throw new ActionException($"unknown character '{a.Text}'");
                if (c.Nation != actor.Code || !c.Alive) throw new ActionException($"{c.Name} cannot command {actor.Name}'s forces");
                if (c.Role is not ("general" or "chief_of_staff" or "admiral")) throw new ActionException($"{c.Name} is not a military officer");
                OrderOfBattle.CheckArmyCommand(g, c, actor.Code == g.PlayerNation);
                OrderOfBattle.Vacate(g, c);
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
                if (Institutions.IsCreated(role) && Institutions.CreatedOffice(actor!, role) == null)
                    role = actor!.Constitution.Offices.FirstOrDefault(o => o.Title.Equals(a.Target.Trim(), StringComparison.OrdinalIgnoreCase))?.Id ?? role;
                if (!Institutions.IsCreated(role) && actor!.Constitution.Offices.FirstOrDefault(o => o.Title.Equals(a.Target.Trim(), StringComparison.OrdinalIgnoreCase)) is { } named) role = named.Id;
                if (!roles.Contains(role) && Institutions.CreatedOffice(actor!, role) == null) throw new ActionException($"unknown role '{a.Target}'");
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
                return $"{actor.Name} set taxes to {actor.TaxRate:P0} of {(g.IsMedieval() ? "the realm's wealth" : "GDP")}.";
            case "set_spending":
                actor!.CivilSpending = Math.Round(Math.Clamp(a.Amount, 0.05, 0.5), 3);
                return $"{actor.Name} set {(g.IsMedieval() ? "household and court spending" : "civil spending")} to {actor.CivilSpending:P0} of {(g.IsMedieval() ? "the realm's wealth" : "GDP")}.";
            case "invest":
            {
                var p = Prov();
                if (a.Text.Contains("extraction", StringComparison.OrdinalIgnoreCase) || a.Text.Trim().Equals("rgo", StringComparison.OrdinalIgnoreCase))
                    return Concessions.BuildOwn(g, actor!, p);
                return Construction.Start(g, actor!, p, a.Text, a.Amount);
            }
            case "set_stance": return Warfare.SetStance(g, actor!, a.Army, a.Text);
            case "launch_operation": return Warfare.Launch(g, actor!, a.Army, Prov(), a.Text, rng);
            case "cancel_operation": return Warfare.Cancel(g, actor!, string.IsNullOrWhiteSpace(a.Text) ? a.Army : a.Text);
            case "establish_base":
            {
                var host = g.FindNation(a.Target) ?? actor!;
                return Warfare.EstablishBase(g, actor!, host, g.FindProvince(a.Province), a.Text, a.Amount, granted: false);
            }
            case "grant_base": return Warfare.EstablishBase(g, Tgt()!, actor!, g.FindProvince(a.Province), a.Text, a.Amount, granted: true);
            case "close_base": return Warfare.CloseBase(g, actor!, string.IsNullOrWhiteSpace(a.Text) ? a.Province : a.Text);
            case "lend_army": return Warfare.LendArmy(g, actor!, a.Army, Tgt()!, granted: false);
            case "send_troops": return Warfare.SendTroops(g, actor!, Tgt()!, a.Amount, string.IsNullOrWhiteSpace(a.Province) ? null : a.Province, granted: false);
            case "recall_army": return Warfare.Recall(g, actor!, string.IsNullOrWhiteSpace(a.Army) ? a.Text : a.Army);
            case "buy_concession":
                return Concessions.Buy(g, actor!, g.FindProvince(a.Province), (int)Math.Round(a.Amount), granted: false, host: g.FindNation(a.Target));
            case "grant_concession":
            {
                var p = g.FindProvince(a.Province) ?? Concessions.PickSite(g, actor!.Code, Tgt()!.Code) ?? throw new ActionException($"{actor!.Name} has no province to offer");
                if (p.Owner != actor!.Code) throw new ActionException($"{p.Name} is not {actor.Name}'s to grant");
                return Concessions.Buy(g, Tgt()!, p, (int)Math.Round(a.Amount), granted: true);
            }
            case "nationalize": case "nationalise": return Concessions.Nationalise(g, actor!, string.IsNullOrWhiteSpace(a.Text) ? a.Province : a.Text, a.Amount);
            case "answer_request": return Warfare.Answer(g, actor!, a.Text.Trim(), a.Amount >= 0.5);
            case "build_ship": return Navy.Build(g, actor!, Prov(), a.Text, (int)Math.Max(1, a.Amount));
            case "move_fleet": return Navy.Move(g, actor!, a.Army, a.Text);
            case "fleet_mission": return Navy.SetMission(g, actor!, a.Army, a.Text);
            case "enact_policy":
            {
                var pol = Policies.Find(a.Text) ?? throw new ActionException($"unknown policy '{a.Text}'");
                if (!actor!.Policies.Contains(pol.Id) && actor.Bodies.Any(b => Bodies.Has(b, "veto_policy")))
                {
                    var pop = actor.Politics.Parties.Count > 0 ? (Politics.Support(actor, pol.Id) - 50) / 50 : 0;
                    if (Bodies.Consent(g, actor, "veto_policy", pol.Name, pop) is { } veto)
                    {
                        if (a.Amount < 0.5)
                            throw new ActionException($"The {veto.Body.Name} voted down {pol.Name} ({veto.Vote.Yes}\u2013{veto.Vote.No}). You can enact it by decree over the {veto.Body.Name} (approval -4, and its members turn against you).");
                        Bodies.Overruled(g, actor, veto.Body, pol.Name);
                    }
                }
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
            case "market_shock": return Markets.Shock(g, actor, a.Amount, a.Text);
            case "stimulus": return Markets.Stimulus(g, actor!, a.Amount);
            case "adjust_stability":
            {
                var lim = 25 * Realism.Scale(g);
                actor!.Stability = Math.Clamp(actor.Stability + Math.Clamp(a.Amount, -lim, lim), 0, 100);
                return $"{actor.Name} stability {(a.Amount >= 0 ? "+" : "")}{Math.Clamp(a.Amount, -lim, lim):0}.";
            }
            case "adjust_economy":
            {
                var lim = 15 * Realism.Scale(g);
                actor!.Productivity *= 1 + Math.Clamp(a.Amount, -lim, lim) / 100;
                return $"{actor.Name} economy {(a.Amount >= 0 ? "+" : "")}{Math.Clamp(a.Amount, -lim, lim):0.#}%.";
            }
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
                if (actor!.Code == g.PlayerNation && g.PlayerCharacterId != "") throw new ActionException("the player's leader is replaced only by the player");
                Characters.Appoint(g, actor, Institutions.LeaderRole(actor), a.Text.Trim(), rng, "took power");
                return $"{actor.Name} is now led by {actor.Leader}.";
            case "set_government":
                if (string.IsNullOrWhiteSpace(a.Text)) throw new ActionException("government required");
                return Institutions.ChangeGovernment(g, actor!, a.Text, rng);
            case "set_institutions":
                return Institutions.Change(g, actor!, a.Text, rng);
            case "create_institution": return Bodies.Create(g, actor!, a.Target, a.Text, rng);
            case "set_rate" or "central_bank" or "fund_deposit" or "fund_withdraw" or "request_bailout": return Banking.Command(g, actor!, a, rng);
            case "nationalize_corp" or "break_up_corp" or "court_corp": return Corporations.Command(g, actor!, a);
            case "occupation_policy" or "prisoner_policy" or "exchange_prisoners" or "install_puppet": return WarAftermath.Command(g, actor!, a, rng);
            case "peace_conference": return WarAftermath.Conference(g, actor!, Tgt()!, a.Text, rng);
            case "build_production" or "build_rail" or "cyber_invest" or "cyber_attack" or "buy_drones" or "drone_strike" or "launch_satellites" or "build_asat" or "asat_strike" or "hire_pmc" or "proxy_war" or "end_proxy":
                return ModernWar.Command(g, actor!, a, rng);
            case "change_institution": return Bodies.Change(g, actor!, a.Target, a.Text, rng);
            case "institution_act": return Bodies.Act(g, actor!, a.Target, a.Text);
            case "dissolve_institution": return Bodies.Dissolve(g, actor!, a.Target);
            case "direct_institution": return Bodies.Direct(g, actor!, a.Target, a.Text);
            case "loan": Sanctions.Check(g, actor!, Tgt()!, "finance", "A loan"); return Deals.Lend(g, actor!, Tgt()!, a.Amount, a.Text, int.TryParse(a.Army.Trim(), out var draw) ? draw : 0);
            case "effect": return Deals.Effect(g, actor, a);
            case "repudiate_loan": return Deals.Repudiate(g, actor!, Tgt()!);
            case "invest_abroad": Sanctions.Check(g, actor!, Tgt()!, "finance", "Investment"); return Deals.InvestAbroad(g, actor!, Tgt()!, a.Amount, string.IsNullOrWhiteSpace(a.Province) ? null : g.FindProvince(a.Province));
            case "share_tech": return Deals.ShareTech(g, actor!, Tgt()!, a.Amount, a.Text.Trim());
            case "arms_sale": Sanctions.Check(g, actor!, Tgt()!, "arms", "An arms sale"); return Deals.ArmsSale(g, actor!, Tgt()!, a.Amount, a.Text.Trim());
            case "set_ambition":
                if (actor!.Code == g.PlayerNation) throw new ActionException("the player sets their own aims");
                return WorldDirector.SetAmbition(g, actor, a);
            case "start_scheme":
                return Schemes.Start(g, actor!, a.Text, a.Target, a.Amount, a.Province);
            case "cancel_scheme":
                return Schemes.Cancel(g, actor!, a.Text);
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
