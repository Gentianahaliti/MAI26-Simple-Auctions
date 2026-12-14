-- =============================================================
-- Simple Auctions – testdata (seed)
-- Anpassad för skolans MySQL-databas: user04
--
-- Förutsättning: Database/script.sql är kört.
--
-- Alla seedade användare har samma lösenord:
-- TestSecret1!
--
-- OBS: Skriptet tömmer befintliga testposter i tabellerna
-- bids, auctions, vehicles och users innan testdata läggs in.
-- Kör endast när det är säkert att ersätta dessa uppgifter.
-- =============================================================

USE user04;

-- -------------------------------------------------------------
-- Nollställ testdata.
-- vehicle_categories bevaras.
-- -------------------------------------------------------------
SET FOREIGN_KEY_CHECKS = 0;

TRUNCATE TABLE bids;
TRUNCATE TABLE auctions;
TRUNCATE TABLE vehicles;
TRUNCATE TABLE users;

SET FOREIGN_KEY_CHECKS = 1;

-- -------------------------------------------------------------
-- users – testanvändare.
-- -------------------------------------------------------------
INSERT INTO users (id, email, password_hash, first_name, last_name, is_admin, created_at) VALUES
    (1, 'admin@example.test',        'AQAAAAIAAYagAAAAENoAc087CLFdcj956L/kprP+GSASN2uwapA26hUsLN7ckIZ7gqK76HYjqwZGByOsYA==', 'Astrid', 'Almgren', 1, NOW(6) - INTERVAL 30 DAY),
    (2, 'seller.anna@example.test',  'AQAAAAIAAYagAAAAEIChGBb5Zw9G6pSWgAQUgIEq9xTrRJwiVFbhXtZi/15cbWg/Xip++5e3Lw4rCxBEMQ==', 'Anna', 'Andersson', 0, NOW(6) - INTERVAL 29 DAY),
    (3, 'seller.bjorn@example.test', 'AQAAAAIAAYagAAAAEF0/hqwMqGFZbAxKLxcQhnQZ5eV5NrRqkswV9QwtntQ0mkPuG1M528D87zX7S4vGFQ==', 'Björn', 'Berg', 0, NOW(6) - INTERVAL 28 DAY),
    (4, 'buyer.carl@example.test',   'AQAAAAIAAYagAAAAECnWOso++lZFQRb8JC4ZW0pGwL+9J8T+9w53eKQyOelGz3sPfKOrftHflp6/2e3yPg==', 'Carl', 'Carlsson', 0, NOW(6) - INTERVAL 27 DAY),
    (5, 'buyer.diana@example.test',  'AQAAAAIAAYagAAAAEA8S6iv2SSpt84fDvrl48gB3evQFLDCfIBfgUKfQN0qBk6taZfpjWOYF55eQYJpygw==', 'Diana', 'Dahl', 0, NOW(6) - INTERVAL 26 DAY),
    (6, 'buyer.erik@example.test',   'AQAAAAIAAYagAAAAEJGRthDrUzxiFvtlT2bhayU4nHlsSvsScYy5I72M4se3nLz6STJ30QH1Ed4uyI4hyQ==', 'Erik', 'Ek', 0, NOW(6) - INTERVAL 25 DAY);

-- -------------------------------------------------------------
-- vehicles – ett fordon per auktion.
-- -------------------------------------------------------------
INSERT INTO vehicles (id, brand, model, description, year, vehicle_category_id) VALUES
    (1, 'Volvo', 'V70 2.0', 'Välbevarad stationvagn, servicehistorik från ny', 2018, 1),
    (2, 'Volvo', 'XC60 D5', 'Långvariant, fyrhjul, en ägare', 2021, 1),
    (3, 'Scania', 'R450', 'Släpvagnskranvagn, låg mil, servicebokad', 2019, 2),
    (4, 'Volvo', 'FL 12', 'Plattbil med kran, besiktigad', 2015, 2),
    (5, 'Porsche', '911 Carrera 4', 'Coupé, PDK, sportavgas, garagetilltagen', 2020, 3),
    (6, 'BMW', 'M4 Competition', 'RWD, karbongra, banhistorik', 2022, 3),
    (7, 'Ford', 'Focus 1.0 EcoBoost', 'Hatchback, stadsbil, nya däck', 2016, 1),
    (8, 'Toyota', 'Yaris', 'Hatchback, hybrid, rökfri', 2017, 1);

-- -------------------------------------------------------------
-- auctions – tider relativa till NOW(6).
-- -------------------------------------------------------------
INSERT INTO auctions (id, name, vehicle_id, start_time, end_time, start_price, seller_id, cancelled_at, created_at) VALUES
    (1, 'Volvo V70 2.0 – privat',          1, NOW(6) - INTERVAL 2 HOUR,    NOW(6) + INTERVAL 2 HOUR,   10000.00, 2, NULL,                      NOW(6) - INTERVAL 72 HOUR),
    (2, 'Scania R450 – företagsflytt',     3, NOW(6) - INTERVAL 1 HOUR,    NOW(6) + INTERVAL 6 HOUR,   25000.00, 3, NULL,                      NOW(6) - INTERVAL 48 HOUR),
    (3, 'Porsche 911 Carrera 4',           5, NOW(6) - INTERVAL 4 HOUR,    NOW(6) + INTERVAL 1 HOUR,   50000.00, 2, NULL,                      NOW(6) - INTERVAL 24 HOUR),
    (4, 'Toyota Yaris – startar senare',   8, NOW(6) + INTERVAL 2 HOUR,    NOW(6) + INTERVAL 2 DAY,   10000.00, 3, NULL,                      NOW(6) - INTERVAL 6 HOUR),
    (5, 'Volvo XC60 D5',                   2, NOW(6) - INTERVAL 72 HOUR,   NOW(6) - INTERVAL 24 HOUR, 10000.00, 2, NULL,                      NOW(6) - INTERVAL 96 HOUR),
    (6, 'Volvo FL 12 – ingen efterfrågan', 4, NOW(6) - INTERVAL 120 HOUR,  NOW(6) - INTERVAL 48 HOUR, 25000.00, 3, NULL,                      NOW(6) - INTERVAL 144 HOUR),
    (7, 'Ford Focus – avbruten',           7, NOW(6) - INTERVAL 3 HOUR,    NOW(6) + INTERVAL 3 HOUR,  10000.00, 2, NOW(6) - INTERVAL 1 HOUR, NOW(6) - INTERVAL 5 HOUR),
    (8, 'BMW M4 Competition',              6, NOW(6) - INTERVAL 48 HOUR,   NOW(6) - INTERVAL 2 HOUR,  50000.00, 3, NULL,                      NOW(6) - INTERVAL 70 HOUR);

-- -------------------------------------------------------------
-- bids – testbud.
-- -------------------------------------------------------------
INSERT INTO bids (id, amount, time, buyer_id, auction_id) VALUES
    (1,  10000.00, NOW(6) - INTERVAL 100 MINUTE, 4, 1),
    (2,  11200.00, NOW(6) - INTERVAL 60 MINUTE,  5, 1),
    (3,  12500.50, NOW(6) - INTERVAL 10 MINUTE,  4, 1),
    (4,  55000.00, NOW(6) - INTERVAL 2 HOUR,     5, 3),
    (5,  10500.00, NOW(6) - INTERVAL 50 HOUR,    4, 5),
    (6,  13900.00, NOW(6) - INTERVAL 30 HOUR,    5, 5),
    (7,  14000.00, NOW(6) - INTERVAL 25 HOUR,    4, 5),
    (8,  10100.00, NOW(6) - INTERVAL 2 HOUR,     5, 7),
    (9,  60000.00, NOW(6) - INTERVAL 30 HOUR,    4, 8),
    (10, 75000.00, NOW(6) - INTERVAL 20 HOUR,    5, 8),
    (11, 75000.00, NOW(6) - INTERVAL 10 HOUR,    4, 8);

-- -------------------------------------------------------------
-- Verifiering av antal poster.
-- -------------------------------------------------------------
SELECT 'users' AS tbl, COUNT(*) AS cnt FROM users
UNION ALL SELECT 'vehicles', COUNT(*) FROM vehicles
UNION ALL SELECT 'auctions', COUNT(*) FROM auctions
UNION ALL SELECT 'bids', COUNT(*) FROM bids;

-- -------------------------------------------------------------
-- Verifiering av auktionernas status och ledande budgivare.
-- -------------------------------------------------------------
SELECT
    a.id,
    a.name,
    CASE
        WHEN a.cancelled_at IS NOT NULL THEN 'cancelled'
        WHEN a.start_time > NOW(6) THEN 'upcoming'
        WHEN a.end_time <= NOW(6) THEN 'ended'
        ELSE 'active'
    END AS `status`,
    a.start_price,
    COALESCE(MAX(b.amount), a.start_price) AS current_or_start_price,
    COUNT(b.id) AS bid_count,
    (
        SELECT x.buyer_id
        FROM bids x
        WHERE x.auction_id = a.id
        ORDER BY x.amount DESC, x.id
        LIMIT 1
    ) AS leading_or_winner_buyer
FROM auctions a
LEFT JOIN bids b ON b.auction_id = a.id
GROUP BY
    a.id,
    a.name,
    a.cancelled_at,
    a.start_time,
    a.end_time,
    a.start_price
ORDER BY a.id;