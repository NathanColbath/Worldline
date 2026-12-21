using Worldline.Api.Domain;

namespace Worldline.Api.Ai;

/// <summary>
/// No-AI fallback: the world runs on the deterministic engine alone. Useful for testing and for
/// playing without an API key. It cannot interpret free-text orders.
/// </summary>
public sealed class OfflineWorldAi : IWorldAi
{
    public string Id => "offline";
    public string DisplayName => "Offline (engine only)";
    public bool Available => true;

    public Task<string> CompleteAsync(string system, string prompt, int maxTokens, CancellationToken ct, IDictionary<string, object>? schema = null) =>
        throw new AiProviderException("The offline engine cannot generate content.");

    public Task<AiTurnResult> SimulateAsync(string systemPrompt, string turnPrompt, CancellationToken ct)
    {
        var hasOrders = !turnPrompt.Contains("(No new orders.");
        return Task.FromResult(new AiTurnResult
        {
            Headline = "A quiet month in world affairs",
            Narrative = "The engine advanced the world by one month. Armies marched, economies grew or shrank, and unrest shifted, " +
                        "but no AI game master was consulted, so no new diplomacy or events took place.",
            AdvisorNote = hasOrders
                ? "Written orders need an AI game master (Claude, DeepSeek or Venice). Direct commands from the panels still work offline."
                : "Use the panels to move armies, recruit, set taxes and invest.",
        });
    }
}
