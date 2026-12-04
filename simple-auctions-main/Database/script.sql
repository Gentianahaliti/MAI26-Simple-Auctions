-- =============================================================
-- Simple Auctions – databas, tabeller, kategori-seed och
-- databaskonton
--
-- Domän: engelsk (stigande) auktion på fordon:
--   bilar, yrkesfordon, sportbilar
--
-- Kör med ett konto som har privilegium CREATE USER (t.ex. root):
--     mysql -u root -p < Database/script.sql
-- Krav: MySQL 8.0.16+
--
-- Skriptet är idempotent och icke-destruktivt: databasen,
-- tabellerna och databaskontona skapas endast om de saknas
-- och befintlig data bevaras alltid. Säkert att köra om.
-- Databaskontona kontrolleras och skapas endast om de
-- saknas (befintliga lösenord bevaras); behörigheterna
-- reapplikeras alltid. Byt platshållar-lösenorden nedan innan
-- körning. Connection strings checkas aldrig in.
--
-- Obs: skriptet uppdaterar inte schemat på tabeller som
-- redan finns. För full återställning (raderar all data,
-- endast för testning) kör i stället Database/reset.sql och
-- kör sedan detta skript igen.
-- =============================================================

SET NAMES utf8mb4;

CREATE DATABASE IF NOT EXISTS simple_auctions
    CHARACTER SET utf8mb4
    COLLATE utf8mb4_unicode_ci;
USE simple_auctions;

-- -------------------------------------------------------------
-- users – användare (budgivare och säljare).
-- is_admin är en applikationsroll för admin-åtgärder (t.ex.
-- avbrytning av auktion). Sätts via seed/manuellt DB-arbete,
-- aldrig via API:et.
-- -------------------------------------------------------------
CREATE TABLE IF NOT EXISTS users (
    id            INT AUTO_INCREMENT PRIMARY KEY,
    email         VARCHAR(254)  NOT NULL,
    first_name    VARCHAR(100)  NOT NULL,
    last_name     VARCHAR(100)  NOT NULL,
    password_hash VARCHAR(512)  NOT NULL,
    is_admin      TINYINT(1)    NOT NULL DEFAULT 0,
    created_at    DATETIME(6)   NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
    CONSTRAINT uq_users_email UNIQUE (email)
) ENGINE=InnoDB;

-- -------------------------------------------------------------
-- vehicle_categories – fordonstyper med minsta tillåtna
-- startpris per typ. En auktions startpris får inte ligga
-- under kategorins minimum (valideras av applikationen).
-- -------------------------------------------------------------
CREATE TABLE IF NOT EXISTS vehicle_categories (
    id              INT AUTO_INCREMENT PRIMARY KEY,
    name            VARCHAR(50)   NOT NULL,
    min_start_price DECIMAL(12,2) NOT NULL,
    CONSTRAINT uq_vehicle_categories_name UNIQUE (name),
    CONSTRAINT ck_vehicle_categories_min CHECK (min_start_price > 0)
) ENGINE=InnoDB;

-- Kategori-seed är idempotent: saknade kategorier läggs till,
-- befintliga får de kanoniska minimipriserna.
INSERT INTO vehicle_categories (name, min_start_price) VALUES
    ('bilar',        10000.00),
    ('yrkesfordon',  25000.00),
    ('sportbilar',   50000.00)
ON DUPLICATE KEY UPDATE min_start_price = VALUES(min_start_price);

-- -------------------------------------------------------------
-- vehicles – fordonet som auktioneras ut. Märke, modell,
-- beskrivning, årgång och kategori hör till fordonet. Ett fordon
-- auktioneras ut i högst en auktion (uq_auctions_vehicle).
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
-- auctions – auktionen över ett fordon. Status härleds:
-- cancelled_at IS NOT NULL => cancelled
-- UtcNow <  start_time     => upcoming (ej påbörjad)
-- UtcNow >= end_time       => ended
-- annars                   => active
-- -------------------------------------------------------------
CREATE TABLE IF NOT EXISTS auctions (
    id           INT AUTO_INCREMENT PRIMARY KEY,
    name         VARCHAR(200)   NOT NULL COMMENT 'Auktionens titel',
    vehicle_id   INT            NOT NULL,
    start_time   DATETIME(6)    NOT NULL COMMENT 'UTC',
    end_time     DATETIME(6)    NOT NULL COMMENT 'UTC',
    start_price  DECIMAL(12,2)  NOT NULL,
    seller_id    INT            NOT NULL,
    cancelled_at DATETIME(6)    NULL     COMMENT 'UTC, sätts vid admin-avbrytning',
    created_at   DATETIME(6)    NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
    CONSTRAINT ck_auctions_window      CHECK (end_time > start_time),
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
-- bids – öppna bud (engelsk auktion). Vinnaren vid avslut är
-- budgivaren med högsta belopp; utan bud finns ingen vinnare.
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

-- -------------------------------------------------------------
-- bid_raise_classes – fast tabell över minsta budhöjning per
-- prisklass (engelsk, stigande auktion). Prisklassen bestäms av
-- det aktuella högsta budet: ett belopp under radens upper_bound
-- kräver en höjning med minst radens min_raise. Den sista raden
-- täcker alla högre belopp (upper_bound = DECIMAL(12,2)-max).
-- Tabellen är konfiguration, inte testdata; seeden är idempotent
-- och reapplikerar värdena vid körning (samma mönster som
-- vehicle_categories ovan).
-- -------------------------------------------------------------
CREATE TABLE IF NOT EXISTS bid_raise_classes (
    upper_bound DECIMAL(12,2) NOT NULL PRIMARY KEY,
    min_raise   DECIMAL(12,2) NOT NULL,
    CONSTRAINT ck_bid_raise_classes_raise CHECK (min_raise > 0)
) ENGINE=InnoDB;

INSERT INTO bid_raise_classes (upper_bound, min_raise) VALUES
    (25000.00,        100.00),
    (50000.00,        250.00),
    (100000.00,       500.00),
    (250000.00,      1000.00),
    (999999999999.99, 5000.00)
ON DUPLICATE KEY UPDATE min_raise = VALUES(min_raise);

-- -------------------------------------------------------------
-- Databaskonton – kontrolleras före skapande, behörigheterna
-- reapplikeras alltid:
-- 1) auctionadmin – underhåll: schema, index och seed-data.
-- 2) auctionuser  – API:ets applikationskonto, minsta
--    privilegier: endast dataoperationer, inga schemaändringar.
-- Kontona skapas för @localhost och @% (samma lösenord) för att
-- täcka både nativ MySQL och Docker.
-- -------------------------------------------------------------
DROP PROCEDURE IF EXISTS create_user_if_missing;
DELIMITER //
CREATE PROCEDURE create_user_if_missing(
    p_user VARCHAR(64), p_host VARCHAR(64), p_password VARCHAR(255)
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM mysql.user
                   WHERE User = p_user AND Host = p_host) THEN
        SET @ddl = CONCAT('CREATE USER ''', p_user, '''@''', p_host,
                          ''' IDENTIFIED BY ''', p_password, '''');
        PREPARE stmt FROM @ddl;
        EXECUTE stmt;
        DEALLOCATE PREPARE stmt;
        SELECT CONCAT('Skapade användare: ', p_user, '@', p_host) AS information;
    ELSE
        SELECT CONCAT('Användaren finns redan (lösenord bevaras): ',
                      p_user, '@', p_host) AS information;
    END IF;
END//
DELIMITER ;

CALL create_user_if_missing('auctionadmin', 'localhost', 'BytMigAdmin1!');
CALL create_user_if_missing('auctionadmin', '%',         'BytMigAdmin1!');
CALL create_user_if_missing('auctionuser',  'localhost', 'BytMigApp1!');
CALL create_user_if_missing('auctionuser',  '%',         'BytMigApp1!');

GRANT SELECT, INSERT, UPDATE, DELETE,
      CREATE, DROP, ALTER, INDEX, REFERENCES
    ON simple_auctions.* TO 'auctionadmin'@'localhost';
GRANT SELECT, INSERT, UPDATE, DELETE,
      CREATE, DROP, ALTER, INDEX, REFERENCES
    ON simple_auctions.* TO 'auctionadmin'@'%';

GRANT SELECT, INSERT, UPDATE, DELETE
    ON simple_auctions.* TO 'auctionuser'@'localhost';
GRANT SELECT, INSERT, UPDATE, DELETE
    ON simple_auctions.* TO 'auctionuser'@'%';

FLUSH PRIVILEGES;

-- Hjälpprocaturen tas bort: procedurer kör med definerns
-- privilegier och ska inte vara åkallbara av applikationskontot.
DROP PROCEDURE IF EXISTS create_user_if_missing;

-- Verifiering (kör manuellt):
--   SHOW GRANTS FOR 'auctionadmin'@'localhost';
--   SHOW GRANTS FOR 'auctionuser'@'localhost';
