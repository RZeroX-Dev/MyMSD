using MyMSD.Domain;
using MyMSD.Infrastructure;
using MyMSD.Storage;
using Xunit;

namespace MyMSD.Tests;

// Two of these tests make the program print a warning, so they share the console with the tests that capture it.
[Collection("Console")]
public sealed class StorageTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"mymsd-tests-{Guid.NewGuid():N}");

    public StorageTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private string PathFor(string name) => Path.Combine(_dir, name);

    [Fact]
    public void Settings_round_trip()
    {
        var store = new SettingsStore(PathFor("settings.json"));
        var settings = new Settings
        {
            ClientNumber = "123456789",
            DateOfBirth = "01/02/1990",
            Pin = "654321",
            RememberPin = true,
        };

        store.Save(settings);
        var loaded = store.Load();

        Assert.NotNull(loaded);
        Assert.Equal("123456789", loaded!.ClientNumber);
        Assert.Equal("654321", loaded.Pin);
        Assert.True(loaded.RememberPin);
        Assert.DoesNotContain("userAgent", File.ReadAllText(PathFor("settings.json")), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Pin_is_never_written_when_remember_pin_is_off()
    {
        var path = PathFor("settings.json");
        var store = new SettingsStore(path);

        store.Save(new Settings
        {
            ClientNumber = "123456789",
            DateOfBirth = "01/02/1990",
            Pin = "654321",
            RememberPin = false,
        });

        Assert.DoesNotContain("654321", File.ReadAllText(path));

        var loaded = store.Load();
        Assert.NotNull(loaded);
        Assert.Equal("", loaded!.Pin);
        Assert.True(loaded.IsComplete); // no PIN is fine when we are going to ask for it
    }

    [Fact]
    public void Pin_is_not_remembered_by_default()
    {
        Assert.False(new Settings().RememberPin);
    }

    [Fact]
    public void Saved_pin_is_ignored_when_the_file_does_not_say_to_remember_it()
    {
        var path = PathFor("settings.json");
        File.WriteAllText(path, """{ "clientNumber": "1", "dateOfBirth": "01/02/1990", "pin": "654321" }""");

        var loaded = new SettingsStore(path).Load();

        Assert.NotNull(loaded);
        Assert.False(loaded!.RememberPin);
        Assert.Equal("", loaded.Pin);
    }

    [Fact]
    public void Settings_without_a_saved_pin_are_incomplete_when_remember_pin_is_on()
    {
        // A valid date of birth, so the missing PIN is the only reason these can be incomplete.
        var settings = new Settings { ClientNumber = "1", DateOfBirth = "01/02/1990", Pin = "", RememberPin = true };

        Assert.False(settings.IsComplete);

        settings.Pin = "1234";
        Assert.True(settings.IsComplete);
    }

    [Fact]
    public void Legacy_settings_are_ignored_and_not_saved_again()
    {
        var path = PathFor("settings.json");
        File.WriteAllText(path, """{ "clientNumber": "1", "dateOfBirth": "2", "pin": null, "userAgent": "Custom/1.0", "keepHistory": true }""");
        var store = new SettingsStore(path);

        var loaded = store.Load();

        Assert.NotNull(loaded);
        Assert.Equal("", loaded!.Pin);

        store.Save(loaded);

        Assert.DoesNotContain("userAgent", File.ReadAllText(path), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Custom/1.0", File.ReadAllText(path));
        Assert.DoesNotContain("keepHistory", File.ReadAllText(path), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Corrupt_settings_file_gives_a_config_error()
    {
        var path = PathFor("settings.json");
        File.WriteAllText(path, "{ this is not json");

        Assert.Throws<ConfigException>(() => new SettingsStore(path).Load());
    }

    [Fact]
    public void Missing_settings_file_loads_as_null()
    {
        Assert.Null(new SettingsStore(PathFor("nope.json")).Load());
    }

    [Fact]
    public void Snapshot_round_trips()
    {
        var store = new SnapshotStore(PathFor("last-snapshot.json"));
        var snapshot = new Snapshot(
            new DateTimeOffset(2026, 11, 24, 0, 0, 0, TimeSpan.Zero),
            [new BenefitInfo("Example benefit", 99.5m, new DateTimeOffset(2026, 12, 4, 0, 0, 0, TimeSpan.FromHours(13)))],
            [new AppointmentInfo("1", null, "raw", "Topic", null, null)],
            "GREEN");

        store.Save(snapshot);
        var loaded = store.Load();

        Assert.NotNull(loaded);
        Assert.Equal(99.5m, loaded!.Benefits[0].Amount);
        Assert.Equal("Topic", loaded.Appointments[0].Topic);
        Assert.Equal("GREEN", loaded.TrafficLight);
    }

    [Fact]
    public void Unreadable_snapshot_is_treated_as_no_baseline()
    {
        var path = PathFor("last-snapshot.json");
        File.WriteAllText(path, "garbage");

        Assert.Null(new SnapshotStore(path).Load());
    }

    [Fact]
    public void Device_cookie_round_trips_and_clears()
    {
        var path = PathFor("device.json");
        var store = new DeviceStore(path);

        Assert.Null(store.Load());
        store.Save("cookie-value");
        Assert.Equal("cookie-value", store.Load());
        store.Clear();
        Assert.Null(store.Load());
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void Device_file_is_json()
    {
        var path = PathFor("device.json");

        new DeviceStore(path).Save("cookie-value");

        var json = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path));
        Assert.Equal("cookie-value", json?["verifiedDeviceCookie"]?.GetValue<string>());
    }

    [Fact]
    public void Unreadable_device_file_is_treated_as_not_verified()
    {
        var path = PathFor("device.json");
        File.WriteAllText(path, "not json at all");

        Assert.Null(new DeviceStore(path).Load());
    }

    [Fact]
    public void Snapshot_that_was_never_saved_loads_as_null()
    {
        Assert.Null(new SnapshotStore(PathFor("never-saved.json")).Load());
    }

    [Fact]
    public void Deleting_the_snapshot_removes_the_file_and_is_safe_to_repeat()
    {
        var path = PathFor("last-snapshot.json");
        var store = new SnapshotStore(path);
        store.Save(new Snapshot(DateTimeOffset.UnixEpoch, [], [], null));
        Assert.True(File.Exists(path));

        store.Delete();
        store.Delete();

        Assert.False(File.Exists(path));
    }

    [Fact]
    public void Device_file_without_a_usable_cookie_is_treated_as_not_verified()
    {
        var path = PathFor("device.json");
        var store = new DeviceStore(path);

        File.WriteAllText(path, "null");
        Assert.Null(store.Load());

        File.WriteAllText(path, """{ "verifiedDeviceCookie": "   " }""");
        Assert.Null(store.Load());

        Assert.Null(new DeviceStore(PathFor("no-device-file.json")).Load());
    }

    [Fact]
    public void Clearing_when_there_is_no_device_file_does_nothing()
    {
        var exception = Record.Exception(() => new DeviceStore(PathFor("no-device-file.json")).Clear());

        Assert.Null(exception);
    }

    [Fact]
    public void Hand_edited_settings_with_explicit_nulls_load_as_empty_text()
    {
        var path = PathFor("settings.json");
        File.WriteAllText(path, """{ "clientNumber": null, "dateOfBirth": null, "pin": null, "rememberPin": true }""");

        var loaded = new SettingsStore(path).Load();

        Assert.NotNull(loaded);
        Assert.Equal("", loaded!.ClientNumber);
        Assert.Equal("", loaded.DateOfBirth);
        Assert.Equal("", loaded.Pin);
        Assert.True(loaded.RememberPin);
    }

    [Fact]
    public void A_settings_file_containing_just_null_loads_as_the_defaults()
    {
        var path = PathFor("settings.json");
        File.WriteAllText(path, "null");

        var loaded = new SettingsStore(path).Load();

        Assert.NotNull(loaded);
        Assert.False(loaded!.IsComplete);
        Assert.False(loaded.RememberPin);
    }
}