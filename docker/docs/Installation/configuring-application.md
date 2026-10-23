# Configuring Your Application

Follow [Local configuration](../../../docs/configuration.md) for the supported environment variables and optional `templatev1/App.local.config`. Set your own database credentials; the repository does not ship a connection password.

For the supplied Docker seed, use schema `itp4915m_se1d_group4` and the password/port you chose in `docker/.env`. Set `WAREHOUSE_CONNECTION_STRING` in the process launching the application, or set `ConnectionString1` in the local settings file before building.
