using System.Text;
using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;
using Worldline.Api.Services;

namespace Worldline.Api.Ai;

/// <summary>
/// Game master backed by Claude. Uses structured outputs so every reply parses, a cached system prompt,
/// and server-side refusal fallbacks. Credentials come from ANTHROPIC_API_KEY or an `ant auth login` profile.
/// </summary>
public sealed class ClaudeWorldAi : IWorldAi
{
    private readonly SettingsService _settings;
    private readonly ILogger<ClaudeWorldAi> _log;
    private IAnthropicClient? _client;
    private int _clientVersion = -1;
    private static readonly Dictionary<string, JsonElement> Schema =
        AiSchema.Build().ToDictionary(kv => kv.Key, kv => JsonSerializer.SerializeToElement(kv.Value));

    public ClaudeWorldAi(SettingsService settings, ILogger<ClaudeWorldAi> log)
    {
        _settings = settings;
        _log = log;
    }

    public string Id => "claude";
    public string DisplayName => $"Claude ({_settings.ClaudeModel})";
    public bool Available => true; // without a saved key the SDK can still use ANTHROPIC_API_KEY or an `ant auth login` profile

    /// <summary>The client for the current settings, rebuilt whenever the key changes.</summary>
    private IAnthropicClient Client()
    {
        if (_client != null && _clientVersion == _settings.Version) return _client;
        var key = _settings.Claude.Key;
        var client = string.IsNullOrWhiteSpace(key) ? new AnthropicClient() : new AnthropicClient { ApiKey = key };
        _client = client.WithOptions(o => o with { Timeout = TimeSpan.FromMinutes(5) });
        _clientVersion = _settings.Version;
        return _client;
    }

    public async Task<string> CompleteAsync(string system, string prompt, int maxTokens, CancellationToken ct, IDictionary<string, object>? schema = null)
    {
        try
        {
            var response = await Client().Beta.Messages.Create(new MessageCreateParams
            {
                Model = _settings.ClaudeModel,
                MaxTokens = maxTokens,
                Betas = ["server-side-fallback-2026-07-01"],
                Fallbacks = new Default(),
                OutputConfig = schema == null
                    ? new BetaOutputConfig { Effort = Effort.Low }
                    : new BetaOutputConfig
                    {
                        Effort = Effort.Low,
                        Format = new BetaJsonOutputFormat { Schema = schema.ToDictionary(kv => kv.Key, kv => JsonSerializer.SerializeToElement(kv.Value)) },
                    },
                System = system,
                Messages = [new BetaUserMessageParam { Content = prompt }],
            }, ct);
            if (response.StopReason == "refusal") return "";
            var text = new StringBuilder();
            foreach (var block in response.Content) if (block.TryPickText(out var t)) text.Append(t.Text);
            return text.ToString();
        }
        catch (AnthropicUnauthorizedException ex) { throw new AiProviderException("Claude has no valid API key. Add one in Settings (the gear icon).", ex); }
        catch (AnthropicApiException ex) { throw new AiProviderException($"Claude API error: {ex.Message}", ex); }
        catch (Exception ex) when (ex is not AiProviderException && ex is not OperationCanceledException)
        {
            throw new AiProviderException($"Could not reach Claude: {ex.Message}. Add an API key in Settings (the gear icon).", ex);
        }
    }

    /// <summary>Checks the key by listing models: free, no tokens used.</summary>
    public async Task<string> TestAsync(CancellationToken ct)
    {
        try
        {
            await Client().Models.Retrieve(_settings.ClaudeModel, cancellationToken: ct);
            return $"Connected. {_settings.ClaudeModel} is available.";
        }
        catch (AnthropicUnauthorizedException) { throw new AiProviderException("The Claude key was rejected. Check it and save again."); }
        catch (AnthropicApiException ex) { throw new AiProviderException($"Claude API error: {ex.Message}"); }
        catch (Exception ex) when (ex is not OperationCanceledException) { throw new AiProviderException($"Could not reach Claude: {ex.Message}"); }
    }

    public async Task<AiTurnResult> SimulateAsync(string systemPrompt, string turnPrompt, CancellationToken ct)
    {
        try
        {
            var response = await Client().Beta.Messages.Create(new MessageCreateParams
            {
                Model = _settings.ClaudeModel,
                MaxTokens = 16000,
                Betas = ["server-side-fallback-2026-07-01"],
                Fallbacks = new Default(),
                OutputConfig = new BetaOutputConfig
                {
                    Effort = Effort.Medium,
                    Format = new BetaJsonOutputFormat { Schema = Schema },
                },
                System = new List<BetaTextBlockParam>
                {
                    new() { Text = systemPrompt, CacheControl = new BetaCacheControlEphemeral() },
                },
                Messages = [new BetaUserMessageParam { Content = turnPrompt }],
            }, ct);

            if (response.StopReason == "refusal")
                throw new AiProviderException("Claude declined to simulate this turn. Try rephrasing your orders.");
            if (response.StopReason == "max_tokens")
                throw new AiProviderException("Claude's reply was cut off. Try again with shorter orders.");

            var text = new StringBuilder();
            foreach (var block in response.Content)
                if (block.TryPickText(out var t)) text.Append(t.Text);

            _log.LogInformation("Claude turn: {In} in / {Out} out tokens, cache read {Cache}",
                response.Usage.InputTokens, response.Usage.OutputTokens, response.Usage.CacheReadInputTokens);
            return AiSchema.Parse(text.ToString());
        }
        catch (AnthropicUnauthorizedException ex)
        {
            throw new AiProviderException(
                "Claude has no valid API key. Add one in Settings (the gear icon).", ex);
        }
        catch (AnthropicApiException ex)
        {
            throw new AiProviderException($"Claude API error: {ex.Message}", ex);
        }
        catch (Exception ex) when (ex is not AiProviderException && ex is not OperationCanceledException)
        {
            throw new AiProviderException($"Could not reach Claude: {ex.Message}. Add an API key in Settings (the gear icon).", ex);
        }
    }
}
