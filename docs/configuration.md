# Local configuration

The committed configuration contains no database password, API key, or demo login. Start the app with environment variables, or copy `templatev1/App.local.config.example` to `templatev1/App.local.config`, fill in the values, and build. The local file is ignored by Git and copied beside `LMCIS.exe`. For an installed app, edit the copy beside the executable.

| Purpose | Environment variable | Local appSettings key | Default |
| --- | --- | --- | --- |
| Application database | `WAREHOUSE_CONNECTION_STRING` | `ConnectionString1`, `ConnectionString2`, etc. | Unconfigured |
| Google Maps | `WAREHOUSE_GOOGLE_MAPS_API_KEY` | `GoogleMapsApiKey` | Unconfigured; needed for maps |
| Developer tools | `WAREHOUSE_DEV_MODE` | `DevMode` | `false` |
| Avatar files | `WAREHOUSE_UPLOAD_DIRECTORY` | `UploadDirectory` | `Upload` under the working directory |

A nonblank environment value takes precedence over local settings. An explicit database environment value is the only connection candidate; a failure does not silently connect to a different database. Otherwise, nonblank legacy `ConnectionString*` settings are tried in configuration order. Blank database, API-key, and upload-path environment values fall back to settings. Any explicit invalid developer-mode override, including a blank value, disables developer tools.

Set a database connection string using your instance's host, port, account, password, and schema. For the supplied seed, the schema is `itp4915m_se1d_group4`. For example, in the PowerShell session that launches the app:

```powershell
$env:WAREHOUSE_CONNECTION_STRING = 'Server=127.0.0.1;Port=3306;User ID=YOUR_USER;Password=YOUR_PASSWORD;Database=itp4915m_se1d_group4;SslMode=None'
& .\templatev1\bin\Release\LMCIS.exe
```

Relative upload directories resolve against the working directory. Set an absolute directory when launching from different locations. Existing database resource rows retain their stored paths; changing the setting does not migrate old files.

Developer shortcuts require both developer mode and a configured `DemoLogin.<Role>.UserId` / `DemoLogin.<Role>.Password` pair. Roles are `Customer`, `LmCustomer`, `SalesManager`, `OrderClerk`, `Storeman`, `DepartmentManager`, `Delivery`, and `GoodsInward`. Missing pairs disable their buttons. Shortcuts still authenticate through the normal login path. The optional developer password reset uses the account and password entered in the tool; no bulk account reset is shipped.

The legacy typed ODBC report adapters read the named `LMCIS.Properties.Settings.itp4915m_se1d_group4ConnectionString` entry in `LMCIS.exe.config`. Its default is empty. Configure that connection string explicitly if using those adapters; MySQL application settings do not configure ODBC or install an ODBC driver.

## Docker database

Copy `docker/.env.example` to `docker/.env` and choose `WAREHOUSE_DB_PASSWORD`. Optional `WAREHOUSE_DB_PORT` and `WAREHOUSE_ADMIN_PORT` default to 3306 and 8080. Run from the repository root in a Docker-capable shell (WSL is supported):

```bash
docker compose --env-file docker/.env -f docker/Docker-compose.yml config --quiet
docker compose --env-file docker/.env -f docker/Docker-compose.yml up -d
docker compose --env-file docker/.env -f docker/Docker-compose.yml down
```

Compose requires a nonempty password and binds published services to localhost. Supply the same credentials to the app or integration tests. The seed fixes the schema name, so renaming the database also requires adapting the seed. Password environment values initialize a new database; changing them does not update credentials in an already initialized database. Keep existing databases and their credentials until deliberately migrating them.
