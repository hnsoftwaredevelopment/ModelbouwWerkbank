-- KAN-420: the complete schema of a new ModelbouwWerkbank database. Run by DatabaseCreator inside the new, empty
-- database (the app selects it first). Works on MySQL 8+ and MariaDB 10.6+, so this file holds no owner accounts,
-- no version comments, no counter start values and no database name. The app handles DELIMITER lines, as the
-- mysql client does. DatabaseCreatorTests checks these rules.
-- Keep this file in step with the live schema: a column added in the app needs a line here as well.

CREATE TABLE `currency` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `Code` varchar(4) COLLATE utf8mb4_general_ci NOT NULL DEFAULT '',
  `Symbol` varchar(2) COLLATE utf8mb4_general_ci NOT NULL DEFAULT '',
  `Name` varchar(45) COLLATE utf8mb4_general_ci NOT NULL,
  `ConversionRate` double(6,4) DEFAULT '1.0000',
  `Created` datetime DEFAULT CURRENT_TIMESTAMP,
  `Modified` datetime DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`Id`),
  UNIQUE KEY `currency_Code` (`Code`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `country` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `Code` varchar(4) COLLATE utf8mb4_general_ci DEFAULT '',
  `Defaultcurrency_Symbol` varchar(2) COLLATE utf8mb4_general_ci NOT NULL DEFAULT '€',
  `Name` varchar(45) COLLATE utf8mb4_general_ci DEFAULT NULL,
  `Defaultcurrency_Id` int DEFAULT NULL,
  `Created` datetime DEFAULT CURRENT_TIMESTAMP,
  `Modified` datetime DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`Id`),
  UNIQUE KEY `country_Code_UNIQUE` (`Code`),
  KEY `FK_Country_Currency_Id` (`Defaultcurrency_Id`),
  CONSTRAINT `FK_Country_Currency_Id` FOREIGN KEY (`Defaultcurrency_Id`) REFERENCES `currency` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `brand` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `Name` varchar(100) COLLATE utf8mb4_general_ci NOT NULL DEFAULT '',
  `Modified` datetime DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  `Created` datetime DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (`Id`),
  UNIQUE KEY `brand_Name` (`Name`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `unit` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `Name` varchar(25) COLLATE utf8mb4_general_ci DEFAULT '',
  `Created` datetime DEFAULT CURRENT_TIMESTAMP,
  `Modified` datetime DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`Id`),
  UNIQUE KEY `unit_Name` (`Name`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `category` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `ParentId` int DEFAULT NULL,
  `Name` varchar(55) COLLATE utf8mb4_general_ci DEFAULT NULL,
  `Created` datetime DEFAULT CURRENT_TIMESTAMP,
  `Modified` datetime DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`Id`),
  KEY `Name` (`Name`),
  KEY `category_category_FK` (`ParentId`),
  CONSTRAINT `category_category_FK` FOREIGN KEY (`ParentId`) REFERENCES `category` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `storage` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `ParentId` int DEFAULT NULL,
  `FullPath` varchar(400) COLLATE utf8mb4_general_ci DEFAULT NULL,
  `Name` varchar(150) COLLATE utf8mb4_general_ci DEFAULT NULL,
  `Created` datetime DEFAULT CURRENT_TIMESTAMP,
  `Modified` datetime DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`Id`),
  KEY `storage_storage_FK` (`ParentId`),
  CONSTRAINT `storage_storage_FK` FOREIGN KEY (`ParentId`) REFERENCES `storage` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `contacttype` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `Name` varchar(50) COLLATE utf8mb4_general_ci DEFAULT '',
  `Created` datetime DEFAULT CURRENT_TIMESTAMP,
  `Modified` datetime DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`Id`),
  KEY `Name` (`Name`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `supplier` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `Code` varchar(20) COLLATE utf8mb4_general_ci DEFAULT NULL,
  `Name` varchar(150) COLLATE utf8mb4_general_ci DEFAULT NULL,
  `Address1` varchar(150) COLLATE utf8mb4_general_ci DEFAULT NULL,
  `Address2` varchar(150) COLLATE utf8mb4_general_ci DEFAULT NULL,
  `Zip` varchar(15) COLLATE utf8mb4_general_ci DEFAULT NULL,
  `City` varchar(40) COLLATE utf8mb4_general_ci DEFAULT NULL,
  `Url` varchar(255) COLLATE utf8mb4_general_ci DEFAULT NULL,
  `ShippingCosts` double DEFAULT '0',
  `MinShippingCosts` double DEFAULT '0',
  `OrderCosts` double DEFAULT '0',
  `MinOrderCosts` double DEFAULT '0',
  `GeneralEmail` varchar(250) COLLATE utf8mb4_general_ci DEFAULT NULL,
  `GeneralPhone` varchar(20) COLLATE utf8mb4_general_ci DEFAULT NULL,
  `Memo` longtext COLLATE utf8mb4_general_ci,
  `Currency_Id` int DEFAULT '1',
  `Country_Id` int DEFAULT '1',
  `Created` datetime DEFAULT CURRENT_TIMESTAMP,
  `Modified` datetime DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`Id`),
  UNIQUE KEY `supplier_Code` (`Code`),
  KEY `Currency_Id` (`Currency_Id`),
  KEY `Country_Id` (`Country_Id`),
  CONSTRAINT `FK_Supplier_Country_Id` FOREIGN KEY (`Country_Id`) REFERENCES `country` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `FK_Supplier_Currency_Id` FOREIGN KEY (`Currency_Id`) REFERENCES `currency` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `suppliercontact` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `Supplier_Id` int DEFAULT '0',
  `Name` varchar(150) COLLATE utf8mb4_general_ci DEFAULT '',
  `Contacttype_Id` int DEFAULT '1',
  `Mail` varchar(150) COLLATE utf8mb4_general_ci DEFAULT '',
  `Phone` varchar(150) COLLATE utf8mb4_general_ci DEFAULT '',
  `Created` datetime DEFAULT CURRENT_TIMESTAMP,
  `Modified` datetime DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`Id`),
  KEY `Supplier_Id` (`Supplier_Id`),
  KEY `Contacttype_Id` (`Contacttype_Id`),
  KEY `Name` (`Name`),
  CONSTRAINT `FK_SupContact_Contacttype_Id` FOREIGN KEY (`Contacttype_Id`) REFERENCES `contacttype` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `FK_SupContact_Supplier_Id` FOREIGN KEY (`Supplier_Id`) REFERENCES `supplier` (`Id`) ON DELETE CASCADE ON UPDATE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `product` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `Code` varchar(30) COLLATE utf8mb4_general_ci DEFAULT NULL,
  `Name` varchar(150) COLLATE utf8mb4_general_ci DEFAULT NULL,
  `Dimensions` varchar(150) COLLATE utf8mb4_general_ci DEFAULT '',
  `Price` double DEFAULT '0',
  `MinimalStock` double DEFAULT '0',
  `StandardOrderQuantity` double DEFAULT '0',
  `ProjectCosts` int DEFAULT '0',
  `Unit_Id` int DEFAULT NULL,
  `ImageRotationAngle` varchar(4) COLLATE utf8mb4_general_ci DEFAULT '0',
  `Image` longblob,
  `Brand_Id` int DEFAULT NULL,
  `Category_Id` int DEFAULT NULL,
  `Storage_Id` int DEFAULT '1',
  `Memo` longtext COLLATE utf8mb4_general_ci,
  `Hide` tinyint(1) DEFAULT '0',
  `Created` datetime DEFAULT CURRENT_TIMESTAMP,
  `Modified` datetime DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`Id`),
  UNIQUE KEY `Code` (`Code`),
  KEY `Brand_Id` (`Brand_Id`),
  KEY `Category_Id` (`Category_Id`),
  KEY `Unit_Id` (`Unit_Id`),
  KEY `Storage_Id` (`Storage_Id`),
  CONSTRAINT `product_brand_FK` FOREIGN KEY (`Brand_Id`) REFERENCES `brand` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `product_category_FK` FOREIGN KEY (`Category_Id`) REFERENCES `category` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `product_storage_FK` FOREIGN KEY (`Storage_Id`) REFERENCES `storage` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `product_unit_FK` FOREIGN KEY (`Unit_Id`) REFERENCES `unit` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `productsupplier` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `Product_Id` int NOT NULL DEFAULT '0',
  `Supplier_Id` int NOT NULL DEFAULT '0',
  `ProductNumber` varchar(150) COLLATE utf8mb4_general_ci DEFAULT NULL,
  `ProductName` varchar(150) COLLATE utf8mb4_general_ci DEFAULT NULL,
  `Price` decimal(11,6) DEFAULT '0.000000',
  `Url` varchar(1024) COLLATE utf8mb4_general_ci DEFAULT NULL,
  `PreferredSupplier` tinyint(1) NOT NULL DEFAULT '0',
  `Created` datetime DEFAULT CURRENT_TIMESTAMP,
  `Modified` datetime DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`Id`),
  KEY `Product_Id` (`Product_Id`),
  KEY `Supplier_Id` (`Supplier_Id`),
  CONSTRAINT `FK_ProdSupplier_Product_Id` FOREIGN KEY (`Product_Id`) REFERENCES `product` (`Id`) ON DELETE CASCADE ON UPDATE RESTRICT,
  CONSTRAINT `FK_ProdSupplier_Supplier_Id` FOREIGN KEY (`Supplier_Id`) REFERENCES `supplier` (`Id`) ON DELETE CASCADE ON UPDATE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `project` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `Code` varchar(20) COLLATE utf8mb4_general_ci NOT NULL DEFAULT '',
  `Name` varchar(150) COLLATE utf8mb4_general_ci DEFAULT '',
  `StartDate` date DEFAULT NULL,
  `EndDate` date DEFAULT NULL,
  `ExpectedTime` int DEFAULT NULL,
  `Image` longblob,
  `ImageRotationAngle` varchar(4) COLLATE utf8mb4_general_ci DEFAULT '0',
  `Closed` tinyint DEFAULT '0',
  `Memo` longtext COLLATE utf8mb4_general_ci,
  `Created` datetime DEFAULT CURRENT_TIMESTAMP,
  `Modified` datetime DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `worktype` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `ParentId` int DEFAULT NULL,
  `Name` char(150) COLLATE utf8mb4_general_ci DEFAULT NULL,
  PRIMARY KEY (`Id`),
  KEY `worktype_worktype_FK` (`ParentId`),
  CONSTRAINT `worktype_worktype_FK` FOREIGN KEY (`ParentId`) REFERENCES `worktype` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `time` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `project_Id` int NOT NULL DEFAULT '0',
  `worktype_Id` int NOT NULL DEFAULT '0',
  `WorkDate` date NOT NULL,
  `StartTime` time DEFAULT NULL,
  `EndTime` time DEFAULT NULL,
  `Comment` varchar(1050) COLLATE utf8mb4_general_ci NOT NULL DEFAULT '',
  `Created` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `Modified` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`Id`),
  KEY `FK_TimeProject_Id` (`project_Id`),
  KEY `FK_TimeWorktype_Id` (`worktype_Id`),
  CONSTRAINT `FK_TimeProject_Id` FOREIGN KEY (`project_Id`) REFERENCES `project` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `FK_TimeWorktype_Id` FOREIGN KEY (`worktype_Id`) REFERENCES `worktype` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `productusage` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `project_Id` int NOT NULL DEFAULT '0',
  `product_Id` int NOT NULL DEFAULT '0',
  `UsageDate` date NOT NULL,
  `AmountUsed` double NOT NULL DEFAULT '0',
  `Comment` varchar(1050) COLLATE utf8mb4_general_ci DEFAULT NULL,
  `Created` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `Modifed` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`Id`),
  KEY `FK_Project_Id` (`project_Id`),
  KEY `FK_Product_Id` (`product_Id`),
  CONSTRAINT `FK_ProductProduct_Id` FOREIGN KEY (`product_Id`) REFERENCES `product` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `FK_ProductProject_Id` FOREIGN KEY (`project_Id`) REFERENCES `project` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `supplyorder` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `Supplier_Id` int DEFAULT '0',
  `Currency_Id` int DEFAULT '0',
  `OrderNumber` varchar(50) COLLATE utf8mb4_general_ci DEFAULT NULL,
  `OrderDate` date DEFAULT NULL,
  `CurrencySymbol` varchar(2) COLLATE utf8mb4_general_ci DEFAULT '€',
  `CurrencyConversionRate` double(6,4) DEFAULT '0.0000',
  `ShippingCosts` double DEFAULT '0',
  `OrderCosts` double DEFAULT '0',
  `Memo` longtext COLLATE utf8mb4_general_ci,
  `Closed` tinyint DEFAULT '0',
  `ClosedDate` date DEFAULT NULL,
  `Created` datetime DEFAULT CURRENT_TIMESTAMP,
  `Modified` datetime DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`Id`),
  KEY `OrderNumber` (`OrderNumber`),
  KEY `FK_Order_Supplier_Id` (`Supplier_Id`),
  KEY `supplyorder_currency_FK` (`Currency_Id`),
  CONSTRAINT `FK_Order_Supplier_Id` FOREIGN KEY (`Supplier_Id`) REFERENCES `supplier` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `supplyorder_currency_FK` FOREIGN KEY (`Currency_Id`) REFERENCES `currency` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `supplyorderline` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `Supplyorder_Id` int DEFAULT '0',
  `Product_Id` int DEFAULT '0',
  `SupplierProductName` varchar(150) COLLATE utf8mb4_general_ci DEFAULT '',
  `Amount` double DEFAULT '0',
  `OpenAmount` double DEFAULT '0',
  `Price` decimal(11,6) DEFAULT '0.000000',
  `RealRowTotal` decimal(11,6) DEFAULT '0.000000',
  `Closed` tinyint DEFAULT '0',
  `ClosedDate` date DEFAULT NULL,
  `Created` datetime DEFAULT CURRENT_TIMESTAMP,
  `Modified` datetime DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`Id`),
  KEY `FK_OrderRow_Supplyorder_Id` (`Supplyorder_Id`),
  KEY `FK_OrderRow_Product_Id` (`Product_Id`),
  CONSTRAINT `FK_OrderRow_Product_Id` FOREIGN KEY (`Product_Id`) REFERENCES `product` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `FK_OrderRow_Supplyorder_Id` FOREIGN KEY (`Supplyorder_Id`) REFERENCES `supplyorder` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `stocklog` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `product_Id` int NOT NULL DEFAULT '0',
  `supplyorder_Id` int DEFAULT NULL,
  `supplyorderline_Id` int DEFAULT NULL,
  `productusage_Id` int DEFAULT NULL,
  `AmountReceived` double DEFAULT '0',
  `AmountUsed` double DEFAULT '0',
  `AmountCorrection` double DEFAULT '0',
  `LogDate` date DEFAULT NULL,
  `Created` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `Modified` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`Id`),
  KEY `FK_StockLog_Product_Id` (`product_Id`),
  KEY `stocklog_productusage_FK` (`productusage_Id`),
  KEY `stocklog_supplyorder_FK` (`supplyorder_Id`),
  KEY `stocklog_supplyorderline_FK` (`supplyorderline_Id`),
  CONSTRAINT `FK_StockLog_Product_Id` FOREIGN KEY (`product_Id`) REFERENCES `product` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `stocklog_productusage_FK` FOREIGN KEY (`productusage_Id`) REFERENCES `productusage` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `stocklog_supplyorder_FK` FOREIGN KEY (`supplyorder_Id`) REFERENCES `supplyorder` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `stocklog_supplyorderline_FK` FOREIGN KEY (`supplyorderline_Id`) REFERENCES `supplyorderline` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE `settings` (
  `Key` varchar(100) COLLATE utf8mb4_general_ci NOT NULL,
  `Value` text COLLATE utf8mb4_general_ci,
  PRIMARY KEY (`Key`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE SQL SECURITY INVOKER VIEW `view_supplyorder` AS
SELECT so.Id, so.Supplier_Id, s.Name AS SupplierName, s.ShippingCosts, s.MinShippingCosts, s.OrderCosts,
  s.Currency_Id AS DefaulCurrencyIdSupplier, cs.Symbol AS DefaulCurrencySymbolSupplier,
  cs.ConversionRate AS DefaulCurrencyConversionRateSupplier, so.Currency_Id, c.Symbol AS DefaultOrderCurrencySymbol,
  c.ConversionRate AS DefaultOrderConversionRate, so.OrderNumber, so.OrderDate, so.CurrencySymbol AS OrderCurrencySymbol,
  so.CurrencyConversionRate AS OrderConversionRate, so.ShippingCosts AS OrderShippingCosts, so.OrderCosts AS OrderOrderCosts,
  so.Closed, so.ClosedDate, so.Memo,
  EXISTS ( SELECT 1 FROM stocklog sl WHERE sl.supplyorder_Id = so.Id ) AS HasStockLog
FROM supplyorder so
  JOIN supplier s ON so.Supplier_Id = s.Id
  JOIN currency c ON so.Currency_Id = c.Id
  JOIN currency cs ON s.Currency_Id = cs.Id;

CREATE SQL SECURITY INVOKER VIEW `view_time` AS
SELECT t.Id, t.project_Id AS ProjectId, p.Name AS ProjectName, t.worktype_Id AS WorktypeId, w.Name AS WorktypeName,
  DATE_FORMAT( t.WorkDate, '%d-%m-%Y' ) AS WorkDate,
  LEFT( t.StartTime, LENGTH( t.StartTime ) - 3 ) AS StartTime,
  LEFT( t.EndTime, LENGTH( t.EndTime ) - 3 ) AS EndTime,
  ( ( LEFT( LEFT( t.EndTime, LENGTH( t.EndTime ) - 3 ), 2 ) * 60 ) + RIGHT( LEFT( t.EndTime, LENGTH( t.EndTime ) - 3 ), 2 ) )
    - ( ( LEFT( LEFT( t.StartTime, LENGTH( t.StartTime ) - 3 ), 2 ) * 60 ) + RIGHT( LEFT( t.StartTime, LENGTH( t.StartTime ) - 3 ), 2 ) ) AS ElapsedMinutes,
  CONCAT(
    ( ( ( LEFT( LEFT( t.EndTime, LENGTH( t.EndTime ) - 3 ), 2 ) * 60 ) + RIGHT( LEFT( t.EndTime, LENGTH( t.EndTime ) - 3 ), 2 ) )
      - ( ( LEFT( LEFT( t.StartTime, LENGTH( t.StartTime ) - 3 ), 2 ) * 60 ) + RIGHT( LEFT( t.StartTime, LENGTH( t.StartTime ) - 3 ), 2 ) ) ) DIV 60,
    ':',
    LPAD( ( ( ( LEFT( LEFT( t.EndTime, LENGTH( t.EndTime ) - 3 ), 2 ) * 60 ) + RIGHT( LEFT( t.EndTime, LENGTH( t.EndTime ) - 3 ), 2 ) )
      - ( ( LEFT( LEFT( t.StartTime, LENGTH( t.StartTime ) - 3 ), 2 ) * 60 ) + RIGHT( LEFT( t.StartTime, LENGTH( t.StartTime ) - 3 ), 2 ) ) ) % 60, 2, '0' ) ) AS ElapsedTime,
  t.Comment, YEAR( t.WorkDate ) AS `Year`, MONTH( t.WorkDate ) AS `Month`, WEEKDAY( t.WorkDate ) AS Workday,
  DATE_FORMAT( t.WorkDate, '%Y%m' ) AS YearMonth,
  CONCAT( YEAR( t.WorkDate ), LPAD( WEEKDAY( t.WorkDate ), 2, '0' ) ) AS YearWorkday,
  CONCAT( DATE_FORMAT( t.WorkDate, '%Y%m%d' ), DATE_FORMAT( t.StartTime, '%H%i' ) ) AS SortIndex
FROM `time` t
  JOIN project p ON t.project_Id = p.Id
  JOIN worktype w ON t.worktype_Id = w.Id
ORDER BY CONCAT( DATE_FORMAT( t.WorkDate, '%Y%m%d' ), DATE_FORMAT( t.StartTime, '%H%i' ) );

DELIMITER ;;

CREATE FUNCTION `GetCategoryPath`( `category_id` INT ) RETURNS text CHARSET utf8mb4
    DETERMINISTIC
    READS SQL DATA
    COMMENT 'Get breadcrumb path for selected categoryId'
BEGIN
    DECLARE category_path TEXT;
    DECLARE parent_id INT;
    DECLARE category_name TEXT;

    SELECT Name, ParentId INTO category_name, parent_id FROM category WHERE Id = category_id;
    SET category_path = category_name;

    WHILE parent_id IS NOT NULL DO
        SELECT Name, ParentId INTO category_name, parent_id FROM category WHERE Id = parent_id;
        SET category_path = CONCAT( category_name, ' \\ ', category_path );
    END WHILE;

    RETURN category_path;
END ;;

CREATE FUNCTION `GetStockLocationPath`( `stocklocation_Id` INT ) RETURNS text CHARSET utf8mb4
    DETERMINISTIC
    READS SQL DATA
    COMMENT 'Get the breadcrumb path for the selected storage location id'
BEGIN
    DECLARE stocklocation_path TEXT;
    DECLARE parent_id INT;
    DECLARE stocklocation_name TEXT;

    SELECT Name, ParentId INTO stocklocation_name, parent_id FROM storage WHERE Id = stocklocation_Id;
    SET stocklocation_path = stocklocation_name;

    WHILE parent_id IS NOT NULL DO
        SELECT Name, ParentId INTO stocklocation_name, parent_id FROM storage WHERE Id = parent_id;
        SET stocklocation_path = CONCAT( stocklocation_name, ' \\ ', stocklocation_path );
    END WHILE;

    RETURN stocklocation_path;
END ;;

CREATE PROCEDURE `GetProductsByProject`( IN SelectedProjectId INT )
BEGIN
    SELECT pu.Id, pu.project_Id, pu.product_Id, p.Name, pu.AmountUsed, pu.UsageDate, pu.Comment
    FROM productusage pu
    LEFT JOIN product p ON pu.product_Id = p.Id
    WHERE pu.project_Id = SelectedProjectId;
END ;;

CREATE PROCEDURE `GetProjectEndDate`( IN p_ProductId INT )
BEGIN
    DECLARE totalWorkedHours DOUBLE;
    DECLARE averageHoursPerWeek DOUBLE;
    DECLARE elapsedDays INT;
    DECLARE requiredWeeks DOUBLE;
    DECLARE projectedEndDate DATE;
    DECLARE totalEstimatedHours DOUBLE;

    SELECT ExpectedTime INTO totalEstimatedHours FROM project WHERE Id = p_ProductId;

    SELECT SUM( TIMESTAMPDIFF( MINUTE, StartTime, EndTime ) / 60 ) INTO totalWorkedHours
    FROM `time`
    WHERE project_Id = p_ProductId AND StartTime IS NOT NULL AND EndTime IS NOT NULL;

    SELECT DATEDIFF( CURDATE(), MIN( WorkDate ) ) INTO elapsedDays FROM `time` WHERE project_Id = p_ProductId;

    SET averageHoursPerWeek = IF( elapsedDays > 0, ( totalWorkedHours / ( elapsedDays / 7 ) ), 0 );
    SET requiredWeeks = IF( averageHoursPerWeek > 0, ( totalEstimatedHours - totalWorkedHours ) / averageHoursPerWeek, NULL );
    SET projectedEndDate = DATE_ADD( CURDATE(), INTERVAL requiredWeeks * 7 DAY );

    SELECT projectedEndDate AS ProjectedEndDate;
END ;;

DELIMITER ;
