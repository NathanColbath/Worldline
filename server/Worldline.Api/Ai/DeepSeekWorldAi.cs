using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Worldline.Api.Services;

namespace Worldline.Api.Ai;

/// <summary>
/// Game master backed by DeepSeek's chat completions API (JSON mode). Needs DEEPSEEK_API_KEY
/// (or Ai:DeepSeek:ApiKey in configuration).
/// </summary>
public sealed class DeepSeekWorldAi : IWorldAi
{
    private readonly HttpClient _http;
    private readonly SettingsService _settings;
    private readonly ILogger<DeepSeekWorldAi> _log;
    private string? _apiKey => _settings.DeepSeek.Key;
    private string _model => _settings.DeepSeekModel;

    public DeepSeekWorldAi(HttpClient http, IConfiguration config, SettingsService settings, ILogger<DeepSeekWorldAi> log)
    {
        _http = http;
        _settings = settings;
        _log = log;
        _http.BaseAddress = new Uri(config["Ai:DeepSeek:BaseUrl"] ?? "https://api.deepseek.com/");
        _http.Timeout = TimeSpan.FromMinutes(5);
    }

    public string Id => "deepseek";
    public string DisplayName => $"DeepSeek ({_model})";
    public bool Available => !string.IsNullOrWhiteSpace(_apiKey);

    public async Task<AiTurnResult> SimulateAsync(string systemPrompt, string turnPrompt, CancellationToken ct)
    {
        if (!Available) throw new AiProviderException("DeepSeek has no API key. Add one in Settings (the gear icon).");

        var body = new JsonObject
        {
            ["model"] = _model,
            ["max_tokens"] = 8000,
            ["response_format"] = new JsonObject { ["type"] = "json_object" },
            ["messages"] = new JsonArray
            {
                new JsonObject { ["role"] = "system", ["content"] = systemPrompt },
                new JsonObject { ["role"] = "user", ["content"] = turnPrompt },
            },
        };
        using var req = new HttpRequestMessage(HttpMethod.Post, "chat/completions")
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);

        HttpResponseMessage res;
        try { res = await _http.SendAsync(req, ct); }
        catch (HttpRequestException ex) { throw new AiProviderException($"Could not reach DeepSeek: {ex.Message}", ex); }

        var json = await res.Content.ReadAsStringAsync(ct);
        if (!res.IsSuccessStatusCode)
            throw new AiProviderException($"DeepSeek API error {(int)res.StatusCode}: {Truncate(json, 300)}");

        using var doc = JsonDocument.Parse(json);
        var choice = doc.RootElement.GetProperty("choices")[0];
        var finish = choice.TryGetProperty("finish_reason", out var fr) ? fr.GetString() : null;
        if (finish == "length") throw new AiProviderException("DeepSeek's reply was cut off. Try again with shorter orders.");
        var content = choice.GetProperty("message").GetProperty("content").GetString() ?? "";
        if (doc.RootElement.TryGetProperty("usage", out var usage))
            _log.LogInformation("DeepSeek turn usage: {Usage}", usage.ToString());
        return AiSchema.Parse(content);
    }

    public async Task<string> CompleteAsync(string system, string prompt, int maxTokens, CancellationToken ct, IDictionary<string, object>? schema = null)
    {
        if (!Available) throw new AiProviderException("DeepSeek has no API key.");
        var body = new JsonObject
        {
            ["model"] = _model, ["max_tokens"] = maxTokens,
            ["messages"] = new JsonArray
            {
                new JsonObject { ["role"] = "system", ["content"] = system },
                new JsonObject { ["role"] = "user", ["content"] = prompt },
            },
        };
        if (schema != null) body["response_format"] = new JsonObject { ["type"] = "json_object" };
        using var req = new HttpRequestMessage(HttpMethod.Post, "chat/completions") { Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json") };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        var res = await _http.SendAsync(req, ct);
        var json = await res.Content.ReadAsStringAsync(ct);
        if (!res.IsSuccessStatusCode) throw new AiProviderException($"DeepSeek API error {(int)res.StatusCode}.");
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? "";
    }

    /// <summary>Checks the key by listing models: free, no tokens used.</summary>
    public async Task<string> TestAsync(CancellationToken ct)
    {
        if (!Available) throw new AiProviderException("No DeepSeek key saved.");
        using var req = new HttpRequestMessage(HttpMethod.Get, "models");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        HttpResponseMessage res;
        try { res = await _http.SendAsync(req, ct); }
        catch (HttpRequestException ex) { throw new AiProviderException($"Could not reach DeepSeek: {ex.Message}"); }
        if (res.StatusCode == System.Net.HttpStatusCode.Unauthorized) throw new AiProviderException("The DeepSeek key was rejected. Check it and save again.");
        if (!res.IsSuccessStatusCode) throw new AiProviderException($"DeepSeek API error {(int)res.StatusCode}.");
        return $"Connected. Using {_model}.";
    }

    private static string Truncate(string s, int n) => s.Length <= n ? s : s[..n] + "…";
}
