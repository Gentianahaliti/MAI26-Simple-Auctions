# Manuella testmanus och resultat – Simple Auctions

**Genomförda:** manuella Postman-körningar dec 2026 (samlingar i `postman/`)
**Miljö:** lokal test-DB (`seed.sql`) respektive driftsatt miljö (Render)
**Resultat antecknade:** 18 december 2026

Manusen nedan härstammar från den utforskande testningen (PR #53 och
senare) och utgör underlag för automatisering. Varje manus har:
förutsättningar, testdata, steg, förväntat resultat och faktiskt resultat.

## MS-01 – Registrera ny användare (A1/A2/A3)

- **Förutsättningar:** API igång, tom e-post i test-DB.
- **Testdata:** `POST /api/users` `{ "email": "ny@example.test", "password": "TestSecret1!", "firstName": "Nyheter", "lastName": "Användare" }`
- **Steg:** 1. Skicka requesten. 2. Skicka samma igen.
- **Förväntat:** 201 + användarobjekt (hash aldrig med); andra gången 409/400.
- **Faktiskt resultat:** **AVVIKELSE FUNNEN** – 500 pga `first_name` NOT NULL
  utan default. Åtgärdad: kolumnerna gjorda NULLbara i `script.sql`
  (commit `f862329`). Efter fix: 201.

## MS-02 – Login och logout (regler 5–9)

- **Förutsättningar:** seedad användare `buyer.carl@example.test` / `TestSecret1!`.
- **Steg:** 1. `POST /api/auth/login`. 2. `GET /api/auth/login`. 3. `DELETE /api/auth/login`. 4. `GET` igen. 5. Fel lösenord.
- **Förväntat:** 200 + cookie; 200 inloggad; 204; 401; 401.
- **Faktiskt:** 200 (spec-arket anger 204 – **dokumenterad avvikelse**);
  övrigt som förväntat. Timing-läckage vid okänd e-post dokumenterat
  (`docs/sakerhet.md`).

## MS-03 – Skapa auktion med startpris och kategori (B1–B6)

- **Förutsättningar:** inloggad säljare.
- **Testdata:** giltigt JSON med `category: "Personbil"`, `startPrice: 10000`.
- **Steg:** 1. Giltigt anrop. 2. Okänd kategori. 3. Saknad kategori. 4. Starttid ≥ sluttid.
- **Förväntat:** 201; 400; 400; 400.
- **Faktiskt resultat:** **FÖR 16 DEC: 500** (P0: `vehicle_id` saknades i
  INSERT). **FIXAT PR #56 (18 dec):** 201 för giltiga anrop, 400 för
  ogiltiga. Verifierad av `b3-category-manual-test` + integrationstester.

## MS-04 – Auktionsstatus och vinnare (C1/C2/C3)

- **Förutsättningar:** seed-data (auktion 5 = ended med bud, 6 = ended utan bud, 7 = cancelled, 8 = likabud).
- **Steg:** `GET /api/auctions/5`, `/6`, `/7`, `/8`, `/1`.
- **Förväntat:** 5: ended + vinnare id 4; 6: ended utan vinnare; 7: cancelled utan vinnare; 8: ended, vinnare = tidigare bud (id 5); 1: active + currentPrice 12500.50.
- **Faktiskt:** stämmer. C2 ("osåld") härleds via `ended` + `currentPrice = null` –
  ingen separat flagga (medvetet; se `docs/regler.md` avsnitt 6).

## MS-05 – Budregler (D1/D4)

- **Förutsättningar:** inloggad budgivare (ej säljare), aktiv auktion utan bud.
- **Testdata:** `{"amount": 0}`, `{"amount": -100}`, `{"amount": 9999.99}` (startpris 10000), `{"amount": 10000}`.
- **Förväntat:** 400, 400, 400, 201.
- **Faktiskt resultat:** **FÖR 18 DEC: 500 för 0/negativt** (D1 saknades;
  DB-CHECK `ck_bids_amount` fångade men gav fel statuskod). **ÅTGÄRDAD
  18 dec:** `BidRules.Validate` avvisar `amount <= 0` → 400, verifierad av
  `BidAmountRuleTests` (9 enhetsfall). D5/D6/D7-manusen är inte
  körbara – reglerna är avgränsade (`docs/regler.md` 5.2/5.3).

## MS-06 – Bud utanför budfönstret (D2)

- **Förutsättningar:** auktion 4 (upcoming) respektive 5 (ended).
- **Steg:** bud på 4 och 5.
- **Förväntat:** 400 båda.
- **Faktiskt:** stämmer. Automatiserat: `BidActiveWindowRuleTests`,
  `BidActiveWindowIntegrationTests` (PR #59) + `b4-d2-postman_collection.json`.

## MS-07 – Säljare buda på egen auktion (D3)

- **Förutsättningar:** inloggad säljare äger auktionen.
- **Steg:** `POST /api/auctions/{egen}/bids`.
- **Förväntat:** 403.
- **Faktiskt:** stämmer. Automatiserat: `BidSellerRuleTests` +
  `BidSellerIntegrationTests` (PR #61).

## MS-08 – Admin avbryter auktion (F1/F2)

- **Förutsättningar:** inloggad `admin@example.test`; aktiv auktion 2.
- **Steg:** 1. Admin avbryter. 2. Samma igen. 3. Vanlig användare avbryter.
- **Förväntat:** 204; 409; 403.
- **Faktiskt:** stämmer (avbrytning ger 204; F2-samlingarna f1/f2).

## MS-09 – Sortering och filter (E1/E2)

- **Steg:** `GET /api/auctions?sort=endingSoon`, `?sort=bogus`, `?status=ended`, `?category=Bilar`, `?category=bogus`.
- **Förväntat:** 200 sorterad; 400; 200; 200 filtrerad; 400.
- **Faktiskt:** stämmer (kategori-filter implementerat PR #60).
  Automatiserat: PR #57 integrationstester + `e1-e4-manual-test`.

## MS-10 – Skapa auktion utan inloggning (regel 10)

- **Steg:** `POST /api/auctions` utan session.
- **Förväntat:** 401.
- **Faktiskt:** stämmer (täcks av CI-samlingens negativvägar).

## Vilka testfall automatiserades, och på vilken nivå?

| Manus | Automatiserad på nivå |
|---|---|
| MS-01 | Enhets (`AdminFlagTests`) + API-fakes; integration saknas (auth mot riktig DB) |
| MS-02 | API-fakes (`AuctionApiTests.AuthenticateAsync`) |
| MS-03 | Integration (`VehicleCategoryIntegrationTests`, B3-suite) + `b3-category-manual-test` |
| MS-04 | Integration (`AuctionListIntegrationTests`, seed-matris) |
| MS-05 | Enhets (`BidAmountRuleTests`, `BidFirstBidRuleTests`) + integration (`BidFirstBidIntegrationTests`) |
| MS-06 | Enhets + integration + Newman (PR #59) |
| MS-07 | Enhets + integration (PR #61) |
| MS-08 | Integration (`AdminCancelAuctionIntegrationTests`, 7 fall) |
| MS-09 | Integration (PR #57/#60) |
| MS-10 | Newman CI-samling |

**Manuell testnings mervärde:** MS-01 och MS-03 avslöjade schemadiskrepanser
(500) som de automatiserade testerna vid den tidpunkten inte fångade –
anledningen till att MS-01/MS-03 nu har integrationstäckning.