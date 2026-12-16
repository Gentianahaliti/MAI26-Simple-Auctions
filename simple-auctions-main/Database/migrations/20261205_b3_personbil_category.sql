
-- Add Personbil category for B3 if it does not already exist.
-- Preserve the existing database schema and category prices.

INSERT INTO vehicle_categories (name, min_start_price) VALUES
    ('personbil', 10000.00)
ON DUPLICATE KEY UPDATE name = VALUES(name);
