-- Arcangel POS - Initial Database Setup
-- Compatible with MySQL 8.0+

CREATE DATABASE IF NOT EXISTS `arcangelv2`;
USE `arcangelv2`;

SET NAMES utf8mb4;
SET FOREIGN_KEY_CHECKS = 0;

-- ----------------------------
-- Table structures
-- ----------------------------

DROP TABLE IF EXISTS `amount_payments`;
CREATE TABLE `amount_payments`  (
  `id` bigint NOT NULL AUTO_INCREMENT,
  `id_payment` bigint NOT NULL,
  `id_mean_payment` int NOT NULL,
  `amount` varchar(255) NOT NULL,
  `id_store` int NOT NULL,
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

DROP TABLE IF EXISTS `caja`;
CREATE TABLE `caja`  (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `id_store` int NULL DEFAULT NULL,
  `initial` int NOT NULL,
  `closure` int NULL DEFAULT NULL,
  `fecha` date NOT NULL,
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

DROP TABLE IF EXISTS `clients`;
CREATE TABLE `clients`  (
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

DROP TABLE IF EXISTS `discounts`;
CREATE TABLE `discounts`  (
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

DROP TABLE IF EXISTS `means_of_payment`;
CREATE TABLE `means_of_payment`  (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `nombre` varchar(255) NOT NULL,
  `status` bit(1) NOT NULL DEFAULT b'1',
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

DROP TABLE IF EXISTS `payments`;
CREATE TABLE `payments`  (
  `id` bigint NOT NULL AUTO_INCREMENT,
  `id_sale` bigint NULL DEFAULT NULL,
  `id_pre_sale` bigint NULL DEFAULT NULL,
  `id_reservation` bigint NULL DEFAULT NULL,
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

DROP TABLE IF EXISTS `permissions`;
CREATE TABLE `permissions`  (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `name` varchar(255) NOT NULL,
  `guard_name` varchar(255) NOT NULL DEFAULT 'web',
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`),
  UNIQUE INDEX `permissions_name_guard_name_unique`(`name`, `guard_name`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

DROP TABLE IF EXISTS `pre_sales`;
CREATE TABLE `pre_sales`  (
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

DROP TABLE IF EXISTS `pre_sales_products`;
CREATE TABLE `pre_sales_products`  (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `id_sale` int NOT NULL,
  `id_product` int NULL DEFAULT NULL,
  `cantidad` int NOT NULL,
  `precio` int NOT NULL,
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

DROP TABLE IF EXISTS `products`;
CREATE TABLE `products`  (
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

DROP TABLE IF EXISTS `providers`;
CREATE TABLE `providers`  (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `id_store` bigint NULL DEFAULT NULL,
  `nombre` varchar(255) NOT NULL,
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at?` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

DROP TABLE IF EXISTS `reservations`;
CREATE TABLE `reservations`  (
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

DROP TABLE IF EXISTS `reserved_products`;
CREATE TABLE `reserved_products`  (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `id_reservation` int NOT NULL,
  `cantidad` int NOT NULL,
  `id_product` bigint NOT NULL,
  `precio` int NOT NULL,
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

DROP TABLE IF EXISTS `roles`;
CREATE TABLE `roles`  (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `name` varchar(255) NOT NULL,
  `guard_name` varchar(255) NOT NULL,
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`),
  UNIQUE INDEX `roles_name_guard_name_unique`(`name`, `guard_name`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

DROP TABLE IF EXISTS `sales`;
CREATE TABLE `sales`  (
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

DROP TABLE IF EXISTS `sales_products`;
CREATE TABLE `sales_products`  (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `id_sale` int NOT NULL,
  `cantidad` int NOT NULL,
  `id_product` bigint NULL DEFAULT NULL,
  `precio` int NOT NULL,
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

DROP TABLE IF EXISTS `stores`;
CREATE TABLE `stores`  (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `nombre` varchar(255) NOT NULL,
  `nit` varchar(255) NOT NULL,
  `direccion` varchar(255) NULL DEFAULT NULL,
  `telefonos` varchar(255) NULL DEFAULT NULL,
  `created_at` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

DROP TABLE IF EXISTS `users`;
CREATE TABLE `users`  (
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

DROP TABLE IF EXISTS `vendedores`;
CREATE TABLE `vendedores`  (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `nombre` varchar(255) NOT NULL,
  `activo` tinyint(1) NOT NULL DEFAULT 1,
  `created_at?` timestamp NULL DEFAULT NULL,
  `updated_at` timestamp NULL DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

-- ----------------------------
-- Basic Data
-- ----------------------------

INSERT INTO `stores` VALUES (1, 'ARCANGEL SHOP', '1023869409-3', 'Cr. 101 #71B-62', '757 1606 / 3238154815', NOW(), NOW());

INSERT INTO `roles` VALUES (1, 'Admin', 'web', NOW(), NOW());

-- Default User: admin / Ymirkel.21
INSERT INTO `users` VALUES (1, 'Administrador', 'admin@arcangel.com', NULL, '$2a$12$FzubyeApmZaj8hJSbAGFp.LzHb5nmP5S/VTleeZVfPMYKsy2AzmQ2', NULL, NOW(), NOW(), 'admin', 0, 1);

INSERT INTO `means_of_payment` VALUES (1, 'Efectivo', b'1', NOW(), NOW());
INSERT INTO `means_of_payment` VALUES (2, 'Tarjeta de Crédito', b'1', NOW(), NOW());
INSERT INTO `means_of_payment` VALUES (3, 'Tarjeta de Débito', b'1', NOW(), NOW());
INSERT INTO `means_of_payment` VALUES (4, 'Transferencia', b'1', NOW(), NOW());

INSERT INTO `clients` VALUES (1, '1', 'Cliente General', '000', 'na@na.com', 'N/A', NOW(), NOW());

SET FOREIGN_KEY_CHECKS = 1;