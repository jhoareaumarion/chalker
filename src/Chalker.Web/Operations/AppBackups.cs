using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;

namespace Chalker.Web.Operations;

/// <summary>The addresses of the athlete's own backups (#1092, ADR 0066). Another athlete's is 404, as one that does not exist.</summary>
internal static class AppBackups
{
    public const string FormatHeader = "Chalker-Backup-Format";
    public const string Sha256Header = "Chalker-Backup-Sha256";

    public static void MapBackups(this IEndpointRouteBuilder routes)
    {
        // The store counts the bytes as they come: the server's own limit would only add another answer.
        routes.MapPost("/v1/backups", Send).WithMetadata(new DisableRequestSizeLimitAttribute());
        routes.MapGet("/v1/backups", List);
        routes.MapGet("/v1/backups/{id:guid}", Read);
        routes.MapDelete("/v1/backups/{id:guid}", Delete);
    }

    private static async Task<IResult> Send(HttpRequest request, ClaimsPrincipal user, BackupStore store, ChalkerDbContext db, Clock clock, CancellationToken cancellation)
    {
        if (!int.TryParse(request.Headers[FormatHeader], NumberStyles.None, CultureInfo.InvariantCulture, out var format) || format == 0
            || Sha256(request.Headers[Sha256Header]) is not { } sha256)
        {
            return Results.StatusCode(StatusCodes.Status400BadRequest);
        }

        try
        {
            var (stored, status) = await store.Receive(db, user.AthleteId()!.Value, format, sha256, request.Body, await clock.Zone(), cancellation);
            return stored is null ? Results.StatusCode(status) : Results.Created($"/api/v1/backups/{stored.Id}", stored);
        }
        catch (BadHttpRequestException e)
        {
            // The body stopped before its end, or nothing came any more.
            return Results.StatusCode(e.StatusCode);
        }
    }

    private static async Task<IResult> List(ClaimsPrincipal user, BackupStore store, ChalkerDbContext db, CancellationToken cancellation) =>
        Results.Ok(new { backups = await store.List(db, user.AthleteId()!.Value, cancellation) });

    private static IResult Read(Guid id, HttpResponse response, ClaimsPrincipal user, BackupStore store, CancellationToken cancellation)
    {
        if (store.Find(user.AthleteId()!.Value, id) is not var (backup, content))
        {
            return Results.StatusCode(StatusCodes.Status404NotFound);
        }

        response.RegisterForDisposeAsync(content);
        response.ContentLength = backup.Size;
        response.Headers[FormatHeader] = backup.Format.ToString(CultureInfo.InvariantCulture);
        response.Headers[Sha256Header] = backup.Sha256;
        return Results.Stream(output => content.CopyToAsync(output, cancellation), "application/octet-stream");
    }

    private static async Task<IResult> Delete(Guid id, ClaimsPrincipal user, BackupStore store, ChalkerDbContext db, CancellationToken cancellation) =>
        Results.StatusCode(await store.Delete(db, user.AthleteId()!.Value, id, cancellation) ? StatusCodes.Status204NoContent : StatusCodes.Status404NotFound);

    private static byte[]? Sha256(string? hex) =>
        hex?.Length == 2 * SHA256.HashSizeInBytes && hex.All(char.IsAsciiHexDigit) ? Convert.FromHexString(hex) : null;
}
