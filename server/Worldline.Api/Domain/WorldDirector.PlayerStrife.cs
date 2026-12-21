namespace Worldline.Api.Domain;

/// <summary>Strife in the player's own country: the same pressure as everywhere else, but every turning point is a
/// decision, and a crisis left to fester can end in a coup against the player or a civil war.</summary>
public static partial class WorldDirector
{
    private static bool Pending(GameState g, string prefix) => g.Choices.Any(c => !c.Resolved && c.Template.StartsWith(prefix));

    private static void Offer(Ctx c, Choice? ch)
    {
        if (ch == null) return;
        ch.Deadline = c.G.Turn + 2;
        c.G.Choices.Add(ch);
        c.Report.Events.Add(new WorldEvent
        {
            Title = ch.Title, Description = ch.Text + " A decision is needed.", Kind = "decision", Nations = [c.G.PlayerNation],
            Location = c.G.Nations[c.G.PlayerNation].CapitalProvince ?? "", Source = "world", Day = c.Rng.Next(3, 25),
        });
    }

    /// <summary>Military figures whose loyalty decides whether a coup can succeed.</summary>
    private static List<Character> Brass(GameState g, string code) =>
        g.Characters.Where(x => x.Nation == code && x.Alive && x.Active && x.Role is "chief_of_staff" or "defence" or "general" or "intelligence" or "admiral").ToList();

    private static void PlayerStrife(Ctx c)
    {
        var g = c.G;
        if (!g.Nations.TryGetValue(g.PlayerNation, out var n) || !n.Alive) return;
        var s = n.Strife;
        var med = g.IsMedieval();

        if (s.Stage == "civil_war") { CivilWarTick(c, n); return; }
        var (pressure, cause) = StrifePressure(g, n);
        // The player is spared the worst of chance: no difficulty-free free ride, but no bad luck spiral either.
        pressure *= Difficulty.Aggression(g);
        if (g.Turn - s.Calmed < 18 && s.Stage is "calm" or "unrest") pressure = Math.Min(pressure, 0.3) - 0.5;
        s.Level = Math.Clamp(s.Level + pressure * 1.4 + (c.Rng.NextDouble() * 2.4 - 1.2) * Realism.Wildness(g), 0, 100);
        if (cause != "") s.Cause = cause;
        var me = g.Characters.FirstOrDefault(x => x.Id == g.PlayerCharacterId && x.Alive);
        var you = me != null ? me.Name : n.Leader;

        switch (s.Stage)
        {
            case "calm" when s.Level >= 35:
                s.Stage = "unrest"; s.Since = g.Turn;
                c.Event("politics", med ? $"Grumbling against {you}" : $"Discontent spreads across {n.Name}",
                    med ? $"In market squares and castle halls they complain of {s.Cause}." : $"Polls are souring and protests are growing over {s.Cause}. Your advisers urge you to act before it organises.",
                    n.CapitalProvince, n.Code);
                break;
            case "unrest" when s.Level >= 55:
                s.Stage = "movement"; s.Since = g.Turn;
                var names = med ? MedievalMovements : ModernMovements;
                s.Movement = names[c.Rng.Next(names.Length)];
                n.Stability = Math.Max(0, n.Stability - 2);
                if (!Pending(g, "strife_"))
                    Offer(c, Choices.Make(g, "strife_movement", med ? $"The {s.Movement} defies you" : $"The {s.Movement} rises against you",
                        med ? $"Lords and commons angry at {s.Cause} have sworn oaths to one another and are gathering men."
                            : $"An organised opposition, the {s.Movement}, has formed over {s.Cause}. It is filling the streets and courting the army.",
                        null, "",
                        ("dialogue", med ? "Hear their grievances" : "Open talks", $"Costs {Era.Money(g, n.Gdp * 0.002)}; strife -15, stability +2."),
                        ("ban", med ? "Outlaw them" : "Ban the movement", "Strife -20 now, stability -3, approval -6; a 30% chance it goes underground and comes back stronger."),
                        ("ignore", "Ignore them", "Nothing now. The movement keeps growing.")));
                break;
            case "movement" when s.Level >= 75:
                s.Stage = "crisis"; s.Since = g.Turn;
                if (!Pending(g, "strife_")) OfferCrisis(c, n);
                break;
            case "crisis":
                CrisisTick(c, n);
                break;
            case "unrest" or "movement" when s.Level < 25:
                var had = s.Movement;
                s.Stage = "calm"; s.Movement = ""; s.Since = g.Turn; s.Calmed = g.Turn;
                if (had != "") c.Event("politics", $"The {had} fades", "Better times and your concessions have drained the anger out of the opposition.", n.CapitalProvince, n.Code);
                break;
        }

        // Ministers with no faith in you jump before the ship sinks.
        if (s.Stage is "movement" or "crisis" && c.Rng.NextDouble() < 0.08)
        {
            var rat = g.Characters.Where(x => x.Nation == n.Code && x.Alive && x.Active && x.Id != g.PlayerCharacterId && x.Loyalty < 35
                    && x.Role is "finance" or "foreign" or "defence" or "intelligence" or "head_of_government").OrderBy(x => x.Loyalty).FirstOrDefault();
            if (rat != null)
            {
                Characters.Retire(g, rat, $"Resigned and joined the {s.Movement}");
                Characters.Ensure(g);
                s.Level = Math.Min(100, s.Level + 6);
                n.Stability = Math.Max(0, n.Stability - 2);
                c.Event("politics", med ? $"{rat.Name} deserts your court" : $"{rat.Title} {rat.Name} resigns and denounces you",
                    med ? $"{rat.Name} rode out at night to join the {s.Movement}." : $"In a televised statement {rat.Name} called your government finished and threw in with the {s.Movement}.",
                    n.CapitalProvince, n.Code);
            }
        }
    }

    private static void OfferCrisis(Ctx c, Nation n)
    {
        var g = c.G;
        var s = n.Strife;
        var med = g.IsMedieval();
        var opts = new List<(string, string, string)>
        {
            ("reforms", med ? "Grant a charter of liberties" : "Concede reforms", $"Costs {Era.Money(g, n.Gdp * 0.01)}; strife -40, stability +4, approval +5."),
        };
        if (!med && Institutions.HasElections(n)) opts.Add(("election", "Call a snap election", "Strife -30. You will hold on, but a bad night costs stability (35% chance, -6)."));
        if (g.Characters.Any(x => x.Nation == n.Code && x.Alive && x.Active && x.Id != g.PlayerCharacterId && x.Role is "head_of_government" or "finance"))
            opts.Add(("scapegoat", med ? "Sacrifice a minister" : "Sack a minister", "Strife -20; the minister's allies will remember it."));
        opts.Add(("martial_law", med ? "Unleash the soldiers" : "Declare martial law", "Strife -30, stability -6, approval -10. Depends on the army staying loyal: if it is not, this can trigger the coup."));
        opts.Add(("stand_firm", "Stand firm", "Nothing changes. Each month the crisis lasts risks a coup or civil war."));
        Offer(c, Choices.Make(g, "strife_crisis", med ? $"The realm turns against you" : $"{n.Name} on the brink",
            med ? $"The {s.Movement} openly defies the crown over {s.Cause}. Your marshal asks for orders."
                : $"Barricades in the capital, strikes everywhere and the {s.Movement} demands your resignation over {s.Cause}. The generals are watching.",
            null, "", opts.ToArray()));
    }

    private static void CrisisTick(Ctx c, Nation n)
    {
        var g = c.G;
        var s = n.Strife;
        var med = g.IsMedieval();
        // An unanswered crisis does not hold the plotters back; only a plot already uncovered does.
        if (Pending(g, "strife_plot") || Pending(g, "strife_restore")) return;
        var months = g.Turn - s.Since;
        if (months > 0 && months % 4 == 0 && !Pending(g, "strife_crisis")) { OfferCrisis(c, n); return; }

        Engine.Phase = "PlayerStrife.CrisisTick";
        var brass = Brass(g, n.Code);
        var loyalty = brass.Count == 0 ? 60 : brass.Average(x => x.Loyalty);
        var risk = (0.05 + (s.Level - 75) / 300.0) * (loyalty < 40 ? 2 : loyalty > 70 ? 0.5 : 1) * Realism.Wildness(g);
        if (c.Rng.NextDouble() < risk)
        {
            var plotter = brass.OrderBy(x => x.Loyalty).FirstOrDefault();
            Offer(c, Choices.Make(g, "strife_plot", med ? "Whispers of treason" : "Rumours of a coup",
                med ? $"Your spymaster warns that {(plotter != null ? plotter.Name : "great lords")} and the {s.Movement} plot to seize you."
                    : $"Your intelligence chief warns that officers{(plotter != null ? $" close to {plotter.Title} {plotter.Name}" : "")} are plotting with the {s.Movement}.",
                null, "",
                ("purge", med ? "Arrest the plotters" : "Purge the officers", "Retires the least loyal commanders; stability -3, army quality -2%, the plot is broken."),
                ("pay", med ? "Buy their loyalty" : "Pay off the army", $"Costs {Era.Money(g, n.Gdp * 0.005)}; military loyalty +15."),
                ("ignore", "Dismiss the warning", "If the warning was true, they strike.")));
            if (plotter != null) g.Choices[^1].Character = plotter.Id;
            return;
        }
        Engine.Phase = "PlayerStrife.CivilWarRoll";
        if (months >= 5 && g.ProvincesOf(n.Code).Count() >= 4 && c.Rng.NextDouble() < 0.1 * Realism.Wildness(g))
            StartCivilWar(c, n);
    }

    /// <summary>A coup against the player. Success puts the plotter in power; the player plays on as the new regime, with one chance to strike back.</summary>
    private static string CoupAgainstPlayer(GameState g, Nation n, Character? plotter, Random rng)
    {
        var med = g.IsMedieval();
        var brass = Brass(g, n.Code);
        var loyalty = brass.Count == 0 ? 60 : brass.Average(x => x.Loyalty);
        var odds = Math.Clamp(0.75 - loyalty / 150, 0.15, 0.8);
        var s = n.Strife;
        if (rng.NextDouble() > odds)
        {
            if (plotter != null) Characters.Retire(g, plotter, "Executed after a failed coup", dies: med || rng.NextDouble() < 0.4);
            Characters.Ensure(g);
            n.Stability = Math.Max(0, n.Stability - 3);
            s.Level = Math.Max(0, s.Level - 25); s.Stage = "movement"; s.Since = g.Turn; s.Calmed = g.Turn;
            return med ? "The plotters struck at night and failed. Their heads are on the gates." : "Tanks moved on the palace, but loyal units held. The coup has failed and its leaders are in custody.";
        }
        var old = g.Characters.FirstOrDefault(x => x.Id == g.PlayerCharacterId);
        var leader = Characters.Appoint(g, n, Institutions.LeaderRole(n), plotter?.Id, rng, med ? "seized the throne" : "seized power in a coup");
        if (old != null && old.Id != leader.Id)
        {
            Characters.Retire(g, old, med ? $"Deposed by {leader.Name}" : $"Overthrown by {leader.Name} in a coup");
            g.Deposed = old.Id;
            g.DeposedGovernment = n.Government;
        }
        if (!med) Institutions.ChangeGovernment(g, n, "Military junta", rng);
        else n.Realm.Legitimacy = Math.Max(10, n.Realm.Legitimacy - 25);
        n.Leader = leader.Name;
        n.Stability = Math.Max(0, n.Stability - 6);
        if (g.PlayerCharacterId != "") { g.PlayerCharacterId = leader.Id; g.PlayerName = leader.Name; }
        leader.Loyalty = 100;
        s.Level = 35; s.Stage = "unrest"; s.Since = g.Turn; s.Calmed = g.Turn;
        g.PendingNotes.Add(med ? $"You have been deposed. {leader.Name} sits on your throne, and you now play as the usurper's regime."
            : $"You have been overthrown. {leader.Name} leads a military junta, and you now play as the new regime.");
        return med ? $"{leader.Name} has taken the crown.{(old != null ? $" {old.Name} is a prisoner." : "")}"
            : $"The army has taken power. {leader.Name} heads a junta{(old != null ? $"; {old.Name} is under arrest" : "")}.";
    }

    /// <summary>Applies the player's answer to a strife decision; null if the choice is not one of these.</summary>
    public static string? ApplyStrifeChoice(GameState g, Choice ch, string option, Random rng)
    {
        if (!ch.Template.StartsWith("strife_")) return null;
        var n = g.Nations[g.PlayerNation];
        var s = n.Strife;
        var med = g.IsMedieval();
        void Pay(double v) { n.Treasury -= v; if (n.Treasury < 0) { n.Debt -= n.Treasury; n.Treasury = 0; } }
        void Approval(double d) { n.Politics.Approval = Math.Clamp(n.Politics.Approval + d, 0, 100); }
        switch (ch.Template + ":" + option)
        {
            case "strife_movement:dialogue":
                Pay(n.Gdp * 0.002); s.Level = Math.Max(0, s.Level - 15); n.Stability = Math.Min(100, n.Stability + 2);
                return med ? "Your envoys heard them out and promised redress." : "Talks have begun. The movement's leaders sound less angry.";
            case "strife_movement:ban":
                s.Level = Math.Max(0, s.Level - 20); n.Stability = Math.Max(0, n.Stability - 3); Approval(-6);
                if (rng.NextDouble() < 0.3) { s.Level = Math.Min(100, s.Level + 25); return "The ban drove them underground, and their cells are growing faster than before."; }
                return med ? "Their oaths are declared treason and their leaders scattered." : "The movement is banned and its offices raided.";
            case "strife_movement:ignore":
                s.Level = Math.Min(100, s.Level + 5);
                return "They take your silence as contempt.";
            case "strife_crisis:reforms":
                Pay(n.Gdp * 0.01); s.Level = Math.Max(0, s.Level - 40); n.Stability = Math.Min(100, n.Stability + 4); Approval(5);
                s.Stage = "unrest"; s.Since = g.Turn; s.Calmed = g.Turn;
                return med ? "The charter is sealed and read in every town. The crisis breaks." : "A reform package and a new tone from the top. The streets empty.";
            case "strife_crisis:election":
                s.Level = Math.Max(0, s.Level - 30); s.Stage = "movement"; s.Since = g.Turn;
                if (rng.NextDouble() < 0.35) { n.Stability = Math.Max(0, n.Stability - 6); return "You held on, barely, after a bruising campaign. The opposition calls it stolen."; }
                Approval(8);
                return "A clear win at the polls has taken the wind out of the opposition.";
            case "strife_crisis:scapegoat":
            {
                var who = g.Characters.Where(x => x.Nation == n.Code && x.Alive && x.Active && x.Id != g.PlayerCharacterId && x.Role is "head_of_government" or "finance").OrderBy(_ => rng.Next()).FirstOrDefault();
                if (who != null) { Characters.Retire(g, who, "Sacrificed to end the crisis"); Characters.Ensure(g); foreach (var x in g.Characters.Where(x => x.Nation == n.Code && x.Alive && x.Active && x.Id != g.PlayerCharacterId)) x.Loyalty = Math.Max(0, x.Loyalty - 4); }
                s.Level = Math.Max(0, s.Level - 20);
                return who != null ? $"{who.Name} takes the blame and goes. The rest of the government wonders who is next." : "There was nobody left to blame.";
            }
            case "strife_crisis:martial_law":
            {
                var brass = Brass(g, n.Code);
                var loyalty = brass.Count == 0 ? 60 : brass.Average(x => x.Loyalty);
                n.Stability = Math.Max(0, n.Stability - 6); Approval(-10);
                if (loyalty < 45 && rng.NextDouble() < 0.5)
                    return "The soldiers were sent into the streets, and turned their guns the other way. " + CoupAgainstPlayer(g, n, brass.OrderBy(x => x.Loyalty).FirstOrDefault(), rng);
                s.Level = Math.Max(0, s.Level - 30); s.Stage = "movement"; s.Since = g.Turn;
                foreach (var p in g.ProvincesOf(n.Code)) p.Unrest = Math.Min(100, p.Unrest + 5);
                return med ? "Men-at-arms clear the squares. Order returns at sword point." : "Troops and curfews: the capital is quiet, and sullen.";
            }
            case "strife_crisis:stand_firm":
                return "You refuse to bend. The crisis goes on.";
            case "strife_plot:purge":
            {
                var brass = Brass(g, n.Code).OrderBy(x => x.Loyalty).Take(2).ToList();
                foreach (var x in brass) Characters.Retire(g, x, "Purged as a suspected plotter");
                Characters.Ensure(g);
                n.Stability = Math.Max(0, n.Stability - 3);
                n.MilitaryQuality = Math.Round(n.MilitaryQuality * 0.98, 3);
                return $"{(brass.Count > 0 ? string.Join(" and ", brass.Select(x => x.Name)) : "Several officers")} removed. The plot is broken, and the army is shaken.";
            }
            case "strife_plot:pay":
                Pay(n.Gdp * 0.005);
                foreach (var x in Brass(g, n.Code)) x.Loyalty = Math.Min(100, x.Loyalty + 15);
                return med ? "Gold and lands buy the captains' swords, for now." : "Pay rises and promotions all round. The officers' mess is happier.";
            case "strife_plot:ignore":
                return CoupAgainstPlayer(g, n, Characters.Find(g, ch.Character), rng);
            case "strife_restore:strike":
            {
                var old = Characters.Find(g, g.Deposed);
                g.Deposed = "";
                if (old == null || !old.Alive) return "There is nobody left to restore.";
                if (rng.NextDouble() < 0.5)
                {
                    var junta = g.Characters.FirstOrDefault(x => x.Id == g.PlayerCharacterId);
                    if (g.DeposedGovernment != "" && !g.IsMedieval()) Institutions.ChangeGovernment(g, n, g.DeposedGovernment, rng);
                    var back = Characters.Appoint(g, n, Institutions.LeaderRole(n), old.Id, rng, "restored by loyalists");
                    if (junta != null && junta.Id != back.Id) Characters.Retire(g, junta, "Overthrown by loyalists");
                    Characters.Ensure(g);
                    if (g.PlayerCharacterId != "") { g.PlayerCharacterId = back.Id; g.PlayerName = back.Name; }
                    back.Loyalty = 100;
                    n.Leader = back.Name;
                    return $"Loyal units stormed the junta's headquarters. {back.Name} is back in power.";
                }
                n.Stability = Math.Max(0, n.Stability - 4);
                return "The counter-coup failed. Its officers are dead or in prison, and the junta is secure.";
            }
            case "strife_restore:accept":
                g.Deposed = "";
                return "The old government is finished. The new regime is yours to run.";
        }
        return null;
    }

    /// <summary>After a coup against the player: the loyalists' offer, a month later.</summary>
    private static void OfferRestoration(Ctx c)
    {
        var g = c.G;
        if (g.Deposed == "" || Pending(g, "strife_")) return;
        var old = Characters.Find(g, g.Deposed);
        if (old == null || !old.Alive) { g.Deposed = ""; return; }
        Offer(c, Choices.Make(g, "strife_restore", g.IsMedieval() ? "Loyalists offer to restore the old ruler" : "Loyalists plan a counter-coup",
            $"Officers still loyal to {old.Name} say they can retake the capital, if you give the word.",
            null, "",
            ("strike", "Strike back", $"50%: {old.Name} returns to power. Failure strengthens the regime's grip."),
            ("accept", "Accept the new order", "Play on as the new regime.")));
    }
}
