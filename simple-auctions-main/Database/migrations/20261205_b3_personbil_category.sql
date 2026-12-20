-- Select the target database before running this migration.
-- Repeating it preserves existing category prices.
ALTER TABLE vehicle_categories
    MODIFY COLUMN min_start_price DECIMAL(12,2) NULL;

INSERT INTO vehicle_categories (name, min_start_price) VALUES
    ('personbil', NULL)
ON DUPLICATE KEY UPDATE name = VALUES(name);
