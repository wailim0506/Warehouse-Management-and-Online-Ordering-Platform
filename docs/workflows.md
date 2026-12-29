# Workflows and data

[Back to the project](../README.md) · [Demo schema](../docker/demo/schema.sql)

The Windows Forms screens call .NET controllers. The data access layer reads and writes the MySQL database. Use a disposable sample when exploring the workflows below.

## Customer orders

Customers browse products, add parts to the [cart](media/cart.png) and track orders. An order header identifies the transaction, while its lines record the products. Staff can follow progress from pending through processing and ready to ship to shipped.

| Area | Tables |
| --- | --- |
| Customer profiles, account status and sign-ins | `customer`, `customer_account`, `customer_login_history` |
| Orders and delivery | `order_`, `order_line`, `shipping_detail`, `deliveryrelay` |
| Invoices and discounts | `invoice`, `discount` |

## Stock and sales

Staff track supplier, category, quantity and reorder thresholds for spare parts. The [sales catalog](media/sales-products.png) shows the products offered to customers. Check both the spare part and the sales listing when investigating availability.

| Area | Tables |
| --- | --- |
| Inventory and listings | `spare_part`, `product`, `category`, `supplier` |
| Staff roles and sign-ins | `staff`, `staff_account`, `staff_login_history`, `department`, `jobtitle` |

For detailed steps, see [order management](../docker/wiki/src/content/docs/user-guide/order-management.mdx), [stock management](../docker/wiki/src/content/docs/user-guide/stock-management.mdx) and [invoices](../docker/wiki/src/content/docs/user-guide/invoice-management.mdx).

## Developer tools

With developer mode enabled, choose a role marked “(set up)” on the login screen. The shortcut still uses normal authentication. The diagnostics panel can check database connectivity, filter recent log entries and control the console. See [local configuration](configuration.md) for settings.
