namespace Chalker.Web.Operations;

internal static class Ports
{
    /// <summary>The athletes' traffic, behind the gateway.</summary>
    public const int App = 8080;

    /// <summary>Health endpoints for the kubelet only. Not in the Service.</summary>
    public const int Management = 8081;
}
