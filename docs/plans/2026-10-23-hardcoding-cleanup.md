# Hardcoding and Repeated Logic Cleanup Implementation Plan

> Execute with the already authorized Luna subagents in this session; the parent owns integration and verification.

**Goal:** Remove deployment credentials and fixed user identities from application logic, and share repeated login, configuration, and avatar handling without changing the warehouse workflows.

**Architecture:** Keep the existing .NET Framework WinForms application and IDatabase adapter. Resolve deployment values through environment variables or optional local appSettings. Use small shared helpers for development logins and avatar files, and keep authentication identity in feedback submissions.

**Tech Stack:** C# / .NET Framework 4.7.2, WinForms, MySql.Data, xUnit, MariaDB in WSL Docker.

## 1. Runtime configuration (configuration worker)

- Modify `templatev1/lib/controller/controller/Utilities/Configuration.cs`.
- Add parameterized `TestController/RuntimeConfigurationTests.cs` for environment precedence, ordered legacy candidates, missing API keys, fail-closed development mode, and relative upload paths.
- Observe behavioral failures using compiling seams, implement the resolvers, then verify the focused suite.
- Keep one explicit environment connection as the sole candidate; never fall back silently to another database.

## 2. Development login and tools (development worker)

- Add `templatev1/Utilities/DevelopmentAccounts.cs` and `TestController/DevelopmentAccountTests.cs`.
- Modify `templatev1/System_page/Login.cs`, `templatev1/DevTool.cs`, and `templatev1/lib/controller/controller/DevTools.cs`.
- Replace eight embedded demo accounts with configured role records and one common async login path. Require development mode, disable unconfigured shortcuts, and remove bulk hardcoded password resets.
- Preserve explicit user-entered single-account reset and the existing background login/single-flight behavior.

## 3. Feedback identity (identity worker)

- Modify `templatev1/Online_Ordering_Platform/giveFeedback.cs` and `templatev1/lib/controller/controller/feedbackController.cs`.
- Add `TestController/FeedbackIdentityTests.cs` exercising the submitted SQL parameters for a non-default customer, unauthenticated rejection, and the current-year feedback prefix.
- Route submit through one validation/persistence method. Preserve the schema's seven-character ID format; reject overflow. Concurrent ID allocation is outside this change.

## 4. Shared uploads and deployment settings (parent)

- Centralize avatar file copy/path/delete handling used by `CreateCustomerAcc.cs`, `proFileController.cs`, and `RecoveryController.cs`; verify custom-directory round trips with temporary files. Preserve filenames and avoid moving the user's source image.
- Update `templatev1/App.config`, `.example`, generated settings defaults, and controller config to remove shipped credentials. Trace report adapters before changing their connection behavior.
- Add optional ignored `App.local.config` copying, a safe local example, required Compose password substitution, `docker/.env.example`, and setup documentation. Preserve legacy configuration support and the already running app/database.
- Parent owns project-file additions so worker files compile without conflicting edits.

## 5. Verification and delivery (parent + independent worker reviews)

- Run focused regression tests after behavioral RED, then the full `scripts/test.ps1` in Debug and Release with `WAREHOUSE_TEST_CONNECTION_STRING` against the existing WSL database. All integration tests must use disposable schemas.
- Validate Compose configuration without restarting services. Verify optional local settings reach build output and source credentials are absent from production configuration.
- Inspect final diff, obtain independent cross-reviews, address findings, and check the running app remains responsive.
- Commit, fast-forward `feature/sql-hardening-vm-workflow` in the original checkout if still clean/current, push that branch, and verify remote hash. Do not modify VM scripts or master.

Baseline: 81 tests passed in Debug before these changes, including nine live database tests.

## Verification record

- Completed runtime configuration, demo-login/tool consolidation, authenticated feedback, shared avatar storage, and safe deployment examples.
- Registration now defers avatar persistence until account creation; account, address, and optional resource writes share one transaction. Selection only previews the source image.
- Review found and fixed sparse feedback ID reuse and the documented API-key placeholder case. Feedback allocation uses the highest valid current-year suffix; concurrent allocation and the legacy customer ID sequence remain documented limitations.
- Observed behavioral RED for registration avatars, owner callback transaction boundaries, borrowed database disposal, placeholder rejection, and sparse feedback IDs; focused GREEN runs followed the changes.
- Final Debug and Release: 135/135 passed in each configuration, no skips, including 16 live database tests. Compose/local configuration and 20-page wiki validation also passed.
