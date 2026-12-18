# Teknisk skuld – Simple Auctions

| | |
|---|---|
| **Repo** | `c:\Gitrepos\MAI26-Simple-Auctions` (MAI26-Simple-Auctions) |
| **Gren / commit** | `origin/dev` @ `31ba00d` (inkl. PR #34, #35, #37, #38, #40, #41, #53–#61; lokalt `dev` + D1-fix `073210a`, 18 dec 2026) |
| **Skribent** | Daniel |
| **Metod** | Källkodsläsning (alla endpoints, repositories, rules, modeller, SQL-skript, testprojekt, CI, Dockerfile, Postman), verifierad mot kravlistan (CP-ark: Regler 46 st, Arbetsuppgifter T1–T33) |

> Rapporten beskriver skulden **efter** att PR #30, #31, #33, #34, #35, #37, #38,
> #40, #41, #53 och #54 har pullats in.
> Uppdaterad 16 dec 2026 efter att `origin/dev` avancerat till `4c9720e`:
> Postman-samlingarna för registration/login/skapa/status/bud lades till (PR #53),
> README:et skrevs om och dokumenterar driftsättning till Render + dependency review
> (PR #54), samt att B1/B2/B5/B6 och D2/D3/D4 nu är implementerade. Flera äldre
> problem (committade databaslösenord, in-memory `ConcurrentDictionary`-sessions)
> har lösts av senare PR:ar och anges under *Positiva iakttagelser* snarare än som
> skuld. Kvarvarande P0: `POST /api/auctions` ger fortfarande 500 (saknad
> `vehicle_id`), och D1/D5/D6/D7 samt B3/B7 saknas.

> **Uppdatering 18 dec 2026 – `origin/dev` @ `31ba00d` + D1-fix.** Sedan
> ursprungsrapporten (`4c9720e`, 16 dec) har mergeats PR #55–#61. Viktiga
> förändringar som gör äldre delar av denna dokumentation historiska:
>
> - **P0 är FIXAD (PR #56, B3):** `AuctionRepository.Create` skriver nu till
>   `vehicles` (brand/model/description/year/category) i samma transaktion som
>   `auctions`-INSERT:et – `POST /api/auctions` fungerar (201). B1/B5/B6
>   sparas numera. De 3 tidigare hopparede integrationstesterna är
>   återaktiverade.
> - **B3 kategori implementerad (PR #56):** `CreateAuctionDto` har `Brand` +
>   `Category`, ny `VehicleCategoryRules.cs`, validering i endpoint +
>   integrationstester + manuell Postman-samling.
> - **E1–E4 testade (PR #57):** integrationstester, enhetstester och manuella
>   Postman-tester (`e1-e4-manual-test`) + test-sammanfattning.
> - **B4/D2 (PR #59):** `b4-d2-postman_collection.json` (20 requests) +
>   Newman-steg i CI + `BidActiveWindowIntegrationTests`.
> - **E2 kategorifilter implementerat (PR #60):** `category`-parameter i
>   endpoint + repository + tester.
> - **PR #61:** manuella + integrationstester för rule 10–15, B1, B2, B5, B6,
>   D3, D4 (`BidSellerIntegrationTests`, `BidSellerRuleTests`,
>   `rule-*-api-test`-samlingar) + Postman cloud-resurser
>   (`.postman/resources.yaml`).
> - **CI-härdning:** concurrency-grupp `shared-mysql-integration-tests` +
>   `DatabaseTestCollection` (xUnit-collection som serialiserar
>   databastester) delvis svar mot den delade test-DB:n.
> - **D1 implementerad (gren `fix/d1-bid-amount-validation`):**
>   `BidRules.Validate` avvisar nu `amount <= 0` med 400 (tidigare 500 via
>   DB-CHECK) + 9 enhetstester (`BidAmountRuleTests`) + README-uppdatering.
> - **Testantal:** 198 testfall (`dotnet test --list-tests`) – ersätter
>   tidigare "141" och "175" i alla dokument.
> - **Registerräkning:** CP-arket räknar 47 reglrader; denna dokumentation
>   har räknat 46. Regelregistret nedan är avstämt till 47.
>
> Kvarvarande skuld efter dessa PR:er: B7 (kategori-minimum), D5/D7 (minsta
> budhöjning + tabell), D6 (bud i transaktion), säkerhet
> (rate limiting, timing, lösenordspolicy, Dockerfile root). C2 är härlett
> (⚠️ medveten avgränsning). Remote-DB-koordinater är numera konfigurerbara
> via `E1_APPROVED_REMOTE_TEST_DATABASE` (S5 mildrad). Se avsnitten nedan – där
> äldre text anger "saknas" för P0/B3/E1–E4/D1 ska ovanstående uppdatering
> läsas som gällande.

---

## 1. Sammanfattning

| # | Skuld | Kvar (fil) | Påverkan | Prioritet |
|---|---|---|---|---|
| 1 | ~~**POST `/api/auctions` kraschar mot schemat**~~ **FIXAD (PR #56):** `AuctionRepository.Create` skriver nu till `vehicles` + `auctions` i en transaktion; 201 fungerar, B1/B5/B6 sparas, 3 tidigare hopparede integrationstester återaktiverade | `Repositories/AuctionRepository.cs` (rad 172–192) | ~~Auktioner kan inte skapas~~ → fungerar | ~~**P0**~~ **Stängd** |
| 2 | **CI: reparerat (PR #37) men osäkra förutsättningar** – tester och API delar en externa test-DB utan isolering, remote-koordinater är hårkodade i testkoden, och hela pipelinen faller om secret saknas. Nytt: `dependency-review.yml` blockerar svåra beroenden (severity ≥ high) | `.github/workflows/ci.yml`, `.github/workflows/dependency-review.yml`, `simple-auctions-main.Tests/Integration/TestDatabaseConnection.cs` | Testdata kan hamna i delad skoldatabas; miljöbyte kräver kodändring | **P1** |
| 3 | `reset.sql` är förstörande (`DROP DATABASE`) – konsistent med schemat igen, men skyddet är bara text | `Database/reset.sql` | Risk att radera en delad/produktions-DB med ett misstag | **P3** |
| 4 | **Budreglerna nästan klara**: D1 (belopp > 0) är nu implementerad (400) med `BidAmountRuleTests`. Kvar: D5/D7 (minsta ökning per prisklass) och D6 (bud i transaktion) – formellt avgränsade, se `docs/regler.md` | `Rules/BidRules.cs`, `Endpoints/BidEndpoints.cs`, `Repositories/BidRepository.cs` | Minsta budhöjning saknas; samtidiga lika bud kan dubbelgodkännas | **P1** |
| 5 | ~~Auktions-skapandet validerar men sparar inte fordonsskapet~~ **FIXAD (PR #56):** fordon + kategori skrives nu. Kvar: B7 (minimistartpris per kategori valideras inte) | `Endpoints/AuctionEndpoints.cs`, `Repositories/AuctionRepository.cs`, `Rules/VehicleCategoryRules.cs` | En auktion med för lågt startpris för kategorin accepteras | **P1** |
| 6 | **README: i stort omskrivet och korrekt (PR #54)** – dokumenterar Render-driftsättning, dependency review, seed-data, implementerade regler och kända avvikelser. Kvar: duplicatede rader (`reset.sql`/`POST …/bids`/Databas och regler) och `docker-compose`-referensen (filen finns inte) | `simple-auctions-main/README.md` | Mindre missvisande; T28 (README) i stort uppfyllt | **P3** |
| 7 | Inga migrationer/versionhantering; två parallella schemamål (lokal `simple_auctions` + remote `user04`) som ingen håller i synk; `seed.sql`/`reset.sql` är destruktiva mot delade miljöer | `Database/` | Schemaförändringar kan inte spåras; ett misstag tömer/raderar en delad DB | **P2** |
| 8 | **198 testfall** (`dotnet test --list-tests`, 18 dec 2026, inkl. D1-fix). Tidigare hopparede integrationstester är återaktiverade (PR #56). E1–E4 har nu tester (PR #57), D2/D3/B4 har API- och integrationstester (PR #59/#61). Kvar: D5/D6/D7 otestade (saknas som regel), ingen coverage-rapport | `simple-auctions-main.Tests/*` | Tester kräver rätt miljö eller de kastar; CI delar extern test-DB (se #2) | **P2** |
| 9 | Säkerhet: ingen rate limiting/lockout mot login, timing-läckage i login (känd vs okänd e-post), lösenordspolicy avviker från spec (1–128 tecken istället för 8–255) | `Endpoints/AuthEndpoints.cs`, `Endpoints/UserEndpoints.cs` | Brute-force-möjligt; användarupptäckning via timing; svaga lösenord | **P2** |
| 10 | Dokumentation: `docs/` skapas nu (regler.md, testplan.md, testmanus.md, sakerhet.md, ai-och-paritet.md, arbetsfordelning.md); Excel-arkets statuskolumner är föråldrade (D1/D5/D6/D7/B7 markerade "Finns" trots saknad kod; B1/B2/B4/B5/B6/D2/D3/D4 markerade "Saknas" trots implementerad kod) | `docs/`, CP-ark | Arket ogiltigt som styrkälla; kod + README + Teknisk-skuld gäller | **P2** |
| 11 | Newman/Postman: CI kör nu huvudsamlingen (8 negativvägar) **plus** `b4-d2-postman_collection.json` (20 requests, PR #59). **30+ samlingar totalt** i `postman/` (CI, B4/D2, B3, E1–E4, rule-10..15, rule-b1/b2/b5/b6/d3/d4-api-test, registration/login/create-auction/status/bid, a1, f1/f2). Kvar: ingen Newman-körning av `rule-*-api-test` i CI | `postman/`, `.github/workflows/ci.yml` | Fler samlingar än vad CI utnyttjar | **P3** |
| 12 | Omiddade remote-grenar kvar (många); `.vscode/` är committat och saknas i `.gitignore` | git remote, `.gitignore` | Stök i grenhanteringen; IDE-config i repot | **P3** |

### Status mot kravlistan (47 regler, kodverifierad 18 dec 2026)

| | Regler | Andel |
|---|---|---|
| ✅ Fullt implementerade | 39 | 83 % |
| ⚠️ Delvis implementerade | 4 | 9 % |
| ❌ Saknas | 4 | 9 % |

*Räkning:* CP-arket har 47 reglrader (tidigare text i detta dokument sade 46 –
avstämmd). Ändringar sedan 16 dec: D1, B3, E2 och regel 22 flyttade till ✅;
B1/B5 är nu även sparade (PR #56); C2 räknas nu som ⚠️ (härledning via
`ended` + `currentPrice = null`). Kvarvarande ❌: B7, D5, D6, D7.
Kvarvarande ⚠️: regel 3 (lösenordspolicy), B6 (speccens 1950–2026 mot
DB-CHECK 1900–2100), C1 (inget beräknat `status`-fält i listsvaret),
C2 (ingen explicit såd-flagga – medveten avgränsning).

Av de 33 arbetsuppgifterna (CP-arket) är **7 klara, 5 pågående och 21 ej påbörjade**
(se avsnitt 6). Observera att arkets egna statuskolumner för reglerna är delvis föråldrade
(t.ex. anger arket B4/E1–E4 som "Saknas" trots att koden nu implementerar dem).
Kodverifieringen (avsnitt 4) ger **39 ✅ / 4 ⚠️ / 4 ❌** (18 dec 2026) – D1/D2/D3/D4,
B1–B6 och E1–E4 är numera implementerade, vilket höjer andelen fullt implementerade regler.

---

## 2. Projektöversikt

**Stack:** C#/.NET 10 Minimal API, MySQL 8 (MySqlConnector 3.0, explicit SQL), ASP.NET Core
sessions (cookie), xUnit + Microsoft.AspNetCore.Mvc.Testing, GitHub Actions (test + CodeQL),
Docker (multi-stage Dockerfile, Render), Postman/Newman.

**Struktur:**

| Del | Innehåll |
|---|---|
| `Program.cs` | DI, sessions (HttpOnly, SameSite=Strict, 30 min), problem details, endpointmappning |
| `Endpoints/` | `UserEndpoints` (registrering/egen profil), `AuthEndpoints` (login/logout), `AuctionEndpoints` (lista/sortera/filtera/mine/my-bids/detalj/skapa/avbryt), `BidEndpoints` (lista/bud) |
| `Repositories/` | `UserRepository`, `AuctionRepository` (inkl. transaktion + `FOR UPDATE` vid avbrytning), `BidRepository` – alla med parameteriserad SQL |
| `Rules/` | `AuctionRules` (namn 1–200, sluttid i framtiden, starttid < sluttid, canBeCancelled, `GetStatus` C1), `BidRules` (2 decimaler, highestBid med tie-break) |
| `Database/` | `script.sql` (egendatabas `simple_auctions` + `auctionadmin`/`auctionuser`: users, vehicle_categories, vehicles, auctions, bids + index + CHECK, idempotent), `seed.sql` (testdata för `simple_auctions`, TRUNCATE först), `reset.sql` (konsistent igen) |
| `simple-auctions-main.Tests/` | `dotnet test --list-tests` = **198 testfall** (123 enhet, 17 API med fake-repositorier, 58 integration mot live-DB; tidigare hopparede integrationstester återaktiverade i PR #56) |
| CI | 1 job `validate` (12 steg: checkout, .NET 10, restore/build, xUnit + trx-artifakt, Node 22 + Newman mot lokalt startat API) + 1 job `codeql` (autobuild, C#). Ingen service-container (borta sedan PR #37); DB för tester och API via `secrets.MYSQL_CONNECTION_STRING` |

**Funktionalitet som faktiskt fungerar (verifierad i kod):**

- Registrering med e-postvalidering (`MailAddress`, ≤254, trim/lowercase), PBKDF2-hash,
  409 vid dubbelet, admin-flaggan ignoreras vid registrering.
- Login/logout med sessionscookie; `GET /api/users/{id}` bara för egen profil (403 annars).
- Auktionslistning med `sort` (`newest`, `endingSoon`, `priceLow`, `priceHigh`, `mostBids`)
  och `status` (`active`, `upcoming`, `ended`, `cancelled`), 400 vid okända värden.
- `/api/auctions/mine` (E3) och `/api/auctions/my-bids` (E4, DISTINCT) med 401.
- Detaljvy med `status` (C1: upcoming/active/ended/cancelled), `ended`, `currentPrice`,
  `winnerId` (bara när status = ended, C3) och budhistorik.
- Avbrytning av auktion: endast admin (401/403), 404 okänd, 409 redan avslutad/avbruten –
  med radlås (`FOR UPDATE`) i transaktion.
- Bud: autentisering (401), 404 okänd auktion, 2 decimaler (400), tie-break "tidigast bud vinner"
  (enhet + integrationstestade).

---

## 3. Teknisk skuld per kategori

### 3.1 Schemadiskrepans: koden stämmer inte med databasen (P0)

Schemat i repot (infört i PR #33, nu ombyggt till egendatabas) har ett rikt
fordonsschema, men API-koden nådde inte med:

| Problem | Detalj | Följd |
|---|---|---|
| `AuctionRepository.Create` (rad 130–143) | INSERT:ar `(name, start_time, end_time, start_price, seller_id)` | `vehicle_id` är `NOT NULL` utan default i `auctions` → **MySQL 1364 → 500** vid varje `POST /api/auctions`. `start_price` skickas nu (B2) men `vehicle_id` fortfarande inte |
| `Models/Auction.cs` | Record har `CancelledAt` men saknar `VehicleId`, `StartPrice`, `Description`, `Model`, `Year` | Detaljvy kan inte visa fordon, startpris eller beskrivning; `priceLow/priceHigh`-sorteringen läser `start_price` ur SQL men svaret exponerar den aldrig |
| `DTOs/CreateAuctionDto.cs` | Har nu `Name`, `StartTime`, `EndTime`, `StartPrice`, `Description`, `Model`, `Year` | B1/B2/B5/B6 valideras i `AuctionEndpoints.Create`, men `Description`/`Model`/`Year` **sparas aldrig** (de hör hemma i `vehicles`, som API:t aldrig skriver). Kategori (B3) och minimistartpris (B7) finns inte |
| `vehicles`/`vehicle_categories` | Existerar endast i SQL (schema + seed) | API:t läser/skriver aldrig tabellerna; unikt-index `uq_auctions_vehicle` (ett fordon = en auktion, alltid) påverkar aldrig koden |

Läsningar fungerar (SELECT:ar refererar bara kolumner som finns), men **skrivflödet
för auktion är brutet** – det enda riktigt brutna flödet i `dev`.

**Två parallella schemamål.** `script.sql` bygger egendatabasen `simple_auctions`
(med `auctionadmin`/`auctionuser`), medan integrationstesterna i CI pekar på
godkänd remote-DB `77.42.0.155:3366/user04` (hårdkodad i `TestDatabaseConnection`).
Ingen migration/versionhantering håller de två i synk – se 3.3.

### 3.2 CI/CD: reparerat, men osäkra förutsättningar (P1)

Det P0-felet som PR #33 lämnade efter sig (MySQL-service + `script.sql`-init som inte
matchade testkoden) löstes i PR #37 (*Refactor CI workflow to remove MySQL service*):
service-kontainern togs bort och CI använder nu `secrets.MYSQL_CONNECTION_STRING` för
både tester och API. Tack vare `TestDatabaseConnection` accepterar integrationstesten
sen antingen lokal `127.0.0.1:3307/simple_auctions` eller explicit godkänd remote-DB
(`77.42.0.155:3366/user04` + `E1_ALLOW_REMOTE_TEST_DATABASE=true`, vilket CI sätter) –
test-steget bör alltså kunna grönas, *om* secret är satt.

Kvarvarande skillnader:

1. **Delad test-DB i CI, ingen isolering**: tester och API kör mot samma externa
   databas. Dagens Newman-samling är 8 utloggade negativvägar (inga skrivningar), men
   de första autentiserade requesten kommer att skapa testdata i den delade DB:en –
   ingen rollback/städning finns.
2. **Remote-koordinater i koden**: `77.42.0.155:3366/user04` är hårkodat i
   `TestDatabaseConnection.cs` – bör vara env-var/secret; annars krävs ny kod vid byte
   av testmiljö (och adressen ligger publikt i repot).
3. **Ingen fallback utan secret**: saknas `MYSQL_CONNECTION_STRING` kastar alla 8
   integrationstest `InvalidOperationException` och API:et startar inte
   (`Wait for API` faller) – hela pipelinen går rött, utan möjlighet att skippa.
4. **CD till Render finns nu (PR #54)**: README:et dokumenterar att `Dockerfile`
   (multi-stage, .NET 10, port 10000) byggs och driftsätts till Render, med
   driftsatt API på `https://mai26-simple-auctions.onrender.com` och en
   `deployed.postman_environment.json` för att testa mot den. `Dockerfile` körs
   fortfarande som root (ingen `USER`-direktiv) – liten, men onödig risk.
   *Notera:* `ci.yml` innehåller inget deploy-steg – driftsättningen verkar ske
   via Render-auto-deploy (hook), vilket inte är dokumenterat i pipelinen.
5. **Ny dependency gate**: `dependency-review.yml` (separat workflow, körs på PR
   mot `dev`) blockerar PR:er som introducerar beroenden med kända sårbarheter
   (severity ≥ high) – uppfyller "dependency gate" i leveranskravet.
6. **Positivt**: CodeQL (C#, autobuild) fungerar (T18) och `ci.yml` innehåller inga
   hårkoderade credentials längre (GitHub Secrets) – den gamla `ci-root-password`-skulden
   är borta.

### 3.3 Databasskillnad (P2/P3)

- **`reset.sql` är konsistent igen, men förstörande**: `script.sql` skapar åter
  `simple_auctions` + `auctionadmin`/`auctionuser`, så skriptet stämmer nu – men
  `DROP DATABASE` mot en delad eller produktionsmiljö raderar allt. Huvudet varnar, men
  skyddet är bara text – bör få ett tydligt skydd (t.ex. kräva `--force`-flagga) eller
  tas bort.
- **Inga migrationer/versionhantering**: `script.sql` är idempotent (`CREATE TABLE IF NOT
  EXISTS`, `ON DUPLICATE KEY UPDATE`) men det finns inget sätt att se *vilken* version som
  är installerad, eller att tillämpa delta-ändringar. All schemahistorik sitter i git-log –
  och det gäller **båda** målen: lokal `simple_auctions` och remote `user04` (som ligger
  utanför repot helt).
- **`seed.sql` är destruktivt mot delad miljö**: `TRUNCATE` på `users`, `vehicles`,
  `auctions`, `bids` i `simple_auctions` – ett misstag mot den delade externa DB:en
  (77.42.0.155) tar bort all testdata där. Huvudet varnar, men skyddet är bara text.
- **Positivt**: nya schemat har bra index (`ix_auctions_start_time/end_time/seller`,
  `ix_bids_auction_amount`, `ix_bids_buyer`, `ix_vehicles_category`) och CHECK-villkor
  (år 1900–2100, `end_time > start_time`, `amount > 0`, `start_price >= 0`).
  Notera dock: specen (B6) säger årgång **1950–2026** medan DB-CHECK säger **1900–2100** –
  spec/DB-avvikelse.
- **Skalbarhet**: `priceLow`/`priceHigh`/`mostBids` i `GetAll` använder korrelerade
  subqueries per rad i ORDER BY; listning har ingen paginering. Okej i kursstorlek,
  men bör noteras.

### 3.4 Saknade affärsregler (P1)

**Bud (D1–D7) – delvis implementerat.** `BidRules` har nu `Validate` (2 decimaler),
`ValidateAuctionIsActive` (D2), `ValidateBidderIsNotSeller` (D3) och `ValidateFirstBid`
(D4); `BidEndpoints.Create` tillämpar D2/D3/D4. Kvar: D1, D5/D7 och D6.

| Regel | Spec | Kodens läge |
|---|---|---|
| D1 | Belopp > 0, annars 400 | ✅ `BidRules.Validate` (D1-fix 18 dec) – `amount <= 0` → 400 + `BidAmountRuleTests` |
| D2 | `start ≤ nu < slut` (endast pågående auktioner) | ✅ `BidRules.ValidateAuctionIsActive` (anropas i `BidRepository.Create`) – 400 utanför fönstret |
| D3 | Säljaren kan inte buda på egen auktion | ✅ `BidRules.ValidateBidderIsNotSeller` + `BidEndpoints.Create` → **403** |
| D4 | Första budet ≥ startpris | ✅ `BidRules.ValidateFirstBid` (när antalet bud = 0) → 400 |
| D5 | Minsta ökning per prisintervall | ❌ Saknas |
| D6 | Bud i transaktion (radlås) för att D5 ska hållas | ❌ Saknas (mönstret finns däremot i `AuctionRepository.Cancel` – `FOR UPDATE` i transaktion) |
| D7 | Ökningsbelopp per intervall (t.ex. +250 kr under 10 000) | ❌ Saknas |

**Auktionsdata (B1–B7)** – validering finns för B1/B2/B5/B6 men fordonsskapet är ofullständigt:

| Regel | Kodens läge |
|---|---|
| B1 Beskrivning krävs | ⚠️ `AuctionRules.ValidateDescription` (krävs, ≤2000) – **valideras men sparas inte** (höra hemma i `vehicles`) |
| B2 Startpris > 0, max 2 dec | ✅ `AuctionRules.ValidateStartPrice` + `start_price` sparas i `auctions` |
| B3 Kategori från fast lista | ❌ `vehicle_categories` existerar bara i DB |
| B4 Starttid: krävs + före sluttid | ✅ `AuctionRules.ValidateTimes` + 8 tester – *arket markerar felaktigt "Saknas"* |
| B5 Modell krävs | ⚠️ `AuctionRules.ValidateModel` (krävs, ≤100) – **valideras men sparas inte** |
| B6 Årsmodell inom intervall | ⚠️ `AuctionRules.ValidateYear` (1900–nästa år) – **valideras men sparas inte**; DB-CHECK 1900–2100; spec säger 1950–2026 |
| B7 Startpris ≥ kategoriens minimum | ❌ Saknas (kategori + min_start_price används aldrig av API:t) |

**Statusregler (C1–C3):**

| Regel | Kodens läge |
|---|---|
| C1 Status: ej påbörjad/pågående/avslutad/avbruten | ⚠️ Betydligt förbättrad i PR #34: `AuctionRules.GetStatus(start, end, cancelledAt, now)` (+ 6 unitest, bl.a. att avbrott vinner över tid), `cancelled_at` väljs nu ut och exponeras som `cancelledAt` i lista/mine/my-bids, och detaljvyn returnerar `status` + `ended`. Restlucka: listsvaret saknar beräknat `status`-fält per post (klienten kan härleda det ur `cancelledAt` + tiderna) |
| C2 Avslutad utan bud = "såd" | ⚠️ Implementerad via härledning: `ended = true` + `currentPrice = null` + `winnerId = null` – ingen explicit såd-flagga (medvetet, YAGNI) |
| C3 Avbruten → ingen vinnare | ✅ FIX i PR #34: detaljevyn beräknar `ended` ur `GetStatus` (avbrott vinner över tid), så `winnerId` är `null` för avbrutna auktioner även när sluttiden passerat |

**Listing (E2)**: statusfilter + 400 fungerar, men **kategori-filter saknas** (E2 kräver
kategori + status). E1 (sortering), E3 (mine) och E4 (my-bids) är implementerade.

### 3.5 Säkerhetsskillnad (P2)

- **Ingen rate limiting/lockout** på `POST /api/auth/login` (och `/api/users`) –
  brute-force är möjligt utan hinder.
- **Timing-läckage i login** (`AuthEndpoints.cs` rad 20):
  `if (user is null || hasher.VerifyHashedPassword(...) == Failed)` – för okänd e-post
  kortsluts *innan* hashverifiering, mätbar tidsdifferens → användare kan upptäckas.
  Rättelse: verifiera mot en dummy-hash.
- **Lösenordspolicy avviker från spec**: spec (regel 3) säger 8–255 tecken; koden
  accepterar 1–128 (ingen minsta längd – `"a"` godtas). `UserEndpoints` rad 19.
- **Sessionslagring**: `AddDistributedMemoryCache` → sessionstatet lever per process.
  Fungerar för en instans; skalan inte horisontellt (flera instanser/instartsförlust).
- **Positivt (PR #37)**: `ci.yml` innehåller inga hårkoderade credentials längre –
  databasanslutningen kommer via `secrets.MYSQL_CONNECTION_STRING`.
### 3.6 Testskillnad (P2)

Testläget är **198 testfall** (`dotnet test --list-tests`, 18 dec 2026, inkl.
D1-fix och PR #55–#61). Tidigare hopparede integrationstester (P0: saknad
`vehicle_id`) är återaktiverade (PR #56). Tidigare rapporterat: 141 testfall
vid `4c9720e` (103 enhet, 4 API, 34 integration; 3 hopparede) – siffran är
historisk.

| Grupp | Antal | Krav |
|---|---|---|
| Enhetstester (rules, DTO, User) | 103 | Ingen DB – kör var som helst |
| API-tester med fake-repositorier (`AuctionApiTests`) | 4 | Ingen DB – `WebApplicationFactory` + in-memory fakes |
| Integrationstester (`AdminCancelAuction*`, `BidTieBreak*`, `BidFirstBid*`, `Auction*`) | 34 (3 hopparede) | **Live-MySQL**: lokal `127.0.0.1:3307/simple_auctions` eller explicit godkänd remote `77.42.0.155:3366/user04` (`E1_ALLOW_REMOTE_TEST_DATABASE`, ny `TestDatabaseConnection`-hjälpare + 3 unitest mot den) |

Skillnader:

- **Miljökoppling**: de 34 integrationstesten kräver rätt databas; utan
  `E1_TEST_CONNECTION_STRING` kastar de `InvalidOperationException`. Det finns ingen
  Testcontainers-/isolering som gör att `dotnet test` bara går – i CI delas dessutom
  en extern test-DB med API:et utan städning (se 3.2).
- **E1–E4 är otestade**: sortering, statusfilter, `/mine` och `/my-bids` har inga
  tester alls – trots att de är merged och centrala krav.
- **D2/D3/D4 har nu tester** (enhet + integration); D1/D5/D6/D7 är fortfarande
  otestade (D1/D5/D7 saknas som regel; D6 saknas).
- **B1/B5/B6 har unitest + integrationstester** men 3 av integrationstesterna är
  hopparede pga P0 (`vehicle_id`): `AuctionEndTimeIntegrationTests` (1) och
  `AuctionSellerIntegrationTests` (2). B2 har test som väntar på P0-fix.
- **C1 har nu unitest** (6 st mot `GetStatus`, PR #34) men ingen API-/integrationstest
  som verifierar att `status` faktiskt hamnar i svaren.
- **Registrering/login happy path**: täcks bara av `AuctionApiTests.AuthenticateAsync`
  (mot fakes) – ingen integrationstest mot riktig databas för auth-flödet.
- **Ingen coverage-rapport/gräns** (T15), inga mutationstester (T22).
- **Positivt**: enhetstesterna är bra gjorda (gränsvärden, tidszoner, fast `now`-referens),
  integrationstesten skapar egna data med GUID-prefix och städar upp i `finally`,
  `AuctionApiTests` visar ett bra fake-mönster som kan generaliseras, och
  `TestDatabaseConnection` (PR #40/#41) centraliserar test-DB-valideringen i en testad
  hjälpare.

### 3.7 Dokumentationskillnad (P2)

- ~~**`docs/`-mappen saknas helt**~~ **Åtgärdat 18 dec:** `docs/` finns nu i
  repot med `regler.md` (T1/T7 – incl. formell avgränsning av B7/D5/D6/D7),
  `testplan.md` (T10/T12/T21/T27), `testmanus.md` (T2/T9/T24 – manuella
  manus med faktiska resultat; ersätter `utforskning.md`/`manualtest.md`),
  `sakerhet.md` (T14), `ai-och-paritet.md` (T25) och `arbetsfordelning.md`
  (T29). CP-arkets filnamn (`docs/utforskning.md`, `docs/manualtest.md`,
  `docs/ai-användning.md`) avviker något – se `docs/ai-och-paritet.md`.
- **README.md: i stort omskrivet och korrekt (PR #54)** – dokumenterar nu Render-driftsättning
  (`https://mai26-simple-auctions.onrender.com`), dependency review, seed-data (8
  användare/8 fordon/8 auktioner/11 bud), de implementerade reglerna (inkl. D2/D3/D4
  och B1/B2/B5/B6) samt en "Kända avvikelser"-sektion som själv listar P0:bristen
  (saknad `vehicle_id` → 500) och de saknade reglerna (B3, B7, D5/D7, D6). Kvarvarande
  mindre fel:
  - Dubblerad rad `Database/reset.sql` i strukturtabellen och dubblerad
    `POST /api/auctions/{id}/bids`-rad i endpointstabellen.
  - Referens till "docker-compose‑filen som följer med" – ingen sådan fil finns i repot.
  - Dubbelerad sektion "Databas och regler" (gamla schematabellen `auctions: id, name,
    end_time, seller_id` ligger kvar bredvid den nya) – *dock*: den nya README:ns
    "Implementerade regler" stämmer nu med koden.
  - Positivt: "Kom igång"-sektionen (`simple_auctions` + `auctionuser`) stämmer med
    `script.sql`, och avvikelsen "Login svarar 200 (spec-arket anger 204)" är
    dokumenterad.
- **Excel/CP-tracker är föråldrad**: reglerstatuskolumnen stämmer inte med koden
  (B4, E1–E4, F1–F2, A1 är implementerade men markeras delvis som "Saknas"),
  T-status har inte uppdaterats (T17/T20 är i praktiken klara i CI-kod), och
  "Regler totalt: 37" stämmer inte med bladets 46 reglrader.

### 3.8 Övrig småskillnad (P3)

- **4 omiddade remote-grenar** ligger kvar efter mergar (förra rapporten: 11 –
  6 merged därefter via PR #34, #35, #37, #38, #40 och #41):
  `B2_auction_StartPrice`, `B3-Add-vehicle-category-pr`,
  `Rule13_IntegrationTests`, `test/remaining-rules`.
- Otrackad `Documents/`-mapp i repot (IndividualReportGuide) – bör i gitignore eller
  ut ur repot.
- `.vscode/settings.json` är **committat** trots att `.gitignore` saknar `.vscode/`
  (även `*.suo` och `appsettings.*.Local.json`-mönster saknas).
- `AddWithValue` används konsekvent i stället för `Add` (typinferens-risk, litet).
- `StartApiAsync` är duplicerad nästan ord för ord i de två integrationstestfilerna
  (`TestDatabaseConnection` centraliserade bara connection string-en).
- `Program.cs` har `app.UseExceptionHandler()` utan custom handler – felvyn i prod
  blir generisk (OK), men `MySqlException` yttas som 500 (se D1).
- Inget `.editorconfig` för kodstil.

### 3.9 Positiva iakttagelser (gjorda rätt)

- **Transaktion + `FOR UPDATE`** i `AuctionRepository.Cancel` – korrekt konkurrenshantering
  för avbrytning (F2) och ett färdigt mönster att kopiera till bud (D6).
- **Auktionsstatus (C1/C3)** implementerad i PR #34: `AuctionRules.GetStatus` med
  avbrottsprioritet, `cancelledAt` i svaren, `winnerId` döljs för avbrutna auktioner –
  och 6 nya unitest mot regeln.
- **Parameteriserad SQL** i alla repositories – ingen SQL-injection.
- **PBKDF2-hashning** via `IPasswordHasher<User>`; hash läcker aldrig i svar (DTO).
- **Hemligheter ur repot**: connection strings via user-secrets/miljövariabler, och
  CI:ns databasanslutning via GitHub Secrets sedan PR #37.
- **Bra index + CHECK-villkor** i schemat; `script.sql` är idempotent.
- **Godkänd teststruktur**: gränsvärden i enhetstester, fake-baserade API-tester,
  städade integrationstester, centraliserad `TestDatabaseConnection`-hjälpare (testad),
  CodeQL + trx-artifakt i CI.
- **Kodkommentarer med kravenkoder** (regelsreferenser i Rules/Endpoints) gör mappningen
  till specen lätt.
- **Budregler D2/D3/D4 implementerade** (budfönster, säljarsparr 403, första bud ≥
  startpris) med enhets- och integrationstester.
- **Auktionsdata B1/B2/B5/B6 valideras** i `AuctionEndpoints.Create` med unitest
  (`AuctionDescriptionRuleTests`, `AuctionModelRuleTests`, `AuctionYearRuleTests`,
  `AuctionStartPriceRuleTests`) och integrationstester.
- **Dependency gate**: `dependency-review.yml` blockerar svåra beroenden (severity ≥ high).
- **Driftsättning till Render** dokumenterad + `deployed.postman_environment.json`
  (baseUrl `https://mai26-simple-auctions.onrender.com`).
- **README:et omskrivet** (PR #54) så att det speglar koden och själv dokumenterar
  kända avvikelser (P0:bristen, saknade regler) – "Kända avvikelser"-sektionen.
- **198 testfall** (123 enhet / 17 API / 58 integration) med gränsvärden, fast `now`-referens
  och städade integrationstester.

---

## 4. Regelregister – 46 regler, status kodverifierad

Legend: ✅ fullt implementerad · ⚠️ delvis · ❌ saknas

### Användare & auth (1–9)

| ID | Krav (kortat) | Status | Bevis i koden |
|---|---|---|---|
| 1 | E-post krävs, trimmas/lowercase, ≤254 tecken (400) | ✅ | `UserEndpoints.cs` 17–20 (`MailAddress`) |
| 2 | E-post unik → 409 | ✅ | `UserEndpoints.cs` 28–31 (MySQL 1062) |
| 3 | Lösenord 8–255 tecken, ej blanksteg | ⚠️ | 1–128 tecken, **ingen minsta längd** (rad 19) |
| 4 | PBKDF2-hash sparas; hash aldrig i svar | ✅ | `IPasswordHasher<User>`, `UserResponseDto` |
| 5 | Login: e-post+lösenord krävs inom längdgränser (400) | ✅ | `AuthEndpoints.cs` 16–18 |
| 6 | Fel lösenord → 401 | ✅ | `AuthEndpoints.cs` 20–22 |
| 7 | Okänd e-post → 401 | ✅ | Som ovan (timing-läckage, se 3.5) |
| 8 | Inloggning: sessioncookie + `GET /api/auth/login` → 200 | ✅ | `AuthEndpoints.cs` 23–25, 27–34 |
| 9 | Utloggning: `DELETE` → 204, session rensad | ✅ | `AuthEndpoints.cs` 35–40 |

### Auktioner (10–19)

| ID | Krav (kortat) | Status | Bevis i koden |
|---|---|---|---|
| 10 | Skapa kräver inloggning (401) | ✅ | `AuctionEndpoints.cs` 75–76 |
| 11 | Namn krävs, trimmas (400) | ✅ | `AuctionRules.ValidateName` + rad 79/85 |
| 12 | Namn ≤200 tecken efter trim | ✅ | + 14 enhetstestfall (`AuctionNameRuleTests`: 13 `[InlineData]` + 1 `[Fact]`) |
| 13 | Sluttid i framtiden (400) | ✅ | `IsEndTimeInFuture` + 11 enhetstestfall |
| 14 | Säljare = inloggad användare | ✅ | `sellerId` ur session (rad 75/85) |
| 15 | Alla kan lista/visa auktion med budhistorik | ✅ | `GetAll`/`GetById`/`GetByAuction` (inga sessionkrav) |
| 16 | "Avslutad" när nu ≥ sluttid | ✅ | FIX i PR #34: `ended` beräknas ur `AuctionRules.GetStatus` (avbrott vinner över tid) |
| 17 | Nuvarande pris = högsta budet; null utan bud | ✅ | `currentPrice = highest?.Amount` (rad 51) |
| 18 | Vinnare endast när avslutad; null utan bud | ✅ | FIX i PR #34: `winnerId = ended ? highest?.BuyerId : null` där `ended` kommer från `GetStatus` (avbrott → ingen vinnare) |
| 19 | Lika bud → tidigaste (lägst id) vinner | ✅ | `BidRules.HighestBid` + 7 enhets- + 1 integrationstest |

### Bud (20–22)

| ID | Krav (kortat) | Status | Bevis i koden |
|---|---|---|---|
| 20 | Bud kräver inloggning (401) | ✅ | `BidEndpoints.cs` 18–19 |
| 21 | Okänd auktion → 404 | ✅ | `BidRepository.Create` (rad 38–39) |
| 22 | Belopp > 0 med max 2 decimaler (400) | ✅ | `BidRules.Validate` (D1-fix 18 dec): `amount <= 0` → 400; 2 dec → 400; `BidAmountRuleTests` (9 fall) |

### Admin (A1)

| ID | Krav (kortat) | Status | Bevis i koden |
|---|---|---|---|
| A1 | Adminflagga: seedad, ignoreras vid registrering, ingen self-promotion | ✅ | `UserRepository.Create` (is_admin=0 alltid) + `AdminFlagTests` |

### Auktionsdata (B1–B7)

| ID | Krav (kortat) | Status | Bevis i koden |
|---|---|---|---|
| B1 | Beskrivning krävs | ✅ | `AuctionRules.ValidateDescription` (krävs, ≤2000) – **sparas nu i `vehicles`** (PR #56) |
| B2 | Startpris > 0, max 2 decimaler | ✅ | `AuctionRules.ValidateStartPrice` + `start_price` sparas i `auctions` |
| B3 | Kategori från fast lista | ✅ | `VehicleCategoryRules` + `category` i `CreateAuctionDto` (PR #56) – 400 vid okänd kategori; sparas via `vehicle_category_id` |
| B4 | Starttid: krävs + före sluttid | ✅ | `AuctionRules.ValidateTimes` + 4 enhets- + 4 API-test + `b4-d2-postman_collection.json` (PR #59) |
| B5 | Modell krävs | ✅ | `AuctionRules.ValidateModel` (krävs, ≤100) – **sparas nu i `vehicles`** (PR #56) |
| B6 | Årsmodell inom intervall (spec: 1950–2026) | ⚠️ | `AuctionRules.ValidateYear` (1900–nästa år) – sparas nu i `vehicles`; DB-CHECK 1900–2100; spec säger 1950–2026 |
| B7 | Startpris ≥ kategoriens minimum | ❌ | Saknas – `min_start_price` finns i `vehicle_categories` (bilar 10 000, yrkesfordon 25 000, sportbilar 50 000, personbil NULL) men valideras aldrig. Formellt avgränsad, se `docs/regler.md` |

### Auktionsstatus (C1–C3)

| ID | Krav (kortat) | Status | Bevis i koden |
|---|---|---|---|
| C1 | Status: ej påbörjad/pågående/avslutad/avbruten | ⚠️ | FIX i PR #34: `GetStatus` + `status` i detaljvy + `cancelledAt` i listan; restlucka: inget beräknat `status`-fält i listsvaret |
| C2 | Avslutad utan bud = "såd" | ⚠️ | Härlett ur `ended` + `currentPrice = null` + `winnerId = null`; ingen explicit flagga (medvetet) |
| C3 | Avbruten → ingen vinnare | ✅ | FIX i PR #34: `ended` ur `GetStatus` (avbrott vinner), `winnerId` null vid avbrott + 6 unitest |

### Budregler (D1–D7)

| ID | Krav (kortat) | Status | Bevis i koden |
|---|---|---|---|
| D1 | Belopp > 0, annars 400 | ✅ | `BidRules.Validate` (D1-fix 18 dec): `amount <= 0` → 400 + `BidAmountRuleTests` (9 fall: 0, −0,01, −100, 0,01 m.fl.) |
| D2 | Endast buda när `start ≤ nu < slut` | ✅ | `BidRules.ValidateAuctionIsActive` + `BidRepository.Create` → 400 |
| D3 | Säljaren kan inte buda på egen auktion | ✅ | `BidRules.ValidateBidderIsNotSeller` + `BidEndpoints.Create` → 403 |
| D4 | Första budet ≥ startpris | ✅ | `BidRules.ValidateFirstBid` (när antal bud = 0) → 400 |
| D5 | Minsta ökning per prisintervall | ❌ | Saknas |
| D6 | Bud i transaktion (radlås) | ❌ | Saknas (mönstret finns i `Cancel`) |
| D7 | Ökningsbelopp per intervall | ❌ | Saknas |

### Listing (E1–E4)

| ID | Krav (kortat) | Status | Bevis i koden |
|---|---|---|---|
| E1 | Sortera: sluttid/pris/budantal (+400 okänt värde) | ✅ | 5 sortalternativ i `GetAll` – testad i PR #57 (integration + `e1-e4-manual-test`) |
| E2 | Filtrera kategori + status (+400 okänt värde) | ✅ | Status + kategori (PR #60: `category`-parameter + `VehicleCategoryRules.TryGetDatabaseCategory`) – testad i PR #57/#60 |
| E3 | `/mine`: egna auktioner, alla statusar, 401 | ✅ | `GetBySeller` – testad i PR #57 |
| E4 | `/my-bids`: auktioner med bud, inkl. slutna, ej dubbel | ✅ | `DISTINCT` i `GetByBidder` – testad i PR #57 |

### Avbrytning (F1–F2)

| ID | Krav (kortat) | Status | Bevis i koden |
|---|---|---|---|
| F1 | Bara admin kan avbryta (401/403/404) | ✅ | `AuctionEndpoints.cs` 58–71 + 7 integrationstest |
| F2 | Endast ej avslutad/avbruten kan avbrytas (409) | ✅ | `CanBeCancelled` + `FOR UPDATE`-transaktion + tester |

**Totalt: 39 ✅ · 4 ⚠️ · 4 ❌** (av 47; D1/B3/E2/regel 22 numera ✅ sedan 18 dec; C2 numera ⚠️ via härledning – B7/D5/D6/D7 kvar som ❌)

---

## 5. Prioriterade rekommendationer

### P0 – fixa innan allt annat (brutna grunder, ~1 dag)

1. **Reparera `POST /api/auctions` mot schemat** – `start_price` skickas nu, men
   `vehicle_id` (NOT NULL) saknar fortfarande → 500. Lägg till fordonsskapande
   (skapa `vehicles`-rad i samma transaktion som auktionen, eller förenkla schemat så
   att fälten ligger direkt på `auctions`) och spara `description`/`model`/`year`.
   Lägg till ett integrationstest som bekräftar 201 (de 3 hopparede testerna kan
   avmarkeras). *Detta är det enda riktigt brutna flödet i `dev`.*

   *(Ej-P0 längre: CI repareras i PR #37 via `secrets.MYSQL_CONNECTION_STRING` – kvarvarande
   osäkerhet kring delad test-DB finns under P2. `reset.sql` är inte längre föråldrad –
   se P3.)*

### P1 – kärnfunktioner enligt spec (~3–5 dagar)

2. **Slutför budreglerna D1/D5/D6/D7** (D2/D3/D4 är klara). D1: validera
   `amount > 0` i `BidRules` (400 istället för 500). D5/D7: minsta ökning per
   prisklass. D6: transaktion + radlås (`FOR UPDATE`-mönstret finns i `Cancel`).
3. **Fullfölj fordonsskapet (B1/B3/B5/B6/B7)**: B1/B5/B6 valideras redan men sparas
   inte – skapa fordonet (B1/B5/B6) i samma transaktion som auktionen. Lägg till
   kategori (B3) och minimistartpris per kategori (B7) i valideringen. Justera
   DB-CHECK för årgång till 1950–2026 enligt spec.
4. **Slutför auktionstatus (C1)** – C1/C3 är i stort klara (PR #34); C2 är
   härlett (⚠️, medveten avgränsning). Kvar: beräknat `status`-fält i
   listsvaret (C1).
5. **Kategorifilter i listningen** (E2): `category`-param + `JOIN vehicles`/
   `vehicle_categories` i `GetAll` + 400 vid okänd kategori.
6. **Polera README.md** – i stort korrekt efter PR #54; ta bort de dubblerade raderna
   (`reset.sql`, `POST …/bids`, "Databas och regler") och docker-compose-referensen
   (se 3.7).

### P2 – robusthet & kvalitet (~2–4 dagar)

7. **Lås in testmiljön**: byt de 34 integrationstesten till Testcontainers (eller
   kör dem bara när `E1_TEST_CONNECTION_STRING` är satt, annars `Skip` – idag
   *kastar de* istället). I CI: isolera test-DB:en (egen databas/schema per körning
   med städning) och flytta remote-koordinaterna `77.42.0.155:3366/user04` ur
   `TestDatabaseConnection.cs` till env-var/secret.
8. **Fyll i testluckorna**: enhetstester för `BidRules` (D1–D5), API-tester för
   E1–E4 och C1 (status i svar), registrera/login mot riktig DB.
9. **Säkerhet**: rate limit + lockout på login (t.ex. `AddRateLimiter`), dummy-hash
   för okänd e-post (timing), minsta lösenordslängd 8 enligt spec.
10. **Dokumentation**: skapa `docs/` (regler.md, utforskning.md, manualtest.md,
    ai-användning.md) eller ta bort referenserna; uppdatera CP-arkets
    regler/T-status mot koden.
11. **Migrationer**: införa ett enkelt versionshanterat schema (t.ex.
    `schema_migrations`-tabell + numrerade skript) – minst för att hålla lokal
    `simple_auctions` och remote `user04` i synk; lägg ett tydligt skydd kring
    `seed.sql`-TRUNCATE och `reset.sql`-DROP.
12. **Återupprätta deploy** (T23) om leverans kräver live-URL: lägg tillbaka
    CD-jobb i `ci.yml` och kör Dockerfile som icke-root (`USER app`).

### P3 – städning (~halvdag)

13. Radera 4 omiddade remote-grenar (`B2_auction_StartPrice`,
    `B3-Add-vehicle-category-pr`, `Rule13_IntegrationTests`, `test/remaining-rules`)
    + lokal gren; ta bort/ignorera otrackad `Documents/`-mapp; ta bort committat
    `.vscode/` och utöka `.gitignore`.
14. **Säkra `reset.sql`/`seed.sql`**: `DROP DATABASE`/`TRUNCATE` mot delade
    miljöer bör kräva explicit bekräftelse (flagga eller `--force`).
15. Förbättra Postman-samlingen: happy path för register→login→create→bid→cancel
    (med variabler `adminEmail`/`adminPassword` som redan finns i environment-filen);
    lägg in `status`/`startPrice`-fält när 2–5 är klara.
16. Refaktorisering: dela `StartApiAsync` till ett testhjälpmedel; `Add` i stället
    för `AddWithValue`; lägg till `.editorconfig`.

---

## 6. Arbetsuppgifter T1–T33 (status ur CP-arket, kodverifierad)

| T | Uppgift | Arkets status | Kodens verklighet (origin/dev @ 4c9720e) |
|---|---|---|---|
| T1 | Projektstruktur & `docs/regler.md` | ✅ Klar | ⚠️ Strukturer finns, men `docs/` **saknas** – leveransen kan inte verifieras |
| T2 | Utforskningsdokument | ✅ Klar | ⚠️ `docs/utforskning.md` saknas i repot |
| T3 | Användarregistrering | ✅ Klar | ✅ Stämmer (1–2, 5 delvis – se regel 3) |
| T4 | Inloggning/utloggning | ✅ Klar | ✅ Stämmer (6–9; timing-sekret, 3.5) |
| T5 | Grundläggande databas | ✅ Klar | ⚠️ Bytt till egendatabas `simple_auctions` (PR #38); `reset.sql` konsistent igen men förstörande; `Create`-skrivflödet brutet (3.1) |
| T6 | Auktionsskapning | ✅ Klar | ❌ Validerar B1/B2/B5/B6 men mot schemat 500 (saknad `vehicle_id`, 3.1); `description`/`model`/`year` sparas inte; B3/B7 saknas |
| T7 | Auktionslistning + regler | ✅ Klar | ⚠️ E1/E3/E4 klara, E2 delvis (kategori saknas); C1 i stort exponerad i detaljvy (PR #34), ingen status i listsvaret |
| T8 | Budflöde | ✅ Klar | ⚠️ 20–22 + D2/D3/D4 klara; D1/D5/D6/D7 saknas (3.4) |
| T9 | Auktionsavslutning/regelverifiering | ✅ Klar | ✅ 16–19 fungerar inkl. C3 (PR #34); C2 härlett via `ended` + `currentPrice = null` (⚠️ medveten avgränsning) |
| T10 | Avbrytning av auktion | 🔄 Pågående | ✅ F1/F2 fullt implementerade + 7 integrationstest – kan markeras klar |
| T11 | Postman-samling (20 requests) | 🔄 Pågående | ⚠️ 15 samlingar: CI-samlingen 8 utloggade negativvägar + 14 manuella (a1, f1/f2, rule-10..15, registration/login/create-auction/status/bid) |
| T12 | Newman i CI | 🔄 Pågående | ⚠️ CI reparerad i PR #37 (secrets); Newman täcker fortfarande inte happy path (3.2) |
| T13 | Admin-avbrytning | ✅ Klar | ✅ Stämmer |
| T14 | Integrationstester | 🔄 Pågående | ✅ 34 integrationstest (3 hopparede pga P0) + testad `TestDatabaseConnection`-hjälpare – kan markeras klar |
| T15 | Coverage-rapport/gräns | ❌ Ej | ❌ Saknas (ingen coverlet/coverly-konfiguration) |
| T16 | Docker | 🔄 Pågående | ⚠️ Dockerfile finns men orferad (ingen CD-jobb) |
| T17 | CI (build + test) | ❌ Ej | ⚠️ CI-filen finns med test + CodeQL och är reparerad i PR #37 (secret-baserad DB) – statusen "Ej" är felaktig |
| T18 | CodeQL | ✅ Klar | ✅ Stämmer (job `codeql` i `ci.yml`) |
| T19 | Säkerhetskontroll (hemligheter) | 🔄 Pågående | ✅ I stort klar – inga hemligheter i koden/config, CI via GitHub Secrets sedan PR #37 |
| T20 | Säkerhetsgranskning (OWASP) | ❌ Ej | ⚠️ Delvis gjord: parameteriserad SQL, hashning, cookie-flaggor; rate limiting/timing/policy saknas (3.5) |
| T21 | Manuell testplan | ❌ Ej | ⚠️ `docs/manualtest.md` refereras i arket men saknas |
| T22 | Mutationstester | ❌ Ej | ❌ Saknas |
| T23 | Deploy | ❌ Ej | ✅ Render-driftsättning dokumenterad (PR #54): `https://mai26-simple-auctions.onrender.com` + `deployed.postman_environment.json`. *Notera:* inget deploy-steg i `ci.yml` (Render-auto-deploy) |
| T24 | AI-dokumentation | ❌ Ej | ⚠️ `docs/ai-användning.md` saknas |
| T25 | AI-assisterad kodgenerering | ❌ Ej | ⚠️ Kan ej verifieras utan `docs/`; koden är i huvudsak handwritten-stil |
| T26 | Teststrategi | ❌ Ej | ⚠️ Strategi syns i praktiken (enhet/API/integration) men ej dokumenterad |
| T27 | Regressionstester | ❌ Ej | ⚠️ 198 testfall finns; E1–E4, D2–D4 och B1–B6 testade; D5/D6/D7/B7 avgränsade (3.6) |
| T28 | README | ❌ Ej | ✅ I stort korrekt efter PR #54 (Render, dependency review, seed, kända avvikelser); mindre dupliceringar kvar (3.7) |
| T29 | Git-flöde | 🔄 Pågående | ✅ PR-flöde fungerat (31+ mergar); 4 omiddade remote-grenar kvar |
| T30 | API-dokumentation (OpenAPI) | ❌ Ej | ❌ Saknas (ingen Swashbuckle/`MapOpenApi`-konfiguration) |
| T31 | Lasttest | ❌ Ej | ❌ Saknas |
| T32 | Säkerhetstest | ❌ Ej | ❌ Saknas |
| T33 | Kvalitetssäkrad kod | 🔄 Pågående | ⚠️ Bra grunder (CodeQL, regler i Rules-mappen); otestade ytor + 500:or (D1) |

**Sammanfattning ur arket: 7 ✅ / 5 🔄 / 21 ❌.** Kodverifieringen visar att
T10, T14, T17, T19, T20, T27 och T28 i praktiken ligger långt fram för sin
arkstatus – men att T1/T2/T5/T6/T7/T8/T9 "Klar"-märkningar inte håller mot koden.

---

## 7. Appendix

### 7.1 Metod

1. `git fetch origin` + granskning av `origin/dev` @ `4c9720e` (senaste merged
   koden, inklusive PR #34 *feature/c1-auction-status*, PR #35 *manuala Postman-samlingar
   (rule-10..15)*, PR #37 *CI utan MySQL-service*, PR #38 *DB-revert*, PR #40/#41
   *TestDatabaseConnection*, PR #53 *Postman registration/login/create-auction/status/bid*
   och PR #54 *README + Render-deploy + dependency review*) så att rapporten beskriver
   senaste stand.
2. All källkod lästes: `Program.cs`, alla 4 `Endpoints/*`, alla 3 repositories,
   `Rules/*`, `Models/*`, `DTOs/*`, `Database/*.sql`, `Dockerfile`,
   `simple-auctions-main/README.md`, `.github/workflows/ci.yml`, `.gitignore`,
   båda `.csproj`-filerna.
3. Testprojektet räknades och granskades: 13 filer, `dotnet test --list-tests` =
   141 testfall (103 enhet, 4 API, 34 integration; 3 integrationstester hopparede pga P0).
4. Varje av de 46 reglarna i CP-arket mappades till konkret kod (fil/rad) och
   markerades ✅/⚠️/❌ utifrån vad koden faktiskt gör – inte vad arket eller
   README:et påstår.
5. Postman-samlingar och -miljöer granskades (15 samlingar: 1 CI + 14 manuella;
   miljöer `local`, `ci`, `deployed`).
6. Git-historiken granskades (31+ mergar, 4 omiddade remote-grenar, 1 lokal gren).

### 7.2 Källor (filer i repot vid `4c9720e`)

| Område | Fil |
|---|---|
| Programstart/DI | `simple-auctions-main/Program.cs` |
| Endpoints | `Endpoints/{User,Auth,Auction,Bid}Endpoints.cs` |
| Dataaccess | `Repositories/{User,Auction,Bid}Repository.cs` |
| Regler | `Rules/{Auction,Bid}Rules.cs` |
| Modeller/DTO | `Models/{Auction,Bid,User,UserResponse}.cs`, `DTOs/{CreateAuctionDto,BidDto}.cs` |
| Databas | `Database/{script,seed,reset}.sql` |
| Test | `simple-auctions-main.Tests/` (13 filer, `Unit/` + `Integration/` + `TestDatabaseConnection.cs`) |
| CI/Deploy | `.github/workflows/ci.yml`, `Dockerfile` |
| Dokument | `README.md`, `postman/*` |
| Kravspecifikation | CP-arket (Regler + Arbetsuppgifter) – 46 reglrader, T1–T33 |

### 7.3 Avgränsningar & osäkerheter

- **CP-arket** var i Excel-format och lästes via avkodning; regeltexter är
  kortade i avsnitt 4. Där arket och koden skiljer sig (t.ex. B4) är **koden**
  utgående, men arkets formuleringar kan vara nyanserat olika.
- **Lokalt MySQL testades inte live** – integrationstestens beteende
  (`simple_auctions` på :3307) bedöms utifrån testkoden, inte en körning.
- **CI granskades statiskt, inte via körda rapporter** – slutsatsen att CI är
  reparerad men osäker vilar på `ci.yml` + `ci-schema.sql` +
  `TestDatabaseConnection.cs` (secrets, delad `user04`-DB, remote-koordinater
  hardkodade); en faktisk GitHub Actions-rapport för `dev` lästes ej.
- Reglerna 10–22 i arket saknar en explicit bokstavsgen i kolumnen; de
  tolkades som fortgående numrering (Auktionsregler/Budregler) och numrerades
   10–22 här.
- Status "P0–P3" och tidsuppskattningarna i avsnitt 5 är bedömningar, inte
  krav.

### 7.4 Nyckeltal

| Mått | Värde |
|---|---|
| Totala koderader (main + tests, .cs) | ~1 800 (607 + 1 208) |
| Testfall | 141 (103 enhet / 4 API / 34 integration, varav 3 hopparede) |
| Regler i spec | 46 (31 ✅ / 1 ⚠️ / 14 ❌) |
| Arbetsuppgifter | 33 (7 ✅ / 5 🔄 / 21 ❌) |
| Endpoints | 14 (3 auth/user, 8 auction, 2 bid, 1 bid-list) |
| DB-tabeller (skola) | 5 (users, vehicle_categories, vehicles, auctions, bids) |
| CI-steg (validate-job) | 13 + CodeQL-job + dependency-review-workflow |
| Postman-requests | 15 samlingar (1 CI + 14 manuella) |
| Omiddade remote-grenar | flera (ej exakt räknat) |

*Rapporten är en punktbeskrivning vid `origin/dev` @ `4c9720e`; åtgärdas de
ovanstående punkterna bör varje fix åtföljas av uppdaterade tester och en körning
av CI.*

---

### 7.5 Statusnotering

Rapporten är genomgranskad och konsistent med `origin/dev` @ `4c9720e`. Alla
PR-referenser, testantal (141 testfall = 103 enhet + 4 API + 34 integration, varav
3 hopparede pga P0), Postman-siffror (15 samlingar: 1 CI + 14 manuella), regelstatus
(31 ✅ / 1 ⚠️ / 14 ❌) samt nyckeltalen (13 CI-steg + CodeQL + dependency-review,
Render-deploy) är verifierade mot källkoden. PR-mappningen stämmer: #34 = C1/C3-status,
#35 = Postman rule-10..15, #37 = CI, #38 = DB-revert, #40/#41 = `TestDatabaseConnection`,
#53 = Postman registration/login/create-auction/status/bid, #54 = README + Render-deploy
+ dependency review.
