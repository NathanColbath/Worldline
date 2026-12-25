using Worldline.Api.Ai;
using Worldline.Api.Domain;

namespace Worldline.Api.Services;

public sealed class TurnService(IEnumerable<IWorldAi> providers, JobQueue jobs, ILogger<TurnService> log)
{
    public static readonly HashSet<string> DirectCommands = ["set_government", "set_institutions", "set_rate", "central_bank", "fund_deposit", "fund_withdraw", "request_bailout", "nationalize_corp", "break_up_corp", "court_corp", "occupation_policy", "prisoner_policy", "exchange_prisoners", "install_puppet", "peace_conference", "build_production", "build_rail", "cyber_invest", "cyber_attack", "buy_drones", "drone_strike", "launch_satellites", "build_asat", "asat_strike", "hire_pmc", "proxy_war", "end_proxy", "create_institution", "change_institution", "dissolve_institution", "direct_institution", "start_scheme", "cancel_scheme", "move_army", "recruit", "disband", "set_tax", "set_spending", "invest", "assign_commander", "appoint", "dismiss",
        "set_tariff", "export_ban", "stockpile", "close_strait", "build_ship", "move_fleet", "fleet_mission", "enact_policy", "repeal_policy",
        "build_network", "counter_intel", "spy_op", "buy_air", "air_strike", "missile_strike", "nuclear_alert", "nuclear_threat", "nuclear_strike",
        "research", "research_spending", "build_squadron", "rebase_squadron", "squadron_mission", "disband_squadron", "set_command", "counter_terror", "raid_group", "assign_admiral", "rename_fleet", "transfer_ships", "refit_fleet", "scrap_ships", "join_bloc", "leave_bloc", "propose_resolution", "vote_resolution", "grant_autonomy", "crackdown", "referendum",
        "raise_levies", "dismiss_levies", "explore", "found_colony", "abandon_colony", "native_relations", "designate_heir", "estate_privilege", "revoke_privilege", "convert_province", "hire_mercenaries",
        "set_stance", "launch_operation", "cancel_operation", "establish_base", "close_base", "lend_army", "send_troops", "recall_army",
        "buy_concession", "nationalize", "answer_request", "stimulus", "split_army", "merge_armies", "promote_officer", "form_army_group", "set_army_group", "disband_army_group", "rename_army_group", "transfer_formation", "sanction", "lift_sanctions", "call_sanctions", "ultimatum", "set_currency"];

    public IWorldAi Provider(string id) =>
        providers.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase))
        ?? throw new AiProviderException($"Unknown AI provider '{id}'.");

    public IEnumerable<IWorldAi> Providers => providers;

    /// <summary>Applies a player's direct command immediately (no AI involved).</summary>
    public string ApplyCommand(GameState g, WorldAction cmd)
    {
        if (Fate.Ended(g)) throw new ActionException("This game has ended.");
        if (Fate.ExileCommands.Contains(cmd.Type))
        {
            var said = Fate.Command(g, cmd, Random.Shared);
            g.PendingNotes.Add(said);
            Fog.Refresh(g);
            return said;
        }
        if (g.Fate.Status == "exile") throw new ActionException("You are in exile and no longer command the state. Use your exile actions, or write orders as an exile.");
        if (g.Fate.Status == "fallen") throw new ActionException("You have lost power. Decide what comes next first.");
        if (!DirectCommands.Contains(cmd.Type)) throw new ActionException($"'{cmd.Type}' cannot be issued directly; write it as an order instead.");
        Normalize(cmd);
        cmd.Actor = g.PlayerNation;
        var result = ActionApplier.Apply(g, cmd, Random.Shared);
        if (cmd.Type is "set_tax" or "set_spending" or "set_tariff" or "export_ban" or "stockpile" or "close_strait" or "join_bloc" or "leave_bloc" or "research_spending" or "nuclear_alert" or "grant_autonomy" or "crackdown")
            Policies.Log(g, g.Nations[g.PlayerNation], cmd.Type, "changed", result);
        Engine.Phase = "Characters.Ensure"; Characters.Ensure(g);
        g.PendingNotes.Add(result);
        Engine.Phase = "Engine.RecalculateEconomy"; Engine.RecalculateEconomy(g);
        if (cmd.Type is "invest" or "move_army" or "recruit" or "disband") { Engine.Phase = "Logistics.Run"; Logistics.Run(g, null, null); }
        Fog.Refresh(g);
        return result;
    }

    /// <summary>Asks the AI for this month's world response, applies it, then runs the engine.</summary>
    public async Task<TurnReport> RunTurnAsync(GameState g, IReadOnlyList<string> orderList, string providerId, CancellationToken ct)
    {
        if (Fate.Ended(g)) throw new ActionException("This game has ended. Start a new one, or read the epilogue.");
        Fate.EnsureBaseline(g);
        var before = OrderAdvice.Measure(g);
        var ai = Provider(providerId);
        var regimes = g.Nations.Values.ToDictionary(n => n.Code, n => Flags.RegimeFamily(n.Government));
        var orders = orderList.Select(o => o.Trim()).Where(o => o.Length > 0).Take(25).ToList();
        Engine.Phase = "Trade.Prepare"; Trade.Prepare(g);
        var prompt = PromptBuilder.BuildTurnPrompt(g, orders, g.PendingNotes);
        var result = await ai.SimulateAsync(PromptBuilder.SystemPromptFor(g.Era), prompt, ct);

        var report = new TurnReport
        {
            Turn = g.Turn,
            Date = g.DateLabel,
            Provider = ai.Id,
            Orders = string.Join("\n", orders),
            OrderList = orders,
            Headline = result.Headline ?? "",
            Narrative = result.Narrative ?? "",
            AdvisorNote = result.AdvisorNote ?? "",
            Events = (result.Events ?? []).Where(e => e != null).ToList(),
        };
        report.Applied.AddRange(g.PendingNotes);
        for (var i = 0; i < orders.Count; i++)
        {
            var o = (result.OrderOutcomes ?? []).FirstOrDefault(x => x != null && x.Index == i + 1);
            report.OrderOutcomes.Add(new OrderOutcome
            {
                Index = i + 1,
                Order = orders[i],
                Status = ai.Id == "offline" ? "skipped" : o?.Status ?? "pending",
                Result = ai.Id == "offline" ? "Written orders need an AI game master (Claude, DeepSeek or Venice)."
                    : string.IsNullOrWhiteSpace(o?.Result) ? "No word yet on this order." : o!.Result,
            });
        }

        var rng = new Random(HashCode.Combine(g.Id, g.Turn));
        var touched = new HashSet<string>();
        foreach (var action in result.Actions ?? [])
        {
            if (action == null) continue;
            Normalize(action);
            try
            {
                report.Applied.Add(ActionApplier.Apply(g, action, rng));
                if (action.Type is not ("remember" or "set_goals")) { touched.Add(action.Actor); touched.Add(action.Target); }
                if (g.FindProvince(action.Province) is { } ap) touched.Add(ap.Owner);
            }
            catch (ActionException ex)
            {
                report.Rejected.Add($"{action}: {ex.Message}");
                log.LogInformation("Rejected AI action {Action}: {Reason}", action, ex.Message);
            }
        }

        foreach (var e in report.Events)
        {
            e.Source = "ai";
            e.Day = Math.Clamp(e.Day <= 0 ? rng.Next(1, 29) : e.Day, 1, 28);
            e.Province = ResolveLocation(g, e);
        }
        // Events the game master wrote but backed with no action changed nothing: show them to it next month.
        g.Unbacked = ai.Id == "offline" ? [] : report.Events
            .Where(e => e.Nations.Count > 0 && !e.Nations.Any(touched.Contains))
            .Select(e => $"{e.Title} ({string.Join(", ", e.Nations)})").Take(8).ToList();
        g.Commitments.RemoveAll(c => g.Turn > c.Until);

        // Background life: nations act on their own and random events strike, every month.
        Engine.Phase = "WorldDirector.Run"; WorldDirector.Run(g, report, rng, aiActive: ai.Id != "offline");

        Engine.Phase = "Engine.RecalculateEconomy"; Engine.RecalculateEconomy(g);
        Engine.Phase = "Engine.PlanAiArmies"; Engine.PlanAiArmies(g);
        Engine.Phase = "Engine.Simulate"; Engine.Simulate(g, report, rng);
        Engine.Phase = "Fate.Run"; Fate.Run(g, report, rng);
        Engine.Phase = "Rivals.Run"; Rivals.Run(g, report, rng);
        Engine.Phase = "Arcs.Run"; Arcs.Run(g, report, rng);
        Engine.Phase = "Fog.Reports"; Fog.Reports(g, report, rng);
        Engine.Phase = "Banking.Run"; Banking.Run(g, report, rng);
        Engine.Phase = "Corporations.Run"; Corporations.Run(g, report, rng);
        Engine.Phase = "Factions.Run"; Factions.Run(g, report, rng);
        Engine.Phase = "Opinion.Run"; Opinion.Run(g, report, rng);
        Engine.Phase = "WarAftermath.Run"; WarAftermath.Run(g, report, rng);
        Engine.Phase = "ModernWar.Run"; ModernWar.Run(g, report, rng);

        if (ai.Id == "offline")
        {
            // No game master wrote the paper: lead with our own battles, else the most consequential story.
            var me = g.PlayerNation;
            var ours = report.BattleRecords.Where(b => b.Attacker == me || b.Defenders.Contains(me))
                .OrderByDescending(b => b.AttackerBefore + b.DefenderBefore).ToList();
            var ranked = report.Events.OrderByDescending(e => Importance(g, e)).ToList();
            if (ours.Count > 0)
            {
                var b = ours[0];
                var place = g.Provinces[b.Province].Name;
                var won = (b.Attacker == me) == b.AttackerWon;
                report.Headline = won ? $"Victory at {place}" : $"Setback at {place}";
                var lines = ours.Select(x =>
                    $"At {g.Provinces[x.Province].Name}, {g.Nations[x.Attacker].Name} attacked with {x.AttackerBefore:0}k troops against {x.DefenderBefore:0}k; " +
                    (x.AttackerWon ? "the attackers broke through" : "the defenders held") + $" (losses {x.AttackerLoss:0}k and {x.DefenderLoss:0}k).");
                report.Narrative = string.Join("\n\n", lines.Take(3).Concat(ranked.Take(2).Select(e => e.Description)));
            }
            else if (ranked.Count > 0)
            {
                report.Headline = ranked[0].Title;
                report.Narrative = string.Join("\n\n", ranked.Take(4).Select(e => e.Description));
            }
        }

        Engine.Phase = "Characters.Ensure"; Characters.Ensure(g);
        Engine.Phase = "AgeCharacters"; AgeCharacters(g, report, rng);
        Player.EnsureSeat(g);
        Engine.Phase = "RefreshSymbols"; RefreshSymbols(g, report, regimes, ai.Id, rng);
        Engine.Phase = "Diplomacy.EndOfTurn"; Diplomacy.EndOfTurn(g, report, rng);
        Choices.Run(g, report, rng);
        Snapshot(g);
        report.Changes = OrderAdvice.Compare(g, before);
        report.Cliffhangers = Arcs.Cliffhangers(g);
        g.Cliffhangers = report.Cliffhangers;
        Fog.Refresh(g);
        g.Provider = ai.Id;
        g.PendingNotes.Clear();
        g.History.Add(report);
        return report;
    }

    private static void Snapshot(GameState g)
    {
        if (!g.Nations.TryGetValue(g.PlayerNation, out var n)) return;
        g.Series.Add(new Snapshot
        {
            Turn = g.Turn, Date = g.DateLabel, Gdp = Math.Round(n.Gdp, 1), Growth = n.AnnualGrowth, Treasury = Math.Round(n.Treasury, 2),
            Debt = Math.Round(n.Debt, 1), Stability = n.Stability, Troops = Math.Round(g.ArmyStrength(n.Code), 1),
            Ships = g.Fleets.Where(f => f.Owner == n.Code).Sum(f => f.Groups.Sum(x => x.Count)),
            Exports = n.Trade.ExportValue, Imports = n.Trade.ImportValue,
            Prod = n.Trade.Goods.ToDictionary(kv => kv.Key, kv => kv.Value.Prod), Cons = n.Trade.Goods.ToDictionary(kv => kv.Key, kv => kv.Value.Cons),
        });
        if (g.Series.Count > 120) g.Series.RemoveAt(0);
    }

    /// <summary>How front-page-worthy an event is: its kind, the size of the nations involved, and the player's stake.</summary>
    public static double Importance(GameState g, WorldEvent e)
    {
        var kind = e.Kind switch
        {
            "military" => 50, "political" => 30, "diplomatic" => 25, "disaster" => 22, "economic" => 18, "science" => 12, "social" => 10, _ => 5,
        };
        var size = (e.Nations ?? []).Select(c => g.Nations.TryGetValue(c, out var n) ? Math.Log10(n.Gdp + 1) * 8 : 0).DefaultIfEmpty(0).Max();
        var mine = (e.Nations ?? []).Contains(g.PlayerNation) ? 40 : 0;
        var war = e.Title.Contains("declares war") || e.Title.Contains(" ends") ? 30 : 0;
        var routine = e.Title.Contains("mobilises") || e.Title.Contains("state visit") || e.Title.Contains("re-elected") ? -30 : 0;
        return kind + size + mine + war + routine;
    }

    /// <summary>
    /// New nations and changed regimes get a fresh generated flag at once (and a recoloured map for a new regime);
    /// a better design is requested in the background when an AI is available.
    /// </summary>
    private void RefreshSymbols(GameState g, TurnReport report, Dictionary<string, string> before, string provider, Random rng)
    {
        foreach (var n in g.Nations.Values.Where(n => n.Alive))
        {
            var isNew = !before.TryGetValue(n.Code, out var old);
            var family = Flags.RegimeFamily(n.Government);
            if (!isNew && old == family) continue;
            n.FlagVariant++;
            n.Flag = Flags.Generated(n.Code, n.Government, n.FlagVariant);
            n.FlagSource = "generated";
            if (!isNew)
            {
                var m = System.Text.RegularExpressions.Regex.Match(n.Color, @"hsl\((\d+),\s*(\d+)%,\s*(\d+)%\)");
                if (m.Success)
                    n.Color = $"hsl({(int.Parse(m.Groups[1].Value) + 40 + rng.Next(0, 40)) % 360}, {m.Groups[2].Value}%, {m.Groups[3].Value}%)";
                report.Events.Add(new WorldEvent
                {
                    Kind = "political", Source = "world", Day = 27, Province = n.CapitalProvince ?? "", Nations = [n.Code],
                    Title = $"{n.Name} raises a new flag", Description = $"The new {n.Government.ToLowerInvariant()} in {n.Name} has replaced the national flag and symbols.",
                });
            }
            if (provider != "offline")
                jobs.Enqueue(g.Id, "flag", n.Code, isNew ? $"{n.Name} has just been founded" : $"{n.Name} has a new regime: {n.Government}");
        }
    }

    /// <summary>A new year ages everyone; the old occasionally die in office.</summary>
    private static void AgeCharacters(GameState g, TurnReport report, Random rng)
    {
        if (g.IsMedieval()) { MedievalRules.Mortality(g, report, rng); return; }
        if (g.Month == 1) foreach (var c in g.Characters.Where(c => c.Alive)) c.Age++;
        foreach (var c in g.Characters.Where(c => c.Alive && c.Active && c.Age > 72 && !Player.Is(g, c)).ToList())
        {
            if (rng.NextDouble() > 0.004 * (c.Age - 70)) continue;
            var role = c.Role;
            Characters.Retire(g, c, "Died of natural causes.", dies: true);
            if (!g.Nations.TryGetValue(c.Nation, out var n) || !n.Alive) continue;
            if (role != "general") Characters.Appoint(g, n, role, null, rng, $"succeeding the late {c.Name}");
            if (role is "head_of_state" or "head_of_government" || n.Gdp > 500)
                report.Events.Add(new WorldEvent
                {
                    Kind = "political", Title = $"{c.Title} {c.Name} of {n.Name} dies", Source = "world", Day = rng.Next(1, 29),
                    Province = n.CapitalProvince ?? "", Nations = [n.Code],
                    Description = $"{c.Name}, {c.Title} of {n.Name}, died at {c.Age}. A successor has taken office.",
                });
        }
    }

    private static string ResolveLocation(GameState g, WorldEvent e)
    {
        var p = g.FindProvince(e.Location);
        if (p == null)
            foreach (var code in e.Nations ?? [])
                if (g.FindNation(code)?.CapitalProvince is { } cap) { p = g.Provinces[cap]; break; }
        return p?.Id ?? "";
    }

    private static void Normalize(WorldAction a)
    {
        a.Type = (a.Type ?? "").Trim().ToLowerInvariant();
        a.Actor = (a.Actor ?? "").Trim();
        a.Target = (a.Target ?? "").Trim();
        a.Province = (a.Province ?? "").Trim();
        a.Army = (a.Army ?? "").Trim();
        a.Text = (a.Text ?? "").Trim();
        if (double.IsNaN(a.Amount) || double.IsInfinity(a.Amount)) a.Amount = 0;
    }
}
