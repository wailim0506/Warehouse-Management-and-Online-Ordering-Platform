# Testing

The application remains a Windows Forms application targeting .NET Framework 4.7.2. Install Visual Studio or Build Tools with the .NET desktop build tools and the 4.7.2 targeting pack.

From PowerShell at the repository root:

```powershell
.\scripts\test.ps1 -Configuration Release
.\scripts\test.ps1 -Configuration Debug
```

The script restores packages, builds the solution, executes xUnit, and checks the generated TRX report. Test failures, failed stages, and zero discovered tests produce an error. Reports are saved in dated directories under `TestResults` by default.

To check compiler warnings as errors, run this in Visual Studio Developer PowerShell, changing the configuration as needed:

```powershell
MSBuild.exe .\LMCIS-1DG4.sln /t:Rebuild /m /p:Configuration=Release /p:TreatWarningsAsErrors=true
```

Ordinary controller and form tests use recording adapters and do not connect to MySQL. WinForms tests run on STA threads with bounded waits and cover offline login loading, background authentication, retry/disposal, catalog rendering, image ownership, and developer account panel behavior. Developer account store tests cover per-role persistence, protected storage, settings fallback, corruption handling, and developer-mode gating. Report export tests render the shipped RDLC using the preview's DataTable without another database query, check the PDF signature and Excel/Word package entries, and reject export without a preview. Configuration tests supply settings and environment readers directly; they do not mutate process environment variables. Developer-login and feedback tests cover configuration gating, authenticated customer identity, order ownership, and database ownership. Logging tests use isolated application domains and temporary directories. See [performance.md](performance.md) for the data-driven scenarios and aggregate timing workflow.

## Database integration tests

Database integration tests are skipped unless `WAREHOUSE_TEST_CONNECTION_STRING` is set. They cover adapter commit/rollback and command paths, nested-transaction rejection, simultaneous shipping requests, simultaneous order additions, replayed restocks, rollback after injected shipping/restock failures, and the joined catalog query. Stock-return tests check immediate task completion, failed updates, and read errors. The report query is checked for all seven fields and their values required by the RDLC. Avatar tests verify generated resource IDs, customer assignment, and copied-file cleanup after rollback. Registration tests check committed rows from another connection and inject account/address failures, with and without an avatar. Feedback allocation is checked against a sequence containing gaps.

Start a disposable MySQL/MariaDB development instance. See [configuration.md](configuration.md) to create `docker/.env` with your own password. For the existing Compose setup, run this from a WSL shell at the repository root, keeping the WSL session open while the Windows tests run:

```bash
docker compose --env-file docker/.env -f docker/Docker-compose.yml up -d
```

Set the connection string in the Windows PowerShell session running the tests. Supply the password chosen in `docker/.env`; adjust the port and account for your instance:

```powershell
$env:WAREHOUSE_TEST_CONNECTION_STRING = 'Server=127.0.0.1;Port=3306;User ID=root;Password=YOUR_PASSWORD;SslMode=None'
try {
    .\scripts\test.ps1 -Configuration Release
} finally {
    Remove-Item Env:WAREHOUSE_TEST_CONNECTION_STRING
}
```

The supplied account needs privileges to create/drop databases and create triggers. Each test creates an isolated schema named `warehouse_test_<guid>`, `catalog_test_<guid>`, or `warehouse_registration_<guid>`, then removes it. The database named in the connection string is never selected or modified. The test fixtures impose short connection/command timeouts and disable pooling so their connections close before schema cleanup.

The inventory fixture includes the columns and keys used by the tested operations; it does not replace validation of the complete seed, schema relationships, or interactive application workflows.

The [demo dataset](demo-data.md) also supplies fresh `DataTable` snapshots for recording adapters. Demo seeder integration tests create isolated `warehouse_demo_test_<guid>` databases from the full schema. They check normal account authentication, sample relationships, repeated initialization, refusal to change unrelated databases, and cleanup after a failed initialization.

## Verified results

On 2026-10-23, the demo-data refinement passed all 218 tests in both Debug and Release with no skips, including 26 live MariaDB tests. Clean rebuilds with `TreatWarningsAsErrors=true` passed in both configurations. The complete demo schema was checked through normal authentication and home/profile queries for all eight roles, catalog queries, courier lists/details, rerun preservation, refusal of unmarked or unsupported databases, and cleanup after both schema and seed-insert failures. The insert-failure check also supplied an existing database in the connection string and verified its sentinel record remained intact. Offline tests exercise the same fixtures through recording adapters and reject nested JSON cells. The console launcher restored packages, built, previewed fixtures, and initialized `warehouse_demo` with 89 synthetic rows; a repeat invocation preserved the data. Before/after checksums matched for the existing customer, staff, product, spare-part, and order tables. The existing app configuration remained unchanged. Full interactive business workflows were not repeated.

On 2026-10-23, the developer diagnostics refinement passed all 177 tests in both Debug and Release with no skips, including 21 live MariaDB tests. Clean rebuilds with `TreatWarningsAsErrors=true` passed in both configurations. New checks cover encrypted shortcut storage and setup, preserving remembered credentials, background/single-flight database diagnostics, closing tools during a check, filtered recent logs, and safe UI error notices. A separate Windows executable verified real console allocation, buffered and new log output, hide/show, file logging while hidden, and the live database check through the rendered Dev Tools window. The logging layout was inspected at default and minimum window sizes. Trace output is captured in both builds; `Debug.WriteLine` calls are captured when compiled into the caller. Full business workflows were not repeated.

On 2026-10-23, the compiler-warning cleanup resolved 104 C# compiler warnings and one xUnit assertion-order warning without suppressing diagnostics. Clean Debug and Release rebuilds with `TreatWarningsAsErrors=true` each reported zero warnings and zero errors. `scripts/test.ps1` restored, built, and passed all 143 tests in each configuration with no skips; twenty tests per run used live MariaDB in WSL Docker. New checks cover the stock-return task behavior, all seven report fields, actual PDF/Excel/Word output, exporting the preview without another query, and rejecting export without a preview. The existing database and desktop app were not restarted, and full interactive desktop workflows were not repeated during this cleanup.

On 2026-10-23, the hardcoding and repeated-logic refinement restored and built Debug and Release, then passed all 135 tests in each configuration with no skips. Sixteen tests in each run used live MariaDB in WSL Docker. Registration/avatar rollback, borrowed database lifetimes, API-key placeholder rejection, and sparse feedback IDs have regression coverage. Compose configuration validation covered a missing-password failure, matching service credentials, custom ports, and localhost binding without restarting the existing database. The optional local configuration file was checked through an actual build and .NET configuration read, both present and absent. The wiki build generated 20 pages. The verified Release app was launched with per-process database settings; Windows UI Automation confirmed its login window, enabled login control, user-ID label, and responsiveness.

Feedback IDs use the highest valid current-year suffix, preserving the seven-character schema and rejecting exhaustion. Simultaneous feedback submissions can still select the same next ID. Customer registration retains the legacy count-based ID lookup, which can collide after deletion or during concurrent registration; failed transactions leave no partial account. These allocators need a separate schema-backed concurrency design. Existing profile-avatar removal behavior and full interactive workflows were not changed or exhaustively tested by this refinement.

On 2026-10-23, the performance refinement restored and built both Debug and Release, then passed all 81 tests in each configuration with no skipped tests. Nine tests in each run exercised live MariaDB using Docker in WSL, including the new catalog join. The performance-summary script was also checked with single/zero-valued measurements, multiple row-count groups, percentile examples, and an empty input; its normal path ran under Windows PowerShell 5.1 as well as PowerShell 7.

The Release executable was launched and its login window, enabled login action, user-ID label, and UI responsiveness were verified through Windows UI Automation. Full interactive desktop workflows were not exercised during that pass. Compiler warnings retained by that baseline are addressed by the subsequent warning cleanup. VM workflow changes are outside this refinement's scope.

The preceding SQL-hardening baseline passed all 50 tests in both configurations, including eight integration tests on MariaDB 10.5.29 and separately MariaDB 11.4.5. That baseline also verified the Compose seed with 33 tables, phpMyAdmin HTTP 200, and a 20-page wiki build; those checks were not repeated by this performance-only refinement.

## Build from a Mac with Parallels

From the repository root, supply the UUID of your Windows VM. The helper starts the VM if needed, sets up a share and resolves the guest path. It restores NuGet packages, then builds the controller and test projects. Run the Windows test script above for full solution and test coverage.

```bash
bash scripts/parallels-vm-build-check.sh --vm-id "<vm-uuid>" --repo-path "$PWD"
```

- Use `--skip-share` when the VM already has access to the repository.
- Use `--skip-test-build` to build only the controller.
- Use `--log-file <path>` to save the build log locally.
