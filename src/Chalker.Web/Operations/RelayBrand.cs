namespace Chalker.Web.Operations;

/// <summary>
/// A brand the phone signs in to through the relay (ADR 0069), as its public documentation describes it, read on
/// 2026-12-25: https://www.polar.com/accesslink-api/ (« Authentication ») and https://developer.withings.com/openapi.yaml
/// (tag <c>oauth2</c>). Both take the same parameters on the consent page.
/// </summary>
/// <param name="Key">Its name in the addresses, <c>/api/v1/apps/{Key}/...</c>.</param>
/// <param name="Name">The brand, in the settings and the logs.</param>
/// <param name="Scope">What the athlete is asked for. Polar has no finer one; Withings: the body measurements only.</param>
internal sealed record RelayBrand(string Key, string Name, string ConsentAddress, string Scope, Uri TokenAddress)
{
    public static readonly RelayBrand Polar = new(
        "polar", "Polar", "https://flow.polar.com/oauth2/authorization", "accesslink.read_all", new("https://polarremote.com/v2/oauth2/token"));

    public static readonly RelayBrand Withings = new(
        "withings", "Withings", "https://account.withings.com/oauth2_user/authorize2", "user.metrics", new("https://wbsapi.withings.net/v2/oauth2"));
}

/// <summary>Our application at a brand. The secret goes to the brand's token address and nowhere else.</summary>
internal sealed record RelayApplication(RelayBrand Brand, string ClientId, string ClientSecret, Uri ReturnUrl)
{
    public string ConsentUrl(string state) =>
        $"{Brand.ConsentAddress}?response_type=code&client_id={Uri.EscapeDataString(ClientId)}&redirect_uri={Uri.EscapeDataString(ReturnUrl.AbsoluteUri)}"
        + $"&scope={Uri.EscapeDataString(Brand.Scope)}&state={Uri.EscapeDataString(state)}";
}
