-- =============================================================
-- Simple Auctions – full återställning av databasen
-- (ENDAST FÖR TESTNING)
--
-- VARNING: Skriptet RADERAR databasen simple_auctions
--          inklusive ALL data (användare, fordon, auktioner
--          och bud). Kör aldrig mot en delad eller
--          produktionsmiljö.
--
-- Databaskontona auctionadmin/auctionuser är globala och
-- påverkas inte av detta skript; behörigheterna reapplikeras
-- när Database/script.sql körs igen.
--
-- Kör med ett konto som har DROP-privilegium (t.ex. root):
--     mysql -u root -p < Database/reset.sql
--
-- Bygg sedan upp databasen på nytt (testdata är valfritt):
--     mysql -u root -p < Database/script.sql
--     mysql -u auctionadmin -p < Database/seed.sql
-- =============================================================

SET NAMES utf8mb4;

DROP DATABASE IF EXISTS simple_auctions;
