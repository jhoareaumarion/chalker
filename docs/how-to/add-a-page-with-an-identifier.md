# Add a page with an identifier

A page whose route takes an identifier (`/sessions/{id}`, `/prs/{id}/edit`) shows one athlete's resource. Another athlete must get 404 for it, by reading and by writing ([ADR 0005](../explanation/adr/0005-per-athlete-isolation.md)). The tests enforce this; this page says what they expect from you.

## 1. Keep the data athlete-owned

The table carries `athlete_id` and the entity has the `Ownership` query filter. `IsolationTests.Every_table_is_athlete_owned_or_on_the_shared_list` fails for a new table that is neither filtered nor on the shared list. Do not use `IgnoreQueryFilters` or raw SQL outside `Data/Sharing/`: `IsolationTests.Filters_are_bypassed_and_raw_SQL_is_used_only_in_the_sharing_namespace` fails.

## 2. Answer "not found" for anything the query does not return

Load the resource through the `DbContext` and return `NotFound()` when it is null. Another athlete's resource is invisible to the query, so it takes the same path as one that does not exist.

## 3. Write the isolation case

In the page's test class, call the helper with a function that creates the resource as athlete A and lists every request that reads or changes it:

```csharp
[Fact]
public async Task Another_athlete_cannot_reach_my_session() =>
    await _app.AssertOnlyTheOwnerCanReach(async athleteA =>
    {
        var id = await CreateSession(athleteA);
        return new IsolationCase(
            [(HttpMethod.Get, $"/sessions/{id}"), (HttpMethod.Post, $"/sessions/{id}/edit"), (HttpMethod.Post, $"/sessions/{id}/delete")],
            async owner => Assert.Equal(HttpStatusCode.OK, (await owner.Get($"/sessions/{id}")).StatusCode));
    });
```

The helper signs in athlete B, sends every request with a valid antiforgery token, expects 404 each time, then lets athlete A check that the resource is unchanged.

## 4. Register the route

Add the route template to `RoutesWithIsolationCase` in `tests/Chalker.Web.Tests/IsolationTests.cs`. `Every_route_with_an_identifier_has_an_isolation_case` fails until you do.

## What you get for free

The security suite (`SecurityTests`) picks up every new route without a test of its own: without a session it must redirect to sign-in (or answer 401 to htmx), a POST without a valid antiforgery token must get 403, and the security headers must be present. A route can only become public by being added to `PublicRoutes` in that file, which is the reviewed list of what is reachable without signing in.
