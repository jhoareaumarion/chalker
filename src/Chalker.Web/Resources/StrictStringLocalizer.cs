using Microsoft.Extensions.Localization;

namespace Chalker.Web.Resources;

/// <summary>
/// A missing French text is a defect (ADR 0009): in development and tests it throws, so any test that
/// renders the page fails; in production it logs a warning and shows the key.
/// </summary>
internal sealed class StrictStringLocalizerFactory(ResourceManagerStringLocalizerFactory inner, IHostEnvironment environment, ILoggerFactory loggers)
    : IStringLocalizerFactory
{
    private readonly bool _throw = environment.IsDevelopment() || environment.IsEnvironment("Testing");
    private readonly ILogger _logger = loggers.CreateLogger("Chalker.Text");

    public IStringLocalizer Create(Type resourceSource) => new Strict(inner.Create(resourceSource), this);

    public IStringLocalizer Create(string baseName, string location) => new Strict(inner.Create(baseName, location), this);

    private LocalizedString Check(LocalizedString text)
    {
        if (!text.ResourceNotFound)
        {
            return text;
        }

        if (_throw)
        {
            throw new InvalidOperationException($"No French text for the key '{text.Name}' (searched {text.SearchedLocation}).");
        }

        _logger.LogWarning("No French text for the key {Key}", text.Name);
        return text;
    }

    private sealed class Strict(IStringLocalizer inner, StrictStringLocalizerFactory factory) : IStringLocalizer
    {
        public LocalizedString this[string name] => factory.Check(inner[name]);

        public LocalizedString this[string name, params object[] arguments] => factory.Check(inner[name, arguments]);

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => inner.GetAllStrings(includeParentCultures);
    }
}
