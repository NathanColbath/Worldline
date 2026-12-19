using System.Text.Json;
using System.Text.Json.Nodes;
using Worldline.Api.Domain;

namespace Worldline.Api.Ai;

/// <summary>What the AI game master returns for one month of world history.</summary>
public sealed class AiTurnResult
{
    public string Headline { get; set; } = "";
    public string Narrative { get; set; } = "";
    public string AdvisorNote { get; set; } = "";
    public List<WorldEvent> Events { get; set; } = [];
    public List<WorldAction> Actions { get; set; } = [];
    public List<OrderOutcome> OrderOutcomes { get; set; } = [];
}

public interface IWorldAi
{
    string Id { get; }
    string DisplayName { get; }
    bool Available { get; }
    Task<AiTurnResult> SimulateAsync(string systemPrompt, string turnPrompt, CancellationToken ct);
    /// <summary>Free-form completion used by background jobs (flag design and the like).</summary>
    Task<string> CompleteAsync(string system, string prompt, int maxTokens, CancellationToken ct, IDictionary<string, object>? schema = null);
}

public sealed class AiProviderException(string message, Exception? inner = null) : Exception(message, inner);

public static class AiSchema
{
    /// <summary>JSON schema for <see cref="AiTurnResult"/>. Every field is required; unused action fields are "" or 0.</summary>
    public static JsonObject Build()
    {
        JsonObject Str() => new() { ["type"] = "string" };
        JsonArray Req(params string[] names) => new(names.Select(n => (JsonNode)n).ToArray());

        var action = new JsonObject
        {
            ["type"] = "object",
            ["additionalProperties"] = false,
            ["properties"] = new JsonObject
            {
                ["type"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray(ActionTypes.All.Select(t => (JsonNode)t).ToArray()) },
                ["actor"] = Str(), ["target"] = Str(), ["province"] = Str(), ["army"] = Str(),
                ["amount"] = new JsonObject { ["type"] = "number" },
                ["text"] = Str(),
            },
            ["required"] = Req("type", "actor", "target", "province", "army", "amount", "text"),
        };
        var evt = new JsonObject
        {
            ["type"] = "object",
            ["additionalProperties"] = false,
            ["properties"] = new JsonObject
            {
                ["title"] = Str(), ["description"] = Str(),
                ["kind"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray("diplomatic", "military", "economic", "political", "disaster", "social", "science", "other") },
                ["nations"] = new JsonObject { ["type"] = "array", ["items"] = Str() },
                ["location"] = Str(),
                ["day"] = new JsonObject { ["type"] = "integer" },
            },
            ["required"] = Req("title", "description", "kind", "nations", "location", "day"),
        };
        var outcome = new JsonObject
        {
            ["type"] = "object",
            ["additionalProperties"] = false,
            ["properties"] = new JsonObject
            {
                ["index"] = new JsonObject { ["type"] = "integer" },
                ["status"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray("success", "partial", "failed", "pending") },
                ["result"] = Str(),
            },
            ["required"] = Req("index", "status", "result"),
        };
        return new JsonObject
        {
            ["type"] = "object",
            ["additionalProperties"] = false,
            ["properties"] = new JsonObject
            {
                ["orderOutcomes"] = new JsonObject { ["type"] = "array", ["items"] = outcome },
                ["headline"] = Str(),
                ["narrative"] = Str(),
                ["advisorNote"] = Str(),
                ["events"] = new JsonObject { ["type"] = "array", ["items"] = evt },
                ["actions"] = new JsonObject { ["type"] = "array", ["items"] = action },
            },
            ["required"] = Req("orderOutcomes", "headline", "narrative", "advisorNote", "events", "actions"),
        };
    }

    /// <summary>Parses model output leniently: tolerates code fences and leading prose.</summary>
    public static AiTurnResult Parse(string raw)
    {
        var text = raw.Trim();
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        if (start < 0 || end <= start) throw new AiProviderException("The AI reply contained no JSON object.");
        text = text[start..(end + 1)];
        try
        {
            return JsonSerializer.Deserialize<AiTurnResult>(text, Json.Options) ?? throw new AiProviderException("The AI reply was empty.");
        }
        catch (JsonException ex)
        {
            throw new AiProviderException($"The AI reply was not valid JSON: {ex.Message}", ex);
        }
    }
}
