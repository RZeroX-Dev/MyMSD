using System.Text.Json;
using Microsoft.Extensions.Logging;
using MyMSD.Cli;
using MyMSD.Domain;
using MyMSD.Infrastructure;
using MyMSD.Services;
using MyMSD.Storage;

namespace MyMSD;

/// <param name="options">The command-line options.</param>
/// <param name="logger">Where this class logs.</param>
/// <param name="loggerFactory">Used to make the logger for each <see cref="MyMsdClient"/>.</param>
/// <param name="files">Where the settings, device and snapshot files are. Normally null (the real data folder); tests pass a temporary one.</param>
/// <param name="clientFactory">
/// Makes the client for one login session, given the saved device cookie. Normally null (a real
/// client); tests pass one that talks to a fake server.
/// </param>
internal sealed class App(
    Options options,
    ILogger<App> logger,
    ILoggerFactory loggerFactory,
    AppFiles? files = null,
    Func<string?, MyMsdClient>? clientFactory = null)
{
    private const int MaxCodeAttempts = 3;
    private const int MaxResends = 2;

    private readonly AppFiles _files = files ?? AppFiles.Default;

    private readonly Func<string?, MyMsdClient> _createClient =
        clientFactory ?? (cookie => new MyMsdClient(cookie, loggerFactory.CreateLogger<MyMsdClient>()));

    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await RunCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("Run cancelled by the user.");
            Ui.Warn("Cancelled.");
            return ExitCodes.Cancelled;
        }
        catch (UserCancelledException ex)
        {
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Run cancelled: {Reason}", ex.Message);
            }

            Ui.Warn(ex.Message);
            return ExitCodes.Cancelled;
        }
        catch (ConfigException ex)
        {
            logger.LogWarning(ex, "Configuration problem.");
            Ui.Error(ex.Message);
            return ExitCodes.Config;
        }
        catch (MyMsdAuthException ex)
        {
            logger.LogWarning(ex, "MyMSD authentication failed.");
            Ui.Error(ex.Message);
            return ExitCodes.AuthFailed;
        }
        catch (DeviceNotVerifiedException ex)
        {
            logger.LogWarning(ex, "Device verification is required.");
            Ui.Error(ex.Message);
            return ExitCodes.VerificationRequired;
        }
        catch (MyMsdException ex)
        {
            logger.LogError(ex, "MyMSD operation failed.");
            Ui.Error(ex.Message);
            return ExitCodes.ServiceError;
        }
        catch (OperationCanceledException ex)
        {
            logger.LogError(ex, "The request to MyMSD timed out.");
            Ui.Error("The request to MyMSD timed out. Try again in a moment.");
            return ExitCodes.ServiceError;
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Network request failed.");
            Ui.Error($"Network problem: {ex.Message}");
            return ExitCodes.ServiceError;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogError(ex, "File operation failed.");
            Ui.Error($"File problem: {ex.Message}");
            return ExitCodes.Config;
        }
        catch (Exception ex)
        {
            Ui.Error($"Unexpected error: {ex.Message}");
            logger.LogError(ex, "Unexpected application error.");
            if (options.Verbose)
            {
                Ui.Error(ex.ToString());
            }
            else
            {
                Ui.Status($"Details were written to {_files.LogDir}");
            }

            return ExitCodes.Error;
        }
    }

    private async Task<int> RunCoreAsync(CancellationToken cancellationToken)
    {
        var settingsStore = new SettingsStore(_files.Settings);
        var deviceStore = new DeviceStore(_files.Device);
        var snapshotStore = new SnapshotStore(_files.LastSnapshot);

        if (options.Reset)
        {
            deviceStore.Clear();
            snapshotStore.Delete();
            Ui.Success("Forgot the verified device and the saved snapshot. Your settings were kept.");
            return ExitCodes.Ok;
        }

        var settings = settingsStore.Load();

        if (options.Setup || settings is null || !settings.IsComplete)
        {
            if (!Ui.CanPrompt)
            {
                Ui.Error("MyMSD is not set up yet, or a setting is missing or invalid. Run `MyMSD --setup` in a terminal first.");
                return ExitCodes.Config;
            }

            var previousClientNumber = settings?.ClientNumber ?? "";
            settings = Wizard.Run(settings ?? new Settings());
            settingsStore.Save(settings);
            Ui.Success($"Saved settings to {_files.Settings}");

            if (previousClientNumber.Length > 0 && previousClientNumber != settings.ClientNumber)
            {
                // The saved device and snapshot belong to a different account.
                deviceStore.Clear();
                snapshotStore.Delete();
            }
        }

        // Settings hold the date of birth as typed (20/03/1997); MyMSD wants 1997-03-20.
        if (!BirthDate.TryNormalize(settings.DateOfBirth, out var dateOfBirth))
        {
            throw new ConfigException(
                "The date of birth in your settings isn't a valid date. Use day/month/year, for example 20/03/1997. Run `MyMSD --setup` to change it.");
        }

        // If the PIN isn't saved, ask for it now (before any spinner is running).
        var pin = settings.Pin;
        if (pin.Length == 0)
        {
            if (!Ui.CanPrompt)
            {
                Ui.Error("Your PIN isn't saved and MyMSD can't ask for it here. Run MyMSD in a terminal, or run `MyMSD --setup` to save your PIN.");
                return ExitCodes.Config;
            }

            pin = Ui.ReadSecret("PIN");
            if (pin.Length == 0)
            {
                throw new UserCancelledException("No PIN entered.");
            }
        }

        var snapshot = await FetchSnapshotAsync(settings, dateOfBirth, pin, deviceStore, cancellationToken).ConfigureAwait(false);
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("Loaded {BenefitCount} benefit(s) and {AppointmentCount} appointment(s).", snapshot.Benefits.Count, snapshot.Appointments.Count);
        }

        var previousSnapshot = snapshotStore.Load();
        var changes = ChangeDetector.Diff(previousSnapshot, snapshot);
        if (previousSnapshot is null)
        {
            logger.LogInformation("No earlier snapshot, so this run is the baseline.");
        }
        else
        {
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("{ChangeCount} change(s) since the last run.", changes.Count);
                foreach (var change in changes)
                {
                    // Summary only: the detail text can contain amounts and appointment information.
                    logger.LogInformation("Change: {ChangeSummary}", change.Summary);
                }
            }
        }

        Output(snapshot, changes);

        snapshotStore.Save(snapshot);

        return ExitCodes.Ok;
    }

    private void Output(Snapshot snapshot, IReadOnlyList<Change> changes)
    {
        if (options.Json)
        {
            Console.Out.WriteLine(JsonSerializer.Serialize(new { snapshot, changes }, JsonOptions.Pretty));
        }
        else
        {
            ConsoleReport.Print(snapshot, changes);
        }
    }

    /// <summary>
    /// Logs in, verifies the device if needed, and loads everything. If a saved device cookie turns
    /// out to be expired (403), it is discarded and - when a person is at the keyboard - verification
    /// is done once more. Never loops more than once.
    /// </summary>
    private async Task<Snapshot> FetchSnapshotAsync(
        Settings settings, string dateOfBirth, string pin, DeviceStore deviceStore, CancellationToken cancellationToken)
    {
        var deviceCookie = deviceStore.Load();

        while (true)
        {
            var usedSavedCookie = !string.IsNullOrEmpty(deviceCookie);
            using var client = _createClient(deviceCookie);

            var csrfToken = await Ui.WorkAsync("Signing in", async () =>
            {
                await client.LoginAsync(settings.ClientNumber, dateOfBirth, pin, cancellationToken).ConfigureAwait(false);
                return await client.GetCsrfTokenAsync(cancellationToken).ConfigureAwait(false);
            }).ConfigureAwait(false);

            if (!usedSavedCookie)
            {
                if (!Ui.CanPrompt)
                {
                    throw new DeviceNotVerifiedException();
                }

                if (string.IsNullOrEmpty(csrfToken))
                {
                    throw new MyMsdApiException("Could not read the CSRF token from the session response. The website may have changed.");
                }

                await VerifyDeviceAsync(client, csrfToken, cancellationToken).ConfigureAwait(false);

                var issuedCookie = client.VerifiedDeviceCookie;
                if (!string.IsNullOrEmpty(issuedCookie))
                {
                    deviceStore.Save(issuedCookie);
                    deviceCookie = issuedCookie;
                }
                else
                {
                    Ui.Warn("MyMSD did not issue a device cookie, so you will be asked for a code again next time.");
                }
            }

            try
            {
                var snapshot = await Ui.WorkAsync("Loading your details", () => LoadSnapshotAsync(client, cancellationToken)).ConfigureAwait(false);

                // The server may rotate the cookie; keep the newest one.
                var latestCookie = client.VerifiedDeviceCookie;
                if (!string.IsNullOrEmpty(latestCookie) && latestCookie != deviceCookie)
                {
                    deviceStore.Save(latestCookie);
                }

                return snapshot;
            }
            catch (DeviceNotVerifiedException) when (usedSavedCookie && Ui.CanPrompt)
            {
                Ui.Warn("The saved device verification has expired. Verifying again.");
                deviceStore.Clear();
                deviceCookie = null;
            }
        }
    }

    private static async Task<Snapshot> LoadSnapshotAsync(MyMsdClient client, CancellationToken cancellationToken)
    {
        var clientDetailsTask = client.GetDataAsync("/rest/client", cancellationToken);
        var appointmentsTask = client.GetDataAsync("/rest/appointments", cancellationToken);
        var benefitsTask = client.GetDataAsync("/rest/benefits/summary", cancellationToken);
        await Task.WhenAll(clientDetailsTask, appointmentsTask, benefitsTask).ConfigureAwait(false);

        return SnapshotParser.Parse(
            await clientDetailsTask.ConfigureAwait(false),
            await appointmentsTask.ConfigureAwait(false),
            await benefitsTask.ConfigureAwait(false),
            DateTimeOffset.UtcNow);
    }

    private static async Task VerifyDeviceAsync(MyMsdClient client, string csrfToken, CancellationToken cancellationToken)
    {
        var verificationToken = await Ui.WorkAsync("Requesting a verification code", () => client.SendDeviceCodeAsync(csrfToken, cancellationToken)).ConfigureAwait(false);
        Ui.Info("A verification code has been sent to your registered device.");

        var wrongCodes = 0;
        var resends = 0;
        while (wrongCodes < MaxCodeAttempts)
        {
            var enteredCode = Ui.Prompt("Enter the verification code (r = resend, blank = cancel)");
            if (enteredCode.Length == 0)
            {
                throw new UserCancelledException("Verification cancelled.");
            }

            if (enteredCode.Equals("r", StringComparison.OrdinalIgnoreCase))
            {
                if (resends >= MaxResends)
                {
                    Ui.Warn($"You have already asked for a new code {MaxResends} times. Enter the latest code or press Enter to cancel.");
                    continue;
                }

                resends++;
                verificationToken = await Ui.WorkAsync("Requesting a new code", () => client.SendDeviceCodeAsync(csrfToken, cancellationToken)).ConfigureAwait(false);
                Ui.Info("A new code has been sent.");
                continue;
            }

            var codeAccepted = await Ui.WorkAsync("Checking the code", () => client.VerifyDeviceCodeAsync(csrfToken, verificationToken, enteredCode, cancellationToken)).ConfigureAwait(false);
            if (codeAccepted)
            {
                Ui.Success("This device is now verified.");
                return;
            }

            wrongCodes++;
            Ui.Warn($"That code was not accepted ({MaxCodeAttempts - wrongCodes} attempt(s) left).");
        }

        throw new MyMsdAuthException("Too many wrong verification codes. Wait a few minutes and try again.");
    }
}
