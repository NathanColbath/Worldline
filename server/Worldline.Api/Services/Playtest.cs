using System.Diagnostics;
using Worldline.Api.Domain;

namespace Worldline.Api.Services;

/// <summary>
/// Headless soak test: dotnet run -- --playtest [scenario] [nation] [months]. Runs offline turns back to back and prints
/// a yearly summary, so crashes and runaway balance show up without the browser.
/// </summary>
public static class Playtest
{
    public static async Task RunAsync(IServiceProvider sp, string[] args)
    {
        var rest = args.SkipWhile(a => a != "--playtest").Skip(1).ToArray();
        var scenarioId = rest.ElementAtOrDefault(0) ?? "medieval-1400";
        var nation = rest.ElementAtOrDefault(1) ?? "POR";
        var months = int.TryParse(rest.ElementAtOrDefault(2), out var m) ? m : 120;
        var scenarios = sp.GetRequiredService<ScenarioService>();
        var turns = sp.GetRequiredService<TurnService>();
        var s = scenarios.Get(scenarioId) ?? throw new InvalidOperationException($"no scenario {scenarioId}");
        var sw = Stopwatch.StartNew();
        var g = scenarios.NewGame(s, nation, "offline");
        Console.WriteLine($"New {s.Name} game as {g.Nations[nation].Name} in {sw.ElapsedMilliseconds} ms: {g.Nations.Count} realms, {g.Provinces.Count} provinces, {g.Armies.Count} armies, {g.Fleets.Count} fleets.");
        Summary(g);
        var errors = 0;
        var lastTurn = -1; var since = Stopwatch.StartNew();
        var watchdog = new Thread(() =>
        {
            while (true)
            {
                Thread.Sleep(5000);
                if (g.Turn != lastTurn) { lastTurn = g.Turn; since.Restart(); continue; }
                if (since.Elapsed.TotalSeconds > 20) { Console.WriteLine($"!! STALL at turn {g.Turn} ({g.DateLabel}) in {Engine.Phase}"); Environment.Exit(3); }
            }
        }) { IsBackground = true };
        watchdog.Start();
        for (var i = 0; i < months; i++)
        {
            // WL_WAR=1: the player opens a base, buys a concession, sends troops, goes to war and launches operations.
            if (Environment.GetEnvironmentVariable("WL_WAR") is { Length: > 0 })
            {
                var me = g.Nations[g.PlayerNation];
                string Try(WorldAction a) { try { return "OK " + ActionApplier.Apply(g, a, Random.Shared); } catch (ActionException e) { return "NO " + e.Message; } }
                if (i == 0)
                {
                    g.AddOpinion(me.Code, "POL", 60); g.AddOpinion(me.Code, "NGA", 60);
                    Console.WriteLine("WAR " + Try(new WorldAction { Type = "establish_base", Actor = me.Code, Target = "POL", Text = "land" }));
                    Console.WriteLine("WAR " + Try(new WorldAction { Type = "buy_concession", Actor = me.Code, Target = "NGA", Amount = 2 }));
                    Console.WriteLine("WAR " + Try(new WorldAction { Type = "send_troops", Actor = me.Code, Target = "POL", Amount = 15 }));
                    Console.WriteLine("WAR " + Try(new WorldAction { Type = "declare_war", Actor = me.Code, Target = "CZE" }));
                    var armies = g.Armies.Where(a => a.Owner == me.Code).OrderByDescending(a => a.Strength).Take(2).ToList();
                    var tgt = g.Provinces.Values.Where(p => p.Owner == "CZE").OrderByDescending(p => p.Gdp).First();
                    Console.WriteLine("WAR " + Try(new WorldAction { Type = "launch_operation", Actor = me.Code, Army = string.Join(",", armies.Select(a => a.Id)), Province = tgt.Id, Text = "offensive:Operation Test" }));
                    var raider = g.Armies.Where(a => a.Owner == me.Code && a.OperationId == null && a.LentBy == null).OrderByDescending(a => a.Strength).FirstOrDefault();
                    if (raider != null) Console.WriteLine("WAR " + Try(new WorldAction { Type = "set_stance", Actor = me.Code, Army = raider.Id, Text = "raid" }));
                }
                if (i is 1 or 3 or 6 or 11)
                {
                    var con = g.Concessions.FirstOrDefault(c => c.Investor == me.Code);
                    Console.WriteLine($"WAR m{i}: ops {string.Join(" | ", g.Operations.Where(o => o.Owner == me.Code).Select(o => $"{o.Name} {o.Status}: {o.Progress}"))}; bases {g.Bases.Count(b => b.Owner == me.Code)}; lent {string.Join(",", g.Armies.Where(a => a.LentBy == me.Code).Select(a => $"{a.Name} {a.Strength:0}k at {g.Provinces[a.Province].Name}"))}; concession {con?.Name} L{con?.Level} div {con?.LastDividend:0.###} earned {con?.Earned:0.##}; CZE held {g.Provinces.Values.Count(p => p.Owner == "CZE" && p.Controller == me.Code)}; treasury {me.Treasury:0.#}");
                }
            }
            // WL_STRIFE=ignore|answer: push the player's country to the brink and log what happens. "answer" picks the first option of each strife decision.
            if (Environment.GetEnvironmentVariable("WL_STRIFE") is { Length: > 0 } strifeMode)
            {
                var me = g.Nations[g.PlayerNation];
                if (i == 0) { Player.Claim(g, "Test Leader"); me.Strife.Level = 60; me.Stability = 25; foreach (var x in g.Characters.Where(x => x.Nation == me.Code && x.Alive && x.Active && x.Id != g.PlayerCharacterId)) x.Loyalty = 30; }
                if (i < 18) me.Stability = Math.Min(me.Stability, 25);
                foreach (var ch in g.Choices.Where(ch => !ch.Resolved && ch.Template.StartsWith("strife_")).ToList())
                    if (strifeMode == "coup")
                    {
                        var pick = ch.Template switch { "strife_plot" => "ignore", "strife_crisis" => "stand_firm", "strife_restore" => "strike", _ => ch.Options[^1].Id };
                        Console.WriteLine($"STRIFE m{i} answer {ch.Template}:{pick} -> " + Choices.Resolve(g, ch, pick, Random.Shared));
                    }
                    else if (strifeMode == "answer") Console.WriteLine($"STRIFE m{i} answer {ch.Template}:{ch.Options[0].Id} -> " + Choices.Resolve(g, ch, ch.Options[0].Id, Random.Shared));
                var lead = g.Characters.FirstOrDefault(x => x.Id == g.PlayerCharacterId);
                Console.WriteLine($"STRIFE m{i} {me.Strife.Stage} lvl {me.Strife.Level:0} '{me.Strife.Movement}' stab {me.Stability:0} gov {me.Government} you {lead?.Name}/{lead?.Title} alive {me.Alive} rebels {me.Strife.Rebels} pending {string.Join(",", g.Choices.Where(c => !c.Resolved).Select(c => c.Template))} deposed {g.Deposed}");
            }
            // WL_GOV=1 names the player, makes the nation an absolute monarchy on turn 2, then recalls a parliament on turn 4.
            if (Environment.GetEnvironmentVariable("WL_GOV") is { Length: > 0 })
            {
                var me = g.Nations[g.PlayerNation];
                void Show(string when) => Console.WriteLine($"GOV {when}: {me.Government} | leader {me.Leader} | player {g.PlayerName} ({Characters.Find(g, g.PlayerCharacterId)?.Title}) | parliament {Institutions.Of(me).Parliament} elections {Institutions.Of(me).Elections} parties {me.Politics.Parties.Count} | cabinet {string.Join(", ", g.Characters.Where(c => c.Nation == me.Code && c.Alive && c.Active && Characters.CivilRoles.Contains(c.Role)).Select(c => c.Title + " " + c.Name))}");
                if (i == 0) { Player.Claim(g, "Nathan Colbath"); Show("start"); }
                if (i == 2) { Console.WriteLine("GOV " + ActionApplier.Apply(g, new WorldAction { Type = "set_government", Actor = me.Code, Text = "Absolute monarchy" }, Random.Shared)); Show("monarchy"); }
                if (i == 3) { Console.WriteLine("GOV " + ActionApplier.Apply(g, new WorldAction { Type = "set_institutions", Actor = me.Code, Text = "title:head_of_state=High King; restore=head_of_government" }, Random.Shared)); Show("titles"); }
                if (i == 4) { Console.WriteLine("GOV " + ActionApplier.Apply(g, new WorldAction { Type = "set_government", Actor = me.Code, Text = "Parliamentary republic" }, Random.Shared)); Show("republic"); }
                if (i == 8) Show("later");
            }
            // WL_ORG=1 splits and merges an army and creates and removes government offices.
            if (Environment.GetEnvironmentVariable("WL_ORG") is { Length: > 0 })
            {
                var me = g.Nations[g.PlayerNation];
                string Try(WorldAction a) { try { return ActionApplier.Apply(g, a, Random.Shared); } catch (Exception e) { return "REFUSED: " + e.Message; } }
                string Armies() => string.Join(", ", g.Armies.Where(a => a.Owner == me.Code).OrderBy(a => a.Id).Take(6).Select(a => $"{a.Id} {a.Name} {a.Strength:0.#}k@{a.Province} [{string.Join("/", a.Formations.Select(f => $"{f.Name} {f.Share:0.##}"))}] cmd {(a.CommanderId != null ? "yes" : "no")}"));
                string Offices() => string.Join(", ", g.Characters.Where(c => c.Nation == me.Code && c.Alive && c.Active && Institutions.IsCreated(c.Role)).Select(c => $"{c.Title} {c.Name} skill {c.Skill}"));
                if (i == 0)
                {
                    var big = g.Armies.Where(a => a.Owner == me.Code).OrderByDescending(a => a.Strength).First();
                    Console.WriteLine("ORG before: " + Armies());
                    Console.WriteLine("ORG " + Try(new WorldAction { Type = "split_army", Actor = me.Code, Army = big.Id }));
                    Console.WriteLine("ORG " + Try(new WorldAction { Type = "split_army", Actor = me.Code, Army = big.Id, Text = big.Formations[0].Name }));
                    Console.WriteLine("ORG " + Try(new WorldAction { Type = "split_army", Actor = me.Code, Army = big.Id, Text = string.Join(",", big.Formations.Select(f => f.Name)) }));
                    Console.WriteLine("ORG after split: " + Armies());
                    var twins = g.Armies.Where(a => a.Owner == me.Code && a.Province == big.Province && a != big).ToList();
                    foreach (var t in twins) Console.WriteLine("ORG " + Try(new WorldAction { Type = "merge_armies", Actor = me.Code, Army = big.Id, Target = t.Id }));
                    Console.WriteLine("ORG after merge: " + Armies());
                    Console.WriteLine($"ORG stats before offices: approval {me.Politics.Approval:0.#} stability {me.Stability:0.#} productivity {me.Productivity:0.####} treasury {me.Treasury:0.#}");
                    foreach (var spec in new[] { "create=Minister of Propaganda", "create=Secret Police:security", "create=Grand Vizier", "create=Minister of Propaganda" })
                        Console.WriteLine("ORG " + Try(new WorldAction { Type = "set_institutions", Actor = me.Code, Text = spec }));
                    Console.WriteLine("ORG offices: " + Offices());
                    var vizier = me.Constitution.Offices.First(o => o.Title == "Grand Vizier");
                    Console.WriteLine("ORG " + Try(new WorldAction { Type = "appoint", Actor = me.Code, Target = "Grand Vizier", Text = "Ada Quill" }));
                }
                if (i == 6) Console.WriteLine($"ORG stats month 6: approval {me.Politics.Approval:0.#} stability {me.Stability:0.#} productivity {me.Productivity:0.####} treasury {me.Treasury:0.#} | {Offices()}");
                if (i == 7)
                {
                    Console.WriteLine("ORG " + Try(new WorldAction { Type = "set_institutions", Actor = me.Code, Text = "remove=Grand Vizier" }));
                    Console.WriteLine("ORG " + Try(new WorldAction { Type = "set_government", Actor = me.Code, Text = "Absolute monarchy" }));
                    Console.WriteLine("ORG offices after regime change: " + Offices());
                }
            }
            // WL_BODIES=1 founds institutions, tests the policy veto and war consent, instructs, packs, purges, suspends and dissolves them.
            if (Environment.GetEnvironmentVariable("WL_BODIES") is { Length: > 0 } && !g.IsMedieval())
            {
                var me = g.Nations[g.PlayerNation];
                string Try(WorldAction a) { a.Actor = me.Code; try { return "OK " + ActionApplier.Apply(g, a, Random.Shared); } catch (ActionException e) { return "NO " + e.Message; } }
                void Stats(string when) => Console.WriteLine($"BODY {when}: approval {me.Politics.Approval:0.#} stability {me.Stability:0.#} strife {me.Strife.Level:0.#} productivity {me.Productivity:0.####} treasury {me.Treasury:0.#} debt {me.Debt:0}");
                void Digest() { foreach (var b in me.Bodies) Console.WriteLine("BODY   " + Bodies.Digest(g, me, b)); }
                var foe = g.Nations.Values.Where(x => x.Alive && x.Code != me.Code && !g.AtWar(me.Code, x.Code)).OrderBy(x => x.Gdp).First();
                if (i == 0)
                {
                    Stats("start");
                    Console.WriteLine("BODY " + Try(new WorldAction { Type = "create_institution", Target = "Citizens' Assembly", Text = "template=assembly" }));
                    Console.WriteLine("BODY " + Try(new WorldAction { Type = "create_institution", Target = "War Council", Text = "template=war_council; independence=80" }));
                    Console.WriteLine("BODY " + Try(new WorldAction { Type = "create_institution", Target = "Star Chamber", Text = "kind=court; powers=tribunal,security; seats=3; voting=chair; independence=5; chair=Lord of the Chamber; rule=Sits at night.; rule=Answers only to the head of state." }));
                    Console.WriteLine("BODY " + Try(new WorldAction { Type = "create_institution", Target = "Hanse Guild", Text = "template=guild; powers=trade,revenue,oversight" }));
                    Console.WriteLine("BODY " + Try(new WorldAction { Type = "create_institution", Target = "Bad", Text = "powers=flying" }));
                    Console.WriteLine("BODY " + Try(new WorldAction { Type = "enact_policy", Text = "austerity" }));
                    Console.WriteLine("BODY " + Try(new WorldAction { Type = "enact_policy", Text = "state_media", Amount = 1 }));
                    Console.WriteLine("BODY " + Try(new WorldAction { Type = "declare_war", Target = foe.Code, Text = "test war" }));
                    Console.WriteLine("BODY " + Try(new WorldAction { Type = "direct_institution", Target = "Star Chamber", Text = "Arrest the ringleaders of the protests" }));
                    Console.WriteLine("BODY " + Try(new WorldAction { Type = "direct_institution", Target = "Hanse Guild", Text = "Open new export markets in Asia" }));
                    Digest();
                }
                if (i is 1 or 2 or 4 or 6) { Stats($"m{i}"); Digest(); }
                if (i == 3)
                {
                    Console.WriteLine("BODY " + Try(new WorldAction { Type = "change_institution", Target = "War Council", Text = "pack=10; rule=Votes are recorded by name." }));
                    Console.WriteLine("BODY " + Try(new WorldAction { Type = "change_institution", Target = "Citizens' Assembly", Text = "purge=5; remove_power=veto_policy" }));
                    Console.WriteLine("BODY " + Try(new WorldAction { Type = "change_institution", Target = "War Council", Text = "suspend" }));
                    Console.WriteLine("BODY " + Try(new WorldAction { Type = "institution_act", Target = "Hanse Guild", Text = "Refused to fund the new port tax." }));
                    Console.WriteLine("BODY " + Try(new WorldAction { Type = "change_institution", Target = "Star Chamber", Text = "chair=; budget=0.5; drop_rule=1" }));
                    Console.WriteLine("BODY " + Try(new WorldAction { Type = "change_institution", Target = "Hanse Guild", Text = "flavour=salty" }));
                    Stats("after control"); Digest();
                }
                if (i == 4)
                {
                    Console.WriteLine("BODY " + Try(new WorldAction { Type = "create_institution", Target = "Council of Elders", Text = "powers=veto_policy; seats=12; voting=unanimity; independence=90" }));
                    Console.WriteLine("BODY " + Try(new WorldAction { Type = "enact_policy", Text = "conscription" }));
                    Console.WriteLine("BODY " + Try(new WorldAction { Type = "enact_policy", Text = "conscription", Amount = 1 }));
                    Console.WriteLine("BODY elders: " + Bodies.Digest(g, me, Bodies.Find(me, "Council of Elders")!));
                }
                if (i == 5)
                {
                    Console.WriteLine("BODY " + Try(new WorldAction { Type = "dissolve_institution", Target = "Hanse Guild" }));
                    Console.WriteLine("BODY chairs: " + string.Join(", ", g.Characters.Where(c => c.Nation == me.Code && c.Role.StartsWith("body_")).Select(c => $"{c.Title} {c.Name} active {c.Active}")));
                }
            }
            // WL_FATE=1 forces a lost election, exile and a return; reports rivals, story arcs, fog and the monthly changes.
            if (Environment.GetEnvironmentVariable("WL_FATE") is { Length: > 0 } && !g.IsMedieval())
            {
                var me = g.Nations[g.PlayerNation];
                string Try(WorldAction a) { try { return "OK " + turns.ApplyCommand(g, a); } catch (ActionException e) { return "NO " + e.Message; } }
                string Decide(string prefix, string option)
                {
                    var ch = g.Choices.FirstOrDefault(c => !c.Resolved && c.Template.StartsWith(prefix));
                    if (ch == null) return $"(no {prefix} choice)";
                    var r = Choices.Resolve(g, ch, ch.Options.Any(o => o.Id == option) ? option : ch.Options[0].Id, Random.Shared);
                    return $"{ch.Title} -> {option}: {r}";
                }
                if (i == 0) { Player.Claim(g, "Test Leader"); Console.WriteLine($"FATE start: {g.Fate.Status}, leader {Characters.Find(g, g.PlayerCharacterId)?.Name}"); }
                if (i == 2)
                {
                    me.Politics.Approval = 15; me.Politics.NextElection = g.Turn;
                    Console.WriteLine("FATE forcing an election at 15% approval");
                }
                if (i == 3)
                {
                    Console.WriteLine($"FATE after election: {g.Fate.Status} ({g.Fate.Reason}); leader now {me.Leader}; choices: {string.Join(" | ", g.Choices.Where(c => !c.Resolved && c.Template.StartsWith("fate")).SelectMany(c => c.Options.Select(o => o.Label)))}");
                    Console.WriteLine("FATE " + Try(new WorldAction { Type = "set_tax", Amount = 0.3 }));
                    Console.WriteLine("FATE " + Decide("fate_fallen", "exile"));
                    Console.WriteLine($"FATE exile: host {g.Fate.Host} support {g.Fate.Support:0} funds {g.Fate.Funds}");
                    Console.WriteLine("FATE " + Try(new WorldAction { Type = "exile_rally" }));
                    var foe = g.Nations.Values.Where(x => x.Alive && x.Code != me.Code).OrderBy(x => g.Opinion(x.Code, me.Code)).First();
                    Console.WriteLine("FATE " + Try(new WorldAction { Type = "exile_appeal", Target = foe.Code }));
                    Console.WriteLine("FATE " + Try(new WorldAction { Type = "exile_broadcast" }));
                    Console.WriteLine("FATE " + Try(new WorldAction { Type = "exile_return" }));
                }
                if (i is 5 or 7) Console.WriteLine($"FATE m{i}: support {g.Fate.Support:0} funds {g.Fate.Funds} backers {string.Join(",", g.Fate.Backers)}");
                if (i == 8)
                {
                    g.Fate.Support = 100; g.Fate.LastAttempt = -99; me.Strife.Level = 90;
                    Console.WriteLine("FATE " + Try(new WorldAction { Type = "exile_return" }));
                    Console.WriteLine($"FATE status {g.Fate.Status}, leader {me.Leader}, player {g.PlayerName}, comebacks {g.Fate.Comebacks}");
                }
                if (i == 12)
                {
                    foreach (var a in g.Arcs) Console.WriteLine($"ARC {a.Title} stage {a.Stage} {a.Status} path {string.Join(">", a.Path)} next {a.NextTurn} teaser '{a.Teaser}'");
                    foreach (var ch in g.Choices.Where(c => !c.Resolved && c.Template.StartsWith("arc_"))) Console.WriteLine("ARC " + Decide(ch.Template, ch.Options[0].Id));
                }
                if (i == 23)
                {
                    foreach (var a in g.Arcs) Console.WriteLine($"ARC {a.Title} stage {a.Stage} {a.Status} path {string.Join(">", a.Path)}");
                    foreach (var r in g.Rivals) Console.WriteLine($"RIVAL {r.Kind} {Characters.Find(g, r.CharacterId)?.Name} ({r.Nation}) {r.Status} feeling {r.Feeling:0} '{r.Epithet}' W{r.Wins}/L{r.Losses}: {string.Join(" / ", r.History.Select(h => h.Text))}");
                    Fog.Refresh(g);
                    foreach (var kv in g.Intel.OrderByDescending(kv => g.Nations[kv.Key].Gdp).Take(6)) Console.WriteLine($"FOG {kv.Key} level {kv.Value.Level} ({kv.Value.Quality}, {kv.Value.Sources}) troops est {kv.Value.Troops:0} vs real {g.ArmyStrength(kv.Key):0}, stab est {kv.Value.Stability:0} vs {g.Nations[kv.Key].Stability:0}");
                    Console.WriteLine($"FOG hidden armies {g.HiddenArmies.Count}/{g.Armies.Count}, hidden treaties {g.HiddenTreaties.Count}, secret treaties {g.Treaties.Count(t => t.Secret)}");
                    foreach (var r in g.IntelReports.TakeLast(4)) Console.WriteLine($"INTEL [{r.Confidence}] {r.Text}");
                    var last = g.History.Last();
                    Console.WriteLine("CHANGES " + string.Join(", ", last.Changes.Select(c => $"{c.Label} {c.Before:0.#}->{c.After:0.#}")));
                    Console.WriteLine("NEXT " + string.Join(" | ", g.Cliffhangers));
                    Console.WriteLine("PREVIEW " + System.Text.Json.JsonSerializer.Serialize(OrderAdvice.Preview(g, $"Declare war on {g.Nations.Values.Where(x => x.Alive && x.Code != me.Code && Diplomacy.IsNeighbour(g, x.Code, me.Code)).First().Name} and take their capital")));
                    Console.WriteLine("PREVIEW " + System.Text.Json.JsonSerializer.Serialize(OrderAdvice.Preview(g, "enact conscription")));
                    var (score, verdict, lines) = Fate.Judge(g, me);
                    Console.WriteLine($"LEGACY {score} {verdict}: {string.Join(" ", lines)}");
                }
            }
            // WL_SIM=1 exercises banking, corporations, factions, polls, the war aftermath and the modern war machine.
            if (Environment.GetEnvironmentVariable("WL_SIM") is { Length: > 0 } && !g.IsMedieval())
            {
                var me = g.Nations[g.PlayerNation];
                string Try(WorldAction a) { try { return "OK " + turns.ApplyCommand(g, a); } catch (ActionException e) { return "NO " + e.Message; } }
                void Show(string when)
                {
                    var b = me.Bank; var f = me.Forces;
                    Console.WriteLine($"SIM {when}: rate {b.PolicyRate:0.##}% {(b.Independent ? "indep" : "govt")} infl {me.Currency.Inflation:0.#}% yield {b.Yield:0.#}% debtRate {b.DebtRate:0.##}% panic {b.Panic:0.00} rating {me.Finance.Rating} fund {b.Fund:0.#} froth {b.Froth:0.00} | approval {me.Politics.Approval:0} stab {me.Stability:0} corrupt {me.Corruption:0}");
                    Console.WriteLine($"SIM   war: exhaustion {f.Exhaustion:0} ammo {f.Ammo:0.0} fuel {f.Fuel:0.0} drones {f.Drones:0.#} sats {f.Satellites} cyber {f.CyberOffense:0}/{f.CyberDefense:0} crimes {f.WarCrimes:0.#} prisoners {string.Join(",", g.Wars.SelectMany(w => w.Prisoners).Select(kv => $"{kv.Key}:{kv.Value:0.#}"))} resistance {g.Resistance.Count}@{(g.Resistance.Count > 0 ? g.Resistance.Values.Average() : 0):0}");
                    Console.WriteLine("SIM   polls: " + string.Join(", ", g.Polls.OrderByDescending(p => p.Salience).Select(p => $"{p.Key} {p.Approve:0}%/s{p.Salience:0}")));
                    Console.WriteLine("SIM   factions: " + string.Join(", ", g.Factions.Select(x => $"{x.Kind} str {x.Strength:0} sat {x.Satisfaction:0} ({x.Members.Count})")));
                    Console.WriteLine("SIM   corps: " + string.Join(", ", g.Corporations.Where(c => c.Nation == me.Code).Select(c => $"{c.Name} [{c.Sector}] {c.Value:0}bn mood {c.Mood:0}")));
                    Console.WriteLine("SIM   choices: " + string.Join(" | ", g.Choices.Where(c => !c.Resolved).Select(c => c.Title)));
                }
                if (i == 0)
                {
                    Show("start");
                    Console.WriteLine("SIM " + Try(new WorldAction { Type = "set_rate", Amount = 8 }));
                    Console.WriteLine("SIM " + Try(new WorldAction { Type = "central_bank", Text = "control" }));
                    Console.WriteLine("SIM " + Try(new WorldAction { Type = "set_rate", Amount = 1 }));
                    Console.WriteLine("SIM " + Try(new WorldAction { Type = "fund_deposit", Amount = 1 }));
                    Console.WriteLine("SIM " + Try(new WorldAction { Type = "build_production", Text = "ammo", Amount = 3 }));
                    Console.WriteLine("SIM " + Try(new WorldAction { Type = "buy_drones", Amount = 5 }));
                    var foe = g.Wars.Where(w => w.Attackers.Contains(me.Code) || w.Defenders.Contains(me.Code)).SelectMany(w => w.Attackers.Contains(me.Code) ? w.Defenders : w.Attackers).FirstOrDefault();
                    if (foe != null)
                    {
                        Console.WriteLine("SIM " + Try(new WorldAction { Type = "cyber_attack", Target = foe, Text = "military" }));
                        var army = g.Armies.Where(a => a.Owner == foe).OrderByDescending(a => a.Strength).First();
                        Console.WriteLine("SIM " + Try(new WorldAction { Type = "drone_strike", Army = army.Id }));
                        Console.WriteLine("SIM " + Try(new WorldAction { Type = "exchange_prisoners", Target = foe }));
                    }
                    Console.WriteLine("SIM " + Try(new WorldAction { Type = "launch_satellites", Amount = 2 }));
                    Console.WriteLine("SIM " + Try(new WorldAction { Type = "hire_pmc", Target = "Sable Ridge", Amount = 6 }));
                    var shaky = g.Nations.Values.Where(x => x.Alive && x.Code != me.Code && g.Opinion(me.Code, x.Code) < -20).OrderBy(x => x.Stability).FirstOrDefault();
                    if (shaky != null) Console.WriteLine("SIM " + Try(new WorldAction { Type = "proxy_war", Target = shaky.Code, Text = "rebels", Amount = 0.2 }));
                    Console.WriteLine("SIM " + Try(new WorldAction { Type = "occupation_policy", Text = "harsh" }));
                    var corp = g.Corporations.FirstOrDefault(c => c.Nation == me.Code);
                    if (corp != null) Console.WriteLine("SIM " + Try(new WorldAction { Type = "court_corp", Target = corp.Id }));
                    Console.WriteLine("PREVIEW " + System.Text.Json.JsonSerializer.Serialize(OrderAdvice.Preview(g, "Raise taxes to pay for the war")));
                }
                if (i is 3 or 6 or 9 or 11) Show($"m{i}");
                if (i == 6)
                {
                    var foe = g.Wars.Where(w => w.Attackers.Contains(me.Code) || w.Defenders.Contains(me.Code)).SelectMany(w => w.Attackers.Contains(me.Code) ? w.Defenders : w.Attackers).FirstOrDefault();
                    if (foe != null)
                    {
                        var (chance, why) = WarAftermath.PeaceOdds(g, me, g.Nations[foe], [], 0);
                        Console.WriteLine($"PEACE odds {chance:0.00}: {why}");
                        Console.WriteLine("PEACE " + Try(new WorldAction { Type = "peace_conference", Target = foe, Text = "prisoners" }));
                    }
                    foreach (var px in g.Proxies) Console.WriteLine($"PROXY {px.Sponsor}->{px.Target} {px.Side} {px.Budget} exposed {px.Exposed} active {px.Active}");
                    Console.WriteLine("CYBER world: " + string.Join(" | ", g.History.SelectMany(h => h.Events).Where(e => e.Title.StartsWith("Cyberattack")).Select(e => e.Description).Take(3)));
                }
            }
            // WL_OOB=1 exercises ranks, army groups, division commands and transfers.
            if (Environment.GetEnvironmentVariable("WL_OOB") is { Length: > 0 })
            {
                var me = g.Nations[g.PlayerNation];
                string Try(WorldAction a) { try { return ActionApplier.Apply(g, a, Random.Shared); } catch (Exception e) { return "REFUSED: " + e.Message; } }
                Character? C(string? id) => id == null ? null : g.Characters.FirstOrDefault(c => c.Id == id);
                string Who(string? id) => C(id) is { } c ? $"{c.Title} {c.Name} (r{c.Rank} s{c.Skill} L{c.Loyalty})" : "VACANT";
                void Tree(string when)
                {
                    Console.WriteLine($"OOB {when}:");
                    foreach (var c in g.Characters.Where(c => c.Nation == me.Code && c.Alive && c.Active && c.Role is "chief_of_staff" or "admiral")) Console.WriteLine($"OOB   HC {c.Role}: {Who(c.Id)}");
                    foreach (var grp in g.ArmyGroups.Where(x => x.Owner == me.Code).Select(x => (x.Id, x.Name, (string?)x.CommanderId)).Append(("-", "independent", null)))
                    {
                        Console.WriteLine($"OOB   {grp.Name} [{grp.Id}] {(grp.Id == "-" ? "" : Who(grp.Item3))}");
                        foreach (var a in g.Armies.Where(a => a.Owner == me.Code && (a.GroupId ?? "-") == grp.Id))
                            Console.WriteLine($"OOB     {a.Id} {a.Name} {a.Strength:0.#}k: {Who(a.CommanderId)} | {string.Join("; ", a.Formations.Select(f => $"{f.Name}: {C(f.CommanderId)?.Title} {C(f.CommanderId)?.Name}"))}");
                    }
                }
                if (i == 0)
                {
                    Tree("start");
                    var armies = g.Armies.Where(a => a.Owner == me.Code).ToList();
                    Console.WriteLine("OOB " + Try(new WorldAction { Type = "form_army_group", Actor = me.Code, Text = "Western Front", Army = string.Join(",", armies.Select(a => a.Id)) }));
                    var grp = g.ArmyGroups.First(x => x.Owner == me.Code);
                    var colonel = g.Characters.First(c => c.Nation == me.Code && c.Alive && c.Active && c.Rank == 1);
                    Console.WriteLine("OOB " + Try(new WorldAction { Type = "assign_commander", Actor = me.Code, Army = grp.Id, Text = colonel.Id }));
                    Console.WriteLine("OOB " + Try(new WorldAction { Type = "assign_commander", Actor = me.Code, Army = armies[0].Id, Text = colonel.Id }));
                    for (var k = 0; k < 4; k++) Console.WriteLine("OOB " + Try(new WorldAction { Type = "promote_officer", Actor = me.Code, Target = colonel.Id, Text = "up" }));
                    Console.WriteLine("OOB " + Try(new WorldAction { Type = "assign_commander", Actor = me.Code, Army = grp.Id, Text = colonel.Id }));
                    Console.WriteLine("OOB " + Try(new WorldAction { Type = "promote_officer", Actor = me.Code, Target = colonel.Id, Text = "Field Marshal" }));
                    Console.WriteLine("OOB " + Try(new WorldAction { Type = "promote_officer", Actor = me.Code, Target = colonel.Id, Text = "down" }));
                    Console.WriteLine("OOB " + Try(new WorldAction { Type = "rename_army_group", Actor = me.Code, Target = grp.Id, Text = "Rhine Army Group" }));
                    Console.WriteLine("OOB " + Try(new WorldAction { Type = "split_army", Actor = me.Code, Army = armies[0].Id, Text = armies[0].Formations[0].Name }));
                    var fresh = g.Armies.Last(a => a.Owner == me.Code);
                    Console.WriteLine("OOB " + Try(new WorldAction { Type = "transfer_formation", Actor = me.Code, Army = armies[0].Id, Target = fresh.Id, Text = armies[0].Formations[0].Name }));
                    Console.WriteLine("OOB " + Try(new WorldAction { Type = "set_army_group", Actor = me.Code, Army = fresh.Id, Target = "none" }));
                    Characters.Ensure(g);
                    Tree("after orders");
                    Console.WriteLine("OOB power bonus: " + string.Join(", ", g.Armies.Where(a => a.Owner == me.Code).Select(a => $"{a.Name} x{OrderOfBattle.Bonus(g, a):0.###}")));
                    Console.WriteLine("OOB AI groups: " + string.Join(", ", g.ArmyGroups.Where(x => x.Owner != me.Code).Take(8).Select(x => $"{x.Owner}:{x.Name}({g.Armies.Count(a => a.GroupId == x.Id)}) {Who(x.CommanderId)}")));
                }
                if (i == 11) { Tree("month 12"); Console.WriteLine($"OOB characters total {g.Characters.Count}, mine active {g.Characters.Count(c => c.Nation == me.Code && c.Alive && c.Active)}"); }
            }
            // WL_SANC=1 sanctions, calls a coalition, issues ultimatums and plays with the currency.
            if (Environment.GetEnvironmentVariable("WL_SANC") is { Length: > 0 })
            {
                var me = g.Nations[g.PlayerNation];
                string Try(WorldAction a) { try { return ActionApplier.Apply(g, a, Random.Shared); } catch (Exception e) { return "REFUSED: " + e.Message; } }
                var irn = g.Nations["IRN"]; var ven = g.Nations["VEN"]; var cub = g.Nations["CUB"];
                string Stat(Nation n) => $"{n.Code} growth {n.AnnualGrowth:0.0}% conf {n.Finance.Confidence:0.00} stab {n.Stability:0} appr {n.Politics.Approval:0} mq {n.MilitaryQuality:0.000} {n.Currency.Code} {n.Currency.Rate:0.###} infl {n.Currency.Inflation:0.0}% edge {n.Currency.Edge:0.000} treas {n.Treasury:0.0} debt {n.Debt:0}";
                if (i == 0)
                {
                    Console.WriteLine("SANC before: " + Stat(irn) + " | " + Stat(me));
                    Console.WriteLine("SANC " + Try(new WorldAction { Type = "sanction", Actor = me.Code, Target = "IRN", Text = "finance, arms" }));
                    Console.WriteLine("SANC " + Try(new WorldAction { Type = "sanction", Actor = me.Code, Target = "IRN", Text = "trade" }));
                    Console.WriteLine("SANC " + Try(new WorldAction { Type = "sanction", Actor = me.Code, Target = "IRN", Text = "trade" }));
                    Console.WriteLine("SANC " + Try(new WorldAction { Type = "call_sanctions", Actor = me.Code, Target = "IRN" }));
                    Console.WriteLine("SANC " + Try(new WorldAction { Type = "loan", Actor = me.Code, Target = "IRN", Amount = 5 }));
                    var vprov = g.ProvincesOf("VEN").First(p => !p.IsCapital);
                    Console.WriteLine("SANC " + Try(new WorldAction { Type = "ultimatum", Actor = me.Code, Target = "VEN", Text = $"pay=2; cede={vprov.Id}", Province = "war", Amount = 1 }));
                    Console.WriteLine("SANC " + Try(new WorldAction { Type = "ultimatum", Actor = me.Code, Target = "CUB", Text = "pay=0.5; custom=release political prisoners", Province = "sanctions", Amount = 1 }));
                    Console.WriteLine("SANC " + Try(new WorldAction { Type = "ultimatum", Actor = me.Code, Target = "CUB", Text = "bogus" }));
                    Console.WriteLine("SANC " + Try(new WorldAction { Type = "set_currency", Actor = me.Code, Text = "devalue=15; name=Liberty Dollar; symbol=L$" }));
                    Console.WriteLine("SANC " + Try(new WorldAction { Type = "set_currency", Actor = "ARG", Text = "peg=USD" }));
                    Console.WriteLine("SANC " + Try(new WorldAction { Type = "set_currency", Actor = "VEN", Text = "print=20" }));
                    Console.WriteLine("SANC " + Try(new WorldAction { Type = "set_currency", Actor = "DEU", Text = "devalue=10" }));
                }
                if (i is 1 or 2 or 4)
                    foreach (var u in g.Ultimatums) Console.WriteLine($"SANC m{i} ultimatum {u.From}->{u.To} {u.Status}: {u.Outcome}");
                if (i is 1 or 2) foreach (var c in g.Choices.Where(c => c.Template.StartsWith("ultimatum") && !c.Resolved).ToList())
                    Console.WriteLine($"SANC m{i} choice {c.Title}: " + Choices.Resolve(g, c, c.Options[0].Id, Random.Shared));
                if (i == 11)
                {
                    Console.WriteLine("SANC month 12: " + Stat(irn) + " | " + Stat(me) + " | " + Stat(g.Nations["VEN"]) + " | " + Stat(g.Nations["ARG"]) + " | " + Stat(g.Nations["DEU"]));
                    Console.WriteLine($"SANC sanctioners of IRN: {string.Join(", ", g.Treaties.Where(t => t.Type == "sanctions" && t.B == "IRN").Select(t => t.A + ":" + string.Join("/", Sanctions.Of(t))))}");
                    Console.WriteLine($"SANC pegs still held: {g.Nations.Values.Count(n => n.Alive && n.Currency.Regime == "peg")} of {g.Nations.Values.Count(n => n.Alive && (n.Currency.Regime == "peg" || n.Currency.Rate / Math.Max(1e-9, n.Currency.StartRate) > 1.15))}; broke: {string.Join(", ", g.Nations.Values.Where(n => n.Alive && n.Currency.Regime == "float" && n.Currency.Parity > 0).Select(n => n.Code))}; inflation >10%: {string.Join(", ", g.Nations.Values.Where(n => n.Alive && n.Currency.Inflation > 10).Select(n => $"{n.Code} {n.Currency.Inflation:0}"))}");
                    Console.WriteLine($"SANC AI ultimatums: {string.Join(" | ", g.Ultimatums.Where(u => u.From != me.Code).Select(u => $"{u.From}->{u.To} {u.Summary} {u.Status}"))}");
                    Console.WriteLine("SANC " + Sanctions.Digest(g, me) + " / " + Currency.Digest(me));
                }
            }
            // WL_DEAL=CODE signs a sweeping trade deal, a loan, an investment and an arms sale with CODE on turn 3 and reports the effect.
            if (Environment.GetEnvironmentVariable("WL_DEAL") is { Length: > 0 } partner && g.Nations.ContainsKey(partner))
            {
                var me = g.Nations[g.PlayerNation];
                if (i == 2)
                {
                    Console.WriteLine($"DEAL before: trade with {partner} {me.Trade.Partners.GetValueOrDefault(partner):0.###}/mo, growth {me.AnnualGrowth}, quality {g.Nations[partner].MilitaryQuality}, {partner} treasury {g.Nations[partner].Treasury:0.###}");
                    foreach (var a in new[]
                    {
                        new WorldAction { Type = "trade_deal", Actor = me.Code, Target = partner, Amount = 2 },
                        new WorldAction { Type = "loan", Actor = me.Code, Target = partner, Amount = me.Gdp * 0.01, Text = "12 months at 6%" },
                        new WorldAction { Type = "invest_abroad", Actor = me.Code, Target = partner, Amount = me.Gdp * 0.005 },
                        new WorldAction { Type = "arms_sale", Actor = me.Code, Target = partner, Amount = g.Nations[partner].Gdp * 0.01, Text = "fighters" },
                        new WorldAction { Type = "share_tech", Actor = me.Code, Target = partner, Amount = 6 },
                        new WorldAction { Type = "loan", Actor = partner, Target = me.Code, Amount = g.Nations[partner].Gdp * 0.02, Army = "6", Text = "48 months at 4%" },
                        new WorldAction { Type = "effect", Actor = me.Code, Target = "growth", Amount = 0.5, Army = "12", Text = "tariff waiver from:" + partner },
                        new WorldAction { Type = "effect", Actor = me.Code, Target = "nonsense", Amount = 1 },
                    })
                        try { Console.WriteLine("DEAL " + ActionApplier.Apply(g, a, Random.Shared)); } catch (ActionException ex) { Console.WriteLine("DEAL failed " + ex.Message); }
                }
                if (i is 3 or 6 or 14)
                {
                    var t = g.Treaties.First(x => x.Type == "trade" && (x.A == partner || x.B == partner) && (x.A == me.Code || x.B == me.Code));
                    var loan = g.Loans.FirstOrDefault(l => l.Borrower == partner);
                    Console.WriteLine($"DEAL partners: exports {string.Join(", ", me.Trade.TopExports.Select(x => $"{x.Nation} {x.Good} {x.Value:0.####}"))} | imports {string.Join(", ", me.Trade.TopImports.Select(x => $"{x.Nation} {x.Good} {x.Value:0.####}"))} | total ex {me.Trade.ExportValue:0.####} im {me.Trade.ImportValue:0.####}");
                    Console.WriteLine($"DEAL month {i}: trade {t.Flow:0.###}/mo (before {t.FlowAtStart:0.###}), {partner} quality {g.Nations[partner].MilitaryQuality}, loan {(loan == null ? "repaid" : loan.MonthsLeft + " months left")}, {partner} treasury {g.Nations[partner].Treasury:0.###}, my treasury {me.Treasury:0.###}, modifiers {g.Modifiers.Count(x => x.Nation == me.Code)}, my loans {string.Join(",", g.Loans.Where(l => l.Borrower == me.Code).Select(l => $"draw {l.DrawMonths} left {l.MonthsLeft}"))}");
                }
            }
            if (Fate.Ended(g)) { Console.WriteLine($"Game ended at turn {g.Turn}: {g.Fate.Verdict} ({g.Fate.Legacy}/100)"); break; }
            try { await turns.RunTurnAsync(g, [], "offline", CancellationToken.None); }
            catch (Exception e)
            {
                errors++;
                Console.WriteLine($"!! turn {g.Turn} ({g.DateLabel}) failed: {e.GetType().Name}: {e.Message}\n{e.StackTrace?.Split('\n').Take(6).Aggregate((a, b) => a + "\n" + b)}");
                if (errors > 3) break;
                g.Turn++; g.Month++; if (g.Month > 12) { g.Month = 1; g.Year++; }
            }
            if (g.Month == 1 || i == months - 1) Summary(g);
            if (Environment.GetEnvironmentVariable("WL_PROMPT") is { Length: > 0 } pf && i == months - 1)
            {
                var sys = Worldline.Api.Ai.PromptBuilder.SystemPromptFor(g.Era);
                var turn = Worldline.Api.Ai.PromptBuilder.BuildTurnPrompt(g, ["Order the army to the border."], []);
                File.WriteAllText(pf + ".system.txt", sys);
                File.WriteAllText(pf + ".turn.txt", turn);
                Console.WriteLine($"PROMPT system {sys.Length} chars, turn {turn.Length} chars");
            }
        }
        var events = g.History.SelectMany(h => h.Events).ToList();
        Console.WriteLine($"\nDone: {g.Turn} turns in {sw.Elapsed.TotalSeconds:0.0}s, {errors} errors, {events.Count} events.");
        foreach (var kind in events.GroupBy(e => e.Kind).OrderByDescending(x => x.Count())) Console.WriteLine($"  {kind.Key}: {kind.Count()}");
        var applied = g.History.SelectMany(h => h.Applied).ToList();
        Console.WriteLine($"Independence lines: {applied.Count(x => x.Contains("declared independence"))}; breakaway events: {events.Count(e => e.Title.Contains("throws off") || e.Title.Contains("independence"))}");
        foreach (var grp in applied.Where(x => x.Contains("declared independence")).GroupBy(x => x.Split(' ').First()).Take(0)) { }
        foreach (var x in applied.Where(x => x.Contains("declared independence")).Take(8)) Console.WriteLine("   " + x);
        var mine = applied.Where(x => x.StartsWith(g.Nations[g.PlayerNation].Name)).GroupBy(x => string.Join(' ', x.Split(' ').Skip(1).Take(2))).OrderByDescending(x => x.Count()).Take(8);
        Console.WriteLine("Player-side actions: " + string.Join("; ", mine.Select(x => $"{x.Key} ×{x.Count()}")));
        Console.WriteLine("Player armies: " + string.Join("; ", g.Armies.Where(a => a.Owner == g.PlayerNation).Select(a => $"{a.Name} {a.Strength:0.#}k [{string.Join(",", a.Formations.Select(f => f.Type).Distinct())}]")));
        var unrest = g.Provinces.Values.Where(p => p.Owner != "").Select(p => p.Unrest).OrderBy(x => x).ToList();
        Console.WriteLine($"Unrest median {unrest[unrest.Count / 2]:0} p90 {unrest[(int)(unrest.Count * 0.9)]:0}; stability median {g.Nations.Values.Where(n => n.Alive).Select(n => n.Stability).OrderBy(x => x).ElementAt(g.Nations.Values.Count(n => n.Alive) / 2):0}");
        foreach (var grp in g.Provinces.Values.Where(p => p.Owner != "" && p.Unrest > 80).GroupBy(p => p.Owner).OrderByDescending(x => x.Count()).Take(8))
        {
            var o = g.Nations[grp.Key];
            var bb = o.LastBudget;
            if (bb != null) Console.WriteLine($"     budget rev {bb.Revenue:0.####} trade {bb.Trade:0.####} civ {bb.Civil:0.####} mil {bb.Military:0.####} int {bb.Interest:0.####} pol {bb.Policies:0.####} res {bb.Research:0.####} inv {bb.Investment:0.####} | army {g.ArmyStrength(o.Code):0.#}k levies {o.Realm.LeviesRaised}");
            Console.WriteLine($"  hot: food short {Engine.Shortfall(o, "food"):0.00} goods {Engine.Shortfall(o, "goods"):0.00} energy {Engine.Shortfall(o, "energy"):0.00} civ {o.CivilSpending:0.00} {o.Name} {grp.Count()}/{g.ProvincesOf(o.Code).Count()} provs, stab {o.Stability:0}, legit {o.Realm.Legitimacy:0}, tax {o.TaxRate:0.00}, debt/w {o.Debt / Math.Max(0.01, o.Gdp):0.0}, occupied {grp.Count(p => p.Controller != p.Owner)}, war {g.Enemies(o.Code).Any()}, est {string.Join("/", o.Realm.Estates.Values.Select(e => e.Loyalty.ToString("0")))}");
        }
        foreach (var est in new[] { "nobility", "clergy", "burghers" })
            Console.WriteLine($"  {est} loyalty median {g.Nations.Values.Where(n => n.Alive && n.Realm.Estates.ContainsKey(est)).Select(n => n.Realm.Estates[est].Loyalty).OrderBy(x => x).DefaultIfEmpty(0).ElementAt(g.Nations.Values.Count(n => n.Alive && n.Realm.Estates.ContainsKey(est)) / 2):0}");
        if (Environment.GetEnvironmentVariable("WL_DUMP") is { Length: > 0 } dump)
            File.WriteAllLines(dump, g.History.SelectMany(h => h.Events.Select(e => $"[{e.Kind}] {e.Title} || {e.Description}")
                .Concat(h.Applied.Select(a => "[applied] " + a)).Concat(h.Battles.Select(b => "[battle] " + b))));
        var aims = g.Nations.Values.Where(n => n.Ambition != null).Select(n => n.Ambition!).ToList();
        Console.WriteLine("Ambitions now: " + string.Join("; ", aims.GroupBy(a => a.Kind + "/" + a.Status).OrderBy(x => x.Key).Select(x => $"{x.Key} ×{x.Count()}")));
        Console.WriteLine($"War: operations {g.Operations.Count} kept (active {g.Operations.Count(o => o.Status == "active")}, succeeded {g.Operations.Count(o => o.Status == "succeeded")}, failed {g.Operations.Count(o => o.Status == "failed")}); " +
            $"bases {g.Bases.Count(b => b.Status == "active")} (offered {g.Bases.Count(b => b.Status == "offered")}); lent armies {g.Armies.Count(a => a.LentBy != null)} ({g.Armies.Where(a => a.LentBy != null).Sum(a => a.Strength):0}k); " +
            $"expedition news {events.Count(e => e.Title.Contains(" troops to "))}, raids {events.Count(e => e.Title.Contains("chevauch") || e.Title.Contains("raid"))}, op news {events.Count(e => e.Title.Contains(" succeeds"))}");
        Console.WriteLine($"Concessions: active {g.Concessions.Count(c => c.Status == "active")}, offered {g.Concessions.Count(c => c.Status == "offered")}, nationalised {g.Concessions.Count(c => c.Status == "nationalised")}; " +
            $"dividends/mo {g.Concessions.Where(c => c.Status == "active").Sum(c => c.LastDividend):0.###}; RGO provinces {g.Provinces.Values.Count(p => p.Rgo > 0)}");
        Console.WriteLine($"Life: clashes {events.Count(e => e.Title.Contains("clash") || e.Title.Contains("cross swords"))}, trade wars {events.Count(e => e.Title.Contains("Trade war") || e.Title.Contains("merchant ships"))}, summits {events.Count(e => e.Title.Contains("summit") || e.Title.Contains("feasts"))}, exercises {events.Count(e => e.Title.Contains("war games") || e.Title.Contains("muster"))}, " +
            $"domestic {events.Count(e => e.Title.Contains("strike") || e.Title.Contains("resigns in disgrace") || e.Title.Contains("Boom times") || e.Title.Contains("protests") || e.Title.Contains("tournament") || e.Title.Contains("Robber") || e.Title.Contains("Heresy") || e.Title.Contains("Feud") || e.Title.Contains("pilgrimage") || e.Title.Contains("Fat years") || e.Title.Contains("celebrates") || e.Title.Contains("Breakthrough"))}; " +
            $"events not involving player {events.Count(e => !e.Nations.Contains(g.PlayerNation))} of {events.Count}");
        Console.WriteLine($"Strife now: {string.Join(", ", g.Nations.Values.Where(n => n.Alive).GroupBy(n => n.Strife.Stage).Select(x => $"{x.Key} {x.Count()}"))}; " +
            $"discontent {events.Count(e => e.Title.StartsWith("Discontent") || e.Title.StartsWith("Grumbling"))}, movements {events.Count(e => e.Title.Contains(" rises against ") || e.Title.Contains(" defies "))}, brink {events.Count(e => e.Title.Contains("on the brink"))}, " +
            $"coups {events.Count(e => e.Title.StartsWith("Coup in") || e.Title.StartsWith("Usurpation"))}, failed coups {events.Count(e => e.Title.Contains("crushed") || e.Title.Contains("foiled"))}, civil wars {events.Count(e => e.Title.StartsWith("Civil war in"))}, reforms {events.Count(e => e.Title.Contains("gives way") || e.Title.Contains("yields to"))}, faded {events.Count(e => e.Title.Contains(" fades in "))}; " +
            $"agendas set {g.Nations.Values.Count(n => n.Agenda.Count > 0)}");
        var econ = events.Where(e => e.Kind == "economy").Select(e => e.Title).ToList();
        Console.WriteLine($"Markets: phase {g.Economy.Phase} cycle {g.Economy.Cycle:0.00} index {g.Economy.Index:0} rate {g.Economy.Rate:0.0}% crises {g.Economy.Crises.Count}; " +
            $"in recession now {g.Nations.Values.Count(n => n.Alive && n.Finance.Recession)}; recessions entered {econ.Count(t => t.Contains("falls into recession") || t.StartsWith("Hard times"))}; " +
            $"world phases {string.Join(" > ", events.Where(e => e.Title.StartsWith("World economy") || e.Title.StartsWith("Global depression") || e.Title.StartsWith("The world turns")).Select(e => e.Title.Replace("World economy ", "").Replace("The world turns to ", "")))}; " +
            $"crashes {econ.Count(t => t.Contains("crash") || t.Contains("bubble bursts") || t.Contains("Credit crunch") || t.Contains("Black Monday") || t.Contains("deleveraging") || t.Contains("bank failure") || t.Contains("Italian houses") || t.Contains("debasement"))}, " +
            $"bank crises {econ.Count(t => t.Contains("banking crisis"))}, defaults {econ.Count(t => t.Contains("defaults on"))}, bailouts {econ.Count(t => t.Contains("bails out"))}, stimulus {econ.Count(t => t.Contains("stimulus") || t.Contains("opens its coffers"))}, commodity {econ.Count(t => t.Contains("prices soar") || t.Contains("prices collapse"))}; " +
            $"player {g.Nations[g.PlayerNation].Finance.Rating} conf {g.Nations[g.PlayerNation].Finance.Confidence:0.00} idx {g.Nations[g.PlayerNation].Finance.Index:0} unemp {g.Nations[g.PlayerNation].Finance.Unemployment}; ratings {string.Join(" ", g.Nations.Values.Where(n => n.Alive).GroupBy(n => n.Finance.Rating).OrderBy(x => Array.IndexOf(Markets.Ratings, x.Key)).Select(x => $"{x.Key}:{x.Count()}"))}");
        {
            var rec = g.Nations.Values.Where(n => n.Alive && n.Finance.Recession).ToList();
            if (rec.Count > 0)
                Console.WriteLine($"Recession diag: n={rec.Count} stab {rec.Average(n => n.Stability):0} debt/gdp {rec.Average(n => n.Debt / Math.Max(n.Gdp, 0.0001)):0.00} atwar {rec.Count(n => g.Enemies(n.Code).Any())} sanctioned {rec.Count(n => g.Treaties.Any(t => t.Type == "sanctions" && t.B == n.Code))} strife {rec.Count(n => n.Strife.Stage is "crisis" or "civil_war" or "movement")} priceEff {rec.Average(n => n.Trade?.PriceEffect ?? 0):0.00} exp/gdp {rec.Average(n => (n.Trade?.ExportValue ?? 0) * 12 / Math.Max(n.Gdp, 0.0001)):0.00} conf {rec.Average(n => n.Finance.Confidence):0.00} months {rec.Average(n => n.Finance.RecessionMonths):0}");
            var ok = g.Nations.Values.Where(n => n.Alive && !n.Finance.Recession).ToList();
            Console.WriteLine($"Healthy diag: n={ok.Count} stab {ok.Average(n => n.Stability):0} debt/gdp {ok.Average(n => n.Debt / Math.Max(n.Gdp, 0.0001)):0.00} priceEff {ok.Average(n => n.Trade?.PriceEffect ?? 0):0.00} exp/gdp {ok.Average(n => (n.Trade?.ExportValue ?? 0) * 12 / Math.Max(n.Gdp, 0.0001)):0.00} conf {ok.Average(n => n.Finance.Confidence):0.00}");
        }
        Console.WriteLine($"Growth median {g.Nations.Values.Where(n => n.Alive).Select(n => n.AnnualGrowth).OrderBy(x => x).ElementAt(g.Nations.Values.Count(n => n.Alive) / 2):0.00}");
        Console.WriteLine($"Ambition lines: achieved {events.Count(e => e.Title.Contains("achieves its aim"))}, faltered {events.Count(e => e.Title.Contains("abandons its aim"))}, announced {events.Count(e => e.Title.Contains("new national ambition") || e.Title.Contains("sets its heart"))}; ambition wars {events.Count(e => e.Title.Contains("declares war") && (e.Description.Contains("long-prepared") || e.Description.Contains("long-gathered")))}, all war declarations {events.Count(e => e.Title.Contains("declares war"))}");
        Console.WriteLine("Schemes: " + string.Join("; ", g.Schemes.GroupBy(x => x.Status).Select(x => $"{x.Key} ×{x.Count()}")) + " | done: " + string.Join(", ", g.Schemes.Where(x => x.Status == "done").Take(8).Select(x => $"{x.Owner} {x.Name}")));
        foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Ambition is { Status: "active" }).OrderByDescending(n => n.Gdp).Take(8))
            Console.WriteLine($"   {n.Code}: {n.Ambition!.Title} {n.Ambition.Progress:0}% — {n.Ambition.Note}");
        Console.WriteLine("Sample headlines:");
        foreach (var e in events.Where(e => e.Kind is "military" or "political" or "disaster" or "science").OrderBy(_ => Random.Shared.Next()).Take(25)) Console.WriteLine($"  [{e.Kind}] {e.Title}");
    }

    private static void Summary(GameState g)
    {
        var alive = g.Nations.Values.Where(n => n.Alive).ToList();
        var top = alive.OrderByDescending(n => g.ProvincesOf(n.Code).Count()).Take(6)
            .Select(n => $"{n.Code} {g.ProvincesOf(n.Code).Count()}p {n.Gdp:0.#}w {g.ArmyStrength(n.Code):0}k").ToList();
        var me = g.Nations[g.PlayerNation];
        var pop = g.Provinces.Values.Sum(p => p.Population);
        Console.WriteLine($"{g.DateLabel,-14} alive {alive.Count,3} wars {g.Wars.Count,2} pop {pop:0}M colonies {g.Colonies.Count} exped {g.Expeditions.Count(e => e.Status == "sailing")} disc {g.Church.Discoveries.Count} chars {g.Characters.Count(c => c.Alive)} | {string.Join(" · ", top)}");
        Console.WriteLine($"{"",-14} player {me.Code}: wealth {me.Gdp:0.##} treasury {me.Treasury:0.##} debt {me.Debt:0.##} stab {me.Stability:0} tax {me.TaxRate:0.00} net {me.LastBudget.Net:0.###} mil {me.LastBudget.Military:0.###} army {g.ArmyStrength(me.Code):0.#}k mp {me.Manpower:0.#}/{me.ManpowerCap:0.#} legit {me.Realm.Legitimacy:0} known {me.Realm.Known.Count} colonists {me.Realm.Colonists:0.#}");
    }
}
