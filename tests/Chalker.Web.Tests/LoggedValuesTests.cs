using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #922: the check of the logs for a health value matches a whole number, and ignores GUIDs and request lines.
public class LoggedValuesTests
{
    [Fact]
    public void A_line_stating_the_value_is_found()
    {
        Assert.Single(LoggedValues.Stating(["Information Chalker.Sync: heart rate hr 151 stored"], "151"));
    }

    [Fact]
    public void A_value_inside_a_longer_number_or_a_word_is_not_found()
    {
        Assert.Empty(LoggedValues.Stating(["Information Chalker.Sync: 1151 workouts, hr151x, 2151.5 km"], "151"));
    }

    [Fact]
    public void A_GUID_containing_the_value_is_ignored()
    {
        Assert.Empty(LoggedValues.Stating(["Warning Microsoft.AspNetCore.DataProtection: key 3f151a2b-1c2d-4e5f-8a9b-0c1d2e3f4a5b was read"], "151"));
    }

    [Fact]
    public void A_request_line_is_ignored()
    {
        Assert.Empty(LoggedValues.Stating(["Information Chalker.Request: GET /workouts?page=151 answered 200"], "151"));
    }

    [Fact]
    public void Any_of_the_values_is_looked_for()
    {
        Assert.Single(LoggedValues.Stating(["Information Chalker.Sync: distance 47,25 km"], "151", "47,25"));
    }
}
