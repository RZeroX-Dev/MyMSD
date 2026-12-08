using System.Text.Json;
using MyMSD.Infrastructure;

namespace MyMSD.Storage;

/// <summary>
/// settings.json, stored as plain, hand-editable JSON in your user profile. It is NOT encrypted:
/// anything that can run as you can read it. If that matters, turn off "remember PIN" so the PIN
/// is never written to disk.
/// </summary>
internal sealed class SettingsStore(string path)
{
    public Settings? Load()
    {
        if (!File.Exists(path))
        {
            return null;
        }

        Settings settings;
        try
        {
            settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path), JsonOptions.Pretty) ?? new Settings();
        }
        catch (JsonException ex)
        {
            throw new ConfigException($"settings.json could not be read ({ex.Message}). Fix it, or run `MyMSD --setup` to enter your details again.", ex);
        }

        // A hand-edited file may contain explicit nulls.
        settings.ClientNumber ??= "";
        settings.DateOfBirth ??= "";
        settings.Pin ??= "";

        if (!settings.RememberPin)
        {
            settings.Pin = "";
        }

        return settings;
    }

    public void Save(Settings settings)
    {
        var toWrite = new Settings
        {
            ClientNumber = settings.ClientNumber,
            DateOfBirth = settings.DateOfBirth,
            Pin = settings.RememberPin ? settings.Pin : "",
            RememberPin = settings.RememberPin,
        };

        AtomicFile.WriteAllText(path, JsonSerializer.Serialize(toWrite, JsonOptions.Pretty));
    }
}