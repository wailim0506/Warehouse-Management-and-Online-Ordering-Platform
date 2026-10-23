-- Synthetic demo database schema derived from setup.sql.
-- No account, product, order, or other seed records are included here.

CREATE TABLE `cart` (
                        `cartID` char(8) NOT NULL,
                        `customerAccountID` char(8) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `category` (
                            `categoryID` char(1) NOT NULL,
                            `type` varchar(17) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `countries` (
                             `country` varchar(30) NOT NULL,
                             `abbreviation` varchar(2) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `customer` (
                            `customerID` char(8) NOT NULL,
                            `firstName` varchar(20) NOT NULL,
                            `lastName` varchar(20) NOT NULL,
                            `sex` char(1) NOT NULL,
                            `emailAddress` varchar(30) NOT NULL,
                            `company` char(30) NOT NULL,
                            `phoneNumber` char(11) NOT NULL,
                            `province` varchar(10) NOT NULL,
                            `city` varchar(10) NOT NULL,
                            `companyAddress` varchar(50) NOT NULL,
                            `warehouseAddress` varchar(50) NOT NULL,
                            `joinDate` date NOT NULL,
                            `paymentMethod` varchar(10) NOT NULL,
                            `imageID` char(8) DEFAULT NULL,
                            `dateOfBirth` date DEFAULT NULL,
                            `warehouseAddress2` varchar(50) DEFAULT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `customer_account` (
                                    `customerAccountID` char(8) NOT NULL,
                                    `customerID` char(8) NOT NULL,
                                    `isLM` char(1) NOT NULL,
                                    `Status` varchar(10) NOT NULL,
                                    `Password` varchar(100) NOT NULL,
                                    `createDate` date NOT NULL,
                                    `pwdChangeDate` date NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `customer_dfadd` (
                                  `customerID` char(8) NOT NULL,
                                  `dfadd` int(11) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `customer_login_history` (
                                          `customerAccountID` char(8) NOT NULL,
                                          `loginDate` datetime NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `deliverman` (
                              `delivermanID` char(6) NOT NULL,
                              `staffID` char(8) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `deliveryrelay` (
                                 `RelayID` int(11) NOT NULL,
                                 `RelayName` varchar(255) DEFAULT NULL,
                                 `province` varchar(15) DEFAULT NULL,
                                 `city` varchar(15) DEFAULT NULL,
                                 `latitude` decimal(9,6) DEFAULT NULL,
                                 `longitude` decimal(9,6) DEFAULT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `department` (
                              `deptID` char(5) NOT NULL,
                              `name` varchar(50) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `discount` (
                            `discountID` char(10) NOT NULL,
                            `percentage` int(11) NOT NULL,
                            `discountRange` int(11) NOT NULL,
                            `endDate` date NOT NULL,
                            `createDate` date NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `favourite` (
                             `customerID` char(8) NOT NULL,
                             `itemID` char(8) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `feedback` (
                            `feedbackID` char(7) NOT NULL,
                            `customerID` char(8) NOT NULL,
                            `orderID` char(10) DEFAULT NULL,
                            `content` varchar(1000) NOT NULL,
                            `feedbackDate` varchar(30) NOT NULL,
                            `staffID` char(8) DEFAULT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `instruction` (
                               `orderID` char(10) NOT NULL,
                               `content` varchar(60) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `invoice` (
                           `customerAccountID` char(8) NOT NULL,
                           `orderID` char(10) NOT NULL,
                           `invoiceNumber` char(10) NOT NULL,
                           `status` varchar(20) DEFAULT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `jobtitle` (
                            `jobTitle` varchar(30) NOT NULL,
                            `department` varchar(30) NOT NULL,
                            `permissionID` char(4) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `location` (
                            `province` varchar(15) NOT NULL,
                            `city` varchar(15) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `message` (
                           `msgID` varchar(5) NOT NULL,
                           `content` varchar(300) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `order_` (
                          `orderID` char(10) NOT NULL,
                          `customerAccountID` char(8) NOT NULL,
                          `staffAccountID` char(8) NOT NULL,
                          `orderSerialNumber` char(10) NOT NULL,
                          `orderDate` date NOT NULL,
                          `discountID` char(10) DEFAULT NULL,
                          `status` varchar(20) NOT NULL,
                          `comment` varchar(60) DEFAULT NULL,
                          `feedbackID` char(7) DEFAULT NULL,
                          `DeliveryRelayID` int(10) DEFAULT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `order_line` (
                              `partNumber` char(6) NOT NULL,
                              `orderID` char(10) NOT NULL,
                              `quantity` int(11) NOT NULL,
                              `orderUnitPrice` int(11) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `permission` (
                              `permissionID` char(4) NOT NULL,
                              `Name` varchar(40) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `product` (
                           `itemID` char(8) NOT NULL,
                           `category` char(1) NOT NULL,
                           `partNumber` char(6) NOT NULL,
                           `onSaleQty` int(11) NOT NULL,
                           `LM_onSaleQty` int(11) NOT NULL,
                           `description` varchar(500) NOT NULL,
                           `price` int(11) NOT NULL,
                           `imageID` char(8) DEFAULT NULL,
                           `lastModified` char(8) NOT NULL,
                           `status` varchar(7) NOT NULL,
                           `onShelvesDate` date NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `product_in_cart` (
                                   `cartID` char(8) NOT NULL,
                                   `itemID` char(8) NOT NULL,
                                   `quantity` int(11) NOT NULL,
                                   `inCartDate` varchar(30) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `reorder_request` (
                                   `reorderID` char(7) NOT NULL,
                                   `partNumber` char(6) NOT NULL,
                                   `senderID` char(8) NOT NULL,
                                   `date` date NOT NULL,
                                   `quantity` int(5) NOT NULL,
                                   `status` varchar(10) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `resource` (
                            `id` int(11) NOT NULL,
                            `name` varchar(255) DEFAULT NULL,
                            `type` varchar(255) DEFAULT NULL,
                            `path` varchar(255) DEFAULT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `shipping_detail` (
    `orderID` char(10) NOT NULL,
    `delivermanID` char(6) NOT NULL,
    `shippingDate` date NOT NULL,
    `remark` varchar(30) DEFAULT NULL,
    `expressNumber` varchar(25) DEFAULT NULL,
    `shippingAddress` varchar(80) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `spare_part` (
                              `partNumber` char(6) NOT NULL,
                              `supplierID` char(10) NOT NULL,
                              `categoryID` char(1) NOT NULL,
                              `name` varchar(50) NOT NULL,
                              `reorderLevel` int(11) NOT NULL,
                              `dangerLevel` int(11) NOT NULL,
                              `quantity` int(11) NOT NULL,
                              `status` varchar(7) NOT NULL,
                              `lastModified` char(8) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `staff` (
                         `staffID` char(8) NOT NULL,
                         `deptID` char(5) NOT NULL,
                         `firstName` varchar(20) NOT NULL,
                         `lastName` varchar(20) NOT NULL,
                         `sex` char(1) NOT NULL,
                         `emailAddress` varchar(30) NOT NULL,
                         `phoneNumber` char(11) NOT NULL,
                         `dateOfBirth` date NOT NULL,
                         `jobTitle` varchar(40) NOT NULL,
                         `delivermanID` char(6) DEFAULT NULL,
                         `imageID` char(8) DEFAULT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `staff_account` (
                                 `staffAccountID` char(8) NOT NULL,
                                 `staffID` char(8) NOT NULL,
                                 `status` varchar(10) NOT NULL,
                                 `password` varchar(100) NOT NULL,
                                 `createDate` date NOT NULL,
                                 `pwdChangeDate` date NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `staff_account_permission` (
                                            `staffAccountID` char(8) NOT NULL,
                                            `permissionID` char(4) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `staff_login_history` (
                                       `staffAccountID` char(8) NOT NULL,
                                       `loginDate` datetime NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `supplier` (
                            `supplierID` char(10) NOT NULL,
                            `name` varchar(50) NOT NULL,
                            `phone` char(20) NOT NULL,
                            `address` varchar(70) NOT NULL,
                            `country` varchar(30) DEFAULT NULL,
                            `status` varchar(7) DEFAULT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

ALTER TABLE `cart`
ADD PRIMARY KEY (`cartID`),
    ADD KEY `cart_fk` (`customerAccountID`);

ALTER TABLE `category`
ADD PRIMARY KEY (`categoryID`);

ALTER TABLE `countries`
ADD PRIMARY KEY (`country`);

ALTER TABLE `customer`
ADD PRIMARY KEY (`customerID`);

ALTER TABLE `customer_account`
ADD PRIMARY KEY (`customerAccountID`),
    ADD KEY `customerAccount_fk` (`customerID`);

ALTER TABLE `customer_dfadd`
ADD PRIMARY KEY (`customerID`);

ALTER TABLE `customer_login_history`
ADD PRIMARY KEY (`customerAccountID`,`loginDate`);

ALTER TABLE `deliverman`
ADD PRIMARY KEY (`delivermanID`),
    ADD KEY `deliverman_fk` (`staffID`);

ALTER TABLE `deliveryrelay`
ADD PRIMARY KEY (`RelayID`);

ALTER TABLE `department`
ADD PRIMARY KEY (`deptID`);

ALTER TABLE `discount`
ADD PRIMARY KEY (`discountID`);

ALTER TABLE `favourite`
ADD PRIMARY KEY (`customerID`,`itemID`),
    ADD KEY `itemID_fk` (`itemID`);

ALTER TABLE `feedback`
ADD PRIMARY KEY (`feedbackID`),
    ADD KEY `feedback_fk` (`customerID`),
    ADD KEY `feedback_orderID_fk` (`orderID`),
    ADD KEY `feedback_staffID_fk` (`staffID`);

ALTER TABLE `instruction`
ADD PRIMARY KEY (`orderID`);

ALTER TABLE `invoice`
ADD PRIMARY KEY (`customerAccountID`,`orderID`),
    ADD KEY `invoice_fk2` (`orderID`);

ALTER TABLE `jobtitle`
ADD PRIMARY KEY (`jobTitle`),
    ADD KEY `permissionID` (`permissionID`);

ALTER TABLE `location`
ADD PRIMARY KEY (`province`,`city`);

ALTER TABLE `message`
ADD PRIMARY KEY (`msgID`);

ALTER TABLE `order_`
ADD PRIMARY KEY (`orderID`),
    ADD KEY `order_fk2` (`discountID`),
    ADD KEY `order_fk3` (`feedbackID`),
    ADD KEY `order_fk4` (`customerAccountID`),
    ADD KEY `order_fk5` (`staffAccountID`);

ALTER TABLE `order_line`
ADD PRIMARY KEY (`partNumber`,`orderID`),
    ADD KEY `order_line_fk2` (`orderID`);

ALTER TABLE `permission`
ADD PRIMARY KEY (`permissionID`);

ALTER TABLE `product`
ADD PRIMARY KEY (`itemID`),
    ADD KEY `product_fk` (`partNumber`),
    ADD KEY `lastMod_fk` (`lastModified`);

ALTER TABLE `product_in_cart`
ADD PRIMARY KEY (`cartID`,`itemID`),
    ADD KEY `product_in_cart_fk2` (`itemID`);

ALTER TABLE `reorder_request`
ADD PRIMARY KEY (`reorderID`),
    ADD KEY `partNumber_fk` (`partNumber`),
    ADD KEY `staffID_fk` (`senderID`);

ALTER TABLE `resource`
ADD PRIMARY KEY (`id`);

ALTER TABLE `resource`
    MODIFY `id` int(11) NOT NULL AUTO_INCREMENT;

ALTER TABLE `shipping_detail`
ADD PRIMARY KEY (`orderID`),
    ADD KEY `shipping_detail_fk2` (`delivermanID`),
    ADD KEY `shipping_detail_fk3` (`orderID`);

ALTER TABLE `spare_part`
ADD PRIMARY KEY (`partNumber`),
    ADD KEY `spare_part_fk1` (`supplierID`),
    ADD KEY `spare_part_fk2` (`categoryID`),
    ADD KEY `lastModify_fk` (`lastModified`);

ALTER TABLE `staff`
ADD PRIMARY KEY (`staffID`),
    ADD KEY `staff_fk` (`deptID`),
    ADD KEY `staff_delivermanID_fk` (`delivermanID`);

ALTER TABLE `staff_account`
ADD PRIMARY KEY (`staffAccountID`) USING BTREE,
    ADD KEY `staffaccount_staffID_fk` (`staffID`);

ALTER TABLE `staff_account_permission`
ADD PRIMARY KEY (`staffAccountID`,`permissionID`),
    ADD KEY `staff_account_permission_fk1` (`permissionID`);

ALTER TABLE `staff_login_history`
ADD PRIMARY KEY (`staffAccountID`,`loginDate`);

ALTER TABLE `supplier`
ADD PRIMARY KEY (`supplierID`),
    ADD KEY `country_fk` (`country`);

ALTER TABLE `cart`
ADD CONSTRAINT `cart_fk` FOREIGN KEY (`customerAccountID`) REFERENCES `customer_account` (`customerAccountID`);

ALTER TABLE `customer_account`
ADD CONSTRAINT `customerAccount_fk` FOREIGN KEY (`customerID`) REFERENCES `customer` (`customerID`);

ALTER TABLE `customer_dfadd`
ADD CONSTRAINT `customerID_fk` FOREIGN KEY (`customerID`) REFERENCES `customer` (`customerID`);

ALTER TABLE `customer_login_history`
ADD CONSTRAINT `customer_login_history_fk` FOREIGN KEY (`customerAccountID`) REFERENCES `customer_account` (`customerAccountID`);

ALTER TABLE `deliverman`
ADD CONSTRAINT `deliverman_fk` FOREIGN KEY (`staffID`) REFERENCES `staff` (`staffID`);

ALTER TABLE `favourite`
ADD CONSTRAINT `fk1` FOREIGN KEY (`customerID`) REFERENCES `customer` (`customerID`),
    ADD CONSTRAINT `item_fk` FOREIGN KEY (`itemID`) REFERENCES `product` (`itemID`);

ALTER TABLE `feedback`
ADD CONSTRAINT `feedback_fk` FOREIGN KEY (`customerID`) REFERENCES `customer` (`customerID`),
    ADD CONSTRAINT `feedback_orderID_fk` FOREIGN KEY (`orderID`) REFERENCES `order_` (`orderID`),
    ADD CONSTRAINT `feedback_staffID_fk` FOREIGN KEY (`staffID`) REFERENCES `staff` (`staffID`);

ALTER TABLE `instruction`
ADD CONSTRAINT `instrucion_fk` FOREIGN KEY (`orderID`) REFERENCES `order_` (`orderID`);

ALTER TABLE `invoice`
ADD CONSTRAINT `invoice_fk1` FOREIGN KEY (`customerAccountID`) REFERENCES `customer_account` (`customerAccountID`),
    ADD CONSTRAINT `invoice_fk2` FOREIGN KEY (`orderID`) REFERENCES `order_` (`orderID`);

ALTER TABLE `jobtitle`
ADD CONSTRAINT `permissionID` FOREIGN KEY (`permissionID`) REFERENCES `permission` (`permissionID`);

ALTER TABLE `order_`
ADD CONSTRAINT `order_fk2` FOREIGN KEY (`discountID`) REFERENCES `discount` (`discountID`),
    ADD CONSTRAINT `order_fk3` FOREIGN KEY (`feedbackID`) REFERENCES `feedback` (`feedbackID`),
    ADD CONSTRAINT `order_fk4` FOREIGN KEY (`customerAccountID`) REFERENCES `customer_account` (`customerAccountID`),
    ADD CONSTRAINT `order_fk5` FOREIGN KEY (`staffAccountID`) REFERENCES `staff_account` (`staffAccountID`);

ALTER TABLE `order_line`
ADD CONSTRAINT `order_line_fk1` FOREIGN KEY (`partNumber`) REFERENCES `spare_part` (`partNumber`),
    ADD CONSTRAINT `order_line_fk2` FOREIGN KEY (`orderID`) REFERENCES `order_` (`orderID`);

ALTER TABLE `product`
ADD CONSTRAINT `lastMod_fk` FOREIGN KEY (`lastModified`) REFERENCES `staff` (`staffID`) ON DELETE NO ACTION ON UPDATE NO ACTION,
    ADD CONSTRAINT `product_fk` FOREIGN KEY (`partNumber`) REFERENCES `spare_part` (`partNumber`);

ALTER TABLE `product_in_cart`
ADD CONSTRAINT `product_in_cart_fk1` FOREIGN KEY (`cartID`) REFERENCES `cart` (`cartID`),
    ADD CONSTRAINT `product_in_cart_fk2` FOREIGN KEY (`itemID`) REFERENCES `product` (`itemID`);

ALTER TABLE `reorder_request`
ADD CONSTRAINT `partNumber_fk` FOREIGN KEY (`partNumber`) REFERENCES `spare_part` (`partNumber`),
    ADD CONSTRAINT `staffID_fk` FOREIGN KEY (`senderID`) REFERENCES `staff` (`staffID`);

ALTER TABLE `shipping_detail`
ADD CONSTRAINT `shipping_detail_fk2` FOREIGN KEY (`delivermanID`) REFERENCES `deliverman` (`delivermanID`),
    ADD CONSTRAINT `shipping_detail_fk3` FOREIGN KEY (`orderID`) REFERENCES `order_` (`orderID`);

ALTER TABLE `spare_part`
ADD CONSTRAINT `lastModify_fk` FOREIGN KEY (`lastModified`) REFERENCES `staff` (`staffID`),
    ADD CONSTRAINT `spare_part_fk1` FOREIGN KEY (`supplierID`) REFERENCES `supplier` (`supplierID`),
    ADD CONSTRAINT `spare_part_fk2` FOREIGN KEY (`categoryID`) REFERENCES `category` (`categoryID`);

ALTER TABLE `staff`
ADD CONSTRAINT `staff_delivermanID_fk` FOREIGN KEY (`delivermanID`) REFERENCES `deliverman` (`delivermanID`),
    ADD CONSTRAINT `staff_fk` FOREIGN KEY (`deptID`) REFERENCES `department` (`deptID`);

ALTER TABLE `staff_account`
ADD CONSTRAINT `staffaccount_staffID_fk` FOREIGN KEY (`staffID`) REFERENCES `staff` (`staffID`);

ALTER TABLE `staff_account_permission`
ADD CONSTRAINT `fk2` FOREIGN KEY (`staffAccountID`) REFERENCES `staff_account` (`staffAccountID`),
    ADD CONSTRAINT `staff_account_permission_fk1` FOREIGN KEY (`permissionID`) REFERENCES `permission` (`permissionID`),
    ADD CONSTRAINT `staff_account_permission_fk2` FOREIGN KEY (`staffAccountID`) REFERENCES `staff_account` (`staffAccountID`);

ALTER TABLE `staff_login_history`
ADD CONSTRAINT `staff_login_history_fk` FOREIGN KEY (`staffAccountID`) REFERENCES `staff_account` (`staffAccountID`);

ALTER TABLE `supplier`
ADD CONSTRAINT `country_fk` FOREIGN KEY (`country`) REFERENCES `countries` (`country`) ON DELETE NO ACTION ON UPDATE NO ACTION;

CREATE SQL SECURITY INVOKER VIEW `shippedordertotals` AS
SELECT `o`.`orderID` AS `orderID`, `ca`.`customerAccountID` AS `CustomerAccountID`, `cu`.`customerID` AS `CustomerID`, concat(`cu`.`firstName`,' ',`cu`.`lastName`) AS `CustomerName`, `o`.`orderDate` AS `orderDate`, `o`.`status` AS `OrderStatus`, round(case when `d`.`percentage` is not null then sum(`ol`.`quantity` * `ol`.`orderUnitPrice`) * (1 - `d`.`percentage` / 100) else sum(`ol`.`quantity` * `ol`.`orderUnitPrice`) end,2) AS `orderTotal` FROM (((((`order_` `o` join `customer_account` `ca` on(`o`.`customerAccountID` = `ca`.`customerAccountID`)) join `customer` `cu` on(`ca`.`customerID` = `cu`.`customerID`)) join `order_line` `ol` on(`o`.`orderID` = `ol`.`orderID`)) join `product` `p` on(`ol`.`partNumber` = `p`.`partNumber`)) left join `discount` `d` on(`o`.`discountID` = `d`.`discountID`)) WHERE `o`.`status` = 'Shipped' GROUP BY `o`.`orderID`, `ca`.`customerAccountID`, `cu`.`customerID`, `cu`.`firstName`, `cu`.`lastName`, `o`.`orderDate`, `o`.`status` ;
