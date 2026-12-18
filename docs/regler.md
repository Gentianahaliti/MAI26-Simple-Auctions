# Auktionsregler och krav – Simple Auctions

**Giltig från:** 18 december 2026, `dev` (leveransversion se git-tagg)
**Auktionstyp:** Engelsk auktion (stigande) for fordon
**Källa till sanning:** detta dokument + kod + tester. Där källorna skiljer sig
gäller koden för faktiskt beteende och detta dokument för avgränsade/planerade
regler (se `docs/ai-och-paritet.md` för paritet genomgång).

## 1. Auktionstyp

Engelsk (stigande) auktion: budgivarna höjer öppet. Högsta giltiga bud vinner
när tiden går ut. Köp nu och förlängning stöds **inte** (medveten avgränsning
– se avsnitt 6).

## 2. Användare och behörighet

| Regel | Beskrivning | Status |
|---|---|---|
| A1 | Adminflagga sätts endast via seed/direkt DB-arbete, aldrig via API (ingen self-promotion vid registrering) | Implementerad |
| A2 | E-post unik (409 vid dubblett), trimmas/lowercase, max 254 tecken | Implementerad |
| A3 | Lösenord hashas med PBKDF2; hash lämnar aldrig API:t | Implementerad |
| – | Inloggning: sessionscookie (HttpOnly, SameSite=Strict, 30 min) | Implementerad |
| – | Admin-behörighet krävs för att avbryta auktion (F1) | Implementerad |
| – | Vem som får skapa auktioner: alla inloggade användare | Implementerat |

> **Beslut (T1 – e-post som användarnamn):** huvuduppgiften säger "logga in
> med användarnamn och lösenord". I denna tjänst är **e-postadressen
> användarnamnet** – det finns inget separat användarnamnsfält. Inloggning
> sker alltså med e-post + lösenord via `POST /api/auth/login`.

## 3. Auktionsregler

| Regel | Beskrivning | Status |
|---|---|---|
| B1 | Beskrivning krävs, max 2000 tecken (sparas i `vehicles`) | Implementerad |
| B2 | Startpris krävs, > 0, max 2 decimaler | Implementerad |
| B3 | Kategori från fast lista: `Bilar`, `Yrkesfordon`, `Sportbil`, `Personbil` (400 vid okänd kategori) | Implementerad |
| B4 | Starttid krävs, måste vara före sluttid; sluttid i framtiden | Implementerad |
| B5 | Modell krävs, max 100 tecken (sparas i `vehicles`) | Implementerad |
| B6 | Årgång: kod validerar 1900–nästa år; DB-CHECK 1900–2100. **Avvikelse mot spec (1950–2026) – se avsnitt 6** | Implementerad (avvikelse) |
| B7 | Startpris ≥ kategoriens `min_start_price` | **Avgränsad – se avsnitt 5.1** |
| C1 | Status härleds: `cancelled` > `upcoming` (nu < start) > `ended` (nu ≥ slut) > `active` | Implementerad |
| C2 | Avslutad auktion utan bud är osåld | Implementerad via härledning – se avsnitt 6 |
| C3 | Avbruten auktion har ingen vinnare (avbrott vinner över tid) | Implementerad |
| F1 | Endast admin kan avbryta (401/403/404) | Implementerad |
| F2 | Endast ej avslutad/avbruten auktion kan avbrytas (409) | Implementerad |

## 4. Budregler

| Regel | Beskrivning | Status |
|---|---|---|
| D1 | Budbelopp måste vara > 0 (400) | Implementerad (18 dec 2026) |
| D2 | Bud endast inom budfönstret `start ≤ nu < slut`, ej avbruten (400) | Implementerad |
| D3 | Säljaren får inte buda på egen auktion (403) | Implementerad |
| D4 | Första budet måste vara ≥ startpris (400) | Implementerad |
| D5 | Nya bud måste vara högsta bud + minsta tillåtna höjning | **Avgränsad – se avsnitt 5.2** |
| D6 | Budkontroll och inskrivning i transaktion med radlås | **Avgränsad – se avsnitt 5.3** |
| D7 | Fast tabell för minsta budhöjning per prisintervall | **Avgränsad – se avsnitt 5.2** |
| 19 | Lika bud: det tidigaste (lägst id) vinner | Implementerad |
| 17 | Nuvarande pris = högsta bud (null utan bud) | Implementerad |
| 18 | Vinnare visas endast när auktionen är avslutad (null utan bud) | Implementerad |
| 18 | Vinnare visas endast när auktionen är avslutad (null utan bud) | Implementerad |

## 5. Formella avgränsningar (specade men ej implementerade)

Dessa regler är **specade men medvetet inte implementerade** för att hålla
omfattningen hanterbar ("Håll omfattningen hanterbar", huvuduppgiften).
Specen nedan är underlag för framtida implementering.

### 5.1 B7 – minimistartpris per kategori

**Spec:** en auktion med `startPrice < vehicle_categories.min_start_price`
för den valda kategorin ska avvisas med 400.

**Kanoniska värden (från `Database/script.sql`, gäller):**

| Kategori | `min_start_price` |
|---|---|
| Bilar | 10 000 |
| Yrkesfordon | 25 000 |
| Sportbil | 50 000 |
| Personbil | NULL (inget minimum – medvetet beslut) |

> **Notera motsägelser (CP-arket vs seed):** CP-arket anger "Yrkesfordon
> 20 000", "Personbil 10 000" och "Minimum för Bilar saknas" – men
> `Database/script.sql` seedar redan **bilar 10 000, yrkesfordon
> 25 000, sportbilar 50 000, personbil NULL**. Seed-värdena ovan är fattat
> beslut (de finns i den körbara databasen) och gäller tills gruppen
> formellt fastställer annat. Motsägelsen är dokumenterad i
> `docs/ai-och-paritet.md`.

**Implementationsplan (~10 rader):** i `AuctionEndpoints.Create`, efter B3-validering,
slå upp kategorins `min_start_price` och jämför med `startPrice`; NULL = ingen kontroll.

### 5.2 D5/D7 – minsta budhöjning per prisintervall

**Spec:** ett nytt bud måste vara ≥ (högsta giltiga bud + minsta höjning),
där minsta höjning beror på det nuvarande prisklassintervallet.

**Föreslagen tabell (D7):**

| Från belopp | Till belopp | Minsta höjning |
|---|---|---|
| 0 | 10 000 | 100 |
| 10 000 | 50 000 | 500 |
| 50 000 | 100 000 | 1 000 |
| 100 000 | – | 2 500 |

Tabell placeras i `Database/script.sql` som `bid_increment_tiers (min_amount, max_amount NULL, min_increment)` + seed ovan.

**Implementationsplan:** ny `BidRules.ValidateIncrement(amount, highestBid, tiers)`;
`BidRepository.Create` läser högsta bud och tabellen innan INSERT. Gränsfall:
auktion utan bud → D4 styr (första bud ≥ startpris); intervall definieras som
`min_amount <= highest < max_amount` (NULL max = obegränsat).

### 5.3 D6 – transaktion + radlås vid bud

**Spec:** budkontroll (D2/D4/D5) och inskrivning måste ske i samma transaktion
med radlås på auktionsraden, så att samtidiga bud inte kan godkännas utifrån
samma läge (race: dubbelgodkännande).

**Implementationsplan:** mönstret finns redan i `AuctionRepository.Cancel`
(`BeginTransactionAsync` + `SELECT ... FOR UPDATE`). Samma mönster
tillämpas i `BidRepository.Create`: lås `auctions`-raden, läs högsta bud,
validera, INSERT, commit. Samtidighetstest kräver två parallella anrop –
svårt att göra pålitligt i CI mot delad DB; rekommenderas med isolerad DB.

## 6. Övriga kända avvikelser och avgränsningar

- **B6 årgång:** spec säger 1950–2026; kod säger 1900–nästa år; DB-CHECK
  1900–2100. Avvikelsen dokumenterad, ej åtgärdad (ändra DB-CHECK kräver
  migration).
- **C2 "osåld" utan explicit flagga:** CP-arket räknar C2 som implementerat
  ("Avslutad auktion utan bud är osåld"). Det stämmer via **härledning**:
  svaret innehåller `ended = true` och `currentPrice = null` (samt
  `winnerId = null`) när en avslutad auktion saknar bud – klienten kan alltså
  avgöra att den är osåld utan en separat flagga. En explicit `sold`/`osåld`-
  flagga har medvetet inte lagts till (YAGNI); härledningen är dokumenterad
  här och i `docs/testmanus.md` MS-04.
- **Login svarar 200** med användarobjekt (spec-arket anger 204) –
  dokumenterad avvikelse i README.
- **Inget köp nu / ingen anti-sniping-förlängning:** medveten avgränsning
  (enligt uppgiften räcker en auktionstyp; vi valde stigande).
- **Ingen uppdatering/radering** av auktioner eller bud (endast skapande +
  admin-avbrytning).
- **Ingen rate limiting** på inloggning (se `docs/sakerhet.md`).

## 7. Gränsfall (krav från huvuduppgiften)

| Gränsfall | Förväntat beteende | Testplats |
|---|---|---|
| Lika bud | Tidigaste (lägst id) vinner | `BidTieBreakRuleTests` + `BidTieBreakIntegrationTests` |
| Inga bud | `currentPrice = null`, ingen vinnare | `AuctionListIntegrationTests`, seed-auktion 6 |
| Endast ett bud | Det budet är högsta/giltigt | `BidFirstBidRuleTests`, seed-auktion 3 |
| Samtidiga anrop | **Kvarvarande risk** – D6 avgränsad (se 5.3) | – |
| Tidsgränser | `start ≤ nu < slut`; exakt vid slut = avslutad | `BidActiveWindowRuleTests` |
| Bud 0/negativt | 400 (D1) | `BidAmountRuleTests` |
| Ogiltig kategori | 400 (B3) | `VehicleCategoryRuleTests` |
| Okänt sort-/statusvärde | 400 (E1/E2) | `AuctionListValidationTests` |