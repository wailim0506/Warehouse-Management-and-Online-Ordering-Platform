# Warehouse inventory and ordering

[Run the React web app](docs/catalog.md) · [Customize branding and products](docs/catalog.md#switch-stores) · [Windows setup](#try-it-on-windows)

The React app uses the Windows application's C# controllers, MySQL accounts and permissions. Customers can reserve inventory, place orders, confirm delivered invoices and send feedback. Staff can take orders through delivery, manage stock and supplier contacts, update listings and discounts, assign feedback, print invoices and reports, and control account access. See [actions by role](docs/catalog.md#staff-workflows).

With Node.js 24, .NET 11, Docker and OpenSSL installed, run this from the repository root in a POSIX shell.

```sh
cd web
npm ci
npm run demo
```

Open [the demo](http://127.0.0.1:4178/). Use a [sample ID](docs/demo-data.md) and the generated password in `web/.warehouse/demo-password`. Stopping the demo discards the temporary MySQL database. The [standalone catalog preview](docs/catalog.md#switch-stores) supports stationery and other product types in a separate SQLite store.

## Windows desktop edition

A Windows Forms application for ordering spare parts. Customers can save items and track orders. Staff manage stock, sales listings and invoices from the same catalog.

[Watch the product search demo (MP4, 15 seconds)](docs/media/sales.mp4) · [English captions](docs/media/sales.vtt) · [View the cart](docs/media/cart.png)

![Sales catalog with product IDs, prices and stock levels](docs/media/sales-products.png)

The demo searches by item ID, shows one match and restores all 20 products. The screenshots and recording come from an earlier sample build running under Mono. The current branch has its own [synthetic dataset](docs/demo-data.md).

## Try it on Windows

Install Visual Studio or Build Tools with MSBuild, VSTest and the .NET Framework 4.7.2 targeting pack. From PowerShell at the repository root, preview the sample data without connecting to MySQL.

```powershell
.\scripts\seed-demo.ps1 -Preview
```

1. Follow the [demo database guide](docs/demo-data.md) to initialize a separate database.
2. Set the [local application connection](docs/configuration.md) for that database. Maps are optional.
3. Run the [build and tests](docs/testing.md), then launch the desktop client and sign in with an account from the demo guide.

```powershell
.\scripts\test.ps1 -Configuration Release
.\templatev1\bin\Release\LMCIS.exe
```

## Find a guide

| Task | Start here |
| --- | --- |
| Follow a customer order or update stock | [Workflows and tables](docs/workflows.md) |
| Start the regular Docker database | [Docker configuration](docs/configuration.md#docker-database) |
| Configure role shortcuts, logging or the console | [Local settings](docs/configuration.md) |
| Validate the build on Windows or from Parallels | [Test workflow](docs/testing.md) |
| Investigate slow startup or catalog loading | [Performance checks](docs/performance.md) |
| Run the full installation and user guides locally | [Documentation site](docker/wiki/README.md) |

ITP4915M Software Engineering · SE1D Group 4. Thanks to the sample data providers and testers.
