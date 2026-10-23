# Synthetic warehouse demo database

The demo dataset is synthetic and is stored in a separate MySQL database named `warehouse_demo` by default. It does not use the current database configuration. The seeder creates the demo database and its schema, and refuses a database that already exists without the expected demo marker. Database names must stay in the `warehouse_demo...` namespace. Running the seeder again against an initialized demo database preserves its records and passwords; there is no reset or overwrite command.

## Preview and seed

From the repository root, the launcher restores NuGet packages and builds the demo tool, then previews the built-in fixtures without a database connection:

```powershell
./scripts/seed-demo.ps1 -Preview
```

To initialize the database, set a local MySQL server connection string and the shared demo login password in the current PowerShell session, then run the script:

```powershell
$env:WAREHOUSE_SEED_CONNECTION_STRING = 'Server=localhost;User ID=root;Password=your-local-admin-password;'
$env:WAREHOUSE_DEMO_PASSWORD = 'your-shared-demo-password'
./scripts/seed-demo.ps1
```

The connection string should identify the server only; the seeder selects the guarded demo database itself. Supply a local account with permission to create the demo database and its tables. The launcher never supplies credentials, prompts for a password, or prints either environment variable. Choose a demo password with at least eight characters and at most 72 UTF-8 bytes; it must pass the application's normal password validation. The password is hashed before storage. Clear the two seed environment variables when finished.

To choose another isolated demo database name, use `-Database warehouse_demo_review`. The tool validates the name before connecting. `-Configuration Debug` selects a Debug build; the default is Release. `-Preview` builds and runs only the fixture preview and needs no MySQL configuration.

The eight synthetic logins are:

| User ID | Role |
| --- | --- |
| `LMC00001` | Customer |
| `LMC00002` | LmCustomer |
| `LMS00001` | SalesManager |
| `LMS00002` | Storeman |
| `LMS00003` | DepartmentManager |
| `LMS00004` | Delivery |
| `LMS00005` | GoodsInward |
| `LMS00006` | OrderClerk |

They share the demo password supplied through `WAREHOUSE_DEMO_PASSWORD` when first seeded. A later run does not change it.

## Pointing the application at the demo database

The demo seed configuration is intentionally separate from the application's active connection. To run the application against the demo, explicitly configure its connection to `warehouse_demo` using either `WAREHOUSE_CONNECTION_STRING` or the ignored local `App.local.config` overlay. For example, the environment value can be:

```powershell
$env:WAREHOUSE_CONNECTION_STRING = 'Server=localhost;Database=warehouse_demo;User ID=demo_app;Password=your-local-app-password;'
```

Alternatively, add a `ConnectionString1` app setting with a connection string whose `Database` is `warehouse_demo` to your local `App.local.config`. Keep the usual encrypted quick-login settings intact; seeding does not alter the active connection or DPAPI-protected login configuration. The current database remains selected until you explicitly change the application's connection.

## Offline fixture use

`DemoDataSet.LoadDefault(new DateTime(2026, 10, 23))` supplies deterministic synthetic account and table fixtures. Omitting the date makes relative fixture dates use today. `GetTable(...)` exposes fresh `DataTable` snapshots for offline tests; JSON cells accept scalar values. The database seed completes the circular staff/courier link after inserting both tables. This supports controller tests against recording database fakes; it is not a complete in-memory implementation of MySQL or the application's SQL engine.
