using System.Text.Json;
using MyMSD.Domain;
using MyMSD.Services;
using MyMSD.Storage;
using Xunit;

namespace MyMSD.Tests;

public class BirthDateTests
{
    private static readonly DateTime Today = new(2026, 11, 24);

    [Theory]
    [InlineData("20/03/1997", "1997-03-20")]
    [InlineData("5/3/1997", "1997-03-05")]
    [InlineData("  20/03/1997  ", "1997-03-20")]
    [InlineData("20-03-1997", "1997-03-20")]
    [InlineData("20.03.1997", "1997-03-20")]
    [InlineData("20 Mar 1997", "1997-03-20")]
    [InlineData("20 March 1997", "1997-03-20")]
    [InlineData("1997-03-20", "1997-03-20")] // already the login format
    public void Converts_what_was_typed_to_the_login_format(string typed, string expected)
    {
        Assert.True(BirthDate.TryNormalize(typed, Today, out var iso));
        Assert.Equal(expected, iso);
    }

    [Fact]
    public void Slash_dates_are_read_day_first()
    {
        Assert.True(BirthDate.TryNormalize("03/04/1997", Today, out var iso));
        Assert.Equal("1997-04-03", iso); // 3 April, not 4 March
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a date")]
    [InlineData("31/02/1997")] // no such day
    [InlineData("1997/03/20")] // not one of the accepted layouts
    [InlineData("20/13/1997")] // month 13
    [InlineData("01/01/1850")] // implausibly old
    [InlineData("25/11/2026")] // in the future
    public void Rejects_things_that_are_not_a_real_past_date(string? typed)
    {
        Assert.False(BirthDate.TryNormalize(typed, Today, out var iso));
        Assert.Equal("", iso);
    }

    [Fact]
    public void Login_request_body_matches_what_the_website_sends()
    {
        BirthDate.TryNormalize("20/03/1997", Today, out var dateOfBirth);

        var json = JsonSerializer.Serialize(MyMsdClient.LoginBody("121212121", dateOfBirth, "9555"));

        Assert.Equal(
            """{"clientNumber":"121212121","dateOfBirth":"1997-03-20","pin":"9555","rememberMe":"false","csrfToken":null}""",
            json);
    }

    [Fact]
    public void Settings_are_incomplete_until_the_date_of_birth_is_a_valid_date()
    {
        var settings = new Settings { ClientNumber = "1", DateOfBirth = "31/02/1997", Pin = "1234" };
        Assert.False(settings.IsComplete);

        settings.DateOfBirth = "20/03/1997";
        Assert.True(settings.IsComplete);
    }
}