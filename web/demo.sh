#!/bin/sh
# Disposable, loopback-only MySQL. Never attach to an existing server.
set -eu
cd "$(dirname "$0")"
umask 077
dotnet build Host -v:q
npm run build
export MYSQL_ROOT_PASSWORD=$(openssl rand -hex 24)
export MYSQL_USER=warehouse_app MYSQL_DATABASE=warehouse_demo
export MYSQL_PASSWORD=$(openssl rand -hex 24)
export WAREHOUSE_DEMO_PASSWORD=${WAREHOUSE_DEMO_PASSWORD:-$(openssl rand -hex 12)}
container=$(docker run --rm -d --tmpfs /var/lib/mysql -p 127.0.0.1::3306 -e MYSQL_ROOT_PASSWORD -e MYSQL_ROOT_HOST=% mysql:8.0)
trap 'docker stop "$container" >/dev/null' EXIT
port=$(docker port "$container" 3306/tcp | cut -d: -f2)
admin() { docker exec -i "$container" sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot -h127.0.0.1'; }
for i in $(seq 1 90); do
  if echo 'SELECT 1' | admin >/dev/null 2>&1; then break; fi
  sleep 1
done
base="Server=127.0.0.1;Port=$port;SslMode=Required"
host=Host/bin/Debug/net11.0/Warehouse.dll
WAREHOUSE_SEED_CONNECTION_STRING="$base;User ID=root;Password=$MYSQL_ROOT_PASSWORD" dotnet "$host" seed-demo
# Only generated hexadecimal text is interpolated into this local provisioning command.
admin <<SQL
CREATE USER 'warehouse_app'@'%' IDENTIFIED BY '$MYSQL_PASSWORD';
GRANT SELECT ON warehouse_demo.* TO 'warehouse_app'@'%';
GRANT INSERT,DELETE ON warehouse_demo.favourite TO 'warehouse_app'@'%';
GRANT INSERT ON warehouse_demo.feedback TO 'warehouse_app'@'%';
GRANT INSERT, UPDATE(status) ON warehouse_demo.reorder_request TO 'warehouse_app'@'%';
GRANT UPDATE(quantity,reorderLevel,dangerLevel,lastModified) ON warehouse_demo.spare_part TO 'warehouse_app'@'%';
GRANT INSERT,UPDATE,DELETE ON warehouse_demo.product_in_cart TO 'warehouse_app'@'%';
GRANT UPDATE(onSaleQty, LM_onSaleQty) ON warehouse_demo.product TO 'warehouse_app'@'%';
GRANT INSERT ON warehouse_demo.order_ TO 'warehouse_app'@'%';
GRANT INSERT ON warehouse_demo.order_line TO 'warehouse_app'@'%';
GRANT INSERT, UPDATE(status) ON warehouse_demo.invoice TO 'warehouse_app'@'%';
GRANT UPDATE(status) ON warehouse_demo.order_ TO 'warehouse_app'@'%';
GRANT UPDATE(status) ON warehouse_demo.customer_account TO 'warehouse_app'@'%';
GRANT UPDATE(status) ON warehouse_demo.staff_account TO 'warehouse_app'@'%';
GRANT UPDATE(staffID) ON warehouse_demo.feedback TO 'warehouse_app'@'%';
GRANT UPDATE(name,phone,address) ON warehouse_demo.supplier TO 'warehouse_app'@'%';
GRANT UPDATE(status,lastModified) ON warehouse_demo.product TO 'warehouse_app'@'%';
GRANT INSERT,UPDATE(percentage,discountRange,endDate) ON warehouse_demo.discount TO 'warehouse_app'@'%';
GRANT INSERT ON warehouse_demo.shipping_detail TO 'warehouse_app'@'%';
SQL
export WAREHOUSE_CONNECTION_STRING="$base;Database=$MYSQL_DATABASE;User ID=$MYSQL_USER;Password=$MYSQL_PASSWORD"
unset MYSQL_ROOT_PASSWORD MYSQL_PASSWORD
state=${WAREHOUSE_DEMO_DIR:-.warehouse}
mkdir -p "$state"
printf '%s\n' "$WAREHOUSE_DEMO_PASSWORD" > "$state/demo-password"
unset WAREHOUSE_DEMO_PASSWORD
echo "Local demo login details in $state/demo-password (relative paths start in web) and docs/demo-data.md"
export WAREHOUSE_DEMO_RUN=$(openssl rand -hex 16)
printf '%s\n' "$WAREHOUSE_DEMO_RUN" > "$state/demo-run"
dotnet "$host"
