using System.Text.Json;
using ai_usage_overlay;
using Xunit;

namespace ai_usage_overlay.Tests;

public class AddCodexWindowTests
{
    [Fact]
    public void ReadsPercentAndUnixResetTime()
    {
        using var doc = JsonDocument.Parse("""{"primary":{"usedPercent":42.5,"resetsAt":1767225600}}""");
        var windows = new List<UsageWindow>();

        UsageReader.AddCodexWindow(doc.RootElement, "primary", "Session", windows);

        var window = Assert.Single(windows);
        Assert.Equal("Session", window.label);
        Assert.Equal(42.5, window.usedPercent);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1767225600).ToString("O"), window.resetsAt);
    }

    [Theory]
    [InlineData(150, 100)]
    [InlineData(-5, 0)]
    public void ClampsPercentTo0To100(double input, double expected)
    {
        using var doc = JsonDocument.Parse("{\"primary\":{\"usedPercent\":" + input + "}}");
        var windows = new List<UsageWindow>();

        UsageReader.AddCodexWindow(doc.RootElement, "primary", "Session", windows);

        Assert.Equal(expected, Assert.Single(windows).usedPercent);
    }

    [Fact]
    public void SkipsWhenIdOrUsedPercentMissing()
    {
        using var doc = JsonDocument.Parse("""{"secondary":{"resetsAt":1767225600}}""");
        var windows = new List<UsageWindow>();

        UsageReader.AddCodexWindow(doc.RootElement, "primary", "Session", windows);
        UsageReader.AddCodexWindow(doc.RootElement, "secondary", "Weekly", windows);

        Assert.Empty(windows);
    }

    [Fact]
    public void NonNumericResetsAtBecomesNull()
    {
        using var doc = JsonDocument.Parse("""{"primary":{"usedPercent":10,"resetsAt":"soon"}}""");
        var windows = new List<UsageWindow>();

        UsageReader.AddCodexWindow(doc.RootElement, "primary", "Session", windows);

        Assert.Null(Assert.Single(windows).resetsAt);
    }
}

public class AddClaudeWindowTests
{
    [Fact]
    public void ReadsUtilizationAndResetsAt()
    {
        using var doc = JsonDocument.Parse("""{"five_hour":{"utilization":30,"resets_at":"2026-01-01T00:00:00Z"}}""");
        var windows = new List<UsageWindow>();

        UsageReader.AddClaudeWindow(doc.RootElement, "five_hour", "Session", windows);

        var window = Assert.Single(windows);
        Assert.Equal("Session", window.label);
        Assert.Equal(30, window.usedPercent);
        Assert.Equal("2026-01-01T00:00:00Z", window.resetsAt);
    }

    [Theory]
    [InlineData(120, 100)]
    [InlineData(-1, 0)]
    public void ClampsUtilizationTo0To100(double input, double expected)
    {
        using var doc = JsonDocument.Parse("{\"seven_day\":{\"utilization\":" + input + "}}");
        var windows = new List<UsageWindow>();

        UsageReader.AddClaudeWindow(doc.RootElement, "seven_day", "Weekly", windows);

        Assert.Equal(expected, Assert.Single(windows).usedPercent);
    }

    [Fact]
    public void SkipsWhenIdOrUtilizationMissing()
    {
        using var doc = JsonDocument.Parse("""{"seven_day":{"resets_at":"2026-01-01T00:00:00Z"}}""");
        var windows = new List<UsageWindow>();

        UsageReader.AddClaudeWindow(doc.RootElement, "five_hour", "Session", windows);
        UsageReader.AddClaudeWindow(doc.RootElement, "seven_day", "Weekly", windows);

        Assert.Empty(windows);
    }

    [Fact]
    public void NumericResetsAtBecomesNull()
    {
        using var doc = JsonDocument.Parse("""{"five_hour":{"utilization":5,"resets_at":1767225600}}""");
        var windows = new List<UsageWindow>();

        UsageReader.AddClaudeWindow(doc.RootElement, "five_hour", "Session", windows);

        Assert.Null(Assert.Single(windows).resetsAt);
    }
}

public class RoutesToOpenAiTests
{
    [Fact]
    public void DefaultProviderWithoutBaseUrlRoutesToOpenAi()
    {
        using var doc = JsonDocument.Parse("{}");

        Assert.True(UsageReader.RoutesToOpenAi(doc.RootElement));
    }

    [Fact]
    public void ChatGptBaseUrlRoutesToOpenAi()
    {
        using var doc = JsonDocument.Parse("""{"openai_base_url":"https://chatgpt.com/backend-api/codex"}""");

        Assert.True(UsageReader.RoutesToOpenAi(doc.RootElement));
    }

    [Fact]
    public void HttpSchemeIsRejected()
    {
        using var doc = JsonDocument.Parse("""{"openai_base_url":"http://api.openai.com/v1"}""");

        Assert.False(UsageReader.RoutesToOpenAi(doc.RootElement));
    }

    [Fact]
    public void UnknownProviderIsRejected()
    {
        using var doc = JsonDocument.Parse("""{"model_provider":"azure","model_providers":{"other":{"base_url":"https://api.openai.com/v1"}}}""");

        Assert.False(UsageReader.RoutesToOpenAi(doc.RootElement));
    }
}
