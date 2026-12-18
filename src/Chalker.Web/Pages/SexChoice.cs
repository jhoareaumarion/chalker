using Chalker.Domain;

namespace Chalker.Web.Pages;

/// <summary>What the « Sexe » bar shows (#707): the choice, the line under it, an error, and whether the label is for screen readers only.</summary>
internal sealed record SexChoice(Sex? Chosen, string Hint, string? Error = null, bool HideLabel = false);
