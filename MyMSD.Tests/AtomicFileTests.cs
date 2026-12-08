using System.Text;
using MyMSD.Infrastructure;
using Xunit;

namespace MyMSD.Tests;

public sealed class AtomicFileTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"mymsd-atomic-tests-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void Writes_the_text_and_creates_any_missing_folders()
    {
        var path = Path.Combine(_dir, "one", "two", "file.txt");

        AtomicFile.WriteAllText(path, "hello");

        Assert.Equal("hello", File.ReadAllText(path));
    }

    [Fact]
    public void Replaces_an_existing_file_and_leaves_no_temporary_files_behind()
    {
        var path = Path.Combine(_dir, "file.txt");

        AtomicFile.WriteAllText(path, "first");
        AtomicFile.WriteAllText(path, "second");

        Assert.Equal("second", File.ReadAllText(path));
        Assert.Equal(path, Assert.Single(Directory.GetFiles(_dir)));
    }

    [Fact]
    public void Text_is_written_as_utf8_without_a_byte_order_mark()
    {
        var path = Path.Combine(_dir, "file.txt");
        const string text = "caf\u00e9";

        AtomicFile.WriteAllText(path, text);

        Assert.Equal(Encoding.UTF8.GetBytes(text), File.ReadAllBytes(path));
    }

    [Fact]
    public void A_failed_write_leaves_no_temporary_file_behind()
    {
        // A folder where the file should go makes the final move fail.
        var path = Path.Combine(_dir, "target");
        Directory.CreateDirectory(path);

        Assert.ThrowsAny<Exception>(() => AtomicFile.WriteAllText(path, "text"));

        Assert.Empty(Directory.GetFiles(_dir));
    }

    [Fact]
    public void On_linux_and_macos_the_file_is_private_to_its_owner()
    {
        if (!OperatingSystem.IsWindows())
        {
            var path = Path.Combine(_dir, "secret.txt");

            AtomicFile.WriteAllText(path, "secret");

            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
        }
    }
}
