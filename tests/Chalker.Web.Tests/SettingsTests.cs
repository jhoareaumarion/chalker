using Chalker.Web.Operations;
using Microsoft.Extensions.Configuration;

namespace Chalker.Web.Tests;

public class SettingsTests
{
    [Fact]
    public void Missing_settings_are_named_by_their_environment_variable()
    {
        var config = new ConfigurationBuilder().Build();

        var error = Assert.Throws<SettingsException>(() => ChalkerSettings.Load(config));

        foreach (var key in new[]
        {
            "Chalker__PublicUrl", "Chalker__Auth__Authority", "Chalker__Auth__ClientId", "Chalker__Auth__ClientSecret",
            "Chalker__Database__Host", "Chalker__Database__Name", "Chalker__Database__Username", "Chalker__Database__Password",
        })
        {
            Assert.Contains(key, error.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void A_malformed_time_zone_is_rejected()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Chalker:TimeZone"] = "Mars/Olympus",
        }).Build();

        var error = Assert.Throws<SettingsException>(() => ChalkerSettings.Load(config));

        Assert.Contains("Chalker__TimeZone", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Defaults_apply_to_optional_settings()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Chalker:PublicUrl"] = "https://chalker.example",
            ["Chalker:Auth:Authority"] = "https://auth.example/realms/r",
            ["Chalker:Auth:ClientId"] = "chalker",
            ["Chalker:Auth:ClientSecret"] = "s",
            ["Chalker:Database:Host"] = "db",
            ["Chalker:Database:Name"] = "chalker",
            ["Chalker:Database:Username"] = "chalker",
            ["Chalker:Database:Password"] = "p",
        }).Build();

        var settings = ChalkerSettings.Load(config);

        Assert.Equal("groups", settings.Auth.GroupClaim);
        Assert.Equal("chalker", settings.Auth.RequiredGroup);
        Assert.Equal(TimeSpan.FromHours(24), settings.Auth.SessionLifetime);
        Assert.Equal("Europe/Paris", settings.TimeZone.Id);
        Assert.Equal(20, settings.RequestsPerSecond);
        Assert.Empty(settings.TrustedProxies);
        Assert.False(settings.WarmupEnabled);
    }

    // ADR 0022: the warm-up feature is a switch, off unless set to true.
    [Fact]
    public void The_warm_up_switch_takes_true_or_false_only()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Chalker:Features:Warmup"] = "yes",
        }).Build();

        var error = Assert.Throws<SettingsException>(() => ChalkerSettings.Load(config));

        Assert.Contains("Chalker__Features__Warmup must be true or false.", error.Message, StringComparison.Ordinal);
    }
}
