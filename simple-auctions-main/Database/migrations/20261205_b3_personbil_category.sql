-- Apply to an existing simple_auctions database before deploying B3.
-- ALTER is safe to repeat and preserves all existing minimum-price values.
USE simple_auctions;

ALTER TABLE vehicle_categories
    MODIFY COLUMN min_start_price DECIMAL(12,2) NULL;

-- The existing CHECK (min_start_price > 0) permits NULL in MySQL.
-- Preserve the value if a personbil row already exists.
INSERT INTO vehicle_categories (name, min_start_price) VALUES
    ('personbil', NULL)
ON DUPLICATE KEY UPDATE name = VALUES(name);
