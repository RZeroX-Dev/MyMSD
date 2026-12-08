using System.Net;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using MyMSD.Infrastructure;
using MyMSD.Services;
using Xunit;

namespace MyMSD.Tests;

public class MyMsdClientTests
{
    private static readonly Uri Home = new("https://my.msd.govt.nz");
    private static readonly CancellationToken NoCancel = CancellationToken.None;

    private static HttpResponseMessage Reply(HttpStatusCode status, string body = "{}") => FakeHandler.Reply(status, body);

    private static MyMsdClient NewClient(FakeHandler handler, string? cookie = null, List<TimeSpan>? delays = null, ILogger<MyMsdClient>? logger = null) =>
        new(
            cookie,
            logger ?? NullLogger<MyMsdClient>.Instance,
            handler,
            (delay, _) =>
            {
                delays?.Add(delay);
                return Task.CompletedTask;
            });

    // ---- Login ----------------------------------------------------------------------------

    [Fact]
    public async Task Login_posts_the_details_the_way_the_website_does()
    {
        var handler = new FakeHandler(_ => Reply(HttpStatusCode.OK));
        using var client = NewClient(handler);

        await client.LoginAsync("123456789", "1997-03-20", "654321", NoCancel);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("/session/login/pin", request.Path);
        Assert.Equal("application/json", request.ContentType);
        Assert.Contains("\"clientNumber\":\"123456789\"", request.Body, StringComparison.Ordinal);
        Assert.Contains("\"dateOfBirth\":\"1997-03-20\"", request.Body, StringComparison.Ordinal);
        Assert.Contains("\"pin\":\"654321\"", request.Body, StringComparison.Ordinal);
        Assert.Equal("XMLHttpRequest", request.Headers["X-Requested-With"]);
        Assert.Equal("https://my.msd.govt.nz/login", request.Headers["Referer"]);
        Assert.Matches(@"^MyMSD/\d+\.\d+\.\d+$", request.Headers["User-Agent"]);
    }

    [Theory]
    [InlineData(400)]
    [InlineData(401)]
    [InlineData(403)]
    [InlineData(422)]
    public async Task Login_refusals_are_reported_as_a_rejected_login(int status)
    {
        var handler = new FakeHandler(_ => Reply((HttpStatusCode)status));
        using var client = NewClient(handler);

        var exception = await Assert.ThrowsAsync<MyMsdAuthException>(() => client.LoginAsync("1", "1997-03-20", "1", NoCancel));

        Assert.Contains($"rejected the login (HTTP {status})", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_rejected_login_includes_the_error_code_the_service_gave()
    {
        var handler = new FakeHandler(_ => Reply(HttpStatusCode.Unauthorized, """{ "error": { "code": "err.bad_login" } }"""));
        using var client = NewClient(handler);

        var exception = await Assert.ThrowsAsync<MyMsdAuthException>(() => client.LoginAsync("1", "1997-03-20", "1", NoCancel));

        Assert.Contains("(HTTP 401, err.bad_login)", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Login_failures_that_are_not_rejections_name_the_status()
    {
        var handler = new FakeHandler(_ => Reply(HttpStatusCode.InternalServerError));
        using var client = NewClient(handler);

        var exception = await Assert.ThrowsAsync<MyMsdApiException>(() => client.LoginAsync("1", "1997-03-20", "1", NoCancel));

        Assert.Equal("Login failed: HTTP 500 InternalServerError.", exception.Message);
    }

    [Fact]
    public async Task Too_many_requests_is_reported_as_rate_limiting()
    {
        var handler = new FakeHandler(_ => Reply(HttpStatusCode.TooManyRequests));
        using var client = NewClient(handler);

        var exception = await Assert.ThrowsAsync<MyMsdApiException>(() => client.LoginAsync("1", "1997-03-20", "1", NoCancel));

        Assert.Equal("Login was refused because MyMSD is rate limiting requests. Try again later.", exception.Message);
    }

    [Fact]
    public async Task The_error_code_is_added_to_other_failures_too()
    {
        var handler = new FakeHandler(_ => Reply(HttpStatusCode.InternalServerError, """{ "error": { "code": "err.oops" } }"""));
        using var client = NewClient(handler);

        var exception = await Assert.ThrowsAsync<MyMsdApiException>(() => client.LoginAsync("1", "1997-03-20", "1", NoCancel));

        Assert.Equal("Login failed: HTTP 500 InternalServerError (err.oops).", exception.Message);
    }

    // ---- Device verification ----------------------------------------------------------------

    [Fact]
    public async Task The_csrf_token_is_read_from_the_session_response()
    {
        var handler = new FakeHandler(_ => Reply(HttpStatusCode.OK, """{ "csrfToken": "csrf-1" }"""));
        using var client = NewClient(handler);

        var token = await client.GetCsrfTokenAsync(NoCancel);

        Assert.Equal("csrf-1", token);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("/rest/session", request.Path);
    }

    [Fact]
    public async Task A_session_response_without_a_token_gives_null()
    {
        var handler = new FakeHandler(_ => Reply(HttpStatusCode.OK, "{}"));
        using var client = NewClient(handler);

        Assert.Null(await client.GetCsrfTokenAsync(NoCancel));
    }

    [Fact]
    public async Task A_failed_session_lookup_is_an_error()
    {
        var handler = new FakeHandler(_ => Reply(HttpStatusCode.InternalServerError));
        using var client = NewClient(handler);

        var exception = await Assert.ThrowsAsync<MyMsdApiException>(() => client.GetCsrfTokenAsync(NoCancel));

        Assert.Equal("Session lookup failed: HTTP 500 InternalServerError.", exception.Message);
    }

    [Fact]
    public async Task Sending_a_code_returns_the_token_to_pass_back_with_it()
    {
        var handler = new FakeHandler(_ => Reply(HttpStatusCode.OK, """{ "token": "verify-1" }"""));
        using var client = NewClient(handler);

        var token = await client.SendDeviceCodeAsync("csrf-1", NoCancel);

        Assert.Equal("verify-1", token);
        var request = Assert.Single(handler.Requests);
        Assert.Equal("/rest/logon/verifydevice/send-code", request.Path);
        Assert.Contains("\"csrfToken\":\"csrf-1\"", request.Body, StringComparison.Ordinal);
        Assert.Contains("\"rememberDevice\":true", request.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sending_a_code_without_a_token_in_the_answer_is_an_error()
    {
        var handler = new FakeHandler(_ => Reply(HttpStatusCode.OK, "{}"));
        using var client = NewClient(handler);

        var exception = await Assert.ThrowsAsync<MyMsdApiException>(() => client.SendDeviceCodeAsync("csrf-1", NoCancel));

        Assert.Contains("did not return a verification token", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sending_a_code_that_fails_names_what_was_being_done()
    {
        var handler = new FakeHandler(_ => Reply(HttpStatusCode.ServiceUnavailable));
        using var client = NewClient(handler);

        var exception = await Assert.ThrowsAsync<MyMsdApiException>(() => client.SendDeviceCodeAsync("csrf-1", NoCancel));

        Assert.Equal("Sending the verification code failed: HTTP 503 ServiceUnavailable.", exception.Message);
        Assert.Single(handler.Requests); // only data requests are retried
    }

    [Fact]
    public async Task A_correct_code_is_accepted_and_sent_with_its_token()
    {
        var handler = new FakeHandler(_ => Reply(HttpStatusCode.OK));
        using var client = NewClient(handler);

        var accepted = await client.VerifyDeviceCodeAsync("csrf-1", "verify-1", "123456", NoCancel);

        Assert.True(accepted);
        var request = Assert.Single(handler.Requests);
        Assert.Equal("/rest/logon/verifydevice/verify-code", request.Path);
        Assert.Contains("\"code\":\"123456\"", request.Body, StringComparison.Ordinal);
        Assert.Contains("\"token\":\"verify-1\"", request.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_wrong_code_is_not_an_error_just_false()
    {
        var handler = new FakeHandler(_ => Reply(HttpStatusCode.BadRequest, """{ "error": { "code": "err.invalid_code" } }"""));
        using var client = NewClient(handler);

        Assert.False(await client.VerifyDeviceCodeAsync("csrf-1", "verify-1", "000000", NoCancel));
    }

    [Theory]
    [InlineData(400, """{ "error": { "code": "err.something_else" } }""")]
    [InlineData(400, "{}")]
    [InlineData(500, "{}")]
    public async Task Any_other_failure_while_verifying_is_an_error(int status, string body)
    {
        var handler = new FakeHandler(_ => Reply((HttpStatusCode)status, body));
        using var client = NewClient(handler);

        await Assert.ThrowsAsync<MyMsdApiException>(() => client.VerifyDeviceCodeAsync("csrf-1", "verify-1", "123456", NoCancel));
    }

    // ---- Data requests ----------------------------------------------------------------------

    [Fact]
    public async Task Data_requests_use_the_leaner_headers_and_return_the_json()
    {
        var handler = new FakeHandler(_ => Reply(HttpStatusCode.OK, """{ "trafficLightStatus": "GREEN" }"""));
        using var client = NewClient(handler);

        var json = await client.GetDataAsync("/rest/client", NoCancel);

        Assert.Equal("GREEN", SafeJson.AsString(SafeJson.Property(json, "trafficLightStatus")));
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("/rest/client", request.Path);
        Assert.Equal("application/json, text/plain, */*", request.Headers["Accept"]);
        Assert.Equal("https://my.msd.govt.nz/", request.Headers["Referer"]);
        Assert.False(request.Headers.ContainsKey("X-Requested-With"));
    }

    [Fact]
    public async Task A_403_means_the_device_needs_verifying()
    {
        var handler = new FakeHandler(_ => Reply(HttpStatusCode.Forbidden));
        using var client = NewClient(handler);

        await Assert.ThrowsAsync<DeviceNotVerifiedException>(() => client.GetDataAsync("/rest/client", NoCancel));
    }

    [Fact]
    public async Task A_401_means_the_session_is_not_signed_in()
    {
        var handler = new FakeHandler(_ => Reply(HttpStatusCode.Unauthorized));
        using var client = NewClient(handler);

        var exception = await Assert.ThrowsAsync<MyMsdAuthException>(() => client.GetDataAsync("/rest/client", NoCancel));

        Assert.Contains("HTTP 401", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Other_failures_name_the_path_that_failed()
    {
        var handler = new FakeHandler(_ => Reply(HttpStatusCode.NotFound));
        using var client = NewClient(handler);

        var exception = await Assert.ThrowsAsync<MyMsdApiException>(() => client.GetDataAsync("/rest/missing", NoCancel));

        Assert.Equal("Request to /rest/missing failed: HTTP 404 NotFound.", exception.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("<html>maintenance</html>")]
    public async Task A_success_that_is_not_json_is_an_error(string body)
    {
        var handler = new FakeHandler(_ => Reply(HttpStatusCode.OK, body));
        using var client = NewClient(handler);

        var exception = await Assert.ThrowsAsync<MyMsdApiException>(() => client.GetDataAsync("/rest/client", NoCancel));

        Assert.Contains("not JSON for /rest/client", exception.Message, StringComparison.Ordinal);
    }

    // ---- Retries ----------------------------------------------------------------------------

    [Fact]
    public async Task Server_errors_are_retried_with_a_growing_wait_and_then_succeed()
    {
        var attempts = 0;
        var handler = new FakeHandler(_ => ++attempts < 3 ? Reply(HttpStatusCode.ServiceUnavailable) : Reply(HttpStatusCode.OK, """{ "ok": true }"""));
        var delays = new List<TimeSpan>();
        var logger = new ListLogger<MyMsdClient>();
        using var client = NewClient(handler, delays: delays, logger: logger);

        var json = await client.GetDataAsync("/rest/client", NoCancel);

        Assert.NotNull(json);
        Assert.Equal(3, handler.Requests.Count);
        TimeSpan[] expectedWaits = [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4)];
        Assert.Equal(expectedWaits, delays);
        Assert.Contains(logger.Entries, entry => entry.Level == LogLevel.Warning
            && entry.Message == "GET /rest/client returned HTTP 503; retrying (attempt 2 of 3).");
    }

    [Fact]
    public async Task A_server_error_that_never_clears_gives_up_after_three_attempts()
    {
        var handler = new FakeHandler(_ => Reply(HttpStatusCode.InternalServerError));
        var delays = new List<TimeSpan>();
        using var client = NewClient(handler, delays: delays);

        var exception = await Assert.ThrowsAsync<MyMsdApiException>(() => client.GetDataAsync("/rest/client", NoCancel));

        Assert.Equal("Request to /rest/client failed: HTTP 500 InternalServerError.", exception.Message);
        Assert.Equal(3, handler.Requests.Count);
        Assert.Equal(2, delays.Count);
    }

    [Fact]
    public async Task A_network_error_is_retried()
    {
        var attempts = 0;
        var handler = new FakeHandler(_ =>
            ++attempts == 1 ? throw new HttpRequestException("connection dropped") : Reply(HttpStatusCode.OK));
        var delays = new List<TimeSpan>();
        using var client = NewClient(handler, delays: delays);

        var json = await client.GetDataAsync("/rest/client", NoCancel);

        Assert.NotNull(json);
        Assert.Equal(TimeSpan.FromSeconds(2), Assert.Single(delays));
    }

    [Fact]
    public async Task A_network_error_that_never_clears_is_passed_on()
    {
        var handler = new FakeHandler(_ => throw new HttpRequestException("no route"));
        using var client = NewClient(handler);

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() => client.GetDataAsync("/rest/client", NoCancel));

        Assert.Equal("no route", exception.Message);
    }

    [Fact]
    public async Task A_timeout_is_retried_and_then_passed_on()
    {
        var handler = new FakeHandler(_ => throw new TaskCanceledException("timed out"));
        var delays = new List<TimeSpan>();
        using var client = NewClient(handler, delays: delays);

        await Assert.ThrowsAsync<TaskCanceledException>(() => client.GetDataAsync("/rest/client", NoCancel));

        Assert.Equal(2, delays.Count);
    }

    [Fact]
    public async Task A_cancelled_request_is_not_retried()
    {
        var handler = new FakeHandler(_ => Reply(HttpStatusCode.OK));
        var delays = new List<TimeSpan>();
        using var client = NewClient(handler, delays: delays);
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetDataAsync("/rest/client", cancelled.Token));

        Assert.Empty(delays);
    }

    // ---- Cookie and logging -----------------------------------------------------------------

    [Fact]
    public void The_saved_device_cookie_is_the_one_the_client_starts_with()
    {
        using var withCookie = NewClient(new FakeHandler(_ => Reply(HttpStatusCode.OK)), cookie: "saved-cookie");
        using var withoutCookie = NewClient(new FakeHandler(_ => Reply(HttpStatusCode.OK)));

        Assert.Equal("saved-cookie", withCookie.VerifiedDeviceCookie);
        Assert.Null(withoutCookie.VerifiedDeviceCookie);
    }

    [Fact]
    public void A_cookie_the_server_sets_later_is_picked_up()
    {
        var cookieJar = new System.Net.CookieContainer();
        using var client = new MyMsdClient(
            null,
            NullLogger<MyMsdClient>.Instance,
            new FakeHandler(_ => Reply(HttpStatusCode.OK)),
            (_, _) => Task.CompletedTask,
            cookieJar);

        cookieJar.Add(Home, new Cookie("verifiedDeviceCookie", "rotated", "/", Home.Host));

        Assert.Equal("rotated", client.VerifiedDeviceCookie);
    }

    [Fact]
    public async Task Requests_are_logged_without_the_details_that_were_sent()
    {
        var handler = new FakeHandler(_ => Reply(HttpStatusCode.OK, """{ "secret": "body-text" }"""));
        var logger = new ListLogger<MyMsdClient>();
        using var client = NewClient(handler, logger: logger);

        await client.LoginAsync("123456789", "1997-03-20", "654321", NoCancel);

        Assert.Contains(logger.Entries, entry => entry.Level == LogLevel.Debug && entry.Message.StartsWith("POST /session/login/pin -> 200 in ", StringComparison.Ordinal));
        Assert.Contains(logger.Entries, entry => entry.Level == LogLevel.Information && entry.Message == "Signed in.");
        Assert.All(logger.Entries, entry =>
        {
            Assert.DoesNotContain("654321", entry.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("123456789", entry.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("1997-03-20", entry.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("body-text", entry.Message, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task A_failed_request_is_logged_at_debug_level()
    {
        var handler = new FakeHandler(_ => throw new HttpRequestException("no route"));
        var logger = new ListLogger<MyMsdClient>();
        using var client = NewClient(handler, logger: logger);

        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetCsrfTokenAsync(NoCancel));

        Assert.Contains(logger.Entries, entry => entry.Level == LogLevel.Debug && entry.Message.StartsWith("GET /rest/session failed after ", StringComparison.Ordinal));
    }
}
