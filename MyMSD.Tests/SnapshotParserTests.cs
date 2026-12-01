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

        var a = Assert.Single(snapshot.Appointments);
        Assert.Equal("350372", a.Id);
        Assert.Equal(new DateTime(2026, 12, 1, 11, 30, 0), a.Date!.Value.DateTime);
        Assert.Equal(new DateTime(2026, 12, 1, 12, 0, 0), a.EndDate!.Value.DateTime);
        Assert.Equal("Linwood Community Link", a.Location);
        Assert.Equal("Linwood, Christchurch", a.Address);
        Assert.Null(a.With);
    }

    [Fact]
    public void Missing_or_oddly_shaped_data_does_not_throw()
    {
        var snapshot = SnapshotParser.Parse(null, JsonNode.Parse("[]"), JsonNode.Parse("""{ "benefits": "oops" }"""), Now);

        Assert.Empty(snapshot.Benefits);
        Assert.Empty(snapshot.Appointments);
        Assert.Null(snapshot.TrafficLight);
    }
}