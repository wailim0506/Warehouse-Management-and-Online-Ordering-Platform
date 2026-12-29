# Database Setup

The supported local stack is defined once in `docker/Docker-compose.yml`; use it rather than maintaining another Compose file.

1. Install Docker Desktop or run Docker in WSL.
2. Copy `docker/.env.example` to `docker/.env` and choose `WAREHOUSE_DB_PASSWORD`.
3. From the repository root, run:

```bash
docker compose --env-file docker/.env -f docker/Docker-compose.yml config --quiet
docker compose --env-file docker/.env -f docker/Docker-compose.yml up -d
```

The stack publishes MariaDB on localhost port 3306 and phpMyAdmin on localhost port 8080 by default. Adjust the optional port values in `docker/.env` if needed. SQL bootstrap assets create schema `itp4915m_se1d_group4` in a new database.

See [Local configuration](../../../docs/configuration.md) to connect the application and handle existing database credentials. An existing externally managed MySQL/MariaDB instance can also import `docker/sql-scripts/setup.sql` followed by `docker/sql-scripts/zz-order-discount.sql` in the same schema (see [upgrade instructions](../../../docs/catalog.md#existing-desktop-database)); use the credentials configured for that instance.
