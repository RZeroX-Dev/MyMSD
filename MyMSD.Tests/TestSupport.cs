using System.Net;
using System.Text;
using Microsoft.Extensions.Logging;
using MyMSD.Cli;

namespace MyMSD.Tests;

/// <summary>One request that reached the fake website.</summary>
internal sealed record RecordedRequest(
    HttpMethod Method,
    string Path,
    string Body,
    string? ContentType,
    IReadOnlyDictionary<string, string> Headers);

/// <summary>Stands in for the MyMSD website: every request is recorded and answered by a function the test supplies.</summary>
internal sealed class FakeHandler(Func<RecordedRequest, HttpResponseMessage> respond) : HttpMessageHandler
{
    private readonly Lock _gate = new();
    private readonly List<RecordedRequest> _requests = [];

    /// <summary>A copy of everything received so far (the real client sends some requests at the same time).</summary>
    public IReadOnlyList<RecordedRequest> Requests
    {
        get
        {
            lock (_gate)
            {
                return [.. _requests];
            }
        }
    }

    public static HttpResponseMessage Reply(HttpStatusCode status, string body = "{}") =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var headers = request.Headers.ToDictionary(
            header => header.Key,
            header => string.Join(", ", header.Value),
            StringComparer.OrdinalIgnoreCase);

        var recorded = new RecordedRequest(
            request.Method,
            request.RequestUri!.AbsolutePath,
            body,
            request.Content?.Headers.ContentType?.MediaType,
            headers);

        lock (_gate)
        {
            _requests.Add(recorded);
        }

        return respond(recorded);
    }
}

/// <summary>A logger that keeps what it is given, so a test can look at it.</summary>
internal sealed class ListLogger<T> : ILogger<T>
{
    private readonly Lock _gate = new();
    private readonly List<(LogLevel Level, string Message)> _entries = [];

    public IReadOnlyList<(LogLevel Level, string Message)> Entries
    {
        get
        {
            lock (_gate)
            {
                return [.. _entries];
            }
        }
    }

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        lock (_gate)
        {
            _entries.Add((logLevel, formatter(state, exception)));
        }
    }
}

/// <summary>
/// Redirects the console (output, errors and input) to memory for the length of a test and puts
/// everything back afterwards. The console is shared by the whole process, so every test class
/// that uses this is in the "Console" collection, which makes those classes run one at a time.
/// </summary>
internal sealed class ConsoleCapture : IDisposable
{
    private readonly TextWriter _originalOut = Console.Out;
    private readonly TextWriter _originalError = Console.Error;
    private readonly TextReader _originalIn = Console.In;
    private readonly bool _canPrompt = Ui.CanPrompt;
    private readonly bool _secretsAsLines = Ui.SecretsAsLines;
    private readonly ProgressMode _progress = Ui.Progress;
    private readonly bool _verbose = Ui.VerboseEnabled;
    private readonly StringWriter _stdout = new();
    private readonly StringWriter _stderr = new();

    /// <param name="input">What the "user" types, one line per answer.</param>
    /// <param name="interactive">Whether the program should believe a person is at the keyboard.</param>
    public ConsoleCapture(string input = "", bool interactive = false)
    {
        Console.SetOut(_stdout);
        Console.SetError(_stderr);
        Console.SetIn(new StringReader(input));

        Ui.CanPrompt = interactive;
        Ui.SecretsAsLines = true;
        Ui.Progress = ProgressMode.Lines;
        Ui.VerboseEnabled = false;
    }

    /// <summary>Everything written to standard output (the report, or --json).</summary>
    public string Out => _stdout.ToString();

    /// <summary>Everything written to standard error (progress, prompts and messages).</summary>
    public string Error => _stderr.ToString();

    public void Dispose()
    {
        Console.SetOut(_originalOut);
        Console.SetError(_originalError);
        Console.SetIn(_originalIn);

        Ui.CanPrompt = _canPrompt;
        Ui.SecretsAsLines = _secretsAsLines;
        Ui.Progress = _progress;
        Ui.VerboseEnabled = _verbose;
    }
}
