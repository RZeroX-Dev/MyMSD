using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using MyMSD.Cli;
using MyMSD.Domain;
using MyMSD.Infrastructure;
using MyMSD.Services;
using MyMSD.Storage;
using Xunit;

namespace MyMSD.Tests;

/// <summary>
/// Runs the whole program (<see cref="App"/>) against a fake MyMSD website and a temporary data
/// folder, with the console redirected to memory. Interactive questions are answered from the
/// "typed" text given to <see cref="ConsoleCapture"/>.
/// </summary>
[Collection("Console")]
public sealed class AppTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"mymsd-app-tests-{Guid.NewGuid():N}");
    private readonly AppFiles _files;
    private readonly Site _site = new();

    public AppTests()
    {
        Directory.CreateDirectory(_dir);
        _files = AppFiles.In(_dir);
        _site.ValidCookies.Add("issued-cookie");
        _site.ValidCookies.Add("rotated-cookie");
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private void SaveSettings(bool rememberPin = true) =>
        new SettingsStore(_files.Settings).Save(new Settings
        {
            ClientNumber = "123456789",
            DateOfBirth = "20/03/1997",
            Pin = rememberPin ? "654321" : "",
            RememberPin = rememberPin,
        });

    private void SaveDevice(string cookie = "saved-cookie", bool stillValid = true)
    {
        new DeviceStore(_files.Device).Save(cookie);
        if (stillValid)
        {
            _site.ValidCookies.Add(cookie);
        }
    }

    private Task<int> RunAsync(string[] args) => RunWithTokenAsync(args, TestContext.Current.CancellationToken);

    private async Task<int> RunWithTokenAsync(string[] args, CancellationToken cancellationToken)
    {
        var options = Options.Parse(args, out var error);
        Assert.Null(error);

        var app = new App(options, NullLogger<App>.Instance, NullLoggerFactory.Instance, _files, _site.CreateClient);
        return await app.RunAsync(cancellationToken);
    }

    private string LoginBody() => _site.Handler.Requests.First(request => request.Path == "/session/login/pin").Body;

    private int Count(string path) => _site.Handler.Requests.Count(request => request.Path == path);

    // ---- Start-up -----------------------------------------------------------------------------

    [Fact]
    public async Task Reset_forgets_the_device_and_snapshot_but_keeps_the_settings()
    {
        using var console = new ConsoleCapture();
        SaveSettings();
        SaveDevice();
        new SnapshotStore(_files.LastSnapshot).Save(new Snapshot(DateTimeOffset.UnixEpoch, [], [], null));

        var exitCode = await RunAsync(["--reset"]);

        Assert.Equal(ExitCodes.Ok, exitCode);
        Assert.False(File.Exists(_files.Device));
        Assert.False(File.Exists(_files.LastSnapshot));
        Assert.True(File.Exists(_files.Settings));
        Assert.Contains("Forgot the verified device", console.Error);
        Assert.Empty(_site.Handler.Requests);
    }

    [Fact]
    public async Task A_run_that_is_not_set_up_cannot_ask_questions_without_a_person()
    {
        using var console = new ConsoleCapture(interactive: false);

        var exitCode = await RunAsync([]);

        Assert.Equal(ExitCodes.Config, exitCode);
        Assert.Contains("not set up yet", console.Error);
        Assert.Empty(_site.Handler.Requests);
    }

    [Fact]
    public async Task A_settings_file_that_cannot_be_read_is_a_config_error()
    {
        using var console = new ConsoleCapture();
        File.WriteAllText(_files.Settings, "{ this is not json");

        var exitCode = await RunAsync([]);

        Assert.Equal(ExitCodes.Config, exitCode);
        Assert.Contains("settings.json could not be read", console.Error);
    }

    [Fact]
    public async Task A_pin_that_was_not_saved_cannot_be_asked_for_without_a_person()
    {
        using var console = new ConsoleCapture(interactive: false);
        SaveSettings(rememberPin: false);
        SaveDevice();

        var exitCode = await RunAsync([]);

        Assert.Equal(ExitCodes.Config, exitCode);
        Assert.Contains("PIN isn't saved", console.Error);
    }

    [Fact]
    public async Task A_pin_that_was_not_saved_is_asked_for_and_used_but_not_stored()
    {
        using var console = new ConsoleCapture(input: "654321\n", interactive: true);
        SaveSettings(rememberPin: false);
        SaveDevice();

        var exitCode = await RunAsync([]);

        Assert.Equal(ExitCodes.Ok, exitCode);
        Assert.Contains("\"pin\":\"654321\"", LoginBody(), StringComparison.Ordinal);
        Assert.DoesNotContain("654321", File.ReadAllText(_files.Settings), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("")]
    public async Task Giving_no_pin_cancels_the_run(string typed)
    {
        using var console = new ConsoleCapture(input: typed, interactive: true);
        SaveSettings(rememberPin: false);
        SaveDevice();

        var exitCode = await RunAsync([]);

        Assert.Equal(ExitCodes.Cancelled, exitCode);
        Assert.Contains("No PIN entered.", console.Error);
        Assert.Empty(_site.Handler.Requests);
    }

    // ---- A normal run -------------------------------------------------------------------------

    [Fact]
    public async Task A_normal_run_signs_in_loads_everything_shows_the_report_and_saves_the_snapshot()
    {
        using var console = new ConsoleCapture();
        SaveSettings();
        SaveDevice();

        var exitCode = await RunAsync([]);

        Assert.Equal(ExitCodes.Ok, exitCode);
        Assert.Contains("Example benefit", console.Out);
        Assert.Contains("GREEN", console.Out);
        Assert.DoesNotContain("What changed", console.Out); // the first run is only a baseline
        Assert.Contains("Signing in", console.Error);
        Assert.Contains("Loading your details", console.Error);
        Assert.Contains("\"clientNumber\":\"123456789\"", LoginBody(), StringComparison.Ordinal);
        Assert.Contains("\"dateOfBirth\":\"1997-03-20\"", LoginBody(), StringComparison.Ordinal);
        Assert.Equal(1, Count("/rest/client"));
        Assert.Equal(1, Count("/rest/appointments"));
        Assert.Equal(1, Count("/rest/benefits/summary"));
        Assert.NotNull(new SnapshotStore(_files.LastSnapshot).Load());
    }

    [Fact]
    public async Task A_later_run_shows_what_changed_since_the_last_one()
    {
        using var console = new ConsoleCapture();
        SaveSettings();
        SaveDevice();
        await RunAsync([]);
        Assert.DoesNotContain("What changed", console.Out);

        _site.BenefitsJson = """{ "benefits": [ { "name": "Example benefit", "bankPaymentAmount": 150.00, "nextPaymentDate": "2026-12-04" } ] }""";
        var exitCode = await RunAsync([]);

        Assert.Equal(ExitCodes.Ok, exitCode);
        Assert.Contains("What changed", console.Out);
    }

    [Fact]
    public async Task The_json_option_prints_only_json_on_standard_output()
    {
        using var console = new ConsoleCapture();
        SaveSettings();
        SaveDevice();

        var exitCode = await RunAsync(["--json"]);

        Assert.Equal(ExitCodes.Ok, exitCode);
        var json = JsonNode.Parse(console.Out);
        Assert.NotNull(json);
        Assert.Equal("GREEN", json!["snapshot"]!["trafficLight"]!.GetValue<string>());
        Assert.Equal("Example benefit", json["snapshot"]!["benefits"]![0]!["label"]!.GetValue<string>());
        Assert.NotNull(json["changes"]);
    }

    [Fact]
    public async Task A_cookie_the_server_rotates_during_the_run_is_saved()
    {
        using var console = new ConsoleCapture();
        SaveSettings();
        SaveDevice();
        _site.RotateTo = "rotated-cookie";

        var exitCode = await RunAsync([]);

        Assert.Equal(ExitCodes.Ok, exitCode);
        Assert.Equal("rotated-cookie", new DeviceStore(_files.Device).Load());
    }

    // ---- Login and verification problems ------------------------------------------------------

    [Fact]
    public async Task A_rejected_login_exits_with_the_auth_code()
    {
        using var console = new ConsoleCapture();
        SaveSettings();
        SaveDevice();
        _site.LoginStatus = HttpStatusCode.Unauthorized;

        var exitCode = await RunAsync([]);

        Assert.Equal(ExitCodes.AuthFailed, exitCode);
        Assert.Contains("rejected the login", console.Error);
        Assert.Equal(0, Count("/rest/client"));
    }

    [Fact]
    public async Task An_unverified_device_cannot_be_verified_without_a_person()
    {
        using var console = new ConsoleCapture(interactive: false);
        SaveSettings();

        var exitCode = await RunAsync([]);

        Assert.Equal(ExitCodes.VerificationRequired, exitCode);
        Assert.Contains("needs to be verified again", console.Error);
    }

    [Fact]
    public async Task An_expired_device_cookie_cannot_be_renewed_without_a_person()
    {
        using var console = new ConsoleCapture(interactive: false);
        SaveSettings();
        SaveDevice("expired-cookie", stillValid: false);

        var exitCode = await RunAsync([]);

        Assert.Equal(ExitCodes.VerificationRequired, exitCode);
    }

    [Fact]
    public async Task An_expired_device_cookie_is_replaced_by_verifying_again()
    {
        using var console = new ConsoleCapture(input: "123456\n", interactive: true);
        SaveSettings();
        SaveDevice("expired-cookie", stillValid: false);

        var exitCode = await RunAsync([]);

        Assert.Equal(ExitCodes.Ok, exitCode);
        Assert.Contains("expired. Verifying again.", console.Error);
        Assert.Equal("issued-cookie", new DeviceStore(_files.Device).Load());
        Assert.Equal(2, Count("/session/login/pin"));
        Assert.Contains("Example benefit", console.Out);
    }

    [Fact]
    public async Task A_new_device_is_verified_with_the_code_that_is_sent()
    {
        using var console = new ConsoleCapture(input: "123456\n", interactive: true);
        SaveSettings();

        var exitCode = await RunAsync([]);

        Assert.Equal(ExitCodes.Ok, exitCode);
        Assert.Contains("A verification code has been sent", console.Error);
        Assert.Contains("This device is now verified.", console.Error);
        Assert.Equal("issued-cookie", new DeviceStore(_files.Device).Load());
    }

    [Fact]
    public async Task Three_wrong_codes_in_a_row_fail_the_run()
    {
        using var console = new ConsoleCapture(input: "1\n2\n3\n", interactive: true);
        SaveSettings();

        var exitCode = await RunAsync([]);

        Assert.Equal(ExitCodes.AuthFailed, exitCode);
        Assert.Contains("2 attempt(s) left", console.Error);
        Assert.Contains("1 attempt(s) left", console.Error);
        Assert.Contains("0 attempt(s) left", console.Error);
        Assert.Contains("Too many wrong verification codes", console.Error);
        Assert.False(File.Exists(_files.Device));
    }

    [Fact]
    public async Task A_blank_code_cancels_verification()
    {
        using var console = new ConsoleCapture(input: "\n", interactive: true);
        SaveSettings();

        var exitCode = await RunAsync([]);

        Assert.Equal(ExitCodes.Cancelled, exitCode);
        Assert.Contains("Verification cancelled.", console.Error);
    }

    [Fact]
    public async Task A_new_code_can_be_asked_for_twice_and_no_more()
    {
        using var console = new ConsoleCapture(input: "r\nr\nr\n123456\n", interactive: true);
        SaveSettings();

        var exitCode = await RunAsync([]);

        Assert.Equal(ExitCodes.Ok, exitCode);
        Assert.Equal(3, Count("/rest/logon/verifydevice/send-code")); // the first code and two new ones
        Assert.Contains("A new code has been sent.", console.Error);
        Assert.Contains("already asked for a new code 2 times", console.Error);
    }

    [Fact]
    public async Task A_verified_device_that_gets_no_cookie_is_warned_about_but_the_run_continues()
    {
        using var console = new ConsoleCapture(input: "123456\n", interactive: true);
        SaveSettings();
        _site.IssueCookie = null;

        var exitCode = await RunAsync([]);

        Assert.Equal(ExitCodes.Ok, exitCode);
        Assert.Contains("did not issue a device cookie", console.Error);
        Assert.False(File.Exists(_files.Device));
    }

    // ---- Setup --------------------------------------------------------------------------------

    [Fact]
    public async Task First_time_setup_asks_for_the_details_and_saves_them_without_the_pin()
    {
        using var console = new ConsoleCapture(input: "123456789\n20/03/1997\nn\n654321\n", interactive: true);
        SaveDevice();

        var exitCode = await RunAsync([]);

        Assert.Equal(ExitCodes.Ok, exitCode);
        Assert.Contains("Saved settings to", console.Error);
        var saved = File.ReadAllText(_files.Settings);
        Assert.Contains("123456789", saved, StringComparison.Ordinal);
        Assert.DoesNotContain("654321", saved, StringComparison.Ordinal);
        Assert.Contains("\"pin\":\"654321\"", LoginBody(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Changing_the_client_number_forgets_the_old_device_and_snapshot()
    {
        // Answers: new client number, keep the date of birth, save the PIN, keep the PIN, then the code.
        using var console = new ConsoleCapture(input: "222222222\n\ny\n\n123456\n", interactive: true);
        SaveSettings();
        SaveDevice();
        new SnapshotStore(_files.LastSnapshot).Save(new Snapshot(
            DateTimeOffset.UnixEpoch, [new BenefitInfo("Old benefit", 1m, null)], [], "RED"));

        var exitCode = await RunAsync(["--setup"]);

        Assert.Equal(ExitCodes.Ok, exitCode);
        Assert.Contains("\"clientNumber\":\"222222222\"", LoginBody(), StringComparison.Ordinal);
        Assert.Contains("222222222", File.ReadAllText(_files.Settings), StringComparison.Ordinal);
        Assert.Equal("issued-cookie", new DeviceStore(_files.Device).Load());
        Assert.DoesNotContain("What changed", console.Out); // the old snapshot was for someone else
    }

    // ---- Things going wrong -------------------------------------------------------------------

    [Fact]
    public async Task A_server_error_exits_with_the_service_code()
    {
        using var console = new ConsoleCapture();
        SaveSettings();
        SaveDevice();
        _site.Override = request =>
            request.Path == "/rest/client" ? FakeHandler.Reply(HttpStatusCode.InternalServerError) : null;

        var exitCode = await RunAsync([]);

        Assert.Equal(ExitCodes.ServiceError, exitCode);
        Assert.Contains("failed: HTTP 500", console.Error);
        Assert.Equal(3, Count("/rest/client"));
    }

    [Fact]
    public async Task A_network_problem_exits_with_the_service_code()
    {
        using var console = new ConsoleCapture();
        SaveSettings();
        SaveDevice();
        _site.Override = request =>
        {
            if (request.Path == "/rest/client")
            {
                throw new HttpRequestException("no network");
            }

            return null;
        };

        var exitCode = await RunAsync([]);

        Assert.Equal(ExitCodes.ServiceError, exitCode);
        Assert.Contains("Network problem: no network", console.Error);
    }

    [Fact]
    public async Task A_timeout_exits_with_the_service_code()
    {
        using var console = new ConsoleCapture();
        SaveSettings();
        SaveDevice();
        _site.Override = request =>
        {
            if (request.Path == "/rest/client")
            {
                throw new TaskCanceledException("timed out");
            }

            return null;
        };

        var exitCode = await RunAsync([]);

        Assert.Equal(ExitCodes.ServiceError, exitCode);
        Assert.Contains("timed out", console.Error);
    }

    [Fact]
    public async Task Pressing_ctrl_c_exits_with_the_cancelled_code()
    {
        using var console = new ConsoleCapture();
        SaveSettings();
        SaveDevice();
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        var exitCode = await RunWithTokenAsync([], cancelled.Token);

        Assert.Equal(ExitCodes.Cancelled, exitCode);
        Assert.Contains("Cancelled.", console.Error);
    }

    [Fact]
    public async Task An_unexpected_error_points_to_the_log()
    {
        using var console = new ConsoleCapture();
        SaveSettings();
        SaveDevice();
        _site.Override = request =>
        {
            if (request.Path == "/session/login/pin")
            {
                throw new InvalidOperationException("surprise");
            }

            return null;
        };

        var exitCode = await RunAsync([]);

        Assert.Equal(ExitCodes.Error, exitCode);
        Assert.Contains("Unexpected error: surprise", console.Error);
        Assert.Contains($"Details were written to {_files.LogDir}", console.Error);
    }

    [Fact]
    public async Task With_verbose_an_unexpected_error_shows_the_full_details()
    {
        using var console = new ConsoleCapture();
        SaveSettings();
        SaveDevice();
        _site.Override = request =>
        {
            if (request.Path == "/session/login/pin")
            {
                throw new InvalidOperationException("surprise");
            }

            return null;
        };

        var exitCode = await RunAsync(["--verbose"]);

        Assert.Equal(ExitCodes.Error, exitCode);
        Assert.Contains("System.InvalidOperationException: surprise", console.Error);
        Assert.DoesNotContain("Details were written to", console.Error);
    }

    [Fact]
    public async Task A_file_that_cannot_be_written_exits_with_the_config_code()
    {
        using var console = new ConsoleCapture();
        SaveSettings();
        SaveDevice();
        Directory.CreateDirectory(_files.LastSnapshot); // a folder where the snapshot file should go

        var exitCode = await RunAsync([]);

        Assert.Equal(ExitCodes.Config, exitCode);
        Assert.Contains("File problem", console.Error);
    }

    /// <summary>A pretend MyMSD website that keeps just enough state to behave like the real one.</summary>
    private sealed class Site
    {
        private static readonly Uri Home = new("https://my.msd.govt.nz");

        private CookieContainer _cookieJar = new();
        private bool _verified;

        public Site() => Handler = new FakeHandler(Respond);

        public FakeHandler Handler { get; }

        /// <summary>Device cookies the website accepts. Fill it in before the run starts.</summary>
        public HashSet<string> ValidCookies { get; } = [];

        public HttpStatusCode LoginStatus { get; set; } = HttpStatusCode.OK;

        public string AcceptedCode { get; set; } = "123456";

        /// <summary>The cookie handed out when a code is accepted (null = none).</summary>
        public string? IssueCookie { get; set; } = "issued-cookie";

        /// <summary>A new cookie handed out with every data response (null = none).</summary>
        public string? RotateTo { get; set; }

        public string BenefitsJson { get; set; } =
            """{ "benefits": [ { "name": "Example benefit", "bankPaymentAmount": 123.45, "nextPaymentDate": "2026-12-04" } ] }""";

        public string AppointmentsJson { get; set; } = """{ "appointments": [] }""";

        /// <summary>Tried first for every request; return null to fall through to the normal answer.</summary>
        public Func<RecordedRequest, HttpResponseMessage?>? Override { get; set; }

        /// <summary>Makes a client that talks to this site. Each client gets its own empty cookie jar, like a real new session.</summary>
        public MyMsdClient CreateClient(string? savedCookie)
        {
            _cookieJar = new CookieContainer();
            return new MyMsdClient(
                savedCookie,
                NullLogger<MyMsdClient>.Instance,
                Handler,
                (_, _) => Task.CompletedTask,
                _cookieJar);
        }

        private HttpResponseMessage Respond(RecordedRequest request)
        {
            if (Override?.Invoke(request) is { } overridden)
            {
                return overridden;
            }

            switch (request.Path)
            {
                case "/session/login/pin":
                    return FakeHandler.Reply(LoginStatus);

                case "/rest/session":
                    return FakeHandler.Reply(HttpStatusCode.OK, """{ "csrfToken": "csrf-1" }""");

                case "/rest/logon/verifydevice/send-code":
                    return FakeHandler.Reply(HttpStatusCode.OK, """{ "token": "verify-1" }""");

                case "/rest/logon/verifydevice/verify-code":
                    if (!request.Body.Contains($"\"code\":\"{AcceptedCode}\"", StringComparison.Ordinal))
                    {
                        return FakeHandler.Reply(HttpStatusCode.BadRequest, """{ "error": { "code": "err.invalid_code" } }""");
                    }

                    _verified = true;
                    if (IssueCookie is not null)
                    {
                        SetCookie(IssueCookie);
                    }

                    return FakeHandler.Reply(HttpStatusCode.OK);

                default:
                    return Data(request.Path);
            }
        }

        private HttpResponseMessage Data(string path)
        {
            var cookie = _cookieJar.GetCookies(Home).Cast<Cookie>().FirstOrDefault(candidate => candidate.Name == "verifiedDeviceCookie")?.Value;
            if (!_verified && (cookie is null || !ValidCookies.Contains(cookie)))
            {
                return FakeHandler.Reply(HttpStatusCode.Forbidden);
            }

            if (RotateTo is not null)
            {
                SetCookie(RotateTo);
            }

            return path switch
            {
                "/rest/client" => FakeHandler.Reply(HttpStatusCode.OK, """{ "trafficLightStatus": "GREEN" }"""),
                "/rest/appointments" => FakeHandler.Reply(HttpStatusCode.OK, AppointmentsJson),
                "/rest/benefits/summary" => FakeHandler.Reply(HttpStatusCode.OK, BenefitsJson),
                _ => FakeHandler.Reply(HttpStatusCode.NotFound),
            };
        }

        private void SetCookie(string value) =>
            _cookieJar.Add(Home, new Cookie("verifiedDeviceCookie", value, "/", Home.Host));
    }
}
