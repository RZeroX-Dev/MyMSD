using MyMSD.Cli;
using System.Text.Json;
using MyMSD.Infrastructure;

namespace MyMSD.Storage;

/// <summary>The contents of device.json.</summary>
internal sealed record DeviceRecord(string VerifiedDeviceCookie);

/// <summary>
/// The "verified device" cookie, saved as device.json. It lets the app skip the SMS/email code,
/// so treat the file like a password: anything that can run as you can read it.
/// </summary>
internal sealed class DeviceStore(string path)
{
    public string? Load()
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var record = JsonSerializer.Deserialize<DeviceRecord>(File.ReadAllText(path), JsonOptions.Pretty);
            return string.IsNullOrWhiteSpace(record?.VerifiedDeviceCookie) ? null : record.VerifiedDeviceCookie;
        }
        catch (JsonException)
        {
            Ui.Warn("device.json could not be read, so this device will be verified again.");
            return null;
        }
    }

    public void Save(string cookie) =>
        AtomicFile.WriteAllText(path, JsonSerializer.Serialize(new DeviceRecord(cookie), JsonOptions.Pretty));

    public void Clear()
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }
}