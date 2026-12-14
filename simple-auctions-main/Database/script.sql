-- =============================================================
-- Simple Auctions – databastabeller och kategorier
-- Anpassad för skolans MySQL-databas: user04
-- Kräver MySQL 8.0.16+
--
-- Databasen och databaskontot tillhandahålls av skolan.
-- Kör med ett konto som har behörighet att skapa tabeller.
-- =============================================================

SET NAMES utf8mb4;

USE user04;

-- -------------------------------------------------------------
-- users – användare (budgivare och säljare).
-- -------------------------------------------------------------
CREATE TABLE IF NOT EXISTS users (
    id            INT AUTO_INCREMENT PRIMARY KEY,
    email         VARCHAR(254)  NOT NULL,
    first_name    VARCHAR(100)  NULL,
    last_name     VARCHAR(100)  NULL,
    password_hash VARCHAR(255)  NOT NULL,
    is_admin      TINYINT(1)    NOT NULL DEFAULT 0,
    created_at    DATETIME(6)   NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
    CONSTRAINT uq_users_email UNIQUE (email)
) ENGINE=InnoDB;

-- -------------------------------------------------------------
-- vehicle_categories – fordonstyper med minimipris.
-- -------------------------------------------------------------
CREATE TABLE IF NOT EXISTS vehicle_categories (
    id              INT AUTO_INCREMENT PRIMARY KEY,
    name            VARCHAR(50)   NOT NULL,
    min_start_price DECIMAL(12,2) NOT NULL,
    CONSTRAINT uq_vehicle_categories_name UNIQUE (name),
    CONSTRAINT ck_vehicle_categories_min CHECK (min_start_price > 0)
) ENGINE=InnoDB;

-- Kategori-seed.
-- Personbil har lagts till eftersom projektets API stöder den.
INSERT INTO vehicle_categories (name, min_start_price) VALUES
    ('bilar',        10000.00),
    ('yrkesfordon',  25000.00),
    ('sportbilar',   50000.00),
    ('personbil',    10000.00)
ON DUPLICATE KEY UPDATE
    min_start_price = VALUES(min_start_price);

-- -------------------------------------------------------------
-- vehicles – fordon som auktioneras ut.
-- -------------------------------------------------------------
CREATE TABLE IF NOT EXISTS vehicles (
    id                  INT AUTO_INCREMENT PRIMARY KEY,
    brand               VARCHAR(100)   NOT NULL COMMENT 'Märke, t.ex. Volvo',
    model               VARCHAR(100)   NOT NULL COMMENT 'Modellnamn, t.ex. V70',
    description         VARCHAR(2000)  NOT NULL,
    year                SMALLINT       NOT NULL COMMENT 'Årgång',
    vehicle_category_id INT            NOT NULL,
    CONSTRAINT fk_vehicles_category FOREIGN KEY (vehicle_category_id)
        REFERENCES vehicle_categories (id) ON DELETE RESTRICT,
    CONSTRAINT ck_vehicles_year CHECK (year >= 1900 AND year <= 2100),
    INDEX ix_vehicles_category (vehicle_category_id)
) ENGINE=InnoDB;

-- -------------------------------------------------------------
-- auctions – auktioner över fordon.
-- -------------------------------------------------------------
CREATE TABLE IF NOT EXISTS auctions (
    id           INT AUTO_INCREMENT PRIMARY KEY,
    name         VARCHAR(200)   NOT NULL COMMENT 'Auktionens titel',
    vehicle_id   INT            NOT NULL,
    start_time   DATETIME(6)    NOT NULL COMMENT 'UTC',
    end_time     DATETIME(6)    NOT NULL COMMENT 'UTC',
    start_price  DECIMAL(12,2)  NOT NULL,
    seller_id    INT            NOT NULL,
    cancelled_at DATETIME(6)    NULL COMMENT 'UTC, sätts vid admin-avbrytning',
    created_at   DATETIME(6)    NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
    CONSTRAINT ck_auctions_window CHECK (end_time > start_time),
    CONSTRAINT ck_auctions_start_price CHECK (start_price >= 0),
    CONSTRAINT uq_auctions_vehicle UNIQUE (vehicle_id),
    CONSTRAINT fk_auctions_vehicle FOREIGN KEY (vehicle_id)
        REFERENCES vehicles (id) ON DELETE RESTRICT,
    CONSTRAINT fk_auctions_seller FOREIGN KEY (seller_id)
        REFERENCES users (id) ON DELETE RESTRICT,
    INDEX ix_auctions_start_time (start_time),
    INDEX ix_auctions_end_time (end_time),
    INDEX ix_auctions_seller (seller_id)
) ENGINE=InnoDB;

-- -------------------------------------------------------------
-- bids – bud i engelska auktioner.
-- -------------------------------------------------------------
CREATE TABLE IF NOT EXISTS bids (
    id         INT AUTO_INCREMENT PRIMARY KEY,
    amount     DECIMAL(12,2) NOT NULL,
    time       DATETIME(6)   NOT NULL COMMENT 'UTC',
    buyer_id   INT           NOT NULL,
    auction_id INT           NOT NULL,
    CONSTRAINT ck_bids_amount CHECK (amount > 0),
    CONSTRAINT fk_bids_buyer FOREIGN KEY (buyer_id)
        REFERENCES users (id) ON DELETE RESTRICT,
    CONSTRAINT fk_bids_auction FOREIGN KEY (auction_id)
        REFERENCES auctions (id) ON DELETE RESTRICT,
    INDEX ix_bids_auction_amount (auction_id, amount),
    INDEX ix_bids_buyer (buyer_id)
) ENGINE=InnoDB;

-- =============================================================
-- Verifiering:
-- SHOW TABLES;
-- =============================================================