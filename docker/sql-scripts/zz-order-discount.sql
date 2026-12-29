-- One-time upgrade. Stop writers and back up first. DDL commits implicitly.
-- Existing orders retain the rate available at migration time.
ALTER TABLE order_ ADD COLUMN appliedDiscountPercent INT NOT NULL DEFAULT 0;

UPDATE order_ o JOIN discount d ON d.discountID = o.discountID
SET o.appliedDiscountPercent = d.percentage;

CREATE TRIGGER capture_order_discount BEFORE INSERT ON order_
FOR EACH ROW SET NEW.appliedDiscountPercent = COALESCE(
    (SELECT percentage FROM discount WHERE discountID = NEW.discountID), 0);

CREATE OR REPLACE SQL SECURITY INVOKER VIEW shippedordertotals AS
SELECT o.orderID, ca.customerAccountID AS CustomerAccountID, cu.customerID AS CustomerID,
       CONCAT(cu.firstName, ' ', cu.lastName) AS CustomerName,
       o.orderDate, o.status AS OrderStatus,
       ROUND(SUM(ol.quantity * ol.orderUnitPrice) * (100 - o.appliedDiscountPercent) / 100, 2) AS orderTotal
FROM order_ o
JOIN customer_account ca ON ca.customerAccountID = o.customerAccountID
JOIN customer cu ON cu.customerID = ca.customerID
JOIN order_line ol ON ol.orderID = o.orderID
JOIN product p ON p.partNumber = ol.partNumber
WHERE o.status = 'Shipped'
GROUP BY o.orderID, ca.customerAccountID, cu.customerID, cu.firstName, cu.lastName,
         o.orderDate, o.status, o.appliedDiscountPercent;
