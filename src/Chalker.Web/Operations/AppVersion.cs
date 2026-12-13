using System.Reflection;

namespace Chalker.Web.Operations;

/// <summary>The version of the application, as the profile page and bug reports show it.</summary>
internal static class AppVersion
{
    // The image build sets the version (Dockerfile); the SDK may append "+<commit>", which is not shown.
    public static string Current { get; } = typeof(AppVersion).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];
}
