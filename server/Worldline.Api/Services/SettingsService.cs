using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Worldline.Api.Domain;

namespace Worldline.Api.Services;

/// <summary>
/// AI provider settings entered in the app. API keys are encrypted with ASP.NET Data Protection
/// (DPAPI-backed on Windows) before they are written to App_Data/settings.json, and are never
/// returned to the browser in full. Keys from configuration or environment variables still work
/// as a fallback when nothing has been saved here.
/// </summary>
public sealed partial class SettingsService
{
    public static readonly string[] ClaudeModels = ["claude-opus-5-5", "claude-sonnet-5-5", "claude-haiku-5-5", "claude-fable-5-2"];
    public static readonly string[] DeepSeekModels = ["deepseek-chat", "deepseek-reasoner"];

    private readonly string _path;
    private readonly IDataProtector _protector;
    private readonly IConfiguration _config;
    private readonly Lock _lock = new();
    private StoredSettings _stored;

    public SettingsService(IWebHostEnvironment env, IConfiguration config, IDataProtectionProvider dp)
    {
        _config = config;
        _protector = dp.CreateProtector("Worldline.ApiKeys.v1");
        var dir = Path.Combine(env.ContentRootPath, "App_Data");
        Directory.CreateDirectory(dir);
        _path = Path.Combine(dir, "settings.json");
        _stored = File.Exists(_path)
            ? JsonSerializer.Deserialize<StoredSettings>(File.ReadAllText(_path), Json.Options) ?? new()
            : new();
    }

    /// <summary>Bumped on every change so providers know to rebuild their clients.</summary>
    public int Version { get; private set; }

    public string ClaudeModel => _stored.ClaudeModel ?? _config["Ai:Claude:Model"] ?? "claude-opus-5-5";
    public string DeepSeekModel => _stored.DeepSeekModel ?? _config["Ai:DeepSeek:Model"] ?? "deepseek-chat";

    public KeyInfo Claude => Resolve(_stored.ClaudeKey, "Ai:Claude:ApiKey", "ANTHROPIC_API_KEY");
    public KeyInfo DeepSeek => Resolve(_stored.DeepSeekKey, "Ai:DeepSeek:ApiKey", "DEEPSEEK_API_KEY");
    public KeyInfo Venice => Resolve(_stored.VeniceKey, "Ai:Venice:ApiKey", "VENICE_API_KEY");

    /// <summary>Venice's model list changes often, so any model id is accepted; "" means Venice's default model.</summary>
    public string VeniceModel => _stored.VeniceModel ?? _config["Ai:Venice:Model"] ?? "";

    public void Update(SettingsUpdate u)
    {
        lock (_lock)
        {
            // null = leave unchanged, "" = remove, anything else = replace.
            if (u.ClaudeKey != null) _stored.ClaudeKey = Protect(u.ClaudeKey);
            if (u.DeepSeekKey != null) _stored.DeepSeekKey = Protect(u.DeepSeekKey);
            if (u.ClaudeModel != null && ClaudeModels.Contains(u.ClaudeModel)) _stored.ClaudeModel = u.ClaudeModel;
            if (u.DeepSeekModel != null && DeepSeekModels.Contains(u.DeepSeekModel)) _stored.DeepSeekModel = u.DeepSeekModel;
            if (u.VeniceKey != null) _stored.VeniceKey = Protect(u.VeniceKey);
            if (u.VeniceModel != null && (u.VeniceModel.Length == 0 || ModelId().IsMatch(u.VeniceModel))) _stored.VeniceModel = u.VeniceModel;
            var tmp = _path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(_stored, Json.Options));
            File.Move(tmp, _path, overwrite: true);
            Version++;
        }
    }

    private string? Protect(string key)
    {
        key = key.Trim();
        return key.Length == 0 ? null : _protector.Protect(key);
    }

    private KeyInfo Resolve(string? protectedKey, string configKey, string envVar)
    {
        if (!string.IsNullOrEmpty(protectedKey))
        {
            try { return new KeyInfo(_protector.Unprotect(protectedKey), "app"); }
            catch (CryptographicException) { /* key ring changed: treat as not set */ }
        }
        var fromConfig = _config[configKey];
        if (!string.IsNullOrWhiteSpace(fromConfig)) return new KeyInfo(fromConfig, "config");
        var fromEnv = Environment.GetEnvironmentVariable(envVar);
        if (!string.IsNullOrWhiteSpace(fromEnv)) return new KeyInfo(fromEnv, "environment");
        return new KeyInfo(null, "none");
    }

    private sealed class StoredSettings
    {
        public string? ClaudeKey { get; set; }
        public string? ClaudeModel { get; set; }
        public string? DeepSeekKey { get; set; }
        public string? DeepSeekModel { get; set; }
        public string? VeniceKey { get; set; }
        public string? VeniceModel { get; set; }
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"^[A-Za-z0-9._:/\-]{1,120}$")]
    private static partial System.Text.RegularExpressions.Regex ModelId();
}

public sealed record KeyInfo(string? Key, string Source)
{
    public bool IsSet => !string.IsNullOrEmpty(Key);
    /// <summary>Safe to show: only the last four characters.</summary>
    public string Hint => IsSet && Key!.Length > 8 ? "••••" + Key[^4..] : IsSet ? "••••" : "";
}

public sealed record SettingsUpdate(string? ClaudeKey, string? ClaudeModel, string? DeepSeekKey, string? DeepSeekModel, string? VeniceKey = null, string? VeniceModel = null);
