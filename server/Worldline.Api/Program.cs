using Microsoft.AspNetCore.DataProtection;
using Worldline.Api.Ai;
using Worldline.Api.Domain;
using Worldline.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.PropertyNamingPolicy = Json.Options.PropertyNamingPolicy;
    o.SerializerOptions.NumberHandling = Json.Options.NumberHandling;
});
builder.Services.AddDataProtection().SetApplicationName("Worldline");
builder.Services.AddSingleton<SettingsService>();
builder.Services.AddSingleton<ClaudeWorldAi>();
builder.Services.AddSingleton<ScenarioService>();
builder.Services.AddSingleton<GameStore>();
builder.Services.AddSingleton<TurnService>();
builder.Services.AddSingleton<DialogueService>();
builder.Services.AddSingleton<JobQueue>();
builder.Services.AddHostedService<JobWorker>();
builder.Services.AddSingleton<IWorldAi>(sp => sp.GetRequiredService<ClaudeWorldAi>());
builder.Services.AddHttpClient<DeepSeekWorldAi>();
builder.Services.AddSingleton<IWorldAi>(sp => sp.GetRequiredService<DeepSeekWorldAi>());
builder.Services.AddHttpClient(nameof(VeniceWorldAi));
builder.Services.AddSingleton<VeniceWorldAi>(sp => ActivatorUtilities.CreateInstance<VeniceWorldAi>(sp,
    sp.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(VeniceWorldAi))));
builder.Services.AddSingleton<IWorldAi>(sp => sp.GetRequiredService<VeniceWorldAi>());
builder.Services.AddSingleton<IWorldAi, OfflineWorldAi>();
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins("http://localhost:4200").AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
if (args.Contains("--playtest")) { await Playtest.RunAsync(app.Services, args); return; }
app.UseCors();

var api = app.MapGroup("/api");

api.MapGet("/scenarios", (ScenarioService s) => s.All.Select(x => new
{
    x.Id, x.Name, x.Description, x.StartYear, x.StartMonth,
    x.MapVersion, x.Era, x.MapFile,
    Nations = x.Nations.Select(n => new { n.Code, n.Name, n.Color, n.Gdp, n.Population, n.Government, n.Military, n.CapitalProvince,
        n.Short, n.Religion, n.Culture, n.TechGroup, n.Rank, n.Overlord, n.Dynasty, Ruler = n.Ruler?.Name, RulerTitle = n.Ruler?.Title, n.Description }),
}));

object SettingsView(SettingsService s, VeniceWorldAi venice) => new
{
    Claude = new { Configured = s.Claude.IsSet, s.Claude.Source, s.Claude.Hint, Model = s.ClaudeModel, Models = SettingsService.ClaudeModels },
    DeepSeek = new { Configured = s.DeepSeek.IsSet, s.DeepSeek.Source, s.DeepSeek.Hint, Model = s.DeepSeekModel, Models = SettingsService.DeepSeekModels },
    // Venice's list is live: filled once a key is tested. "" = Venice's own default model.
    Venice = new
    {
        Configured = s.Venice.IsSet, s.Venice.Source, s.Venice.Hint, Model = s.VeniceModel,
        Models = venice.KnownModels.Select(m => m.Id).ToArray(),
        ModelDetails = venice.KnownModels,
    },
};

api.MapGet("/settings", (SettingsService s, VeniceWorldAi v) => SettingsView(s, v));

api.MapPut("/settings", (SettingsUpdate u, SettingsService s, VeniceWorldAi v) =>
{
    s.Update(u);
    return SettingsView(s, v);
});

api.MapPost("/settings/test/{provider}", async (string provider, ClaudeWorldAi claude, DeepSeekWorldAi deepseek, VeniceWorldAi venice, CancellationToken ct) =>
{
    try
    {
        var message = provider switch
        {
            "claude" => await claude.TestAsync(ct),
            "deepseek" => await deepseek.TestAsync(ct),
            "venice" => await venice.TestAsync(ct),
            _ => throw new AiProviderException("Unknown provider."),
        };
        return Results.Ok(new { ok = true, message });
    }
    catch (AiProviderException ex) { return Results.Ok(new { ok = false, message = ex.Message }); }
});

api.MapGet("/institutions/catalogue", () => new
{
    powers = Bodies.Powers.Select(p => new { id = p.Id, label = p.Label, effect = p.Effect }),
    templates = Bodies.Templates,
    kinds = Bodies.Kinds,
    votings = Bodies.Votings,
    maxBodies = Bodies.MaxBodies, maxPowers = Bodies.MaxPowers, maxRules = Bodies.MaxRules,
});

api.MapGet("/providers", (TurnService t) => t.Providers.Select(p => new { p.Id, p.DisplayName, p.Available }));

api.MapGet("/games", (GameStore store) => store.ListAsync());

api.MapPost("/games", async (NewGameRequest req, ScenarioService scenarios, GameStore store) =>
{
    var s = scenarios.Get(req.ScenarioId);
    if (s == null) return Results.BadRequest(new { error = "Unknown scenario." });
    if (!s.Nations.Any(n => n.Code == req.Nation)) return Results.BadRequest(new { error = "Unknown nation." });
    var g = scenarios.NewGame(s, req.Nation, req.Provider ?? "claude");
    if (req.Difficulty != null && Difficulty.Levels.Contains(req.Difficulty)) g.Difficulty = req.Difficulty;
    if (req.Realism != null && Realism.Levels.Contains(req.Realism)) g.Realism = req.Realism;
    if (!string.IsNullOrWhiteSpace(req.PlayerName)) Player.Claim(g, req.PlayerName);
    await store.SaveAsync(g);
    return Results.Ok(g);
});

api.MapGet("/games/{id}", async (string id, GameStore store, ScenarioService scenarios) =>
{
    var g = await store.LoadAsync(id);
    if (g == null) return Results.NotFound();
    var current = scenarios.Get(g.ScenarioId)?.MapVersion ?? g.MapVersion;
    if (g.MapVersion != current)
        return Results.Json(new { error = "This save was made on an older version of the map and can't be loaded. Start a new game to play on the new provinces." }, statusCode: 409);
    if (Adviser.Repair(g)) await store.SaveAsync(g);
    Fate.EnsureBaseline(g);
    Banking.Ensure(g); ModernWar.Ensure(g); Corporations.Ensure(g); Opinion.Ensure(g); Factions.Ensure(g);
    Fog.Refresh(g);
    if (g.Market is not { Ready: true } || g.Designs.Count == 0 || !g.IsMedieval() && (g.Bodies.Blocs.Count == 0 || g.AircraftDesigns.Count == 0 || g.TerrorGroups.Count == 0))
    {
        Engine.EnsureSystems(g);
        Trade.Prepare(g);
        Engine.RecalculateEconomy(g);
        await store.SaveAsync(g);
    }
    return Results.Ok(g);
});

api.MapDelete("/games/{id}", (string id, GameStore store) => store.Delete(id) ? Results.NoContent() : Results.NotFound());

api.MapPost("/games/{id}/commands", async (string id, WorldAction cmd, GameStore store, TurnService turns) =>
{
    var gate = store.LockFor(id);
    await gate.WaitAsync();
    try
    {
        var g = await store.LoadAsync(id);
        if (g == null) return Results.NotFound();
        try
        {
            var result = turns.ApplyCommand(g, cmd);
            await store.SaveAsync(g);
            return Results.Ok(new { result, state = g });
        }
        catch (ActionException ex) { return Results.BadRequest(new { error = ex.Message }); }
    }
    finally { gate.Release(); }
});

api.MapGet("/games/{id}/jobs", (string id, JobQueue jobs) => jobs.For(id));

api.MapPost("/games/{id}/jobs/flag/{nation}", async (string id, string nation, GameStore store, JobQueue jobs) =>
{
    var g = await store.LoadAsync(id);
    if (g == null || !g.Nations.TryGetValue(nation, out var n)) return Results.NotFound();
    return Results.Ok(jobs.Enqueue(id, "flag", n.Code, $"redesign requested for {n.Name}"));
});

api.MapPost("/games/{id}/orders/preview", async (string id, OrderTextRequest req, GameStore store) =>
{
    var g = await store.LoadAsync(id);
    if (g == null) return Results.NotFound();
    if (string.IsNullOrWhiteSpace(req.Text)) return Results.BadRequest(new { error = "Write an order first." });
    Fog.Refresh(g);
    return Results.Ok(OrderAdvice.Preview(g, req.Text));
});

api.MapPost("/games/{id}/orders/enhance", async (string id, OrderTextRequest req, GameStore store, TurnService turns, CancellationToken ct) =>
{
    var g = await store.LoadAsync(id);
    if (g == null) return Results.NotFound();
    if (string.IsNullOrWhiteSpace(req.Text)) return Results.BadRequest(new { error = "Write an order first." });
    IWorldAi? ai = null;
    try { var p = turns.Provider(req.Provider ?? g.Provider); if (p.Available) ai = p; } catch (Exception) { }
    var text = await OrderAdvice.EnhanceAsync(g, req.Text.Trim(), ai, ct);
    return Results.Ok(new { text, provider = ai?.Id ?? "offline" });
});

api.MapPost("/games/{id}/peace/preview", async (string id, PeaceRequest req, GameStore store) =>
{
    var g = await store.LoadAsync(id);
    if (g == null) return Results.NotFound();
    var t = g.FindNation(req.Target);
    if (t == null) return Results.BadRequest(new { error = "Unknown nation." });
    var (cede, rep, _) = WarAftermath.ParseTerms(g, req.Text ?? "");
    var (chance, why) = WarAftermath.PeaceOdds(g, g.Nations[g.PlayerNation], t, cede, rep);
    return Results.Ok(new { chance, why });
});

api.MapPost("/games/{id}/plan", async (string id, PlanRequest req, GameStore store) =>
{
    var g = await store.LoadAsync(id);
    if (g == null) return Results.NotFound();
    var target = g.FindProvince(req.Province);
    if (target == null) return Results.BadRequest(new { error = "Unknown province." });
    return Results.Ok(Planner.Plan(g, g.PlayerNation, req.Armies ?? [], target));
});

api.MapPost("/games/{id}/turn", async (string id, TurnRequest req, GameStore store, TurnService turns, CancellationToken ct) =>
{
    var gate = store.LockFor(id);
    if (!await gate.WaitAsync(0, ct)) return Results.Conflict(new { error = "A turn is already being simulated for this game." });
    try
    {
        var g = await store.LoadAsync(id);
        if (g == null) return Results.NotFound();
        try
        {
            var list = req.OrderList ?? (string.IsNullOrWhiteSpace(req.Orders) ? [] : req.Orders.Split('\n').ToList());
            var report = await turns.RunTurnAsync(g, list, req.Provider ?? g.Provider, ct);
            await store.SaveAsync(g);
            return Results.Ok(new { report, state = g });
        }
        catch (AiProviderException ex) { return Results.Json(new { error = ex.Message }, statusCode: 502); }
    }
    finally { gate.Release(); }
});

// ---- Direct conversations ----
api.MapPost("/games/{id}/talk", async (string id, TalkRequest req, GameStore store, DialogueService dialogue, CancellationToken ct) =>
{
    var message = (req.Message ?? "").Trim();
    if (message.Length == 0 && string.IsNullOrEmpty(req.Speaker)) return Results.BadRequest(new { error = "Say something first." });
    if (message.Length > 2000) message = message[..2000];

    // Read a snapshot, ask the character without holding the game lock, then apply under the lock.
    var snapshot = await store.LoadAsync(id);
    if (snapshot == null) return Results.NotFound();
    var (conv, who, err) = ResolveTalk(snapshot, req);
    if (err != null) return Results.BadRequest(new { error = err });
    var forced = string.IsNullOrEmpty(req.Speaker) ? null : Diplomacy.People(snapshot, conv!).FirstOrDefault(p => p.Id == req.Speaker);
    if (message.Length == 0 && forced == null) return Results.BadRequest(new { error = "That delegate is not at the table." });
    Diplomacy.Exchange reply;
    try { reply = await dialogue.ExchangeAsync(snapshot, conv!, who!, forced, message, req.Provider ?? snapshot.Provider, ct); }
    catch (AiProviderException ex) { return Results.Json(new { error = ex.Message }, statusCode: 502); }

    var gate = store.LockFor(id);
    await gate.WaitAsync(ct);
    try
    {
        var g = await store.LoadAsync(id);
        if (g == null) return Results.NotFound();
        var (c2, _, e2) = ResolveTalk(g, req);
        if (e2 != null) return Results.BadRequest(new { error = e2 });
        DialogueService.Apply(g, c2!, message, reply);
        await store.SaveAsync(g);
        return Results.Ok(new { conversationId = c2!.Id, state = g });
    }
    finally { gate.Release(); }
});

api.MapPost("/games/{id}/choices/{cid}/{option}", async (string id, string cid, string option, GameStore store) =>
{
    var gate = store.LockFor(id);
    await gate.WaitAsync();
    try
    {
        var g = await store.LoadAsync(id);
        var c = g?.Choices.FirstOrDefault(x => x.Id == cid);
        if (g == null || c == null) return Results.NotFound();
        try
        {
            var result = Choices.Resolve(g, c, option, Random.Shared);
            Engine.RecalculateEconomy(g);
            await store.SaveAsync(g);
            return Results.Ok(new { result, state = g });
        }
        catch (ActionException ex) { return Results.BadRequest(new { error = ex.Message }); }
    }
    finally { gate.Release(); }
});

api.MapPut("/games/{id}/options", async (string id, OptionsRequest req, GameStore store) =>
{
    var gate = store.LockFor(id);
    await gate.WaitAsync();
    try
    {
        var g = await store.LoadAsync(id);
        if (g == null) return Results.NotFound();
        if (req.Difficulty != null)
        {
            if (!Difficulty.Levels.Contains(req.Difficulty)) return Results.BadRequest(new { error = "Unknown difficulty." });
            g.Difficulty = req.Difficulty;
        }
        if (!string.IsNullOrWhiteSpace(req.PlayerName)) Player.Claim(g, req.PlayerName);
        if (req.Fog is { } fog) { g.Fog = fog; Fog.Refresh(g); }
        if (req.Realism != null)
        {
            if (!Realism.Levels.Contains(req.Realism)) return Results.BadRequest(new { error = "Unknown realism level." });
            g.Realism = req.Realism;
        }
        await store.SaveAsync(g);
        return Results.Ok(new { state = g });
    }
    finally { gate.Release(); }
});

api.MapGet("/games/{id}/highcommand", async (string id, GameStore store) =>
{
    var g = await store.LoadAsync(id);
    if (g == null || !g.Nations.ContainsKey(g.PlayerNation)) return Results.NotFound();
    return Results.Ok(HighCommand.Brief(g));
});

api.MapPost("/games/{id}/advisor", async (string id, AdviserRequest req, GameStore store, DialogueService dialogue, CancellationToken ct) =>
{
    var message = (req.Message ?? "").Trim();
    if (message.Length == 0) return Results.BadRequest(new { error = "Ask something first." });
    if (message.Length > 2000) message = message[..2000];
    var snapshot = await store.LoadAsync(id);
    if (snapshot == null) return Results.NotFound();
    Adviser.Answer answer;
    try { answer = await dialogue.AdviseAsync(snapshot, message, req.Provider ?? snapshot.Provider, ct); }
    catch (AiProviderException ex) { return Results.Json(new { error = ex.Message }, statusCode: 502); }
    var gate = store.LockFor(id);
    await gate.WaitAsync(ct);
    try
    {
        var g = await store.LoadAsync(id);
        if (g == null) return Results.NotFound();
        var chat = g.Adviser;
        chat.Lines.Add(new AdviserLine { Role = "player", Text = message, Date = g.DateLabel, Turn = g.Turn });
        var line = new AdviserLine { Role = "adviser", Text = string.IsNullOrWhiteSpace(answer.Text) ? "\u2026" : answer.Text, Date = g.DateLabel, Turn = g.Turn };
        foreach (var (kind, nations) in answer.Charts.Take(3))
            if (Adviser.Build(g, kind, nations) is { } chart) line.Charts.Add(chart);
        foreach (var (order, summary) in answer.Orders.Take(8))
        {
            if (!Adviser.OrderTypes.Contains(order.Type)) continue;
            order.Actor = g.PlayerNation;
            line.Orders.Add(new AdviserOrder { Id = $"O{chat.NextOrderId++}", Summary = string.IsNullOrWhiteSpace(summary) ? order.ToString() : summary.Trim(), Action = order });
        }
        chat.Lines.Add(line);
        if (chat.Lines.Count > 120) chat.Lines.RemoveRange(0, chat.Lines.Count - 120);
        await store.SaveAsync(g);
        return Results.Ok(new { state = g });
    }
    finally { gate.Release(); }
});

api.MapPost("/games/{id}/advisor/orders/{oid}/{verb}", async (string id, string oid, string verb, GameStore store) =>
{
    var gate = store.LockFor(id);
    await gate.WaitAsync();
    try
    {
        var g = await store.LoadAsync(id);
        var order = g?.Adviser.Lines.SelectMany(l => l.Orders).FirstOrDefault(o => o.Id == oid);
        if (g == null || order == null) return Results.NotFound();
        if (order.Status != "offered") return Results.BadRequest(new { error = "Already settled." });
        string result;
        if (verb == "cancel") { order.Status = "cancelled"; result = "Cancelled."; }
        else if (order.Action.Type == "queue") { order.Status = "done"; result = "Added to your actions for this month."; }
        else
        {
            try
            {
                result = ActionApplier.Apply(g, order.Action, Random.Shared);
                order.Status = "done";
                g.PendingNotes.Add(result);
                Engine.RecalculateEconomy(g);
                if (order.Action.Type is "invest" or "move_army" or "recruit") Logistics.Run(g, null, null);
            }
            catch (ActionException ex) { order.Status = "failed"; result = ex.Message; }
        }
        order.Result = result;
        await store.SaveAsync(g);
        return Results.Ok(new { result, queue = order.Status == "done" && order.Action.Type == "queue" ? order.Action.Text : null, state = g });
    }
    finally { gate.Release(); }
});

api.MapDelete("/games/{id}/advisor", async (string id, GameStore store) =>
{
    var gate = store.LockFor(id);
    await gate.WaitAsync();
    try
    {
        var g = await store.LoadAsync(id);
        if (g == null) return Results.NotFound();
        g.Adviser = new AdviserChat();
        await store.SaveAsync(g);
        return Results.Ok(new { state = g });
    }
    finally { gate.Release(); }
});

api.MapGet("/navy/catalogue", (string? era) => era == Era.Medieval
    ? (object)new { hulls = Array.Empty<object>(), modules = Array.Empty<object>(), zones = Navy.Zones, policies = Policies.For(Era.Medieval), construction = Construction.For(Era.Medieval),
        techs = Tech.For(Era.Medieval), spyOps = Espionage.Ops, airKinds = Array.Empty<object>(), permanent = Array.Empty<string>(), frames = Array.Empty<object>(), systems = Array.Empty<object>(),
        ships = Navy.MedievalDesigns.Select(m => new { m.Design.Id, m.Design.Name, m.Design.Cost, m.Design.Months, m.Design.Yard, m.Unlock, m.Help }),
        units = Military.MedievalTypes, regions = Geography.Regions, faiths = MedievalRules.Faiths }
    : new { hulls = Navy.Hulls, modules = Navy.Modules, zones = Navy.Zones, policies = Policies.For(Era.Modern), construction = Construction.For(Era.Modern),
        techs = Tech.For(Era.Modern), spyOps = Espionage.Ops, airKinds = Strategic.Kinds, permanent = Assembly.Permanent, frames = AirUnits.Frames, systems = AirUnits.Systems });

api.MapPost("/games/{id}/aircraft/preview", (DesignRequest req) =>
{
    try { return Results.Ok(AirUnits.Design("preview", "", req.Name ?? "", req.Hull ?? "", req.Modules ?? [])); }
    catch (ActionException ex) { return Results.BadRequest(new { error = ex.Message }); }
});

api.MapPost("/games/{id}/aircraft", async (string id, DesignRequest req, GameStore store) =>
{
    var gate = store.LockFor(id);
    await gate.WaitAsync();
    try
    {
        var g = await store.LoadAsync(id);
        if (g == null) return Results.NotFound();
        AirUnits.Ensure(g);
        if (string.IsNullOrWhiteSpace(req.Name)) return Results.BadRequest(new { error = "Give the aircraft a name." });
        if (g.AircraftDesigns.Any(d => (d.Owner == g.PlayerNation || d.Owner == "") && string.Equals(d.Name, req.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
            return Results.BadRequest(new { error = "An aircraft with that name already exists." });
        try
        {
            var d = AirUnits.Design($"UA{g.NextAircraftDesignId++}", g.PlayerNation, req.Name!, req.Hull ?? "", req.Modules ?? []);
            g.AircraftDesigns.Add(d);
            await store.SaveAsync(g);
            return Results.Ok(new { design = d, state = g });
        }
        catch (ActionException ex) { return Results.BadRequest(new { error = ex.Message }); }
    }
    finally { gate.Release(); }
});

api.MapDelete("/games/{id}/aircraft/{designId}", async (string id, string designId, GameStore store) =>
{
    var gate = store.LockFor(id);
    await gate.WaitAsync();
    try
    {
        var g = await store.LoadAsync(id);
        if (g == null) return Results.NotFound();
        var d = g.AircraftDesigns.FirstOrDefault(x => x.Id == designId && x.Owner == g.PlayerNation);
        if (d == null) return Results.NotFound();
        if (g.Squadrons.Any(s => s.DesignId == d.Id) || g.Projects.Any(x => x.DesignId == d.Id)) return Results.BadRequest(new { error = "Squadrons fly this aircraft or are being formed." });
        g.AircraftDesigns.Remove(d);
        await store.SaveAsync(g);
        return Results.Ok(new { state = g });
    }
    finally { gate.Release(); }
});

api.MapPost("/games/{id}/designs/preview", (DesignRequest req) =>
{
    try { return Results.Ok(Navy.Design("preview", "", req.Name ?? "", req.Hull ?? "", req.Modules ?? [])); }
    catch (ActionException ex) { return Results.BadRequest(new { error = ex.Message }); }
});

api.MapPost("/games/{id}/designs", async (string id, DesignRequest req, GameStore store) =>
{
    var gate = store.LockFor(id);
    await gate.WaitAsync();
    try
    {
        var g = await store.LoadAsync(id);
        if (g == null) return Results.NotFound();
        Navy.Ensure(g);
        if (string.IsNullOrWhiteSpace(req.Name)) return Results.BadRequest(new { error = "Give the class a name." });
        if (g.Designs.Any(d => (d.Owner == g.PlayerNation || d.Owner == "") && string.Equals(d.Name, req.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
            return Results.BadRequest(new { error = "A class with that name already exists." });
        var locked = (req.Modules ?? []).Where(m => !Tech.Unlocked(g.Nations[g.PlayerNation], m)).Distinct().ToList();
        if (locked.Count > 0) return Results.BadRequest(new { error = $"Not yet researched: {string.Join(", ", locked)}." });
        try
        {
            var d = Navy.Design($"U{g.NextDesignId++}", g.PlayerNation, req.Name!, req.Hull ?? "", req.Modules ?? []);
            g.Designs.Add(d);
            await store.SaveAsync(g);
            return Results.Ok(new { design = d, state = g });
        }
        catch (ActionException ex) { return Results.BadRequest(new { error = ex.Message }); }
    }
    finally { gate.Release(); }
});

api.MapDelete("/games/{id}/designs/{designId}", async (string id, string designId, GameStore store) =>
{
    var gate = store.LockFor(id);
    await gate.WaitAsync();
    try
    {
        var g = await store.LoadAsync(id);
        if (g == null) return Results.NotFound();
        var d = g.Designs.FirstOrDefault(x => x.Id == designId && x.Owner == g.PlayerNation);
        if (d == null) return Results.NotFound();
        if (g.Fleets.Any(f => f.Groups.Any(x => x.DesignId == d.Id)) || g.Projects.Any(x => x.DesignId == d.Id))
            return Results.BadRequest(new { error = "Ships of this class are in service or being built." });
        g.Designs.Remove(d);
        await store.SaveAsync(g);
        return Results.Ok(new { state = g });
    }
    finally { gate.Release(); }
});

api.MapPost("/games/{id}/summit", async (string id, SummitRequest req, GameStore store) =>
{
    var gate = store.LockFor(id);
    await gate.WaitAsync();
    try
    {
        var g = await store.LoadAsync(id);
        if (g == null) return Results.NotFound();
        var people = new List<Character>();
        foreach (var n in req.Nations ?? [])
            if (g.FindNation(n) is { Alive: true } nation && nation.Code != g.PlayerNation && Diplomacy.Spokesperson(g, nation.Code) is { } sp) people.Add(sp);
        foreach (var cid in req.CharacterIds ?? [])
            if (Characters.Find(g, cid) is { Alive: true } c && !people.Any(p => p.Id == c.Id)) people.Add(c);
        people = people.DistinctBy(p => p.Id).Take(8).ToList();
        if (people.Count < 2) return Results.BadRequest(new { error = "A summit needs at least two other parties." });
        var subject = string.IsNullOrWhiteSpace(req.Subject) ? $"Summit: {string.Join(", ", people.Select(p => g.Nations[p.Nation].Name).Distinct())}" : req.Subject.Trim();
        var conv = Diplomacy.OpenSummit(g, people, subject.Length > 120 ? subject[..120] : subject);
        await store.SaveAsync(g);
        return Results.Ok(new { conversationId = conv.Id, state = g });
    }
    finally { gate.Release(); }
});

api.MapPost("/games/{id}/conversations/{cid}/participants", async (string id, string cid, ParticipantRequest req, GameStore store) =>
{
    var gate = store.LockFor(id);
    await gate.WaitAsync();
    try
    {
        var g = await store.LoadAsync(id);
        var conv = g?.Conversations.FirstOrDefault(c => c.Id == cid);
        if (g == null || conv == null) return Results.NotFound();
        if (!conv.Summit) return Results.BadRequest(new { error = "Only summits have a guest list." });
        if (!string.IsNullOrEmpty(req.Add))
        {
            var who = Characters.Find(g, req.Add) is { Alive: true } c ? c
                : g.FindNation(req.Add) is { Alive: true } n && n.Code != g.PlayerNation ? Diplomacy.Spokesperson(g, n.Code) : null;
            if (who == null) return Results.BadRequest(new { error = "Nobody by that name can attend." });
            if (conv.Participants.Count >= 8) return Results.BadRequest(new { error = "The table is full (8 delegates)." });
            if (!conv.Participants.Contains(who.Id))
            {
                conv.Participants.Add(who.Id);
                Diplomacy.Say(g, conv, "note", "", $"{who.Name} ({g.Nations[who.Nation].Name}) joined the summit.");
            }
        }
        if (!string.IsNullOrEmpty(req.Remove) && conv.Participants.Contains(req.Remove))
        {
            if (conv.Participants.Count <= 2) return Results.BadRequest(new { error = "A summit needs at least two other parties." });
            conv.Participants.Remove(req.Remove);
            var gone = Characters.Find(g, req.Remove);
            if (gone != null)
            {
                Diplomacy.Say(g, conv, "note", "", $"{gone.Name} left the summit.");
                if (gone.Nation != g.PlayerNation) { g.AddOpinion(g.PlayerNation, gone.Nation, -2); Characters.Remember(g, gone, "Was shown the door at a summit"); }
            }
            conv.CharacterId = conv.Participants[0];
            conv.Nation = Characters.Find(g, conv.CharacterId)?.Nation ?? conv.Nation;
        }
        await store.SaveAsync(g);
        return Results.Ok(new { conversationId = conv.Id, state = g });
    }
    finally { gate.Release(); }
});

api.MapPost("/games/{id}/conversations/{cid}/deals/{did}/{verb}", async (string id, string cid, string did, string verb, GameStore store) =>
{
    var gate = store.LockFor(id);
    await gate.WaitAsync();
    try
    {
        var g = await store.LoadAsync(id);
        if (g == null) return Results.NotFound();
        var conv = g.Conversations.FirstOrDefault(c => c.Id == cid);
        var deal = conv?.Deals.FirstOrDefault(d => d.Id == did);
        if (conv == null || deal == null) return Results.NotFound();
        try
        {
            string result;
            if (verb == "sign") { result = Diplomacy.Sign(g, conv, deal, Random.Shared); Engine.RecalculateEconomy(g); }
            else if (verb == "decline") { Diplomacy.Decline(g, conv, deal); result = "Declined."; }
            else return Results.BadRequest(new { error = "Unknown action." });
            await store.SaveAsync(g);
            return Results.Ok(new { result, state = g });
        }
        catch (ActionException ex) { await store.SaveAsync(g); return Results.BadRequest(new { error = ex.Message }); }
    }
    finally { gate.Release(); }
});

api.MapPost("/games/{id}/conversations/{cid}/read", async (string id, string cid, GameStore store) =>
{
    var gate = store.LockFor(id);
    await gate.WaitAsync();
    try
    {
        var g = await store.LoadAsync(id);
        var conv = g?.Conversations.FirstOrDefault(c => c.Id == cid);
        if (g == null || conv == null) return Results.NotFound();
        conv.Unread = false;
        await store.SaveAsync(g);
        return Results.NoContent();
    }
    finally { gate.Release(); }
});

app.Run();

static (Conversation? Conv, Character? Who, string? Error) ResolveTalk(GameState g, TalkRequest req)
{
    Character? who = null;
    Conversation? conv = null;
    if (!string.IsNullOrEmpty(req.ConversationId))
    {
        conv = g.Conversations.FirstOrDefault(c => c.Id == req.ConversationId);
        if (conv == null) return (null, null, "Unknown conversation.");
        // Anyone who left office passes the talks to whoever speaks for their nation now.
        Diplomacy.Refresh(g, conv);
        who = Characters.Find(g, conv.CharacterId);
        if (who == null || !who.Alive) return (null, null, "Nobody answers.");
    }
    else if (!string.IsNullOrEmpty(req.CharacterId))
    {
        who = Characters.Find(g, req.CharacterId);
        if (who == null || !who.Alive) return (null, null, "That person can no longer be reached.");
    }
    else if (!string.IsNullOrEmpty(req.Nation))
    {
        var n = g.FindNation(req.Nation);
        if (n == null || !n.Alive) return (null, null, "Unknown nation.");
        who = Diplomacy.Spokesperson(g, n.Code);
        if (who == null) return (null, null, $"{n.Name} has nobody to speak for it.");
    }
    else return (null, null, "Choose who to talk to.");
    conv ??= Diplomacy.Open(g, who, incoming: false, who.Nation == g.PlayerNation ? $"Meeting with {who.Title}" : $"Talks with {g.Nations[who.Nation].Name}");
    return (conv, who, null);
}

public sealed record NewGameRequest(string ScenarioId, string Nation, string? Provider, string? Difficulty = null, string? Realism = null, string? PlayerName = null);
public sealed record TurnRequest(string? Orders, List<string>? OrderList, string? Provider);
public sealed record TalkRequest(string? ConversationId, string? CharacterId, string? Nation, string? Message, string? Provider, string? Speaker);
public sealed record AdviserRequest(string? Message, string? Provider);
public sealed record OptionsRequest(string? Difficulty, string? Realism = null, string? PlayerName = null, bool? Fog = null);
public sealed record PeaceRequest(string? Target, string? Text);
public sealed record OrderTextRequest(string? Text, string? Provider = null);
public sealed record DesignRequest(string? Name, string? Hull, List<string>? Modules);
public sealed record SummitRequest(List<string>? Nations, List<string>? CharacterIds, string? Subject);
public sealed record ParticipantRequest(string? Add, string? Remove);
public sealed record PlanRequest(List<string> Armies, string Province);
