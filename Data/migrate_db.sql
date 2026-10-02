-- ============================================================
-- Arcangel POS - Migracion / Actualizacion de Base de Datos
-- ============================================================
-- Script SEGURO e IDEMPOTENTE: se puede ejecutar tantas veces
-- como se quiera. NO elimina tablas, NO borra datos.
--
--  - Crea las tablas que falten (CREATE TABLE IF NOT EXISTS)
--  - Agrega SOLO las columnas que falten (ALTER TABLE ADD COLUMN)
--  - Inserta datos base solo si faltan (INSERT ... WHERE NOT EXISTS)
--
-- Compatible con MySQL 8.0+
-- ============================================================

CREATE DATABASE IF NOT EXISTS `arcangelv2`;
USE `arcangelv2`;

SET NAMES utf8mb4;

-- ============================================================
-- 1. TABLAS
-- ============================================================

CREATE TABLE IF NOT EXISTS `amount_payments` (
  `id` bigint NOT NULL AUTO_INCREMENT,
  `id_payment` bigint NOT NULL,
  `id_mean_payment` int NOT NULL,
  `amount` varchar(255) NOT NULL,
  `id_store` int NOT NULL,
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

CREATE TABLE IF NOT EXISTS `caja` (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `id_store` int NULL DEFAULT NULL,
  `initial` int NOT NULL,
  `closure` int NULL DEFAULT NULL,
  `fecha` date NOT NULL,
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `clients` (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `documento` varchar(255) NOT NULL,
  `nombres` varchar(255) NOT NULL,
  `telefono` varchar(255) NULL DEFAULT NULL,
  `correo` varchar(255) NULL DEFAULT NULL,
  `direccion` varchar(255) NULL DEFAULT NULL,
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `discounts` (
  `id` bigint NOT NULL AUTO_INCREMENT,
  `id_sale` bigint NULL DEFAULT NULL,
  `id_pre_sale` bigint NULL DEFAULT NULL,
  `id_reservation` bigint NULL DEFAULT NULL,
  `amount` varchar(255) NOT NULL,
  `percent` varchar(255) NOT NULL,
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

CREATE TABLE IF NOT EXISTS `means_of_payment` (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `nombre` varchar(255) NOT NULL,
  `status` bit(1) NOT NULL DEFAULT b'1',
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `payments` (
  `id` bigint NOT NULL AUTO_INCREMENT,
  `id_sale` bigint NULL DEFAULT NULL,
  `id_pre_sale` bigint NULL DEFAULT NULL,
  `id_reservation` bigint NULL DEFAULT NULL,
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

CREATE TABLE IF NOT EXISTS `permissions` (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `name` varchar(255) NOT NULL,
  `guard_name` varchar(255) NOT NULL DEFAULT 'web',
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`),
  UNIQUE INDEX `permissions_name_guard_name_unique`(`name`, `guard_name`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `pre_sales` (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `id_cliente` int NOT NULL,
  `precio_total` varchar(255) NOT NULL,
  `descuento` varchar(255) NOT NULL,
  `id_pago` int NOT NULL DEFAULT 0,
  `id_usuario` int NOT NULL,
  `id_store` int NOT NULL,
  `observaciones` text NULL,
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `pre_sales_products` (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `id_sale` int NOT NULL,
  `id_product` int NULL DEFAULT NULL,
  `cantidad` int NOT NULL,
  `precio` int NOT NULL,
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `products` (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `id_store` int NOT NULL,
  `name` varchar(255) NOT NULL,
  `quantity` int NOT NULL,
  `quantity_old` int NULL DEFAULT 0,
  `price_sale` varchar(255) NOT NULL,
  `id_clasification` int NULL DEFAULT NULL,
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `providers` (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `id_store` bigint NULL DEFAULT NULL,
  `nombre` varchar(255) NOT NULL,
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `reservations` (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `date_vencimiento` datetime NOT NULL,
  `id_cliente` int NOT NULL,
  `precio_total` varchar(255) NOT NULL,
  `descuento` varchar(255) NOT NULL,
  `id_pago` int NOT NULL,
  `id_usuario` int NOT NULL,
  `id_store` int NULL DEFAULT NULL,
  `observacion` text NULL,
  `id_vendedor` bigint UNSIGNED NULL DEFAULT NULL,
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `reserved_products` (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `id_reservation` int NOT NULL,
  `cantidad` int NOT NULL,
  `id_product` bigint NOT NULL,
  `precio` int NOT NULL,
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `roles` (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `name` varchar(255) NOT NULL,
  `guard_name` varchar(255) NOT NULL,
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`),
  UNIQUE INDEX `roles_name_guard_name_unique`(`name`, `guard_name`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `sales` (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `id_cliente` int NOT NULL,
  `precio_total` varchar(255) NOT NULL,
  `descuento` varchar(255) NOT NULL,
  `observaciones` text NULL,
  `id_pago` int NOT NULL,
  `id_usuario` int NOT NULL,
  `id_vendedor` bigint UNSIGNED NULL DEFAULT NULL,
  `id_store` int NULL DEFAULT NULL,
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `sales_products` (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `id_sale` int NOT NULL,
  `cantidad` int NOT NULL,
  `id_product` bigint NULL DEFAULT NULL,
  `precio` int NOT NULL,
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `stores` (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `nombre` varchar(255) NOT NULL,
  `nit` varchar(255) NOT NULL,
  `direccion` varchar(255) NULL DEFAULT NULL,
  `telefonos` varchar(255) NULL DEFAULT NULL,
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `users` (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `name` varchar(255) NOT NULL,
  `email` varchar(255) NOT NULL,
  `email_verified_at` timestamp NULL DEFAULT NULL,
  `password` varchar(255) NOT NULL,
  `remember_token` varchar(100) NULL DEFAULT NULL,
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  `user_name` varchar(255) NOT NULL,
  `status` int NOT NULL DEFAULT 0,
  `store` int NULL DEFAULT NULL,
  PRIMARY KEY (`id`),
  UNIQUE INDEX `users_email_unique`(`email`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `vendedores` (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `nombre` varchar(255) NOT NULL,
  `activo` tinyint(1) NOT NULL DEFAULT 1,
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

-- Tablas de modulos (se crean si faltan)
CREATE TABLE IF NOT EXISTS `bonos` (
  `id` INT AUTO_INCREMENT PRIMARY KEY,
  `codigo` VARCHAR(50) UNIQUE NOT NULL,
  `tipo` VARCHAR(20) NOT NULL,
  `valor` DECIMAL(10,2) NOT NULL,
  `fecha_inicio` DATETIME NULL,
  `fecha_fin` DATETIME NULL,
  `status` VARCHAR(20) DEFAULT 'ACTIVO',
  `id_sale_used` BIGINT UNSIGNED NULL,
  `created_at` DATETIME DEFAULT CURRENT_TIMESTAMP,
  `updated_at` DATETIME DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `commission_settings` (
  `id` INT AUTO_INCREMENT PRIMARY KEY,
  `tipo` VARCHAR(50) DEFAULT 'POR_VENTA',
  `minimo_cantidad` INT DEFAULT 0,
  `minimo_valor` DECIMAL(10,2) DEFAULT 0,
  `valor_comision` DECIMAL(10,2) DEFAULT 0,
  `es_porcentaje` BOOLEAN DEFAULT FALSE
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `returns` (
  `id` INT AUTO_INCREMENT PRIMARY KEY,
  `id_sale` INT NOT NULL,
  `total_returned` DECIMAL(10,2) NOT NULL,
  `user_id` INT DEFAULT 1,
  `return_date` DATETIME DEFAULT CURRENT_TIMESTAMP
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `vouchers` (
  `id` INT AUTO_INCREMENT PRIMARY KEY,
  `descripcion` VARCHAR(255),
  `proveedor` VARCHAR(255),
  `valor` DECIMAL(10,2) NOT NULL,
  `status` VARCHAR(20) DEFAULT 'ACTIVO',
  `created_at` DATETIME DEFAULT CURRENT_TIMESTAMP
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

-- ============================================================
-- 2. COLUMNAS FALTANTES (ALTER TABLE ADD COLUMN)
-- ============================================================
-- MySQL no soporta "ADD COLUMN IF NOT EXISTS", por eso se usa
-- un procedimiento que verifica en INFORMATION_SCHEMA.
-- ============================================================

DROP PROCEDURE IF EXISTS `sp_add_column_if_not_exists`;
DELIMITER $$
CREATE PROCEDURE `sp_add_column_if_not_exists`(
  IN p_table VARCHAR(64),
  IN p_column VARCHAR(64),
  IN p_ddl VARCHAR(255)
)
BEGIN
  IF NOT EXISTS (
    SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE()
      AND TABLE_NAME = p_table
      AND COLUMN_NAME = p_column
  ) THEN
    SET @ddl = CONCAT('ALTER TABLE `', p_table, '` ADD COLUMN `', p_column, '` ', p_ddl);
    PREPARE stmt FROM @ddl;
    EXECUTE stmt;
    DEALLOCATE PREPARE stmt;
  END IF;
END$$
DELIMITER ;

-- Tabla: vouchers (columnas opcionales esperadas por la app)
CALL `sp_add_column_if_not_exists`('vouchers', 'id_cost_type', 'INT NOT NULL DEFAULT 1');
CALL `sp_add_column_if_not_exists`('vouchers', 'id_store', 'INT NOT NULL DEFAULT 1');

-- Limpieza del procedimiento
DROP PROCEDURE IF EXISTS `sp_add_column_if_not_exists`;

-- ============================================================
-- 3. DATOS BASE (solo si faltan)
-- ============================================================

INSERT INTO `stores` (id, nombre, nit, direccion, telefonos, created_at, updated_at)
SELECT 1, 'ARCANGEL SHOP', '1023869409-3', 'Cr. 101 #71B-62', '757 1606 / 3238154815', NOW(), NOW()
WHERE NOT EXISTS (SELECT 1 FROM `stores` WHERE id = 1);

INSERT INTO `roles` (id, name, guard_name, created_at, updated_at)
SELECT 1, 'Admin', 'web', NOW(), NOW()
WHERE NOT EXISTS (SELECT 1 FROM `roles` WHERE id = 1);

INSERT INTO `users` (id, name, email, email_verified_at, password, remember_token, created_at, updated_at, user_name, status, store)
SELECT 1, 'Administrador', 'admin@arcangel.com', NULL, '$2a$12$FzubyeApmZaj8hJSbAGFp.LzHb5nmP5S/VTleeZVfPMYKsy2AzmQ2', NULL, NOW(), NOW(), 'admin', 0, 1
WHERE NOT EXISTS (SELECT 1 FROM `users` WHERE id = 1);

INSERT INTO `means_of_payment` (id, nombre, status, created_at, updated_at)
SELECT 1, 'Efectivo', b'1', NOW(), NOW()
WHERE NOT EXISTS (SELECT 1 FROM `means_of_payment` WHERE id = 1);

INSERT INTO `means_of_payment` (id, nombre, status, created_at, updated_at)
SELECT 2, 'Tarjeta de Crédito', b'1', NOW(), NOW()
WHERE NOT EXISTS (SELECT 1 FROM `means_of_payment` WHERE id = 2);

INSERT INTO `means_of_payment` (id, nombre, status, created_at, updated_at)
SELECT 3, 'Tarjeta de Débito', b'1', NOW(), NOW()
WHERE NOT EXISTS (SELECT 1 FROM `means_of_payment` WHERE id = 3);

INSERT INTO `means_of_payment` (id, nombre, status, created_at, updated_at)
SELECT 4, 'Transferencia', b'1', NOW(), NOW()
WHERE NOT EXISTS (SELECT 1 FROM `means_of_payment` WHERE id = 4);

INSERT INTO `clients` (id, documento, nombres, telefono, correo, direccion, created_at, updated_at)
SELECT 1, '1', 'Cliente General', '000', 'na@na.com', 'N/A', NOW(), NOW()
WHERE NOT EXISTS (SELECT 1 FROM `clients` WHERE id = 1);

INSERT INTO `commission_settings` (tipo, minimo_cantidad, minimo_valor, valor_comision, es_porcentaje)
SELECT 'POR_VENTA', 0, 0, 0, FALSE
WHERE NOT EXISTS (SELECT 1 FROM `commission_settings`);