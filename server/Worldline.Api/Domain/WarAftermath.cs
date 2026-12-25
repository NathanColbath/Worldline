namespace Worldline.Api.Domain;

/// <summary>A nation's modern war machine and war record: stockpiles, production, rail, cyber, drones, space, exhaustion and conduct.</summary>
public sealed class ForceState
{
    /// <summary>0-100: how tired of war the country is.</summary>
    public double Exhaustion { get; set; }
    /// <summary>Months of wartime ammunition and fuel in stock.</summary>
    public double Ammo { get; set; } = 6;
    public double Fuel { get; set; } = 6;
    /// <summary>Production lines: each adds a quarter-month of stock a month.</summary>
    public int AmmoLines { get; set; } = 2;
    public int FuelLines { get; set; } = 2;
    /// <summary>0-3: military railways and depots; speeds resupply on home ground.</summary>
    public int Rail { get; set; } = 1;
    public double CyberOffense { get; set; }
    public double CyberDefense { get; set; }
    /// <summary>Combat drones, in hundreds.</summary>
    public double Drones { get; set; }
    public double Satellites { get; set; }
    public double Asat { get; set; }
    /// <summary>lenient | harsh | puppet</summary>
    public string Occupation { get; set; } = "lenient";
    /// <summary>geneva | harsh</summary>
    public string Prisoners { get; set; } = "geneva";
    public double WarCrimes { get; set; }
    public bool Indicted { get; set; }
    public int LastDrone { get; set; } = -99;
    public int LastCyber { get; set; } = -99;
    public bool Ready { get; set; }
}

/// <summary>Occupation and partisans, prisoners of war, war crimes and tribunals, war exhaustion, and peace conferences.</summary>
public static class WarAftermath
{
    public static bool AtWar(GameState g, string code) => g.Wars.Any(w => w.Attackers.Contains(code) || w.Defenders.Contains(code));

    /// <summary>After a battle: some of the losing side's losses are taken prisoner.</summary>
    public static void TakePrisoners(GameState g, BattleRecord rec)
    {
        var war = g.WarBetween(rec.Attacker, rec.Defenders.FirstOrDefault() ?? "");
        if (war == null) return;
        var (captor, lost) = rec.AttackerWon ? (rec.Attacker, rec.DefenderLoss) : (rec.Defenders[0], rec.AttackerLoss);
        var taken = Math.Round(lost * 0.3, 2);
        if (taken <= 0) return;
        war.Prisoners[captor] = Math.Round(war.Prisoners.GetValueOrDefault(captor) + taken, 2);
    }

    public static void Run(GameState g, TurnReport report, Random rng)
    {
        if (g.IsMedieval()) return;
        foreach (var n in g.Nations.Values.Where(n => n.Alive))
        {
            var f = n.Forces;
            // ---- exhaustion: months of war, casualties, enemy boots on home soil; it fades in peace.
            var war = AtWar(g, n.Code);
            if (war)
            {
                var lost = report.BattleRecords.Where(b => b.Attacker == n.Code || b.Defenders.Contains(n.Code))
                    .Sum(b => b.Attacker == n.Code ? b.AttackerLoss : b.DefenderLoss);
                var occupied = g.Provinces.Values.Count(p => p.Owner == n.Code && p.Controller != "" && p.Controller != n.Code);
                f.Exhaustion = Math.Min(100, f.Exhaustion + 0.4 + lost / Math.Max(10, g.ArmyStrength(n.Code)) * 22 + Math.Min(2, occupied * 0.15));
            }
            else f.Exhaustion = Math.Max(0, f.Exhaustion - 2.5);
            if (f.Exhaustion > 50)
            {
                n.Stability = Math.Max(0, n.Stability - (f.Exhaustion - 50) / 60);
                n.WarSupport = Math.Max(0, n.WarSupport - (f.Exhaustion - 50) / 40);
                if (n.Code == g.PlayerNation) n.Strife.Level = Math.Min(100, n.Strife.Level + (f.Exhaustion - 50) / 70);
            }
            // ---- harsh treatment of prisoners is a crime, and noticed.
            if (f.Prisoners == "harsh" && g.Wars.Any(w => w.Prisoners.GetValueOrDefault(n.Code) > 1)) f.WarCrimes = Math.Min(100, f.WarCrimes + 1.5);
        }

        // ---- occupation and partisans
        foreach (var p in g.Provinces.Values.Where(p => p.Controller != "" && p.Controller != p.Owner && g.Nations.ContainsKey(p.Controller)))
        {
            var occ = g.Nations[p.Controller];
            var policy = occ.Forces.Occupation;
            var r = g.Resistance.GetValueOrDefault(p.Id);
            r += policy switch { "harsh" => 2.2, "puppet" => 0.5, _ => 1.2 } + (g.Nations.TryGetValue(p.Owner, out var owner) && owner.Alive && AtWar(g, owner.Code) ? 0.8 : 0) - g.Armies.Count(a => a.Owner == occ.Code && a.Province == p.Id) * 0.4;
            r = Math.Clamp(r, 0, 100);
            g.Resistance[p.Id] = Math.Round(r, 1);
            if (r < 30 || rng.NextDouble() > r / 200) continue;
            // An attack: ambushes thin the garrison and cut its supply.
            foreach (var a in g.Armies.Where(a => a.Owner == occ.Code && a.Province == p.Id))
            {
                a.Strength = Math.Round(a.Strength * (1 - 0.01 - r / 5000), 1);
                a.Supply = Math.Max(0, a.Supply - 0.15);
            }
            if (policy == "harsh" && rng.NextDouble() < 0.5)
            {
                occ.Forces.WarCrimes = Math.Min(100, occ.Forces.WarCrimes + 3);
                g.Resistance[p.Id] = Math.Min(100, r + 6);
                if (rng.NextDouble() < 0.5) Ev(report, rng, $"Reprisals in {p.Name}", $"{occ.Name}'s troops shot hostages after a partisan attack in {p.Name}. The world is watching.", p.Id, occ.Code, p.Owner);
            }
            else if (rng.NextDouble() < 0.35)
                Ev(report, rng, $"Partisans strike in {p.Name}", $"Fighters loyal to {g.Nations.GetValueOrDefault(p.Owner)?.Name ?? "the old government"} ambushed a {occ.Name} convoy in {p.Name}.", p.Id, occ.Code, p.Owner);
        }
        foreach (var id in g.Resistance.Keys.ToList())
            if (!g.Provinces.TryGetValue(id, out var pr) || pr.Controller == "" || pr.Controller == pr.Owner) g.Resistance.Remove(id);

        // ---- the international tribunal
        foreach (var n in g.Nations.Values.Where(n => n.Alive && !n.Forces.Indicted && n.Forces.WarCrimes >= 35))
        {
            if (rng.NextDouble() > 0.06 + (n.Forces.WarCrimes - 35) / 400) continue;
            n.Forces.Indicted = true;
            var leader = Characters.Holder(g, n.Code, Institutions.LeaderRole(n));
            Characters.Remember(g, leader, "Indicted by the international tribunal for war crimes.");
            foreach (var o in g.Nations.Values.Where(o => o.Alive && o.Code != n.Code && o.Constitution.Elections)) g.AddOpinion(o.Code, n.Code, -15);
            if (n.Code == g.PlayerNation)
            {
                var ch = Choices.Make(g, "tribunal", "The international tribunal indicts your government",
                    $"Prosecutors accuse {(leader != null ? leader.Name : "your leadership")} and senior commanders of war crimes. Allies are distancing themselves.", null, "",
                    ("cooperate", "Hand over a general", "The worst offender stands trial; the army is bitter, the world is satisfied."),
                    ("investigate", "Open your own investigation", "Costs money and time; it may be enough."),
                    ("defy", "Denounce the court", "Sanctions follow from many countries; your base cheers."))!;
                ch.Deadline = g.Turn + 2; ch.Default = "defy";
                g.Choices.Add(ch);
            }
            Ev(report, rng, $"Tribunal indicts {n.Name}'s leaders", $"The international tribunal has issued warrants over war crimes committed by {n.Name}'s forces.", n.CapitalProvince ?? "", n.Code);
        }
        foreach (var n in g.Nations.Values) n.Forces.WarCrimes = Math.Max(0, n.Forces.WarCrimes - 0.2);
    }

    private static void Ev(TurnReport report, Random rng, string title, string text, string province, params string[] nations) => report.Events.Add(new WorldEvent
    {
        Kind = "military", Title = title, Description = text, Nations = [.. nations.Where(x => x != "")], Province = province, Location = province, Source = "world", Day = rng.Next(3, 27),
    });

    public static string? ApplyChoice(GameState g, Choice ch, string option, Random rng)
    {
        if (ch.Template != "tribunal") return null;
        var n = g.Nations[g.PlayerNation];
        switch (option)
        {
            case "cooperate":
                var gen = g.Characters.Where(c => c.Nation == n.Code && c.Alive && c.Active && c.Role is "general" or "chief_of_staff").OrderBy(c => c.Loyalty).FirstOrDefault();
                if (gen != null) Characters.Retire(g, gen, "Handed over to the international tribunal");
                Characters.Ensure(g);
                n.Forces.WarCrimes = Math.Max(0, n.Forces.WarCrimes - 25); n.Forces.Indicted = false;
                foreach (var c in g.Characters.Where(c => c.Nation == n.Code && c.Alive && c.Active && c.Role is "general" or "chief_of_staff")) c.Loyalty = Math.Max(0, c.Loyalty - 10);
                return $"{(gen != null ? gen.Name : "A senior officer")} is flown to the court. The officers' mess is silent.";
            case "investigate":
                n.Treasury -= n.Gdp * 0.0005; n.Forces.WarCrimes = Math.Max(0, n.Forces.WarCrimes - 10);
                if (rng.NextDouble() < 0.5) { n.Forces.Indicted = false; return "Your own inquiry convinces the court to suspend its case."; }
                return "The court is not impressed by your inquiry.";
            case "defy":
                foreach (var o in g.Nations.Values.Where(o => o.Alive && o.Code != n.Code && o.Constitution.Elections && g.Opinion(o.Code, n.Code) < 10).Take(6))
                    try { ActionApplier.Apply(g, new WorldAction { Type = "sanction", Actor = o.Code, Target = n.Code }, rng); } catch (ActionException) { }
                n.Politics.Approval = Math.Min(95, n.Politics.Approval + 3);
                return "You call the court a political circus. Sanctions follow.";
        }
        return null;
    }

    /// <summary>Player commands: occupation_policy, prisoner_policy, exchange_prisoners, install_puppet.</summary>
    public static string Command(GameState g, Nation n, WorldAction a, Random rng)
    {
        switch (a.Type)
        {
            case "occupation_policy":
            {
                var p = a.Text.Trim().ToLowerInvariant();
                if (p is not ("lenient" or "harsh")) throw new ActionException("Choose lenient or harsh. (A puppet government is installed with install_puppet.)");
                n.Forces.Occupation = p;
                return p == "harsh" ? $"{n.Name} orders a harsh occupation: curfews, hostages and reprisals. Resistance will burn hotter, and so will the world's anger."
                    : $"{n.Name} orders a lenient occupation: local officials stay, food is distributed.";
            }
            case "prisoner_policy":
            {
                var p = a.Text.Trim().ToLowerInvariant();
                if (p is not ("geneva" or "harsh")) throw new ActionException("Choose geneva or harsh.");
                n.Forces.Prisoners = p;
                return p == "harsh" ? "Prisoners will be held in harsh conditions. It will be noticed." : "Prisoners will be treated by the Geneva Conventions.";
            }
            case "exchange_prisoners":
            {
                var t = g.FindNation(a.Target) ?? throw new ActionException("Name the enemy to exchange prisoners with.");
                var war = g.WarBetween(n.Code, t.Code) ?? throw new ActionException($"You are not at war with {t.Name}.");
                var ours = war.Prisoners.GetValueOrDefault(n.Code); var theirs = war.Prisoners.GetValueOrDefault(t.Code);
                if (ours + theirs < 0.1) throw new ActionException("Neither side holds prisoners.");
                if (g.Opinion(t.Code, n.Code) < -70 && rng.NextDouble() < 0.5) throw new ActionException($"{t.Name} refuses to talk about prisoners.");
                var back = Math.Min(ours, theirs) + (theirs > ours ? 0 : 0);
                n.Manpower = Math.Min(n.ManpowerCap, n.Manpower + Math.Min(theirs, ours + 1));
                t.Manpower = Math.Min(t.ManpowerCap, t.Manpower + Math.Min(ours, theirs + 1));
                war.Prisoners[n.Code] = Math.Max(0, ours - theirs - 1); war.Prisoners[t.Code] = Math.Max(0, theirs - ours - 1);
                n.Politics.Approval = Math.Min(95, n.Politics.Approval + 2); g.AddOpinion(t.Code, n.Code, 5);
                return $"Prisoners cross the lines at dawn: {n.Name} and {t.Name} exchange about {Math.Max(back, 0.1):0.#}k men each.";
            }
            case "install_puppet":
            {
                var t = g.FindNation(a.Target) ?? throw new ActionException("Name the nation.");
                if (!g.AtWar(n.Code, t.Code)) throw new ActionException($"You are not at war with {t.Name}.");
                var cap = t.CapitalProvince != null ? g.Provinces.GetValueOrDefault(t.CapitalProvince) : null;
                if (cap == null || cap.Controller != n.Code) throw new ActionException($"You must hold {t.Name}'s capital to install a government there.");
                ActionApplier.Apply(g, new WorldAction { Type = "make_peace", Actor = n.Code, Target = t.Code }, rng);
                Institutions.ChangeGovernment(g, t, "Provisional government (puppet regime)", rng);
                var puppet = Characters.Appoint(g, t, Institutions.LeaderRole(t), null, rng, $"installed by {n.Name}");
                puppet.Loyalty = 30;
                g.Treaties.RemoveAll(x => x.Type == "alliance" && (x.A == t.Code || x.B == t.Code));
                g.Treaties.Add(new Treaty { Type = "alliance", A = n.Code, B = t.Code, StartTurn = g.Turn });
                g.Treaties.Add(new Treaty { Type = "military_access", A = n.Code, B = t.Code, StartTurn = g.Turn });
                g.AddOpinion(t.Code, n.Code, 60);
                t.Strife.Level = Math.Min(100, t.Strife.Level + 30);
                foreach (var o in g.Nations.Values.Where(o => o.Alive && o.Code != n.Code && o.Code != t.Code && o.Constitution.Elections)) g.AddOpinion(o.Code, n.Code, -8);
                return $"{n.Name} installs a friendly government in {t.Name} under {puppet.Name}. Few believe it will last without your troops.";
            }
        }
        throw new ActionException("Unknown war action.");
    }

    /// <summary>How likely an enemy is to accept peace terms: war score, both sides' exhaustion, relative strength, and how much is asked.</summary>
    public static (double Chance, string Why) PeaceOdds(GameState g, Nation me, Nation t, IReadOnlyList<string> cede, double reparations)
    {
        var war = g.WarBetween(me.Code, t.Code);
        if (war == null) return (0, $"You are not at war with {t.Name}.");
        var score = war.Attackers.Contains(me.Code) ? war.WarScore : -war.WarScore;
        var ratio = g.ArmyStrength(me.Code) / Math.Max(1, g.ArmyStrength(t.Code));
        var ask = cede.Count * 0.06 + reparations / Math.Max(1, t.Gdp) * 6;
        var held = cede.Count(id => g.Provinces.TryGetValue(id, out var p) && p.Controller == me.Code);
        var chance = Math.Clamp(0.35 + score / 150 + (t.Forces.Exhaustion - me.Forces.Exhaustion) / 120 + Math.Clamp((ratio - 1) * 0.15, -0.2, 0.25) - ask + held * 0.03, 0.02, 0.97);
        var why = $"War score {score:+0;-0;0}, their exhaustion {t.Forces.Exhaustion:0} vs yours {me.Forces.Exhaustion:0}, strength ratio {ratio:0.0}, you ask for {cede.Count} provinces ({held} already held){(reparations > 0 ? $" and {Era.Money(g, reparations)} in reparations" : "")}.";
        return (chance, why);
    }

    /// <summary>A peace conference: text = "cede=P1,P2; reparations=20; prisoners; demilitarize=P3". Accepted or refused on the odds.</summary>
    public static string Conference(GameState g, Nation me, Nation t, string text, Random rng)
    {
        var (cede, rep, swap) = ParseTerms(g, text);
        var (chance, why) = PeaceOdds(g, me, t, cede, rep);
        if (rng.NextDouble() > chance)
        {
            g.AddOpinion(t.Code, me.Code, -3);
            return $"The peace conference with {t.Name} breaks up without a deal ({chance * 100:0}% chance). {why}";
        }
        var war = g.WarBetween(me.Code, t.Code)!;
        if (swap) { me.Manpower += war.Prisoners.GetValueOrDefault(t.Code); t.Manpower += war.Prisoners.GetValueOrDefault(me.Code); }
        ActionApplier.Apply(g, new WorldAction { Type = "make_peace", Actor = me.Code, Target = t.Code }, rng);
        foreach (var id in cede)
            if (g.Provinces.TryGetValue(id, out var p) && p.Owner == t.Code)
                try { ActionApplier.Apply(g, new WorldAction { Type = "transfer_province", Actor = t.Code, Target = me.Code, Province = id }, rng); } catch (ActionException) { }
        if (rep > 0)
        {
            var now = Math.Min(rep, Math.Max(0, t.Treasury));
            t.Treasury -= now; me.Treasury += now;
            if (rep - now > 0) { t.Debt += rep - now; me.Treasury += rep - now; }
        }
        me.Forces.Exhaustion = Math.Max(0, me.Forces.Exhaustion - 20);
        t.Forces.Exhaustion = Math.Max(0, t.Forces.Exhaustion - 20);
        return $"Peace with {t.Name} is signed{(cede.Count > 0 ? $": {t.Name} cedes {string.Join(", ", cede.Select(id => g.Provinces.GetValueOrDefault(id)?.Name ?? id))}" : "")}{(rep > 0 ? $"; reparations of {Era.Money(g, rep)}" : "")}{(swap ? "; prisoners go home" : "")}.";
    }

    public static (List<string> Cede, double Reparations, bool Prisoners) ParseTerms(GameState g, string text)
    {
        var cede = new List<string>(); double rep = 0; var swap = false;
        foreach (var part in (text ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var kv = part.Split('=', 2, StringSplitOptions.TrimEntries);
            switch (kv[0].ToLowerInvariant())
            {
                case "cede": cede.AddRange(kv.ElementAtOrDefault(1)?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(x => g.FindProvince(x)?.Id ?? "").Where(x => x != "") ?? []); break;
                case "reparations": double.TryParse(kv.ElementAtOrDefault(1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out rep); break;
                case "prisoners": swap = true; break;
            }
        }
        return (cede.Distinct().ToList(), Math.Max(0, rep), swap);
    }

    public static string Digest(GameState g, Nation me)
    {
        var f = me.Forces;
        var occ = g.Provinces.Values.Where(p => p.Controller == me.Code && p.Owner != me.Code).Select(p => g.Resistance.GetValueOrDefault(p.Id)).ToList();
        return $"War record: exhaustion {f.Exhaustion:0}, occupation policy {f.Occupation}, prisoners {f.Prisoners}, war crimes {f.WarCrimes:0}{(f.Indicted ? " (INDICTED by the tribunal)" : "")}" +
               (occ.Count > 0 ? $", {occ.Count} occupied provinces with average resistance {occ.Average():0}" : "") + ".";
    }
}
