using System.Collections.Concurrent;
using System.Text.Json;
using Worldline.Api.Domain;

namespace Worldline.Api.Services;

/// <summary>Saves each game as a JSON file under App_Data/games. One lock per game serialises turns.</summary>
public sealed class GameStore
{
    private readonly string _dir;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new();

    public GameStore(IWebHostEnvironment env, IConfiguration config)
    {
        _dir = config["Storage:GamesPath"] ?? Path.Combine(env.ContentRootPath, "App_Data", "games");
        Directory.CreateDirectory(_dir);
    }

    public SemaphoreSlim LockFor(string id) => _locks.GetOrAdd(id, _ => new SemaphoreSlim(1, 1));

    private string PathFor(string id)
    {
        if (id.Any(c => !char.IsLetterOrDigit(c))) throw new ArgumentException("bad game id");
        return Path.Combine(_dir, id + ".json");
    }

    public async Task<GameState?> LoadAsync(string id)
    {
        var p = PathFor(id);
        if (!File.Exists(p)) return null;
        await using var fs = File.OpenRead(p);
        var g = await JsonSerializer.DeserializeAsync<GameState>(fs, Json.Options);
        if (g != null) { g.Attach(); Characters.Ensure(g); } // older saves get their cast on first load
        return g;
    }

    public async Task SaveAsync(GameState g)
    {
        g.UpdatedUtc = DateTime.UtcNow;
        var p = PathFor(g.Id);
        var tmp = p + ".tmp";
        await using (var fs = File.Create(tmp)) await JsonSerializer.SerializeAsync(fs, g, Json.Options);
        File.Move(tmp, p, overwrite: true);
    }

    public bool Delete(string id)
    {
        var p = PathFor(id);
        if (!File.Exists(p)) return false;
        File.Delete(p);
        return true;
    }

    public async Task<List<SavedGameSummary>> ListAsync()
    {
        var list = new List<SavedGameSummary>();
        foreach (var file in Directory.EnumerateFiles(_dir, "*.json"))
        {
            try
            {
                var g = await LoadAsync(Path.GetFileNameWithoutExtension(file));
                if (g == null) continue;
                list.Add(new SavedGameSummary(g.Id, g.PlayerNation, g.Nations.GetValueOrDefault(g.PlayerNation)?.Name ?? g.PlayerNation,
                    g.DateLabel, g.Turn, g.Provider, g.UpdatedUtc, g.MapVersion, g.ScenarioId, g.Era));
            }
            catch (JsonException) { /* skip unreadable saves */ }
        }
        return list.OrderByDescending(s => s.UpdatedUtc).ToList();
    }
}

public sealed record SavedGameSummary(string Id, string Nation, string NationName, string Date, int Turn, string Provider, DateTime UpdatedUtc, int MapVersion, string ScenarioId = "", string Era = "modern");
