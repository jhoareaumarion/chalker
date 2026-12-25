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
        Assert.True(settings.WarmupEnabled);
    }

    // ADR 0028: the warm-up feature is a switch, on unless set to false.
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

    // #1149: an ID token of the site has the site's client as its audience, and must not open the addresses of the app.
    [Fact]
    public void The_audience_of_the_app_is_optional_and_is_not_the_client_of_the_site()
    {
        var config = WithKeys(null, null);
        Assert.Null(ChalkerSettings.Load(config).Api);

        config["Chalker:Api:Audience"] = "chalker-api";
        Assert.Equal(new ApiSettings("chalker-api"), ChalkerSettings.Load(config).Api);

        config["Chalker:Api:Audience"] = "chalker";
        var error = Assert.Throws<SettingsException>(() => ChalkerSettings.Load(config));
        Assert.Contains("Chalker__Api__Audience", error.Message, StringComparison.Ordinal);
    }

    // #1092: without a path there are no backups. A path of the working directory would be lost with the container.
    [Fact]
    public void The_backups_are_off_without_an_absolute_path()
    {
        var config = WithKeys(null, null);
        Assert.Null(ChalkerSettings.Load(config).Backups);

        config["Chalker:Backups:Path"] = "/backups";
        Assert.Equal(new BackupSettings("/backups", 100 * 1024 * 1024, 1000 * 1024 * 1024), ChalkerSettings.Load(config).Backups);

        config["Chalker:Backups:Path"] = "backups";
        var error = Assert.Throws<SettingsException>(() => ChalkerSettings.Load(config));
        Assert.Contains("Chalker__Backups__Path", error.Message, StringComparison.Ordinal);
    }

    // ADR 0069: each brand on its own, both values or neither, and nothing taken from the settings of Open Wearables.
    [Fact]
    public void The_relay_takes_the_application_of_each_brand_whole_or_not_at_all()
    {
        var config = WithKeys(null, null);
        config["Chalker:Wearables:BaseUrl"] = "http://open-wearables";
        config["Chalker:Wearables:ApiKey"] = "key";
        Assert.Null(ChalkerSettings.Load(config).Relay);

        config["Chalker:Apps:Withings:ClientId"] = "id";
        foreach (var half in new[] { "", " " })
        {
            config["Chalker:Apps:Withings:ClientSecret"] = half;
            var error = Assert.Throws<SettingsException>(() => ChalkerSettings.Load(config));
            Assert.Contains("Chalker__Apps__Withings__ClientId and Chalker__Apps__Withings__ClientSecret must both be set, or neither.", error.Message, StringComparison.Ordinal);
        }

        config["Chalker:Apps:Withings:ClientSecret"] = "a-secret\n";
        var relay = ChalkerSettings.Load(config).Relay!;
        Assert.Null(relay.Polar);
        Assert.Equal(("id", "a-secret"), (relay.Withings!.ClientId, relay.Withings.ClientSecret));
        Assert.Equal("https://chalker.example/api/v1/apps/withings/return", relay.Withings.ReturnUrl.AbsoluteUri);

        config["Chalker:Apps:Polar:ClientSecret"] = "a-polar-secret";
        var other = Assert.Throws<SettingsException>(() => ChalkerSettings.Load(config));
        Assert.Contains("Chalker__Apps__Polar__ClientId", other.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("a-polar-secret", other.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, "eu.hoareaumarion.chalker")]
    [InlineData("eu.hoareaumarion.chalker", "eu.hoareaumarion.chalker")]
    [InlineData("eu.hoareaumarion.chalker.test", "eu.hoareaumarion.chalker.test")]
    [InlineData("https", null)]
    [InlineData("EU.hoareaumarion.chalker", null)]
    [InlineData("eu.hoareaumarion.chalker.other", null)]
    [InlineData("eu.hoareaumarion.chalker:/x?", null)]
    public void The_relay_returns_to_one_of_our_two_apps_only(string? setting, string? scheme)
    {
        var config = WithKeys(null, null);
        config["Chalker:Apps:ReturnScheme"] = setting;
        if (scheme is null)
        {
            // Even before a brand is set.
            var error = Assert.Throws<SettingsException>(() => ChalkerSettings.Load(config));
            Assert.Contains("Chalker__Apps__ReturnScheme must be", error.Message, StringComparison.Ordinal);
            return;
        }

        config["Chalker:Apps:Polar:ClientId"] = "id";
        config["Chalker:Apps:Polar:ClientSecret"] = "secret";
        Assert.Equal(scheme, ChalkerSettings.Load(config).Relay!.ReturnScheme);
    }

    // ADR 0027: the VAPID pair is both keys or neither, and a wrong one stops the start.
    [Theory]
    [InlineData(true, false, "Chalker__Push__PrivateKey")]
    [InlineData(false, true, "Chalker__Push__PublicKey")]
    public void Half_a_key_pair_is_rejected(bool withPublic, bool withPrivate, string missing)
    {
        var error = Assert.Throws<SettingsException>(() => ChalkerSettings.Load(WithKeys(
            withPublic ? PublicKey : null, withPrivate ? PrivateKey : null)));

        Assert.Contains(missing, error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("not base64 at all", "Chalker__Push__PublicKey")]
    [InlineData("AAAA", "Chalker__Push__PublicKey")]
    public void A_malformed_public_key_is_rejected_without_being_repeated(string key, string name)
    {
        var error = Assert.Throws<SettingsException>(() => ChalkerSettings.Load(WithKeys(key, PrivateKey)));

        Assert.Contains(name, error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(key, error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(PrivateKey, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_key_pair_is_read_and_is_optional()
    {
        Assert.Null(ChalkerSettings.Load(WithKeys(null, null)).Push);
        Assert.Equal(new PushSettings(PublicKey, PrivateKey), ChalkerSettings.Load(WithKeys(PublicKey, PrivateKey)).Push);
    }

    // A point and a scalar of the right shape; no message is signed with them here.
    private static readonly string PublicKey = System.Buffers.Text.Base64Url.EncodeToString([4, .. new byte[64]]);
    private static readonly string PrivateKey = System.Buffers.Text.Base64Url.EncodeToString(new byte[32]);

    private static IConfiguration WithKeys(string? publicKey, string? privateKey) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Chalker:PublicUrl"] = "https://chalker.example",
            ["Chalker:Auth:Authority"] = "https://auth.example/realms/r",
            ["Chalker:Auth:ClientId"] = "chalker",
            ["Chalker:Auth:ClientSecret"] = "s",
            ["Chalker:Database:Host"] = "db",
            ["Chalker:Database:Name"] = "chalker",
            ["Chalker:Database:Username"] = "chalker",
            ["Chalker:Database:Password"] = "p",
            ["Chalker:Push:PublicKey"] = publicKey,
            ["Chalker:Push:PrivateKey"] = privateKey,
        }).Build();
}
