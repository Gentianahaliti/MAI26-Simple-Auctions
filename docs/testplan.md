# Testplan – Simple Auctions

**Giltig från:** 18 december 2026
**Ansvarig:** gruppen (teststrategi: se individuella rapporter)

## 1. Vad som verifieras och prioriterade risker

Prioriteringen bygger på affärsrisk: fel i bud- och auktionsregler ger
direkt ekonomisk eller juridisk skada, fel i listning/auth är besvärliga men
återställbara.

| Risk | Prioritet | Verifieras av |
|---|---|---|
| Budregler (D1–D4, tie break) godkänner/avvisar fel | **Hög** | Enhets- + integrationstester, Postman |
| Auktionsstatus/vinnare beräknas fel (C1/C3, tidsgränser) | **Hög** | `AuctionRulesTests`, `BidActiveWindow*`, integration |
| Auktion kan inte skapas (P0: `vehicle_id`) – **stängd 18 dec (PR #56)** | Stängd | Integrationstester (3 återaktiverade) |
| Samtidiga bud kan dubbelgodkännas (D6 avgränsad) | **Kvarvarande** | Ej automatiserad – se `docs/regler.md` 5.3 |
| Auth/sessionsäkerhet (401/403, ingen self-promotion) | Medel | `AuctionApiTests`, Postman, integration |
| SQL-injection | Medel | Parameteriserad SQL (CodeQL + granskning) |
| Listning/sortering/filter (E1/E2) | Medel | PR #57 integrationstester + `e1-e4-manual-test` |
| Minsta budhöjning (D5/D7) och kategori-minimum (B7) | Avgränsad | Spec i `docs/regler.md`, ej testad |

## 2. Testmetoder och varför

Testtratten (från snabbast/minst till långsammast/störst):

1. **Enhetstester (`Rules/`)** – rena regelfunktioner, ingen DB, fast
   `now()-referens och gränsvärden. Snabb återkoppling; varje affärsregel har
   en egen testfil (t.ex. `BidAmountRuleTests`, `BidTieBreakRuleTests`,
   `VehicleCategoryRuleTests`). Valdes eftersom reglerna är isolerbara
   statiska funktioner – mockning behövs inte.
2. **API-tester med fake-repositorier (`AuctionApiTests`)** –
   `WebApplicationFactory` + in-memory-fakes verifierar statuskoder och
   svarformer utan DB. Används för auth-flöden och endpoints som annars
   kräver seed-data.
3. **Integrationstester (`Tests/Integration/`)** – mot riktig MySQL via
   `E1_TEST_CONNECTION_STRING`. Verifierar att repositories, transaktioner
   och SQL stämmer med schemat (t.ex. `BidTieBreakIntegrationTests`,
   `AdminCancelAuctionIntegrationTests`, `BidSellerIntegrationTests`).
   Databastesterna körs serialiserade via `DatabaseTestCollection` + CI-
   concurrency-grupp för att skydda den delade test-DB:n.
4. **API-tester (Newman/Postman)** – `simple-auctions.postman_collection.json`
   (8 negativvägar) + `b4-d2-postman_collection.json` (20 requests) körs i CI;
   30+ manuella samlingar i `postman/` för utforskande testning.

**Manuellt/utforskande:** ekvivalensklasser och gränsvärden användes vid
design av testfallen (t.ex. D1: 0, −0,01, 0,01; B2: startpris ± 0,01).
Manus och resultat: se `docs/testmanus.md`.

**Mutationskontroll (avsiktlig feländring, T22):** genomförd 17 dec –
`BidRules.HighestBid` ändrades till `ThenByDescending(bid => bid.Id)`;
4 av 7 tester i `BidTieBreakRuleTests` underkändes omedelbart
(`Expected: 10, Actual: 11`). koden återskapades (`git checkout`) och alla
tester blev gröna igen. Slutsats: tie break-regeln är reality-testad av
enhetstesterna.

## 3. Testdata och testmiljö

- **Seed:** `Database/seed.sql` – 6 användare (alla `TestSecret1!`), 8
  fordon, 8 auktioner som täcker hela statusmatrizen, 11 bud. Idempotent.
- **Lokal test-DB:** `127.0.0.1:3307/simple_auctions` (godkänd av
  `TestDatabaseConnection`).
- **CI:** extern test-DB via GitHub Secret `MYSQL_CONNECTION_STRING` +
  `E1_ALLOW_REMOTE_TEST_DATABASE=true`. Delad miljö – testerna städar egen
  data (GUID-prefix + `finally`). Kvarvarande risk: ingen full isolering
  (Testcontainers är förbättringsförslag).
- **Driftsatt miljö:** Render, verifieras med
  `deployed.postman_environment.json`.

## 4. Felanalys: kod, test, testdata eller miljö? (T21)

När tester misslyckats har vi klassificerat felet i en av fyra kategorier och
verifierat rättningar med regressionstester:

| Exempel | Kategori | Slutsats |
|---|---|---|
| Registrering gav 500 (`first_name` NOT NULL utan default) | **Kod/schema** | Schemadiskrepans – kolumnerna gjorda NULLbara (`f862329`); regressionsverifiering i manuellt manus MS-01 |
| `POST /api/auctions` gav 500 (saknat `vehicle_id`) | **Kod/schema** | P0 – fixad i PR #56 (transaktion med `vehicles` + `auctions`); 3 återaktiverade integrationstester verifierar |
| Bud med belopp 0 gav 500 i stället för 400 | **Kod** | D1 saknades i `BidRules.Validate` – implementerad 18 dec med `BidAmountRuleTests` |
| Integrationstester kastar utan `E1_TEST_CONNECTION_STRING` | **Miljö** | Medvetet designat (passerar inte tyst); löses av CI-secret + `TestDatabaseConnection`-validering |
| Delad test-DB i CI kan påverkas av andra körningar | **Miljö/testdata** | Mildrat via `DatabaseTestCollection` + concurrency-grupp; testerna städar egen data (GUID-prefix + `finally`) |
| Manuskript som förväntade 400 för D5/D7 ("för liten höjning") | **Test** | Felet låg i testförväntan – reglerna är avgränsade; manus MS-05 korrigerat |

**Mutationskontroll (avsiktlig feländring, T22):** genomförd 17 dec –
`BidRules.HighestBid` ändrades till `ThenByDescending(bid => bid.Id)`;
4 av 7 tester i `BidTieBreakRuleTests` underkändes omedelbart
(`Expected: 10, Actual: 11`). Koden återskapades (`git checkout`) och alla
tester blev gröna igen. Slutsats: tie break-regeln är verifierad av
enhetstesterna.

## 5. Resultat, avvikelser och kvarvarande begränsningar

- **Resultat (18 dec 2026):** 198 testfall (`dotnet test --list-tests`);
  enhets- och API-tester passerar utan DB; integrationstester kräver
  `E1_TEST_CONNECTION_STRING` (kastar annars – de passerar inte tyst).
- **Rökprov mot driftsatt API (T26, 18 dec 2026):**
  `https://mai26-simple-auctions.onrender.com` – `GET /` → 200,
  `GET /api/auctions` → 200, `GET /api/auctions?sort=bogus` → 400,
  `GET /api/auctions?category=Bilar` → 200, `GET /api/auctions?category=bogus`
  → 400. Listresponsen innehåller `category`-fältet. Det driftsatta API:t
  fungerar och speglar dev (E2:s kategorifilter verifierat).
- **Manuella testmanus (T2/T9/T24):** `docs/testmanus.md` innehåller
  utforskning, testmanus med faktiska resultat och automatiseringsmappning –
  filen täcker CP-arkets T2 (`utforskning.md`), T9 (`testmanus.md`) och T24.
- **Avvikelser som upptäckts och åtgärdats:** registrerings-500
  (`first_name`/`last_name` NOT NULL, commit `f862329`); P0
  `POST /api/auctions` → 500 (PR #56); D1 500 → 400 (18 dec).
- **Avvikelser som dokumenterats ej åtgärdade:** login 200 vs spec 204;
  B6 årgångsintervall; D5/D6/D7/B7 avgränsade (`docs/regler.md`).
- **Kvarvarande begränsningar:** delad test-DB i CI utan isolering;
  samtidighetsrisk (D6); ingen coverage-rapport; Newman i CI täcker inte
  `rule-*-api-test`-samlingarna; integrationstester kan inte köras utan
  DB-anslutning.