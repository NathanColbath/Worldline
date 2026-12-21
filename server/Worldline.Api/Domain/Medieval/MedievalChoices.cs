namespace Worldline.Api.Domain;

/// <summary>Decisions that wait on the player in the 1400s: hard choices with ugly options, in the voice of the age.</summary>
public static class MedievalChoices
{
    private static string M(GameState g, double v) => Era.Money(g, v);

    public static Choice? Generate(GameState g, Random rng)
    {
        var me = g.Nations[g.PlayerNation];
        var mine = g.ProvincesOf(me.Code).Where(p => p.Controller == me.Code).ToList();
        if (mine.Count == 0) return null;
        var others = g.Nations.Values.Where(n => n.Alive && n.Code != me.Code).ToList();
        var neighbours = others.Where(n => Diplomacy.IsNeighbour(g, me.Code, n.Code)).ToList();
        var enemies = g.Enemies(me.Code).Select(c => g.Nations.GetValueOrDefault(c)).Where(n => n != null).Select(n => n!).ToList();
        var w = Math.Max(0.05, me.Gdp);
        var catholic = me.Realm.Religion == "catholic";
        Province Any() => mine[rng.Next(mine.Count)];
        Province Big() => mine.OrderByDescending(p => p.Population).Take(3).OrderBy(_ => rng.Next()).First();
        var noble = MedievalRules.NewName(g, me, rng);
        var clergy = catholic ? "the bishops" : me.Realm.Religion is "sunni" or "shia" ? "the ulema" : "the priests";

        var options = new List<Func<Choice?>>
        {
            () => { var p = Any(); return Choices.Make(g, "m_heretic", $"A preacher in {p.Name}",
                $"A wandering preacher in {p.Name} denounces {clergy} as thieves and calls the poor to take back what is theirs. Crowds follow him from village to village.", null, p.Id,
                ("burn", "Burn him in the square", $"{Cap(clergy)} rejoice (clergy +10); unrest in {p.Name} +10."),
                ("tolerate", "Let him preach", "The clergy are outraged (-15); burghers quietly approve (+5)."),
                ("prison", "Shut him in a dungeon", "He disappears. Clergy -3.")); },

            () => { var x = enemies.Count > 0 ? enemies[rng.Next(enemies.Count)] : null; return x == null ? null : Choices.Make(g, "m_ransom", $"{noble} is a prisoner",
                $"{noble}, one of our great lords, was taken in battle by {x.Name}. They ask {M(g, w * 0.04)} for his release, and his kin are at court every day.", x, "",
                ("pay", "Pay the ransom", $"Costs {M(g, w * 0.04)}; the nobility are grateful (+10)."),
                ("raid", "Send men to free him", "Half the time he comes home a hero (prestige +5); otherwise he dies in his cell (nobility -10, stability -3)."),
                ("abandon", "Let him rot", "The nobility will remember (-12).")); },

            () => { var p = Big(); return Choices.Make(g, "m_plague", $"Plague in {p.Name}",
                $"The pestilence has come to {p.Name}. Carts collect the dead each morning; the rich are fleeing to the countryside and taking the plague with them.", null, p.Id,
                ("seal", "Seal the gates", $"Nobody leaves {p.Name}: many die inside (population -2% there, unrest +20), but it spreads no further."),
                ("court", "Move the court away", "The crown is safe; the people call it cowardice (legitimacy -6, stability -3)."),
                ("pray", "Order processions and prayers", $"The clergy approve (+8), but the crowds spread it (population -4% in {p.Name}, unrest +5).")); },

            () => { var x = neighbours.Where(n => g.Opinion(me.Code, n.Code) > -20 && !g.AtWar(me.Code, n.Code)).OrderBy(_ => rng.Next()).FirstOrDefault();
                return x == null ? null : Choices.Make(g, "m_marriage", $"{x.Name} offers a marriage",
                $"Envoys from {x.Name} propose a marriage between our houses. The dowry is modest; the alliance could be worth more.", x, "",
                ("accept", "Accept the match", $"A royal marriage with {x.Name} (relations +20, a possible claim one day)."),
                ("refuse", "Refuse politely", $"Relations with {x.Name} -10.")); },

            () => { var p = mine.Where(q => q.Population > 0.05).OrderByDescending(q => q.Population).FirstOrDefault(); return p == null ? null : Choices.Make(g, "m_scapegoat", $"A mob gathers in {p.Name}",
                $"After a bad year, preachers in {p.Name} blame the Jewish quarter for every misfortune. A mob is gathering, and the town council asks what the crown will do.", null, p.Id,
                ("protect", "Send soldiers to protect them", $"Order is kept (burghers +5); some clergy rage (-5); unrest in {p.Name} +10."),
                ("expel", "Expel them and take their goods", $"The treasury gains {M(g, w * 0.03)}; trade suffers (wealth -1.5%), burghers -8."),
                ("nothing", "Do nothing", $"The quarter burns. Many die; the town's trade suffers (wealth -1%), stability -2.")); },

            () => { var p = Any(); return Choices.Make(g, "m_robber_knight", $"A robber knight near {p.Name}",
                $"Sir {noble} has turned his castle near {p.Name} into a bandits' nest, robbing merchants on the road and holding travellers for ransom.", null, p.Id,
                ("hang", "Storm the castle and hang him", $"Merchants cheer (burghers +8); his peers are uneasy (nobility -8); unrest in {p.Name} -10."),
                ("pardon", "Pardon him in exchange for service", "He brings 2k hardened men to the host; burghers -8."),
                ("ignore", "Look the other way", "The roads stay dangerous: wealth -0.5%, burghers -5.")); },

            () => Choices.Make(g, "m_famine", "The harvest has failed",
                $"Rain rotted the grain in the fields. Bread prices have tripled in {me.Name} and the poor are eating bark and grass by spring.", null, "",
                ("granaries", "Open the royal granaries", $"Costs {M(g, w * 0.03)}; stability +3."),
                ("monasteries", "Seize grain from the monasteries", "Grain reaches the towns (stability +1); the clergy are furious (-12)."),
                ("starve", "Let God's will be done", "Thousands die (population -2% in our three largest provinces); unrest +15 there.")),

            () => !catholic || g.Church.Papacy == "" || g.Church.Papacy == me.Code ? null : Choices.Make(g, "m_tithe", "The Pope's legate demands a tithe",
                $"A papal legate has arrived to collect a tithe of {M(g, w * 0.03)} for the defence of Christendom. He makes clear that refusal will be reported to Rome.", g.Nations.GetValueOrDefault(g.Church.Papacy), "",
                ("pay", "Pay in full", $"Costs {M(g, w * 0.03)}; clergy +10, prestige +3."),
                ("refuse", "Send him home empty-handed", "Clergy -10, relations with the Papacy -15, and Rome may excommunicate us."),
                ("haggle", "Haggle him down", $"Costs {M(g, w * 0.01)}; clergy +2.")),

            () => { var p = mine.OrderByDescending(q => q.Unrest).First(); return Choices.Make(g, "m_peasants", $"Peasants march from {p.Name}",
                $"Thousands of peasants from {p.Name} are marching on the court with scythes and a list of grievances: the poll tax, the lords' dues and the price of bread.", null, p.Id,
                ("hear", "Hear their grievances", "Promises are made (stability +3, nobility -8)."),
                ("knights", "Send the knights", $"They are ridden down in the fields (population -1% and devastation +10 in {p.Name}, unrest there -20, nobility +3)."),
                ("hang", "Promise pardons, then hang the leaders", $"The march breaks up; unrest in {p.Name} +10, nobility +5, stability -1.")); },

            () => Choices.Make(g, "m_plot", "A plot at court",
                $"Our spymaster has a letter showing {noble} plotting to poison the {MedievalRules.Gendered(MedievalRules.Title(me, "head_of_state"), Characters.Holder(g, me.Code, "head_of_state")?.Female ?? false).ToLowerInvariant()}. Others may be involved.", null, "",
                ("execute", "Execute him publicly", "Legitimacy +3; the nobility are afraid (-10)."),
                ("torture", "Put him to the question", "Half the time he names his friends (stability +2); otherwise an innocent man dies on the rack (nobility -15)."),
                ("exile", "Strip his lands and exile him", "Nobility -3.")),

            () => Choices.Make(g, "m_bankers", "Bankers offer a loan",
                $"{(catholic ? "A Florentine banking house" : "A great merchant house")} offers to lend the crown {M(g, w * 0.1)}, to be repaid with interest that their contract politely calls a gift.", null, "",
                ("accept", "Take the loan", $"Treasury +{M(g, w * 0.1)}; debt +{M(g, w * 0.12)}."),
                ("refuse", "Refuse", "Nothing changes.")),
        };
        foreach (var f in options.OrderBy(_ => rng.Next()))
            if (f() is { } c) return c;
        return null;
    }

    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>Applies a medieval decision; null when the template is not one of these.</summary>
    public static string? Apply(GameState g, Choice c, string option, Random rng)
    {
        if (!c.Template.StartsWith("m_")) return null;
        var me = g.Nations[g.PlayerNation];
        var x = c.Target != "" && g.Nations.TryGetValue(c.Target, out var t) ? t : null;
        var p = c.Province != "" && g.Provinces.TryGetValue(c.Province, out var pp) ? pp : null;
        var w = Math.Max(0.05, me.Gdp);
        void Do(string type, double amount = 0, string target = "", string province = "", string text = "")
        {
            try { ActionApplier.Apply(g, new WorldAction { Type = type, Actor = me.Code, Target = target, Province = province, Amount = amount, Text = text }, rng); }
            catch (ActionException) { }
        }
        void Pay(double v) { me.Treasury -= v; if (me.Treasury < 0) { me.Debt -= me.Treasury; me.Treasury = 0; } }
        void Est(string id, double d) { if (me.Realm.Estates.TryGetValue(id, out var e)) e.Loyalty = Math.Clamp(e.Loyalty + d, 0, 100); }
        void Unrest(Province? q, double d) { if (q != null) q.Unrest = Math.Clamp(q.Unrest + d, 0, 100); }
        void Kill(Province? q, double share) { if (q != null) q.Population = Math.Round(Math.Max(0.001, q.Population * (1 - share)), 4); }
        void Legit(double d) => me.Realm.Legitimacy = Math.Clamp(me.Realm.Legitimacy + d, 0, 100);
        void Prestige(double d) => me.Realm.Prestige = Math.Clamp(me.Realm.Prestige + d, -100, 100);

        switch (c.Template + ":" + option)
        {
            case "m_heretic:burn": Est("clergy", 10); Unrest(p, 10); return "He was burned before a great crowd. Some wept; some cheered; nobody preaches in the square now.";
            case "m_heretic:tolerate": Est("clergy", -15); Est("burghers", 5); return "He preaches on, and his followers grow. The bishops write to Rome.";
            case "m_heretic:prison": Est("clergy", -3); return "He was taken at night. His followers say he will return.";

            case "m_ransom:pay": Pay(w * 0.04); Est("nobility", 10); return $"The ransom was paid and he rode home thinner, but loyal.";
            case "m_ransom:raid":
                if (rng.NextDouble() < 0.5) { Prestige(5); return "Our men scaled the walls by night and brought him home. The ballads have already begun."; }
                Est("nobility", -10); Do("adjust_stability", -3); return "The raid failed. His captors sent back his head.";
            case "m_ransom:abandon": Est("nobility", -12); return "He died in captivity. His family has not forgotten who would not pay.";

            case "m_plague:seal": Kill(p, 0.02); Unrest(p, 20); return "The gates stayed shut. Inside, the dead outnumbered the living for a season; outside, the plague went no further.";
            case "m_plague:court": Legit(-6); Do("adjust_stability", -3); return "The court rode away to a hunting lodge. The people noticed.";
            case "m_plague:pray": Est("clergy", 8); Kill(p, 0.04); Unrest(p, 5); return "Flagellants and processions filled the streets, and the sickness spread with them.";

            case "m_marriage:accept": Do("arrange_marriage", 0, x!.Code); Do("change_opinion", 20, x.Code); return $"The marriage was celebrated with a week of feasting. Our houses are bound to {x.Name}.";
            case "m_marriage:refuse": Do("change_opinion", -10, x!.Code); return $"{x.Name}'s envoys left stiffly.";

            case "m_scapegoat:protect": Est("burghers", 5); Est("clergy", -5); Unrest(p, 10); return "Soldiers held the streets. The mob dispersed, cursing the crown.";
            case "m_scapegoat:expel": me.Treasury += w * 0.03; Do("adjust_economy", -1.5); Est("burghers", -8); return $"They were driven out with what they could carry; the rest went to the crown ({M(g, w * 0.03)}). Moneylending and trade dried up.";
            case "m_scapegoat:nothing": Kill(p, 0.005); Do("adjust_economy", -1); Do("adjust_stability", -2); return "The quarter burned for two days. Afterwards the town was quieter and poorer.";

            case "m_robber_knight:hang": Est("burghers", 8); Est("nobility", -8); Unrest(p, -10); return "The castle fell after a short siege. He hangs from his own gate.";
            case "m_robber_knight:pardon": Do("recruit", 2, "", p?.Id ?? me.CapitalProvince ?? "", "men_at_arms"); Est("burghers", -8); return "He knelt, swore fealty and joined the host with his cutthroats.";
            case "m_robber_knight:ignore": Do("adjust_economy", -0.5); Est("burghers", -5); return "Merchants now travel in armed caravans or not at all.";

            case "m_famine:granaries": Pay(w * 0.03); Do("adjust_stability", 3); return "Bread was handed out at the church doors. The people bless the crown, for now.";
            case "m_famine:monasteries": Do("adjust_stability", 1); Est("clergy", -12); return "Soldiers emptied the monastery barns. The abbots preach that God will punish it.";
            case "m_famine:starve":
                foreach (var q in g.ProvincesOf(me.Code).OrderByDescending(q => q.Population).Take(3)) { Kill(q, 0.02); Unrest(q, 15); }
                return "The poor died in ditches by the roads. In the spring there were fewer mouths to feed.";

            case "m_tithe:pay": Pay(w * 0.03); Est("clergy", 10); Prestige(3); return "The legate left with full chests and warm words for Rome.";
            case "m_tithe:refuse":
                Est("clergy", -10);
                if (x != null) Do("change_opinion", -15, x.Code);
                if (rng.NextDouble() < 0.25) { me.Realm.Excommunicated = true; Legit(-10); return "The legate left in a fury. Weeks later word came from Rome: we are excommunicated."; }
                return "The legate left in a fury. Rome has not yet answered.";
            case "m_tithe:haggle": Pay(w * 0.01); Est("clergy", 2); return "After three days of argument the legate settled for a third.";

            case "m_peasants:hear": Do("adjust_stability", 3); Est("nobility", -8); return "The crown promised relief from the poll tax. The lords are muttering.";
            case "m_peasants:knights":
                Kill(p, 0.01); if (p != null) p.Devastation = Math.Min(100, p.Devastation + 10); Unrest(p, -20); Est("nobility", 3);
                return "The knights rode them down in the open fields. The survivors went home.";
            case "m_peasants:hang": Unrest(p, 10); Est("nobility", 5); Do("adjust_stability", -1); return "The leaders were promised pardons and hanged a week later. Nobody believes the crown's word now.";

            case "m_plot:execute": Legit(3); Est("nobility", -10); return "He was beheaded before the court. The other lords watched in silence.";
            case "m_plot:torture":
                if (rng.NextDouble() < 0.5) { Do("adjust_stability", 2); return "On the rack he named three others. They followed him to the block."; }
                Est("nobility", -15); return "He died on the rack, protesting his innocence. The letter was a forgery.";
            case "m_plot:exile": Est("nobility", -3); return "He left the realm with nothing but his horse.";

            case "m_bankers:accept": me.Treasury += w * 0.1; me.Debt += w * 0.12; return $"The bankers' gold is in the treasury ({M(g, w * 0.1)}). So is their contract.";
            case "m_bankers:refuse": return "The bankers bowed and went to see our neighbours.";
        }
        return "Nothing happened.";
    }
}
