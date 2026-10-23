# Setup

1. Clone the repository.
2. Copy `templatev1/App.local.config.example` to `templatev1/App.local.config`.
3. Supply your local connection string and, if needed, Google Maps API key.
4. Copy `docker/.env.example` to `docker/.env` and choose a database password before starting Compose.

See [Local configuration](../../../docs/configuration.md) for precedence, paths, demo accounts, and Docker commands. Developer mode defaults to false. Local configuration files are ignored by Git; keep the committed `App.config` as the shared baseline.
