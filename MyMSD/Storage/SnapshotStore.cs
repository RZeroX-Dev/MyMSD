using MyMSD.Cli;
using System.Text.Json;
using MyMSD.Domain;
using MyMSD.Infrastructure;

namespace MyMSD.Storage;

/// <summary>The last result we saw, used to detect changes. Plain JSON (it holds payment amounts and appointments).</summary>
internal sealed class SnapshotStore(string path)
{
    public Snapshot? Load()
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<Snapshot>(File.ReadAllText(path), JsonOptions.Pretty);
        }
        catch (JsonException)
        {
            Ui.Warn("The saved snapshot could not be read, so this run starts a new baseline and will not report any changes.");
            return null;
        }
    }

    public void Save(Snapshot snapshot) =>
        AtomicFile.WriteAllText(path, JsonSerializer.Serialize(snapshot, JsonOptions.Pretty));

    public void Delete()
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }
}