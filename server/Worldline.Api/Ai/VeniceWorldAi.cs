using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Worldline.Api.Services;

namespace Worldline.Api.Ai;

/// <summary>
/// Game master backed by Venice's OpenAI-compatible chat completions API. Needs VENICE_API_KEY
/// (or Ai:Venice:ApiKey in configuration, or a key saved in Settings).
/// Venice hosts many open models whose abilities differ, so the model list is read from the
/// API (GET models?type=text, free) and cached: it decides the default model when none is chosen
/// and whether a model accepts a JSON schema. Models without schema support get the schema in the
/// prompt and a lenient parse.
/// </summary>
public sealed partial class VeniceWorldAi : IWorldAi
{
    public sealed record ModelInfo(string Id, string Name, int ContextTokens, bool SupportsSchema, bool IsDefault, bool Reasoning);

    private readonly HttpClient _http;
    private readonly SettingsService _settings;
    private readonly ILogger<VeniceWorldAi> _log;
    private readonly SemaphoreSlim _modelsLock = new(1, 1);
    private List<ModelInfo>? _models;
    private DateTime _modelsAt;
    private int _modelsVersion = -1;

    private string? ApiKey => _settings.Venice.Key;

    public VeniceWorldAi(HttpClient http, IConfiguration config, SettingsService settings, ILogger<VeniceWorldAi> log)
    {
        _http = http;
        _settings = settings;
        _log = log;
        _http.BaseAddress = new Uri(config["Ai:Venice:BaseUrl"] ?? "https://api.venice.ai/api/v1/");
        _http.Timeout = TimeSpan.FromMinutes(5);
    }

    public string Id => "venice";
    public string DisplayName => $"Venice ({(string.IsNullOrEmpty(_settings.VeniceModel) ? "default model" : _settings.VeniceModel)})";
    public bool Available => !string.IsNullOrWhiteSpace(ApiKey);

    /// <summary>Models seen at the last successful listing; empty until a key has been tested or used.</summary>
    public IReadOnlyList<ModelInfo> KnownModels => _models ?? [];

    public async Task<AiTurnResult> SimulateAsync(string systemPrompt, string turnPrompt, CancellationToken ct)
    {
        if (!Available) throw new AiProviderException("Venice has no API key. Add one in Settings (the gear icon).");
        var content = await ChatAsync(systemPrompt, turnPrompt, 8000, AiSchema.Build(), "world_turn", strict: true, ct);
        return AiSchema.Parse(content);
    }

    public async Task<string> CompleteAsync(string system, string prompt, int maxTokens, CancellationToken ct, IDictionary<string, object>? schema = null)
    {
        if (!Available) throw new AiProviderException("Venice has no API key.");
        JsonObject? s = schema == null ? null : JsonSerializer.SerializeToNode(schema, Domain.Json.Options) as JsonObject;
        return await ChatAsync(system, prompt, maxTokens, s, "reply", strict: false, ct);
    }

    /// <summary>Checks the key by listing models: free, no tokens used.</summary>
    public async Task<string> TestAsync(CancellationToken ct)
    {
        if (!Available) throw new AiProviderException("No Venice key saved.");
        var models = await ModelsAsync(ct, force: true);
        var model = await ResolveModelAsync(ct);
        var info = models.FirstOrDefault(m => m.Id == model);
        var note = info == null ? " (not in Venice's current list: pick another)" : info.SupportsSchema ? "" : " (no structured output: replies are parsed leniently)";
        return $"Connected. {models.Count} text models available. Using {model}{note}.";
    }

    private async Task<string> ChatAsync(string system, string user, int maxTokens, JsonObject? schema, string schemaName, bool strict, CancellationToken ct)
    {
        var model = await ResolveModelAsync(ct);
        // The list (cached) says whether this model takes a JSON schema; if it can't be read, fall back to the prompt.
        List<ModelInfo> models;
        try { models = await ModelsAsync(ct); }
        catch (AiProviderException ex) when (ex.InnerException is not HttpRequestException) { models = []; }
        var info = models.FirstOrDefault(m => m.Id == model);
        var useSchema = schema != null && info?.SupportsSchema == true;

        var body = new JsonObject
        {
            ["model"] = model,
            ["max_tokens"] = maxTokens,
            ["messages"] = new JsonArray
            {
                new JsonObject { ["role"] = "system", ["content"] = system },
                new JsonObject { ["role"] = "user", ["content"] = schema != null && !useSchema
                    ? user + "\n\nReply with only a JSON object matching this JSON schema:\n" + schema.ToJsonString()
                    : user },
            },
            // Venice adds its own system prompt unless told not to; the game's prompt must stand alone.
            ["venice_parameters"] = new JsonObject
            {
                ["include_venice_system_prompt"] = false,
                ["strip_thinking_response"] = true,
            },
        };
        if (useSchema)
            body["response_format"] = new JsonObject
            {
                ["type"] = "json_schema",
                ["json_schema"] = new JsonObject { ["name"] = schemaName, ["strict"] = strict, ["schema"] = schema!.DeepClone() },
            };

        using var req = new HttpRequestMessage(HttpMethod.Post, "chat/completions")
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ApiKey);

        HttpResponseMessage res;
        try { res = await _http.SendAsync(req, ct); }
        catch (HttpRequestException ex) { throw new AiProviderException($"Could not reach Venice: {ex.Message}", ex); }

        var json = await res.Content.ReadAsStringAsync(ct);
        if (res.StatusCode == System.Net.HttpStatusCode.Unauthorized) throw new AiProviderException("The Venice key was rejected. Check it in Settings.");
        if (!res.IsSuccessStatusCode) throw new AiProviderException($"Venice API error {(int)res.StatusCode}: {Truncate(json, 300)}");

        using var doc = JsonDocument.Parse(json);
        var choice = doc.RootElement.GetProperty("choices")[0];
        var finish = choice.TryGetProperty("finish_reason", out var fr) ? fr.GetString() : null;
        if (finish == "length") throw new AiProviderException("Venice's reply was cut off. Try a model with a larger context, or shorter orders.");
        var content = choice.GetProperty("message").GetProperty("content").GetString() ?? "";
        if (doc.RootElement.TryGetProperty("usage", out var usage))
            _log.LogInformation("Venice {Model} usage: {Usage}", model, usage.ToString());
        // Reasoning models may still return their thinking inline; it can hold braces that confuse the JSON parse.
        return ThinkBlock().Replace(content, "").Trim();
    }

    private async Task<string> ResolveModelAsync(CancellationToken ct)
    {
        var chosen = _settings.VeniceModel;
        if (!string.IsNullOrEmpty(chosen)) return chosen;
        var models = await ModelsAsync(ct);
        return (models.FirstOrDefault(m => m.IsDefault) ?? models.FirstOrDefault(m => m.SupportsSchema) ?? models.FirstOrDefault())?.Id
            ?? throw new AiProviderException("Venice listed no text models.");
    }

    private async Task<List<ModelInfo>> ModelsAsync(CancellationToken ct, bool force = false)
    {
        await _modelsLock.WaitAsync(ct);
        try
        {
            if (!force && _models != null && _modelsVersion == _settings.Version && DateTime.UtcNow - _modelsAt < TimeSpan.FromHours(6))
                return _models;

            using var req = new HttpRequestMessage(HttpMethod.Get, "models?type=text");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ApiKey);
            HttpResponseMessage res;
            try { res = await _http.SendAsync(req, ct); }
            catch (HttpRequestException ex) { throw new AiProviderException($"Could not reach Venice: {ex.Message}", ex); }
            if (res.StatusCode == System.Net.HttpStatusCode.Unauthorized) throw new AiProviderException("The Venice key was rejected. Check it and save again.");
            if (!res.IsSuccessStatusCode) throw new AiProviderException($"Venice API error {(int)res.StatusCode} while listing models.");

            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
            var list = new List<ModelInfo>();
            foreach (var m in doc.RootElement.GetProperty("data").EnumerateArray())
            {
                var id = m.GetProperty("id").GetString();
                if (string.IsNullOrEmpty(id)) continue;
                var spec = m.TryGetProperty("model_spec", out var sp) ? sp : default;
                bool Cap(string name) => spec.ValueKind == JsonValueKind.Object && spec.TryGetProperty("capabilities", out var c)
                    && c.ValueKind == JsonValueKind.Object && c.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
                var traits = spec.ValueKind == JsonValueKind.Object && spec.TryGetProperty("traits", out var t) && t.ValueKind == JsonValueKind.Array
                    ? t.EnumerateArray().Select(x => x.GetString() ?? "").ToList() : [];
                var ctx = spec.ValueKind == JsonValueKind.Object && spec.TryGetProperty("availableContextTokens", out var a) && a.TryGetInt32(out var n) ? n : 0;
                var name = spec.ValueKind == JsonValueKind.Object && spec.TryGetProperty("name", out var nm) ? nm.GetString() ?? id : id;
                if (spec.ValueKind == JsonValueKind.Object && spec.TryGetProperty("offline", out var off) && off.ValueKind == JsonValueKind.True) continue;
                list.Add(new ModelInfo(id, name, ctx, Cap("supportsResponseSchema"), traits.Contains("default"), Cap("supportsReasoning")));
            }
            _models = list;
            _modelsAt = DateTime.UtcNow;
            _modelsVersion = _settings.Version;
            return list;
        }
        finally { _modelsLock.Release(); }
    }

    private static string Truncate(string s, int n) => s.Length <= n ? s : s[..n] + "…";

    [GeneratedRegex(@"<think>.*?</think>", RegexOptions.Singleline)]
    private static partial Regex ThinkBlock();
}
