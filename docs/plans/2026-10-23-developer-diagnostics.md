# Developer Tools and WinForms Diagnostics Implementation Plan

> **Execution:** Use subagent-driven development, targeted regression tests, and verification before completion. Keep all commits local.

**Goal:** Make role shortcuts usable without embedded credentials and provide practical developer diagnostics, a toggleable logging console, and useful WinForms lifecycle/error logs.

**Architecture:** Keep the existing developer-mode gate and normal authentication. Provide a reusable account-configuration panel and an encrypted per-Windows-user shortcut store, retaining existing appSettings mappings as a fallback. Extend the existing Dev Tools form with diagnostic and log controls. Reuse the shared logger for a bounded log tail, debugger output, redacted exception details, lifecycle and elapsed-operation diagnostics; expose a Windows console toggle and an optional startup environment setting. Database checks use a dedicated disposable connection on a worker thread and run only read-only SQL.

**Tech Stack:** C# / .NET Framework 4.7.2 WinForms, Microsoft.Extensions.Logging 8, MySql.Data, DPAPI, xUnit, MSBuild and VSTest.

## Scope and behavior

- Missing role mappings offer setup instead of unexplained disabled buttons. Saving a mapping refreshes the login buttons immediately; no authentication bypass or automatic password reset.
- Store shortcut passwords using Windows current-user protection outside the repository. Support clearing mappings and retaining explicit appSettings mappings. Do not commit personal settings, credentials, generated logs, or the user's current App.config edit.
- Developer Tools has account shortcuts, database checks and logging, and password utilities. Bound expensive operations, prevent duplicate clicks, and keep all database/hash work off the UI thread. Failures give an actionable message and a safe diagnostic record.
- Add show/hide console, recent log viewing, copy/refresh, a sample log event, and current log path. Console visibility does not stop file logging. No process is killed when hiding the console.
- Add safe exception type, HRESULT, bounded stack and inner types without exception messages/SQL/credentials. Capture startup/shutdown, unhandled UI/background errors, form navigation and elapsed operations. Keep event handlers detached and recent diagnostics bounded.

## Task 1 — Account shortcuts

**Owner:** Luna account worker. Files: Utilities/DevelopmentAccounts.cs, new Utilities/DevelopmentAccountStore.cs, new Utilities/DevelopmentAccountsPanel.cs, new TestController/DevelopmentAccountStoreTests.cs. Root owns Login.cs and project includes.

1. Write regression tests for missing/invalid mappings, encrypted persistence and round trips, clear, corrupt-file handling, and developer-mode gating.
2. Observe focused failures before implementation, then implement the smallest store/API/panel.
3. Review that configuration never writes credentials to logs or tracked configuration and that saving does not reset unrelated mappings.

## Task 2 — Shared diagnostics

**Owner:** Luna logging worker. Files: controller Utilities/Log.cs, new controller Utilities/DiagnosticsConsole.cs, new logging/console tests. Root owns Program.cs and project includes.

1. Add tests for bounded concurrent recent entries, level filtering, safe exception details, and console toggle seam/failure handling.
2. Observe focused failures and implement compatible logger APIs and Windows console service, preserving existing constructor and LogMessage/LogException callers.
3. Keep logger failures from disrupting app operations; support logs before explicit logger initialization.

## Task 3 — Read-only diagnostic checks

**Owner:** Luna diagnostics worker. Files: new controller Utilities/DevelopmentDiagnostics.cs, new TestController/DevelopmentDiagnosticsTests.cs. Root owns form UI and project includes.

1. Test developer-mode gating, lazy dedicated database ownership/disposal, read-only success/failure results and elapsed timing.
2. Implement a deterministic diagnostics service with a safe result suitable for showing/copying in the UI, with no SQL editor or bulk data mutation.
3. Confirm failures never print connection strings, parameter values, or raw exception messages.

## Task 4 — WinForms integration

**Owner:** Root. Files: DevTool.cs / Designer, Login.cs, Program.cs, new Utilities/WinFormsDiagnostics.cs, project includes, config examples and docs.

1. Add an STA regression for available role-setup actions without preconfigured credentials, refresh after setup, and developer-mode gating.
2. Integrate account panel and diagnostics/log/password tabs; provide asynchronous single-flight UI actions with disposal guards and validation.
3. Hook and detach lifecycle/global exception diagnostics, honor optional console startup configuration, and log authentication outcomes without user credentials.
4. Test focused paths and independently review agent code before integrating.

## Verification and delivery

1. Preserve the original checkout's App.config edit; run baseline validation in the isolated worktree.
2. Run focused tests, then full Debug and Release suites with the already-running WSL database; clean rebuild with warnings as errors.
3. Smoke-test the actual WinForms executable, account-setup flow, log viewer, console toggling, and read-only database check. Recheck that developer-mode-off keeps tools unavailable.
4. Commit verified changes locally, fast-forward the requested feature branch while preserving the user's edit, and restart the app from the updated original checkout if its current debug target can be stopped safely. Do not push or reconnect GitHub.

## Validation record

- Baseline: 143 tests passed. Final Debug and Release: 177 tests passed each, no skips; 21 live database tests each. Clean rebuilds passed with compiler warnings treated as errors.
- Reviewed fixes include shortcut passwords bypassing Remember Me persistence, UI errors pointing at a reachable log file, SQL-free database diagnostics, and a console logger that follows runtime stream changes.
- A WinExe smoke check reproduced attaching to a hidden parent console. The fixed service allocates its own console in that case; native visibility and actual buffered/new text, hide/show, continued file logging, log filtering, and the read-only database action all passed. The default and minimum-size layouts were inspected.
