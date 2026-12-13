using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;

namespace ai_usage_overlay;

internal sealed record UsageWindow(string label, double usedPercent, string? resetsAt = null);
internal sealed record ProviderUsage(string id, string name, string status, UsageWindow[] windows);
internal sealed record UsageSnapshot(string checkedAt, ProviderUsage[] providers);

internal sealed class UsageReader
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(12) };

    public async Task<UsageSnapshot> ReadAll()
    {
        var providers = await Task.WhenAll(ReadCodex(), ReadClaude());
        return new(DateTimeOffset.Now.ToString("O"), providers);
    }

    private async Task<ProviderUsage> ReadCodex()
    {
        Process? process = null;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(18));
            process = new Process
            {
                StartInfo = new ProcessStartInfo("cmd.exe", "/d /c codex app-server")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                }
            };
            process.Start();
            _ = process.StandardError.ReadToEndAsync();
            await Rpc(process, 1, "initialize", new
            {
                clientInfo = new { name = "UsageFloat", title = "UsageFloat", version = "0.1.0" },
                capabilities = new { experimentalApi = true }
            }, timeout.Token);
            await process.StandardInput.WriteLineAsync("{\"method\":\"initialized\"}");
            using var account = await Rpc(process, 2, "account/read", new { }, timeout.Token);
            var accountResult = account.RootElement.GetProperty("result");
            if (!accountResult.TryGetProperty("account", out var accountInfo) ||
                accountInfo.GetProperty("type").GetString() != "chatgpt" ||
                !accountResult.GetProperty("requiresOpenaiAuth").GetBoolean())
                return Unavailable("codex", "Codex", "ChatGPT login required");
            using var config = await Rpc(process, 3, "config/read", new { includeLayers = false }, timeout.Token);
            if (!RoutesToOpenAi(config.RootElement.GetProperty("result").GetProperty("config")))
                return Unavailable("codex", "Codex", "Custom endpoint does not use ChatGPT quota");
            using var response = await Rpc(process, 4, "account/rateLimits/read", null, timeout.Token);
            var limits = response.RootElement.GetProperty("result").GetProperty("rateLimits");
            var windows = new List<UsageWindow>();
            AddCodexWindow(limits, "primary", "5H", windows);
            AddCodexWindow(limits, "secondary", "1W", windows);
            return windows.Count == 0
                ? Unavailable("codex", "Codex", "No quota data")
                : new("codex", "Codex", "Connected", windows.ToArray());
        }
        catch (Exception ex)
        {
            return Unavailable("codex", "Codex", ex is FileNotFoundException ? "Codex CLI not found" : "Refresh failed");
        }
        finally
        {
            if (process is not null)
            {
                try { process.StandardInput.Close(); } catch (InvalidOperationException) { }
                try
                {
                    if (!process.WaitForExit(1000)) process.Kill(entireProcessTree: true);
                }
                catch (InvalidOperationException) { }
                process.Dispose();
            }
        }
    }

    private async Task<ProviderUsage> ReadClaude()
    {
        try
        {
            var configDir = Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR") ??
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude");
            using var credentials = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(configDir, ".credentials.json")));
            var token = credentials.RootElement.GetProperty("claudeAiOauth").GetProperty("accessToken").GetString();
            if (string.IsNullOrWhiteSpace(token)) return Unavailable("claude", "Claude", "Claude Code login required");
            using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.anthropic.com/api/oauth/usage?cedar_ember=1&skip_spend=1");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.TryAddWithoutValidation("anthropic-beta", "oauth-2025-04-20");
            request.Headers.TryAddWithoutValidation("user-agent", "claude-cli/2.1 (external, cli)");
            using var response = await Http.SendAsync(request);
            response.EnsureSuccessStatusCode();
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var windows = new List<UsageWindow>();
            AddClaudeWindow(body.RootElement, "five_hour", "5H", windows);
            AddClaudeWindow(body.RootElement, "seven_day", "1W", windows);
            return windows.Count == 0
                ? Unavailable("claude", "Claude", "No quota data")
                : new("claude", "Claude", "Connected", windows.ToArray());
        }
        catch (Exception)
        {
            return Unavailable("claude", "Claude", "Login required or refresh failed");
        }
    }

    private static async Task<JsonDocument> Rpc(Process process, int id, string method, object? parameters,
        CancellationToken cancellationToken)
    {
        var message = JsonSerializer.Serialize(new { id, method, @params = parameters });
        await process.StandardInput.WriteLineAsync(message.AsMemory(), cancellationToken);
        while (true)
        {
            var line = await process.StandardOutput.ReadLineAsync(cancellationToken)
                ?? throw new IOException("Codex app-server closed output");
            using var parsed = JsonDocument.Parse(line);
            if (!parsed.RootElement.TryGetProperty("id", out var responseId) || responseId.GetInt32() != id) continue;
            if (parsed.RootElement.TryGetProperty("error", out _)) throw new InvalidOperationException("Codex request failed");
            return JsonDocument.Parse(line);
        }
    }

    internal static void AddCodexWindow(JsonElement limits, string id, string label, List<UsageWindow> windows)
    {
        if (!limits.TryGetProperty(id, out var value) || !value.TryGetProperty("usedPercent", out var percent)) return;
        var reset = value.TryGetProperty("resetsAt", out var time) && time.ValueKind == JsonValueKind.Number
            ? DateTimeOffset.FromUnixTimeSeconds(time.GetInt64()).ToString("O") : null;
        windows.Add(new(label, Math.Clamp(percent.GetDouble(), 0, 100), reset));
    }

    internal static void AddClaudeWindow(JsonElement body, string id, string label, List<UsageWindow> windows)
    {
        if (!body.TryGetProperty(id, out var value) || !value.TryGetProperty("utilization", out var percent)) return;
        var reset = value.TryGetProperty("resets_at", out var time) && time.ValueKind == JsonValueKind.String
            ? time.GetString() : null;
        windows.Add(new(label, Math.Clamp(percent.GetDouble(), 0, 100), reset));
    }

    internal static bool RoutesToOpenAi(JsonElement config)
    {
        var providerId = config.TryGetProperty("model_provider", out var selected)
            ? selected.GetString() ?? "openai" : "openai";
        string? baseUrl;
        if (providerId == "openai")
            baseUrl = config.TryGetProperty("openai_base_url", out var openAiUrl) ? openAiUrl.GetString() : null;
        else if (config.TryGetProperty("model_providers", out var providers) &&
                 providers.TryGetProperty(providerId, out var provider) &&
                 provider.TryGetProperty("base_url", out var customUrl))
            baseUrl = customUrl.GetString();
        else
            return false;
        if (string.IsNullOrWhiteSpace(baseUrl)) return providerId == "openai";
        return Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) && uri.Scheme == "https" &&
               (uri.Host.Equals("api.openai.com", StringComparison.OrdinalIgnoreCase) ||
                uri.Host.Equals("chatgpt.com", StringComparison.OrdinalIgnoreCase));
    }

    private static ProviderUsage Unavailable(string id, string name, string status) => new(id, name, status, []);
}
