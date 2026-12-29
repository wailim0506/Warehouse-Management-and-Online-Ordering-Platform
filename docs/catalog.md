# Customizing a catalog

## Run the React app

Use Node.js 24.2 or newer on the 24.x line, the .NET 11 SDK, Docker, OpenSSL and a POSIX shell. Start in the repository root.

```sh
cd web
npm ci
npm run demo
```

Open [the local store](http://127.0.0.1:4178/). Choose a [sample user ID](demo-data.md) and read the shared password from `web/.warehouse/demo-password`. Keep this file private. For parallel demos, give each process its own `PORT` and `WAREHOUSE_DEMO_DIR` so the login files stay separate. Stopping the process discards the MySQL 8 container and its in-memory database. The next run generates new credentials by default.

### Existing desktop database

Before upgrading an existing database, stop writers and take a verified backup. Test the [one-time discount migration](../docker/sql-scripts/zz-order-discount.sql) on a copy first. From the repository root, select the intended schema explicitly and run the following with a database administrator account.

```sh
mysql --user=ADMIN --password --database=DATABASE < docker/sql-scripts/zz-order-discount.sql
```

Replace both placeholders. The migration adds `order_.appliedDiscountPercent`, fills existing rows from the currently linked rates, installs an insert trigger and replaces the shipped totals view. DDL commits implicitly. Check shipped totals against the backup before restarting writers. If any step fails, restore the backup before retrying. Rates overwritten before migration require historical records to reconstruct. Orders without a linked discount receive zero. Fresh Compose databases and new C# demos run this automatically. Existing volumes and previously seeded demos require the upgrade.

Supply `WAREHOUSE_CONNECTION_STRING` through the host environment using a dedicated MySQL account with the grants listed in [demo.sh](../web/demo.sh). Use the existing desktop schema and a verified TLS connection. Run `npm run build` followed by `npm start` in `web`. This starts the loopback server without seeding. Customer and staff actions write directly to the configured database. Use a separate test copy for evaluation.

The ASP.NET Core host compiles the shared C# controllers. TanStack Query refreshes records after changes and Radix Dialog handles shipping details. Sign-in uses desktop credentials. Each request rechecks account status, password and permission against MySQL. Sessions expire after 30 minutes or on sign-out. Keep this local HTTP service on loopback.

### Staff workflows

| Who | Available in the MySQL app |
| --- | --- |
| Customers | Browse enabled products, save favourites, reserve and remove items, check out with a future shipping date, inspect order lines, print and confirm delivered invoices and submit feedback |
| Order clerk | Review assigned orders, confirm pending orders and print available invoices |
| Storeman | Prepare processing orders and deduct stock in one transaction. Review invoices, edit supplier contacts and stock thresholds, request stock and cancel pending requests |
| Goods inward | Inspect stock and receive or cancel pending requests |
| Delivery staff | Review assigned shipments and complete ready deliveries on or after their shipping date |
| Sales manager | Confirm orders, inspect invoices, edit stock thresholds, hide or publish listings, create or update discounts, claim unassigned feedback and generate daily, monthly or yearly reports |
| Department manager | Enable or disable staff and customer accounts. Managers cannot disable their own account |

On a fresh demo, confirm the pending order as the clerk, mark it ready as the storeman, then complete it as the assigned courier. The server checks permissions on every action. Disabling an account blocks its next authenticated request.

Order details, invoices and reports support printing or saving as PDF through the browser. Sign in as the customer who placed the order after the courier completes delivery. Open Invoices, view the document and choose Confirm invoice. Confirmation requires a blank invoice status and preserves existing payment records. Order details, invoices and sales reports use the discount percentage captured when the order was placed. Later discount edits apply only to new orders linked to that discount. The feedback screen records ownership. The existing schema has no reply field.

Set `WAREHOUSE_CATALOG` to an absolute directory for branding and product PNGs. The MySQL host reads company, system, currency and accent from `brand.json`. Images match part numbers of up to six characters. Inventory, category names and whole-unit prices come from the existing tables. Changing the currency label does not convert stored prices. The SQLite sample file has no effect on MySQL.

### Verify locally

Run `npm test`, then `npx playwright install chromium` and `npm run test:ui` for isolated catalog checks. With a fresh `npm run demo` running, use `npm run test:desktop` in another terminal with the same port and demo directory. Use a fresh disposable instance for each run. The suite checks the demo identifier before changing sample orders, accounts, inventory, supplier contacts, listings, feedback and discounts. It tests role restrictions, concurrent requests, session revocation and browser workflows.

## Switch stores

The following sections describe the standalone SQLite design preview. It has no sign-in in explicit preview mode. Anyone with local access can edit the catalog. It never synchronizes with MySQL. Stop the other server, build the UI in `web`, then run one of these commands from the repository root with no MySQL connection configured.

```sh
WAREHOUSE_CATALOG="$PWD/examples/stationery" node web/server.mjs --preview
```

```powershell
$env:WAREHOUSE_CATALOG = (Resolve-Path .\examples\stationery).Path
node web/server.mjs --preview
```

For a new business, copy just the two JSON files into a fresh writable folder. Point `WAREHOUSE_CATALOG` at that folder. Use an absolute path for consistent results across launchers.

| File | Purpose |
| --- | --- |
| `brand.json` | Set company, system, invoiceName, address and contact. The web app also reads a dark six-digit hex accent and a supported two-decimal currency code. Restart after edits. |
| `sample.json` | Initial web inventory. Start with `[]` for an empty store. Prices use minor units, so 1250 means 12.50. Stock and low-stock thresholds count whole units. |
| `products/PEN-01.png` | Optional image named after the exact SKU. Use letters and digits with internal hyphens or underscores, up to 64 characters. Reserve Windows device names and placeholder. |
| `logo.png` | Optional web logo. The default shows company initials. |
| `icon.ico` and `products/placeholder.png` | Optional desktop window icon and fallback product image. |

Use **New product** to create a SKU, category and unit. Use **Edit** to change price or stock. Editing a cart item removes it from the cart for review. Placing an order checks the current product revisions and stock in one transaction. Refresh after conflicting edits. The cart lasts until reload. Order history survives restarts.

Each folder has its own ignored `.warehouse/inventory.sqlite`. Stop the server before backing up the entire folder. The seed is read once. Changing currency requires a fresh folder so existing amounts keep their meaning.

## Use the modules

Select a section in the left sidebar or the module menu on a narrow screen.

| Module | Workflow |
| --- | --- |
| Suppliers and Stock | Add a supplier, select Receive beside a product and enter a count. Each receipt updates quantity and records the supplier. Direct product edits do not create receipts. |
| Listings | Set a whole percentage discount or hide a product. Hidden items remain available to staff here and in Stock. Prices round per unit to the nearest minor currency unit. |
| Products and Favourites | Star products for quick access. The local operator shares favourites across browser sessions for that catalog. |
| Customers | Save a contact and address, then choose the customer in the cart. The order retains the name and address when placed. Walk-in orders need no contact. |
| Orders | Edit quantities on pending orders. Zero removes a line. Cancellation restores stock until shipment. Advance pending orders through Processing and Ready to ship. |
| Staff and Delivery | Add a staff contact. Open a ready order, assign a courier and tracking reference, mark it shipped and then delivered. The timeline records each change. |
| Invoices | Open a non-cancelled order and print its invoice using the browser. Pending orders reflect the latest quantity edits. |
| Reports | Review order value and units by SKU. Totals include pending orders and exclude cancellations. Print the report from the browser. |
| Feedback | Choose Give feedback on an order, then open Feedback to record a reply. Replies stay in the catalog. |

Before upgrading an existing catalog, back up its database with the server stopped. The first run adds the new tables and columns in a transaction. Previous orders start as Pending with no assigned customer. Existing products start listed at their original price. Contacts identify customers, suppliers and delivery staff within this local store. Desktop sign-in, login history, account recovery and role enforcement remain separate.

## Windows desktop

The build copies the default brand and PNGs beside the executable under `catalog`. Point the application at a separate catalog folder to keep customizations across builds. Desktop uses the profile for window titles, company labels and invoice headers. Product photos use the existing database part numbers. Desktop inventory, accounts, roles, invoicing and fulfillment still use the original application and MySQL schema. The web seed does not change them.
