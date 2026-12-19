using System.Collections.Concurrent;
using System.Threading.Channels;
using Worldline.Api.Ai;
using Worldline.Api.Domain;

namespace Worldline.Api.Services;

public sealed class JobInfo
{
    public string Id { get; set; } = "";
    public string GameId { get; set; } = "";
    /// <summary>flag (more kinds, e.g. illustrations, can be added)</summary>
    public string Kind { get; set; } = "";
    public string Target { get; set; } = "";
    public string Reason { get; set; } = "";
    /// <summary>queued | running | done | skipped | failed</summary>
    public string Status { get; set; } = "queued";
    public string Message { get; set; } = "";
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Queue of slow generation work that runs in the background so the game never waits on it.</summary>
public sealed class JobQueue
{
    private readonly Channel<JobInfo> _channel = Channel.CreateUnbounded<JobInfo>();
    private readonly ConcurrentDictionary<string, JobInfo> _jobs = new();

    public JobInfo Enqueue(string gameId, string kind, string target, string reason)
    {
        // One pending job per target is enough.
        var pending = _jobs.Values.FirstOrDefault(j => j.GameId == gameId && j.Kind == kind && j.Target == target && j.Status is "queued" or "running");
        if (pending != null) return pending;
        var job = new JobInfo { Id = Guid.NewGuid().ToString("n")[..10], GameId = gameId, Kind = kind, Target = target, Reason = reason };
        _jobs[job.Id] = job;
        _channel.Writer.TryWrite(job);
        return job;
    }

    public ChannelReader<JobInfo> Reader => _channel.Reader;

    public IEnumerable<JobInfo> For(string gameId) =>
        _jobs.Values.Where(j => j.GameId == gameId).OrderByDescending(j => j.CreatedUtc).Take(30);
}

/// <summary>Works through the job queue one job at a time.</summary>
public sealed class JobWorker(JobQueue queue, GameStore store, TurnService turns, ILogger<JobWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        await foreach (var job in queue.Reader.ReadAllAsync(stop))
        {
            job.Status = "running";
            try
            {
                switch (job.Kind)
                {
                    case "flag": await DesignFlag(job, stop); break;
                    default: job.Status = "skipped"; job.Message = "Unknown job kind."; break;
                }
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { return; }
            catch (Exception ex)
            {
                job.Status = "failed";
                job.Message = ex.Message;
                log.LogWarning(ex, "Job {Kind} for {Target} failed", job.Kind, job.Target);
            }
        }
    }

    private async Task DesignFlag(JobInfo job, CancellationToken ct)
    {
        var snapshot = await store.LoadAsync(job.GameId);
        if (snapshot == null || !snapshot.Nations.TryGetValue(job.Target, out var n)) { job.Status = "skipped"; job.Message = "Nation no longer exists."; return; }
        var ai = PickAi(snapshot.Provider);
        if (ai == null) { job.Status = "skipped"; job.Message = "No AI configured; keeping the generated flag."; return; }

        var leader = Characters.Holder(snapshot, n.Code, "head_of_state");
        var prompt = $"""
            Design a national flag for {n.Name} as a single SVG.
            Context: {job.Reason}. Government: {n.Government}. Leader: {leader?.Name ?? n.Leader}. National goals: {n.Goals}.
            Requirements: root <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 30 20">; only rect, circle, ellipse, polygon, path, g, line elements
            with fill/stroke attributes; no text, images, styles, scripts or links; bold, simple and recognisable at small size; original
            (do not copy an existing country's flag). Reply with the SVG only.
            """;
        var raw = await ai.CompleteAsync("You are a vexillologist who designs clean, symbolic flags as compact SVG.", prompt, 2000, ct);
        var svg = Flags.Sanitize(raw);
        if (svg == null) { job.Status = "failed"; job.Message = "The AI's design was not a safe, simple SVG; keeping the generated flag."; return; }

        var gate = store.LockFor(job.GameId);
        await gate.WaitAsync(ct);
        try
        {
            var g = await store.LoadAsync(job.GameId);
            if (g == null || !g.Nations.TryGetValue(job.Target, out var nation)) { job.Status = "skipped"; return; }
            nation.Flag = svg;
            nation.FlagSource = "ai";
            await store.SaveAsync(g);
        }
        finally { gate.Release(); }
        job.Status = "done";
        job.Message = $"New flag designed for {n.Name}.";
    }

    private IWorldAi? PickAi(string preferred)
    {
        var all = turns.Providers.Where(p => p.Id != "offline" && p.Available).ToList();
        return all.FirstOrDefault(p => p.Id == preferred) ?? all.FirstOrDefault(p => p.Id == "deepseek") ?? all.FirstOrDefault();
    }
}
