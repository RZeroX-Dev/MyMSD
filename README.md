# MyMSD

A small console tool that signs in to **your own** MyMSD account and shows your benefit payments, appointments and traffic-light status. It tells you what changed since the last time you ran it, and writes a log file so you can see what happened.

## Quick start

```
dotnet run --project MyMSD -- --setup
```

Setup asks for your client number, date of birth and whether to save your PIN (the default is No). Your PIN appears as bullets while you type it. Setup then signs in and asks for the verification code that MyMSD sends you. After that, just run `MyMSD` to see where things stand.

## What it looks like

Progress shows as a spinner that turns into a tick, and the result is laid out in boxed sections (colours are not shown here):

```
✓ Signing in
✓ Loading your details

╭────────────────────────────────────────────────────────────────╮
│ MyMSD  ·  Summary                                              │
│ Checked Tue 24 Nov 2026, 8:51 pm                               │
╰────────────────────────────────────────────────────────────────╯

╭─ What changed ─────────────────────────────────────────────────╮
│ ▲ Example benefit: next payment is now Thu 4 Dec 2026 (was Thu │
│   27 Nov 2026)                                                 │
╰────────────────────────────────────────────────────────────────╯

╭─ Benefits ─────────────────────────────────────────────────────╮
│ Example benefit                                                │
│   Amount        $123.45                                        │
│   Next payment  Thu 4 Dec 2026 · In 10 days                    │
╰────────────────────────────────────────────────────────────────╯

╭─ Appointments ─────────────────────────────────────────────────╮
│ Example topic                                                  │
│   When          Tue 1 Dec 2026, 11:30 am - 12:00 pm · In 7 days│
│   With          N/A                                            │
│   Where         Example Community Link                         │
│   Address       Example Street, Example City                   │
│   ID            123                                            │
╰────────────────────────────────────────────────────────────────╯

● Traffic light  GREEN
```

Anything the service doesn't give is shown as `N/A`.

**Colour.** The program only colours specific parts: the `MyMSD` heading, benefit and appointment names and the box borders (cyan), amounts (green), "What changed" markers and a payment or appointment that is **Today** or **Tomorrow** (yellow or green), the traffic light (its own colour) and errors (red). Everything else, including the "Checked ..." line, has no colour set, so it uses your terminal's normal text colour. No text is greyed out. PIN entry shows a bullet per character. It uses only the built-in console colours, so it works in any terminal on Windows, Linux and macOS. When output is redirected, `TERM=dumb`, or you pass `--plain`, it falls back to plain ASCII with no colour or spinner. Setting `NO_COLOR` turns off colour only; the boxes and spinner stay.

## Commands

| Option | What it does |
|---|---|
| `--setup` | Enter or change your details, then verify this device |
| `--reset` | Forget the verified device and the saved snapshot (settings are kept) |
| `--json` | Print `{ snapshot, changes }` as JSON on stdout. Prompts and messages go to stderr |
| `--verbose` | Also print raw server responses (they contain personal data) and write debug detail to the log |
| `--plain` | No colour, boxes or spinner (also automatic when output is redirected) |
| `--pause` / `--no-pause` | Force or suppress "Press any key to exit". On Windows it waits at the end by default (so a double-clicked window stays open), unless output is redirected. On Linux and macOS it never waits by default |

Exit codes: `0` ok, `2` not set up or settings unreadable, `3` device needs verifying, `4` network or service problem, `5` login or code rejected, `64` bad arguments, `130` cancelled.

## Change detection and the snapshot

After every successful run the tool saves what it saw (your benefits, appointments and traffic light) to `last-snapshot.json`. That file is the **snapshot**. On the next run the new result is compared with it, and the differences are shown in the **What changed** box. Without a snapshot there would be nothing to compare against.

You are told when:

- a benefit's **next payment date** or **amount** changes (the date moves forward after each payment, so expect that after every pay day),
- a benefit appears or disappears,
- an appointment is **added, moved (date, end time or place) or removed** (appointments that have simply happened are ignored),
- the **traffic-light status** changes.

The first run only records a baseline and reports nothing. `--reset` deletes the snapshot, so the next run is a baseline again. The snapshot is stored only on your computer and is never sent anywhere.

## Logging

Each run writes to a daily log file in the `logs` folder inside the data folder (see [Where things are stored](#where-things-are-stored)) using Serilog. Log files use the `mymsd-yyyyMMdd.log` naming pattern and the 14 most recent daily files are retained. The application uses Microsoft `ILogger<T>` interfaces, with Serilog providing the file sink.

```
2026-11-24 20:51:03.412 +13:00 [INF] MyMSD 1.2.0 starting.
2026-11-24 20:51:04.100 +13:00 [INF] Signed in.
2026-11-24 20:51:05.002 +13:00 [INF] Loaded 1 benefit(s) and 1 appointment(s).
2026-11-24 20:51:05.003 +13:00 [INF] 1 change(s) since the last run.
2026-11-24 20:51:05.003 +13:00 [INF] Change: Next payment date updated
2026-11-24 20:51:05.120 +13:00 [INF] Finished with exit code 0 in 2144 ms.
```

- It records key application events, errors with stack traces, HTTP status and timing, and a generic description of each change such as "Payment amount changed".
- It never records your PIN, date of birth, client number, cookies, verification codes, CSRF token, response bodies, or the amounts, names and dates in the report.
- Normal runs log at Information level. `--verbose` also logs Debug detail (every request's method, path, status and time).
- Logging is provided by Serilog through Microsoft.Extensions.Logging. Do not log PINs, dates of birth, client numbers, cookies, CSRF tokens, or raw response bodies.

## Where things are stored

Everything is in one folder in your local (non-roaming) profile, so it does not follow you between PCs:

| System | Folder |
|---|---|
| Windows | `%LOCALAPPDATA%\MyMSD` |
| Linux and macOS | `~/.local/share/MyMSD` (or `$XDG_DATA_HOME/MyMSD` if that is set) |

**Nothing is encrypted.** The files rely on your account's normal file permissions (on Linux and macOS the app also limits them to your user), so anything running as you, including malware, can read them.

| File | Contents |
|---|---|
| `settings.json` | client number, date of birth, PIN (if you chose to save it), options. Plain, hand-editable JSON |
| `device.json` | the "verified device" cookie, as JSON. It lets you skip the code, so treat it like a password |
| `last-snapshot.json` | the last result (amounts, dates, appointments) for change detection |
| `logs` folder | the daily log files described above |

**Your PIN is not saved by default.** `--setup` asks "Save your PIN on this computer?" and the default answer is No, so you'll be asked for it each run. Answer Yes (or set `"rememberPin": true`) if you would rather not type it each time, or if you run MyMSD unattended, for example from Task Scheduler or cron, where it can't ask you. With the PIN saved, runs need no typing at all, because the saved device cookie already skips the verification code. The trade-off is that the PIN sits on disk in plain text. The device cookie is saved either way, so if the PIN is not saved, someone with your files could skip the code step but would still need your PIN.

If you ever think the files were exposed, change your PIN on MyMSD, then run `MyMSD --reset`.

## Settings

`settings.json` looks like this:

```json
{
  "clientNumber": "121212121",
  "dateOfBirth": "20/03/1997",
  "pin": "1234",
  "rememberPin": true
}
```

This example is for someone who chose to save their PIN. By default `rememberPin` is `false` and `pin` is empty. A file that doesn't contain `rememberPin` is treated as `false`, so any `pin` in it is ignored.

Type the date of birth as day/month/year, the way you do on the MyMSD login page. It is sent to MyMSD as `1997-03-20`. Dashes, dots, `20 Mar 1997` and `1997-03-20` are also accepted. Slash dates are always read day-first.

## Things to know

- The endpoints are undocumented (they are what the MyMSD website calls) and could change without notice. Check the MyMSD terms of use for automated access, and keep polling gentle. Repeated wrong PINs can lock the account.
- The label for each benefit comes from the first of `benefitName`, `name`, `benefitType`, `type`, `description`, `displayName`, `title` that exists; otherwise it shows "Benefit 1", "Benefit 2". Run once with `--verbose` and add the right field name to `BenefitLabelKeys` in `SnapshotParser.cs` if needed.
- Appointments use the `endDate` the service provides for the time range, and the location's address is shown on its own row. When no person is named for an appointment, "With" shows `N/A`.
- Dates are always shown in New Zealand time and formatted for en-NZ, whatever the machine's own settings are. On Linux and macOS that relies on the system time zone data (`tzdata`) and the ICU library. Normal desktops and servers have both; a minimal container may need `tzdata` and `libicu` installed, otherwise times fall back to UTC and dates use a generic format.

## Dependencies

The application uses the following NuGet packages:

- **Serilog** for structured logging.
- **Serilog.Extensions.Logging** to integrate Serilog with Microsoft's `ILogger<T>` abstraction.
- **Serilog.Sinks.File** to write daily rolling log files.

The test project uses xUnit v3 (`xunit.v3`) and `Microsoft.NET.Test.Sdk` for unit testing, and `Microsoft.Testing.Extensions.CodeCoverage` for code coverage.

## First build

Needs the .NET 10 SDK. The same steps work on Windows, Linux and macOS.

```
dotnet restore
dotnet build
dotnet test
dotnet publish MyMSD -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
dotnet publish MyMSD -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true
dotnet publish MyMSD -c Release -r osx-arm64 --self-contained true -p:PublishSingleFile=true
```

Use the `-r` value for the system you are building for: `win-x64`, `linux-x64`, `osx-arm64` (Apple silicon Macs) or `osx-x64` (Intel Macs). The published program includes the .NET runtime, so nothing needs to be installed to run it (the downloads on the Releases page are built this way). Use `--self-contained false` instead for a much smaller file that needs the .NET 10 runtime installed.

## Code coverage

```
dotnet test --coverage --coverage-output-format cobertura
```

This writes a `*.cobertura.xml` file in a `TestResults` folder. To turn it into a readable HTML report:

```
dotnet tool install --global dotnet-reportgenerator-globaltool
reportgenerator -reports:"**/*.cobertura.xml" -targetdir:coverage-report -assemblyfilters:+MyMSD
```

Then open `coverage-report/index.html`.

## Continuous integration and releases

- `.github/workflows/ci.yml` builds and tests on Windows, Linux and macOS for every push to `master` and every pull request.
- `.github/workflows/release.yml` makes a release when you push a tag that starts with `v`. It builds and tests on Windows, Linux and macOS, publishes MyMSD for `win-x64`, `linux-x64`, `osx-arm64` and `osx-x64`, and creates a GitHub release with those downloads. GitHub writes the release notes from the merged pull requests. A tag with a dash in it, like `v1.2.0-rc.1`, is marked as a pre-release.

To make a release, first merge everything you want in it to `master`, then update your local copy and tag it:

```
git switch master
git pull
git tag v1.2.0
git push origin v1.2.0
```

Pulling first matters: a tag points at the commit you are on when you create it. The published programs take their version from the tag, so `v1.2.0` gives `1.2.0`. Also change `<Version>` in `MyMSD/MyMSD.csproj` to the same number, so builds you make yourself report it too.
