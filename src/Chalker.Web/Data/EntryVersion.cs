using System.Globalization;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Mvc;

namespace Chalker.Web.Data;

/// <summary>
/// What an edit or delete form was made from (#200, ADR 0025): the entry's <c>updated_at</c>. A form made from
/// another one changes nothing, and the athlete chooses. A form that holds none, such as one of the previous
/// release, is applied.
/// </summary>
internal static class EntryVersion
{
    public static string Of(DateTimeOffset updatedAt) => updatedAt.UtcTicks.ToString(CultureInfo.InvariantCulture);

    public static bool Changed(string? held, DateTimeOffset updatedAt) => !string.IsNullOrEmpty(held) && held != Of(updatedAt);

    /// <summary>Whether the post comes from the script, which reads the answer (see <see cref="AppliedOnce"/>).</summary>
    public static bool IsReplay(HttpRequest request) => request.Headers.ContainsKey(AppliedOnce.Header);

    /// <summary>
    /// The answer to a replayed change that was made from another state: what is saved now, and the field that,
    /// given this value, applies the change all the same.
    /// </summary>
    public static ContentResult Conflict(string said, string field, string value) => new()
    {
        StatusCode = StatusCodes.Status409Conflict,
        ContentType = "text/html; charset=utf-8",
        Content = $"<p class=\"error-msg\" data-field=\"{field}\" data-value=\"{HtmlEncoder.Default.Encode(value)}\">{HtmlEncoder.Default.Encode(said)}</p>",
    };
}
