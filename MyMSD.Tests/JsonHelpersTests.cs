using System.Text.Json;
using System.Text.Json.Nodes;
using MyMSD.Infrastructure;
using Xunit;

namespace MyMSD.Tests;

public class JsonHelpersTests
{
    [Fact]
    public void Property_reads_a_member_of_an_object_and_gives_null_for_anything_else()
    {
        var jsonObject = JsonNode.Parse("""{ "name": "Example" }""");

        Assert.Equal("Example", SafeJson.AsString(SafeJson.Property(jsonObject, "name")));
        Assert.Null(SafeJson.Property(jsonObject, "missing"));
        Assert.Null(SafeJson.Property(JsonNode.Parse("[1, 2]"), "name"));
        Assert.Null(SafeJson.Property(JsonNode.Parse("5"), "name"));
        Assert.Null(SafeJson.Property(null, "name"));
    }

    [Fact]
    public void Strings_numbers_and_booleans_are_rendered_as_text()
    {
        Assert.Equal("text", SafeJson.AsString(JsonNode.Parse("\"text\"")));
        Assert.Equal("42", SafeJson.AsString(JsonNode.Parse("42")));
        Assert.Equal("true", SafeJson.AsString(JsonNode.Parse("true")));
    }

    [Fact]
    public void Objects_arrays_and_nulls_have_no_text()
    {
        Assert.Null(SafeJson.AsString(JsonNode.Parse("""{ "a": 1 }""")));
        Assert.Null(SafeJson.AsString(JsonNode.Parse("[1]")));
        Assert.Null(SafeJson.AsString(JsonNode.Parse("null")));
        Assert.Null(SafeJson.AsString(null));
    }

    [Fact]
    public void Decimals_are_read_from_numbers_and_from_text_using_a_full_stop()
    {
        Assert.Equal(12.5m, SafeJson.AsDecimal(JsonNode.Parse("12.5")));
        Assert.Equal(12.5m, SafeJson.AsDecimal(JsonNode.Parse("\"12.5\"")));
        Assert.Equal(1234.5m, SafeJson.AsDecimal(JsonNode.Parse("\"1,234.50\"")));
    }

    [Fact]
    public void Text_that_is_not_a_number_gives_null()
    {
        Assert.Null(SafeJson.AsDecimal(JsonNode.Parse("\"abc\"")));
        Assert.Null(SafeJson.AsDecimal(JsonNode.Parse("true")));
        Assert.Null(SafeJson.AsDecimal(null));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{ this is not json")]
    public void Unusable_bodies_parse_to_null_instead_of_throwing(string? body)
    {
        Assert.Null(SafeJson.TryParse(body));
    }

    [Fact]
    public void A_valid_body_is_parsed()
    {
        var node = SafeJson.TryParse("""{ "a": 1 }""");

        Assert.NotNull(node);
        Assert.Equal("1", SafeJson.AsString(SafeJson.Property(node, "a")));
    }

    [Fact]
    public void Pretty_options_write_indented_camel_case_and_read_any_case()
    {
        var json = JsonSerializer.Serialize(new Sample { FirstName = "Example" }, JsonOptions.Pretty);

        Assert.Contains("\"firstName\": \"Example\"", json, StringComparison.Ordinal);
        Assert.Contains("\n", json, StringComparison.Ordinal);

        var loaded = JsonSerializer.Deserialize<Sample>("""{ "FIRSTNAME": "Other" }""", JsonOptions.Pretty);
        Assert.Equal("Other", loaded!.FirstName);
    }

    private sealed class Sample
    {
        public string FirstName { get; set; } = "";
    }
}
