namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// The rating of a session's effort (#391, ADR 0037): the same control in the session form, the end of a run and the
/// card of the list.
/// </summary>
/// <param name="Prefix">Makes the ids unique in the page.</param>
/// <param name="Name">The name of the field posted.</param>
/// <param name="Value">The rating chosen; null for none, so that a default is never saved as one.</param>
/// <param name="Optional">Says that the form can be saved without it.</param>
/// <param name="Titled">The title of the page asks the question already: the legend is only heard.</param>
internal sealed record RpeFields(string Prefix, string Name, int? Value, bool Optional = false, bool Titled = false);
