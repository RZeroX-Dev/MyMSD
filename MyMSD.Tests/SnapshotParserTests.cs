using System.Text.Json.Nodes;
using MyMSD.Domain;
using Xunit;

namespace MyMSD.Tests;

public class SnapshotParserTests
{
    // Synthetic data shaped like the fields the app reads. Not a real response.
    private const string BenefitsJson = """
        { "benefits": [
            { "name": "Example benefit", "bankPaymentAmount": "123.45", "nextPaymentDate": "2026-12-04T00:00:00+13:00" },
            { "bankPaymentAmount": 50, "nextPaymentDate": null }
        ] }
        """;

    private const string AppointmentsJson = """
        { "appointments": [
            { "id": 123, "date": "2026-12-02T14:30:00+13:00", "topic": "Example topic",
              "personMeeting": "A Person", "location": { "name": "Example office" } }
        ] }
        """;

    private static readonly DateTimeOffset Now = new(2026, 11, 24, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Parses_benefits_appointments_and_traffic_light()
    {
        var snapshot = SnapshotParser.Parse(
            JsonNode.Parse("""{ "trafficLightStatus": "GREEN" }"""),
            JsonNode.Parse(AppointmentsJson),
            JsonNode.Parse(BenefitsJson),
            Now);

        Assert.Equal("GREEN", snapshot.TrafficLight);
        Assert.Equal(2, snapshot.Benefits.Count);

        var first = snapshot.Benefits[0];
        Assert.Equal("Example benefit", first.Label);
        Assert.Equal(123.45m, first.Amount);
        Assert.Equal(new DateTime(2026, 12, 4), first.NextPayment!.Value.Date);

        var second = snapshot.Benefits[1];
        Assert.Equal("Benefit 2", second.Label); // no name field -> numbered label
        Assert.Equal(50m, second.Amount);        // numeric amount works as well as a string
        Assert.Null(second.NextPayment);

        var appointment = Assert.Single(snapshot.Appointments);
        Assert.Equal("123", appointment.Id);
        Assert.Equal("Example topic", appointment.Topic);
        Assert.Equal("A Person", appointment.With);
        Assert.Equal("Example office", appointment.Location);
        Assert.Equal(new DateTime(2026, 12, 2, 14, 30, 0), appointment.Date!.Value.DateTime);
    }

    // An appointment shaped like a real MyMSD response (names and ids are as sent; reasons trimmed).
    private const string RealShapedAppointmentJson = """
        { "appointments": [ {
            "date": "2026-12-01 11:30",
            "endDate": "2026-12-01 12:00",
            "topic": "Jobseeker Support reapplication",
            "includeInCount": true,
            "personMeeting": null,
            "location": { "address": ["Linwood", "Christchurch"], "directions": null, "name": "Linwood Community Link", "id": "CALW" },
            "reasons": [ { "id": "benefitReapp26WeekFaceToFace", "type": "appointment" } ],
            "id": "350372"
        } ], "type": "REAPPLICATIONS" }
        """;

    [Fact]
    public void Reads_the_end_time_and_address_and_leaves_a_null_person_as_null()
    {
        var snapshot = SnapshotParser.Parse(null, JsonNode.Parse(RealShapedAppointmentJson), null, Now);

        var appointment = Assert.Single(snapshot.Appointments);
        Assert.Equal("350372", appointment.Id);
        Assert.Equal(new DateTime(2026, 12, 1, 11, 30, 0), appointment.Date!.Value.DateTime);
        Assert.Equal(new DateTime(2026, 12, 1, 12, 0, 0), appointment.EndDate!.Value.DateTime);
        Assert.Equal("Linwood Community Link", appointment.Location);
        Assert.Equal("Linwood, Christchurch", appointment.Address);
        Assert.Null(appointment.With);
    }

    [Fact]
    public void Missing_or_oddly_shaped_data_does_not_throw()
    {
        var snapshot = SnapshotParser.Parse(null, JsonNode.Parse("[]"), JsonNode.Parse("""{ "benefits": "oops" }"""), Now);

        Assert.Empty(snapshot.Benefits);
        Assert.Empty(snapshot.Appointments);
        Assert.Null(snapshot.TrafficLight);
    }

    [Fact]
    public void Benefit_label_comes_from_the_first_field_that_has_text()
    {
        var benefits = JsonNode.Parse("""{ "benefits": [ { "benefitName": "  ", "name": "Chosen name", "type": "Other" } ] }""");

        var snapshot = SnapshotParser.Parse(null, null, benefits, Now);

        Assert.Equal("Chosen name", Assert.Single(snapshot.Benefits).Label);
    }

    [Fact]
    public void Empty_entries_in_the_lists_are_skipped()
    {
        var benefits = JsonNode.Parse("""{ "benefits": [ null, { "name": "Example benefit" } ] }""");
        var appointments = JsonNode.Parse("""{ "appointments": [ null, { "id": "1", "topic": "Example topic" } ] }""");

        var snapshot = SnapshotParser.Parse(null, appointments, benefits, Now);

        Assert.Equal("Example benefit", Assert.Single(snapshot.Benefits).Label);
        Assert.Equal("1", Assert.Single(snapshot.Appointments).Id);
    }

    [Fact]
    public void Appointment_without_an_id_is_identified_by_its_date_and_topic()
    {
        var appointments = JsonNode.Parse("""{ "appointments": [ { "date": "2026-12-01 11:30", "topic": "Example topic" } ] }""");

        var appointment = Assert.Single(SnapshotParser.Parse(null, appointments, null, Now).Appointments);

        Assert.Equal("2026-12-01 11:30|Example topic", appointment.Id);
    }

    [Fact]
    public void A_date_that_cannot_be_read_is_kept_as_the_original_text()
    {
        var appointments = JsonNode.Parse("""{ "appointments": [ { "id": "1", "date": "sometime soon" } ] }""");

        var appointment = Assert.Single(SnapshotParser.Parse(null, appointments, null, Now).Appointments);

        Assert.Null(appointment.Date);
        Assert.Equal("sometime soon", appointment.RawDate);
    }

    [Theory]
    [InlineData("""{ "name": "Office", "address": "  1 Example Street  " }""", "1 Example Street")]
    [InlineData("""{ "name": "Office", "address": [ " Linwood ", "", "Christchurch" ] }""", "Linwood, Christchurch")]
    [InlineData("""{ "name": "Office", "address": [ "", "  " ] }""", null)]
    [InlineData("""{ "name": "Office" }""", null)]
    public void Address_is_tidied_up(string locationJson, string? expected)
    {
        var appointments = JsonNode.Parse($$"""{ "appointments": [ { "id": "1", "location": {{locationJson}} } ] }""");

        var appointment = Assert.Single(SnapshotParser.Parse(null, appointments, null, Now).Appointments);

        Assert.Equal(expected, appointment.Address);
    }
}