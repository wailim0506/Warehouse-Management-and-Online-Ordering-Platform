# Local configuration

The committed configuration contains no database password, API key, or demo login. Start the app with environment variables, or copy `templatev1/App.local.config.example` to `templatev1/App.local.config`, fill in the values, and build. The local file is ignored by Git and copied beside `LMCIS.exe`. For an installed app, edit the copy beside the executable.

| Purpose | Environment variable | Local appSettings key | Default |
| --- | --- | --- | --- |
| Application database | `WAREHOUSE_CONNECTION_STRING` | `ConnectionString1`, `ConnectionString2`, etc. | Unconfigured |
| Google Maps | `WAREHOUSE_GOOGLE_MAPS_API_KEY` | `GoogleMapsApiKey` | Unconfigured; needed for maps |
| Developer tools | `WAREHOUSE_DEV_MODE` | `DevMode` | `false` |
| Developer console | `WAREHOUSE_SHOW_CONSOLE` | `ShowConsole` | `false` |
| Minimum log level | `WAREHOUSE_LOG_LEVEL` | `LogMinimumLevel` | `Information` |
| Avatar files | `WAREHOUSE_UPLOAD_DIRECTORY` | `UploadDirectory` | `Upload` under the working directory |

A nonblank environment value takes precedence over local settings. An explicit database environment value is the only connection candidate; a failure does not silently connect to a different database. Otherwise, nonblank legacy `ConnectionString*` settings are tried in configuration order. Blank database, API-key, and upload-path environment values fall back to settings. Any explicit invalid developer-mode or console override, including a blank value, disables that option. An invalid log-level override uses `Information`.

Set a database connection string using your instance's host, port, account, password, and schema. For the supplied seed, the schema is `itp4915m_se1d_group4`. For example, in the PowerShell session that launches the app:

```powershell
$env:WAREHOUSE_CONNECTION_STRING = 'Server=127.0.0.1;Port=3306;User ID=YOUR_USER;Password=YOUR_PASSWORD;Database=itp4915m_se1d_group4;SslMode=None'
& .\templatev1\bin\Release\LMCIS.exe
```

Relative upload directories resolve against the working directory. Set an absolute directory when launching from different locations. Existing database resource rows retain their stored paths; changing the setting does not migrate old files.

The login screen offers a role button marked “(set up)” when that role has no shortcut yet. Select it to enter a user ID and password, then save or clear the shortcut. Saved credentials are protected with Windows DPAPI for the current Windows user and stored at `%LOCALAPPDATA%\LMCIS\Development\accounts.dat`. A shortcut saved on one Windows account is not shared with another. The app also accepts existing `DemoLogin.<Role>.UserId` / `DemoLogin.<Role>.Password` appSettings pairs as a fallback when no local shortcut exists. Supported roles are `Customer`, `LmCustomer`, `SalesManager`, `OrderClerk`, `Storeman`, `DepartmentManager`, `Delivery`, and `GoodsInward`. Quick login always uses the normal authentication path.

Developer tools require `DevMode` (or `WAREHOUSE_DEV_MODE`) to be enabled. They include a database connectivity check that runs `SELECT 1`, a recent-log view with a text filter, and a show/hide console checkbox. `ShowConsole` defaults to `false`, and `LogMinimumLevel` defaults to `Information`; set `WAREHOUSE_SHOW_CONSOLE` or `WAREHOUSE_LOG_LEVEL` to override those settings for the process. Valid log levels are `Trace`, `Debug`, `Information`, `Warning`, `Error`, `Critical`, and `None`. Changing the minimum level affects new entries; the Contains field filters the recent entries already recorded. The optional developer password reset uses the account and password entered in the tool; no bulk account reset is shipped.

The legacy typed ODBC report adapters read the named `LMCIS.Properties.Settings.itp4915m_se1d_group4ConnectionString` entry in `LMCIS.exe.config`. Its default is empty. Configure that connection string explicitly if using those adapters; MySQL application settings do not configure ODBC or install an ODBC driver.

## Docker database

Copy `docker/.env.example` to `docker/.env` and choose `WAREHOUSE_DB_PASSWORD`. Optional `WAREHOUSE_DB_PORT` and `WAREHOUSE_ADMIN_PORT` default to 3306 and 8080. Run from the repository root in a Docker-capable shell (WSL is supported):

```bash
docker compose --env-file docker/.env -f docker/Docker-compose.yml config --quiet
docker compose --env-file docker/.env -f docker/Docker-compose.yml up -d
docker compose --env-file docker/.env -f docker/Docker-compose.yml down
```

Compose requires a nonempty password and binds published services to localhost. Supply the same credentials to the app or integration tests. The seed fixes the schema name, so renaming the database also requires adapting the seed. Password environment values initialize a new database; changing them does not update credentials in an already initialized database. Keep existing databases and their credentials until deliberately migrating them.
