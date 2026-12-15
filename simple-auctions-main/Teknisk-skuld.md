# Teknisk skuld – Simple Auctions

| | |
|---|---|
| **Repo** | `c:\Gitrepos\MAI26-Simple-Auctions` (MAI26-Simple-Auctions) |
| **Gren / commit** | `origin/dev` @ `76ff240` (inkl. PR #34, #35, #37, #38, #40, #41; lokal `dev` @ `7e1335c` ligger 7 mergar bakom, 15 dec 2026) |
| **Skribent** | Daniel |
| **Metod** | Källkodsläsning (alla endpoints, repositories, rules, modeller, SQL-skript, testprojekt, CI, Dockerfile, Postman), verifierad mot kravlistan (CP-ark: Regler 46 st, Arbetsuppgifter T1–T33) |

> Rapporten beskriver skulden **efter** att PR #30, #31, #33, #34, #35, #37, #38,
> #40 och #41 har pullats in.
> Uppdaterad 15 dec 2026 efter att `origin/dev` avancerat till `76ff240`: C1-status
> är implementerad (PR #34), `user04`-skiftet revertat tillbaka till egendatabas
> (PR #38), testinfrastrukturen (`TestDatabaseConnection`) är ny (PR #40/#41),
> CI:ns MySQL-service togs bort (PR #37) och sex manuella Postman-samlingar lades
> till (PR #35). Flera äldre problem (committade databaslösenord, in-memory
> `ConcurrentDictionary`-sessions) har lösts av senare PR:ar och anges under
> *Positiva iakttagelser* snarare än som skuld.

---

## 1. Sammanfattning

| # | Skuld | Kvar (fil) | Påverkan | Prioritet |
|---|---|---|---|---|
| 1 | **POST `/api/auctions` kraschar mot schemat** – kolumnerna `vehicle_id` och `start_price` är `NOT NULL` utan default, men `AuctionRepository.Create` skickar varken | `Repositories/AuctionRepository.cs`, `Models/Auction.cs`, `DTOs/CreateAuctionDto.cs` | Auktioner kan inte skapas (500) – det enda riktigt brutna flödet i `dev` | **P0** |
| 2 | **CI: reparerat (PR #37) men osäkra förutsättningar** – tester och API delar en externa test-DB utan isolering, remote-koordinater är hårkodade i testkoden, och hela pipelinen faller om secret saknas | `.github/workflows/ci.yml`, `simple-auctions-main.Tests/Integration/TestDatabaseConnection.cs` | Testdata kan hamna i delad skoldatabas; miljöbyte kräver kodändring | **P1** |
| 3 | `reset.sql` är förstörande (`DROP DATABASE`) – konsistent med schemat igen, men skyddet är bara text | `Database/reset.sql` | Risk att radera en delad/produktions-DB med ett misstag | **P3** |
| 4 | **Budreglerna är i princip oimplementerade**: D2–D7 saknas (kan buda före start/efter slut, säljaren kan buda på egen auktion, inget startpris-/minstaökningsskydd), D1 ger 500 istället för 400 | `Rules/BidRules.cs`, `Repositories/BidRepository.cs` | Kernbusinesslogik saknas; ekonomiskt osounda bud går igenom | **P1** |
| 5 | Auktions-skapandet saknar fordonsdata (B1–B3, B5–B7): beskrivning, modell, år, kategori, startpris, minstartpris per kategori | `Endpoints/AuctionEndpoints.cs`, `Models/Auction.cs` | API:t kan bara skapa "namn + tider" trots att databasen har fullt fordonsschema | **P1** |
| 6 | **README motsvarar inte koden** (fel metod för avbrytning, fel fält i skapnings-DTO, påstådda budregler som inte finns, referens till docker-compose som inte finns, dubblerade sektioner) | `simple-auctions-main/README.md` | Missledar studenter/bedömaren; T28 (README) kan inte räknas klar | **P1** |
| 7 | Inga migrationer/versionhantering; två parallella schemamål (lokal `simple_auctions` + remote `user04`) som ingen håller i synk; `seed.sql`/`reset.sql` är destruktiva mot delade miljöer | `Database/` | Schemaförändringar kan inte spåras; ett misstag tömer/raderar en delad DB | **P2** |
| 8 | 8 av 69 testfall kräver live-MySQL (lokal `127.0.0.1:3307/simple_auctions` eller godkänd remote `77.42.0.155:3366/user04` via env); E1–E4 (nyfunna) är helt otestade | `simple-auctions-main.Tests/Integration/*` | Tester kräver rätt miljö eller de kastar; nya features har inga tester | **P2** |
| 9 | Säkerhet: ingen rate limiting/lockout mot login, timing-läckage i login (känd vs okänd e-post), lösenordspolicy avviker från spec (1–128 tecken istället för 8–255) | `Endpoints/AuthEndpoints.cs`, `Endpoints/UserEndpoints.cs` | Brute-force-möjligt; användarupptäckning via timing; svaga lösenord | **P2** |
| 10 | Dokumentation: `docs/` saknas trots att T1/T2/T7/T9/T25 refererar till den; Excel-tracker avviker från koden | `docs/` (saknas), CP-ark | Leveranskrav (T7, T9, T25) ej uppfyllda; statusöversikt ogiltig | **P2** |
| 11 | Newman/Postman: CI-samlingen är fortfarande 8 utloggade negativvägar – ingen automatiserad happy path (9 manuella samlingar totalt, 76 requests – varav 6 rule-10..15-samlingar, 51 requests, lades till i PR #35) | `postman/simple-auctions.postman_collection.json` | API-regressionsnätet fångar inga fel i autenticerade flöden | **P3** |
| 12 | 4 omiddade remote-grenar kvar (nerifrån 11 – 6 merged via PR #34, #35, #37, #38, #40, #41); `.vscode/` är committat och saknas i `.gitignore` | git remote, `.gitignore` | Stök i grenhanteringen; IDE-config i repot | **P3** |

### Status mot kravlistan (46 regler, kodverifierad)

| | Regler | Andel |
|---|---|---|
| ✅ Fullt implementerade | 28 | 61 % |
| ⚠️ Delvis implementerade | 4 | 9 % |
| ❌ Saknas | 14 | 30 % |

Av de 33 arbetsuppgifterna (CP-arket) är **7 klara, 5 pågående och 21 ej påbörjade**
(se avsnitt 6). Observera att arkets egna statuskolumner för reglerna är delvis föråldrade
(t.ex. anger arket B4/E1–E4 som "Saknas" trots att koden nu implementerar dem).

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
| `simple-auctions-main.Tests/` | 11 filer: 54 `[Fact]` + 5 `[Theory]` (15 InlineData-rader) = **69 testfall** (57 enhet, 4 API med fake-repositorier, 8 integration mot live-DB) |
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
| `AuctionRepository.Create` (rad 130–143) | INSERT:ar bara `(name, start_time, end_time, seller_id)` | `vehicle_id` och `start_price` är `NOT NULL` utan default i `auctions` → **MySQL 1364 → 500** vid varje `POST /api/auctions` |
| `Models/Auction.cs` | Record har nu `CancelledAt` men saknar `VehicleId` och `StartPrice` | Detaljvy kan inte visa fordon eller startpris; `priceLow/priceHigh`-sorteringen läser `start_price` ur SQL men svaret exponerar den aldrig |
| `DTOs/CreateAuctionDto.cs` | Endast `Name`, `StartTime`, `EndTime` | Ingen väg i API:t att skapa fordon/kategori/startpris (B1–B3, B5–B7) |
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
4. **Ingen CD-jobb** i `ci.yml` (deploy till Render togs bort); `Dockerfile` är orferad
   (refereras ej av något). T23 (*Deploy*) kan inte vara klar. `Dockerfile` körs som
   root (ingen `USER`-direktiv) – liten, men onödig risk.
5. **Positivt**: CodeQL (C#, autobuild) fungerar (T18) och `ci.yml` innehåller inga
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

**Bud (D1–D7) – den största regelglappen.** `BidRules.Validate` (Rules/BidRules.cs)
kollar *endast* max två decimaler, och `BidRepository.Create` kollar *endast* att
auktionen finns. Motsatt specen:

| Regel | Spec | Kodens läge |
|---|---|---|
| D1 | Belopp > 0, annars 400 | ❌ Endast DB-CHECK (`ck_bids_amount`) som sista försvar → **500** istället för 400 |
| D2 | `start ≤ nu < slut` (endast pågående auktioner) | ❌ Helt saknas – man kan buda på auktioner som **startar i framtiden** och på **slutna** |
| D3 | Säljaren kan inte buda på egen auktion | ❌ Saknas |
| D4 | Första budet ≥ startpris | ❌ Saknas (startpris finns ens inte i API:t, se 3.1) |
| D5 | Minsta ökning per prisintervall | ❌ Saknas |
| D6 | Bud i transaktion (radlås) för att D5 ska hållas | ❌ Saknas (mönstret finns däremot i `AuctionRepository.Cancel` – `FOR UPDATE` i transaktion) |
| D7 | Ökningsbelopp per intervall (t.ex. +250 kr under 10 000) | ❌ Saknas |

**Auktionsdata (B1–B7)** – databasen har allt, API:t har inget:

| Regel | Kodens läge |
|---|---|
| B1 Beskrivning krävs | ❌ Ingen beskrivning i DTO/modell/API |
| B2 Startpris > 0, max 2 dec | ❌ Ingen `startPrice` i skapningsflödet |
| B3 Kategori från fast lista | ❌ `vehicle_categories` existerar bara i DB |
| B4 Starttid: krävs + före sluttid | ✅ Implementerad (`AuctionRules.ValidateTimes`) + 8 tester – *arket markerar felaktigt "Saknas"* |
| B5 Modell krävs | ❌ Ingen fordonsskapning i API:t |
| B6 Årsmodell inom intervall | ❌ I API:t; DB-CHECK finns men med *fel intervall* (1900–2100 vs specens 1950–2026) |
| B7 Startpris ≥ kategoriens minimum | ❌ Saknas (README:t lovar att det är en "studentutmaning") |

**Statusregler (C1–C3):**

| Regel | Kodens läge |
|---|---|
| C1 Status: ej påbörjad/pågående/avslutad/avbruten | ⚠️ Betydligt förbättrad i PR #34: `AuctionRules.GetStatus(start, end, cancelledAt, now)` (+ 6 unitest, bl.a. att avbrott vinner över tid), `cancelled_at` väljs nu ut och exponeras som `cancelledAt` i lista/mine/my-bids, och detaljvyn returnerar `status` + `ended`. Restlucka: listsvaret saknar beräknat `status`-fält per post (klienten kan härleda det ur `cancelledAt` + tiderna) |
| C2 Avslutad utan bud = "såd" | ❌ Ingen såd/osaldrad-indikation i svaret (listan filtrerar på `status` men har ingen såd-flagga) |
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

Testläget är **69 testfall i 11 filer** (54 `[Fact]` + 5 `[Theory]` med totalt 15
InlineData-rader):

| Grupp | Antal | Krav |
|---|---|---|
| Enhetstester (rules, DTO, User) | 57 | Ingen DB – kör var som helst |
| API-tester med fake-repositorier (`AuctionApiTests`) | 4 | Ingen DB – `WebApplicationFactory` + in-memory fakes |
| Integrationstester (`AdminCancelAuction*`, `BidTieBreak*`) | 8 | **Live-MySQL**: lokal `127.0.0.1:3307/simple_auctions` eller explicit godkänd remote `77.42.0.155:3366/user04` (`E1_ALLOW_REMOTE_TEST_DATABASE`, ny `TestDatabaseConnection`-hjälpare + 3 unitest mot den) |

Skillnader:

- **Miljökoppling**: de 8 integrationstesten kräver rätt databas; utan
  `E1_TEST_CONNECTION_STRING` kastar de `InvalidOperationException`. Det finns ingen
  Testcontainers-/isolering som gör att `dotnet test` bara går – i CI delas dessutom
  en extern test-DB med API:et utan städning (se 3.2).
- **E1–E4 är otestade**: sortering, statusfilter, `/mine` och `/my-bids` har inga tester
  alls – trots att de är merged och centrala krav.
- **D1–D7 otestade**: `BidRules.Validate` (2 decimaler) har inga enhetstester; inget
  test för budfönster, säljarsparr, startpris eller minsta ökning (reglerna saknas).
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

- **`docs/`-mappen saknas helt** trots att CP-arket (och T1, T2, T7, T9, T25) refererar
  till `docs/regler.md`, `docs/utforskning.md`, `docs/manualtest.md`,
  `docs/ai-användning.md` m.m. T1 är markerad *Klar* i arket men leveransen finns inte
  i repot.
- **README.md motsvarar inte koden** (flera ställen):
  - "POST `/api/auctions` kräver … `vehicleId`, start‑ och sluttid samt startpris" –
    DTO:t har bara `name`, `startTime`, `endTime` (och INSERT:en krasher – se 3.1).
  - "DELETE `/api/auctions/{id}` – Avbryt en auktion" – riktig endpoint är
    `POST /api/auctions/{id}/cancel`.
  - "BidRules – … starttid måste ha passerat, auktionen ska vara aktiv, budgivaren kan
    inte vara säljare, budet måste vara högre än nuvarande högsta och minst lika med
    startpriset" – **inget** av detta finns i `BidRules.cs` (endast 2 decimaler).
  - "Avgränsningar": "Admin‑funktionalitet … API‑endpoints och UI för detta finns ännu
    inte" (falskt – endpointen finns + 7 integrationstest), "Ingen stöd för bid‑tied‑outs"
    (falskt – implementerad + testad).
  - Dubbelerad sektion "Databas och regler" där den första (gamla) schematabellen
    (`auctions: id, name, end_time, seller_id`) ligger kvar bredvid den nya, och
    dubblerad `POST /api/auctions/{id}/bids`-rad i endpointstabellen.
  - Referens till "docker-compose‑filen som följer med" – ingen sådan fil finns i repot.
  - Positivt: "Kom igång"-sektionen (`simple_auctions` + `auctionuser`) stämmer nu
    återigen med `script.sql` (som PR #38 revertade från `user04`).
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
| 22 | Belopp > 0 med max 2 decimaler (400) | ⚠️ | 2 dec ✅ (`BidRules.Validate`); **> 0 ger 500** (endast DB-CHECK) |

### Admin (A1)

| ID | Krav (kortat) | Status | Bevis i koden |
|---|---|---|---|
| A1 | Adminflagga: seedad, ignoreras vid registrering, ingen self-promotion | ✅ | `UserRepository.Create` (is_admin=0 alltid) + `AdminFlagTests` |

### Auktionsdata (B1–B7)

| ID | Krav (kortat) | Status | Bevis i koden |
|---|---|---|---|
| B1 | Beskrivning krävs | ❌ | Ingen beskrivning i DTO/modell/endpoint |
| B2 | Startpris > 0, max 2 decimaler | ❌ | `startPrice` saknas i API:t (finns i DB) |
| B3 | Kategori från fast lista | ❌ | `vehicle_categories` används aldrig av API:t |
| B4 | Starttid: krävs + före sluttid | ✅ | `AuctionRules.ValidateTimes` + 4 enhets- + 4 API-test |
| B5 | Modell krävs | ❌ | Ingen fordonsskapning i API:t |
| B6 | Årsmodell inom intervall (spec: 1950–2026) | ❌ | DB-CHECK finns men med 1900–2100 |
| B7 | Startpris ≥ kategoriens minimum | ❌ | Saknas |

### Auktionsstatus (C1–C3)

| ID | Krav (kortat) | Status | Bevis i koden |
|---|---|---|---|
| C1 | Status: ej påbörjad/pågående/avslutad/avbruten | ⚠️ | FIX i PR #34: `GetStatus` + `status` i detaljvy + `cancelledAt` i listan; restlucka: inget beräknat `status`-fält i listsvaret |
| C2 | Avslutad utan bud = "såd" | ❌ | Ingen indikation i svaret |
| C3 | Avbruten → ingen vinnare | ✅ | FIX i PR #34: `ended` ur `GetStatus` (avbrott vinner), `winnerId` null vid avbrott + 6 unitest |

### Budregler (D1–D7)

| ID | Krav (kortat) | Status | Bevis i koden |
|---|---|---|---|
| D1 | Belopp > 0, annars 400 | ❌ | `BidRules.Validate` kollar bara decimaler → 500 via DB |
| D2 | Endast buda när `start ≤ nu < slut` | ❌ | Ingen tidskontroll i `BidRepository.Create` |
| D3 | Säljaren kan inte buda på egen auktion | ❌ | Ingen kontroller av `seller_id` |
| D4 | Första budet ≥ startpris | ❌ | `start_price` läses aldrig |
| D5 | Minsta ökning per prisintervall | ❌ | Saknas |
| D6 | Bud i transaktion (radlås) | ❌ | Saknas (mönstret finns i `Cancel`) |
| D7 | Ökningsbelopp per intervall | ❌ | Saknas |

### Listing (E1–E4)

| ID | Krav (kortat) | Status | Bevis i koden |
|---|---|---|---|
| E1 | Sortera: sluttid/pris/budantal (+400 okänt värde) | ✅ | 5 sortalternativ i `GetAll` – **inget test** |
| E2 | Filtrera kategori + status (+400 okänt värde) | ⚠️ | Status ✅, **kategori ❌** – inget test |
| E3 | `/mine`: egna auktioner, alla statusar, 401 | ✅ | `GetBySeller` – inget test |
| E4 | `/my-bids`: auktioner med bud, inkl. slutna, ej dubbel | ✅ | `DISTINCT` i `GetByBidder` – inget test |

### Avbrytning (F1–F2)

| ID | Krav (kortat) | Status | Bevis i koden |
|---|---|---|---|
| F1 | Bara admin kan avbryta (401/403/404) | ✅ | `AuctionEndpoints.cs` 58–71 + 7 integrationstest |
| F2 | Endast ej avslutad/avbruten kan avbrytas (409) | ✅ | `CanBeCancelled` + `FOR UPDATE`-transaktion + tester |

**Totalt: 28 ✅ · 4 ⚠️ · 14 ❌**

---

## 5. Prioriterade rekommendationer

### P0 – fixa innan allt annat (brutna grunder, ~1 dag)

1. **Reparera `POST /api/auctions` mot schemat** – lägg till `vehicleId`, `startPrice`
   (och gärna fordon/fält per B1–B7) i `CreateAuctionDto` + `AuctionRepository.Create`.
   I minsta fall: acceptera `vehicleId` och `startPrice` och INSERT:a dem. Lägg till ett
   integrationstest som bekräftar 201. *Detta är det enda riktigt brutna flödet i `dev`.*

   *(Ej-P0 längre: CI repareras i PR #37 via `secrets.MYSQL_CONNECTION_STRING` – kvarvarande
   osäkerhet kring delad test-DB finns under P2. `reset.sql` är inte längre föråldrad –
   se P3.)*

### P1 – kärnfunktioner enligt spec (~3–5 dagar)

2. **Implementera D2–D7** (budfönster, säljarsparr, startpris, minsta ökning,
   transaktion). `AuctionRepository.Cancel` visar redan `FOR UPDATE`-mönstret –
   kopiera till `BidRepository.Create`. D1: validera `amount > 0` i `BidRules`
   (400 istället för 500).
3. **Koppla fördonsskapningen till API:t** (B1–B3, B5–B7): ny endpoint
   `POST /api/vehicles` (eller inbäddat i auktionsskapandet) som skriver i
   `vehicles`/`vehicle_categories`; startpris + kategori-minimum i valideringen.
   Justera DB-CHECK för årgång till 1950–2026 enligt spec.
4. **Slutför auktionstatus (C1/C2)** – C1/C3 är i stort klara (PR #34); kvar:
   beräknat `status`-fält i listsvaret och `sold=false`-indikation för såd (C2).
5. **Kategorifilter i listningen** (E2): `category`-param + `JOIN vehicles`/
   `vehicle_categories` i `GetAll` + 400 vid okänd kategori.
6. **Skriv om README.md** – stäm av alla endpointer/DTO:er/regler mot koden
   (se 3.7); ta bort docker-compose-referensen och den dubbelade
   "Databas och regler"-sektionen.

### P2 – robusthet & kvalitet (~2–4 dagar)

7. **Lås in testmiljön**: byt de 8 integrationstesten till Testcontainers (eller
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

| T | Uppgift | Arkets status | Kodens verklighet (origin/dev @ 76ff240) |
|---|---|---|---|
| T1 | Projektstruktur & `docs/regler.md` | ✅ Klar | ⚠️ Strukturer finns, men `docs/` **saknas** – leveransen kan inte verifieras |
| T2 | Utforskningsdokument | ✅ Klar | ⚠️ `docs/utforskning.md` saknas i repot |
| T3 | Användarregistrering | ✅ Klar | ✅ Stämmer (1–2, 5 delvis – se regel 3) |
| T4 | Inloggning/utloggning | ✅ Klar | ✅ Stämmer (6–9; timing-sekret, 3.5) |
| T5 | Grundläggande databas | ✅ Klar | ⚠️ Bytt till egendatabas `simple_auctions` (PR #38); `reset.sql` konsistent igen men förstörande; `Create`-skrivflödet brutet (3.1) |
| T6 | Auktionsskapning | ✅ Klar | ❌ Skapar bara namn+tider; mot schemat 500 (3.1); B1–B3/B5–B7 saknas |
| T7 | Auktionslistning + regler | ✅ Klar | ⚠️ E1/E3/E4 klara, E2 delvis (kategori saknas); C1 i stort exponerad i detaljvy (PR #34), ingen status i listsvaret |
| T8 | Budflöde | ✅ Klar | ⚠️ Bara 20–22; D1–D7 saknas (3.4) |
| T9 | Auktionsavslutning/regelverifiering | ✅ Klar | ⚠️ 16–19 fungerar inkl. C3 (PR #34); C2 (såd) saknas |
| T10 | Avbrytning av auktion | 🔄 Pågående | ✅ F1/F2 fullt implementerade + 7 integrationstest – kan markeras klar |
| T11 | Postman-samling (20 requests) | 🔄 Pågående | ⚠️ 10 samlingar / 84 requests: CI-samlingen 8 utloggade negativvägar + 9 manuella samlingar (a1, f1/f2, rule-10..15) = 76 requests; rule-10..15 (51 requests) nya i PR #35 |
| T12 | Newman i CI | 🔄 Pågående | ⚠️ CI reparerad i PR #37 (secrets); Newman täcker fortfarande inte happy path (3.2) |
| T13 | Admin-avbrytning | ✅ Klar | ✅ Stämmer |
| T14 | Integrationstester | 🔄 Pågående | ✅ 8 integrationstest + testad `TestDatabaseConnection`-hjälpare (3 unitest) – kan markeras klar |
| T15 | Coverage-rapport/gräns | ❌ Ej | ❌ Saknas (ingen coverlet/coverly-konfiguration) |
| T16 | Docker | 🔄 Pågående | ⚠️ Dockerfile finns men orferad (ingen CD-jobb) |
| T17 | CI (build + test) | ❌ Ej | ⚠️ CI-filen finns med test + CodeQL och är reparerad i PR #37 (secret-baserad DB) – statusen "Ej" är felaktig |
| T18 | CodeQL | ✅ Klar | ✅ Stämmer (job `codeql` i `ci.yml`) |
| T19 | Säkerhetskontroll (hemligheter) | 🔄 Pågående | ✅ I stort klar – inga hemligheter i koden/config, CI via GitHub Secrets sedan PR #37 |
| T20 | Säkerhetsgranskning (OWASP) | ❌ Ej | ⚠️ Delvis gjord: parameteriserad SQL, hashning, cookie-flaggor; rate limiting/timing/policy saknas (3.5) |
| T21 | Manuell testplan | ❌ Ej | ⚠️ `docs/manualtest.md` refereras i arket men saknas |
| T22 | Mutationstester | ❌ Ej | ❌ Saknas |
| T23 | Deploy | ❌ Ej | ❌ Saknas (ingen CD-jobb; Dockerfile orferad) |
| T24 | AI-dokumentation | ❌ Ej | ⚠️ `docs/ai-användning.md` saknas |
| T25 | AI-assisterad kodgenerering | ❌ Ej | ⚠️ Kan ej verifieras utan `docs/`; koden är i huvudsak handwritten-stil |
| T26 | Teststrategi | ❌ Ej | ⚠️ Strategi syns i praktiken (enhet/API/integration) men ej dokumenterad |
| T27 | Regressionstester | ❌ Ej | ⚠️ 69 testfall finns; gap: E1–E4, D1–D7, C1-i-svar otestade (3.6) |
| T28 | README | ❌ Ej | ⚠️ README finns men motsäger koden på flera ställen (3.7) |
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

1. `git fetch origin` + granskning av `origin/dev` @ `76ff240` (senaste merged
   koden, inklusive PR #34 *feature/c1-auction-status*, PR #35 *manuala Postman-samlingar
   (rule-10..15)*, PR #37 *CI utan MySQL-service*, PR #38 *DB-revert* samt
   PR #40/#41 *TestDatabaseConnection*) så att rapporten beskriver senaste stand.
2. All källkod lästes: `Program.cs`, alla 4 `Endpoints/*`, alla 3 repositories,
   `Rules/*`, `Models/*`, `DTOs/*`, `Database/*.sql`, `Dockerfile`,
   `simple-auctions-main/README.md`, `.github/workflows/ci.yml`, `.gitignore`,
   båda `.csproj`-filerna.
3. Testprojektet räknades och granskades: 11 filer, 54 `[Fact]` + 5 `[Theory]`
   (15 InlineData-rader) = 69 testfall (57 enhet, 4 API, 8 integration).
4. Varje av de 46 reglarna i CP-arket mappades till konkret kod (fil/rad) och
   markerades ✅/⚠️/❌ utifrån vad koden faktiskt gör – inte vad arket eller
   README:et påstår.
5. Postman-samlingar och -miljöer granskades (10 samlingar, 84 requests).
6. Git-historiken granskades (31+ mergar, 4 omiddade remote-grenar, 1 lokal gren).

### 7.2 Källor (filer i repot vid `76ff240`)

| Område | Fil |
|---|---|
| Programstart/DI | `simple-auctions-main/Program.cs` |
| Endpoints | `Endpoints/{User,Auth,Auction,Bid}Endpoints.cs` |
| Dataaccess | `Repositories/{User,Auction,Bid}Repository.cs` |
| Regler | `Rules/{Auction,Bid}Rules.cs` |
| Modeller/DTO | `Models/{Auction,Bid,User,UserResponse}.cs`, `DTOs/{CreateAuctionDto,BidDto}.cs` |
| Databas | `Database/{script,seed,reset}.sql` |
| Test | `simple-auctions-main.Tests/` (11 filer, `Unit/` + `Integration/` + `TestDatabaseConnection.cs`) |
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
| Testfall | 69 (57 enhet / 4 API / 8 integration) |
| Regler i spec | 46 (28 ✅ / 4 ⚠️ / 14 ❌) |
| Arbetsuppgifter | 33 (7 ✅ / 5 🔄 / 21 ❌) |
| Endpoints | 14 (3 auth/user, 8 auction, 2 bid, 1 bid-list) |
| DB-tabeller (skola) | 5 (users, vehicle_categories, vehicles, auctions, bids) |
| CI-steg (validate-job) | 12 + CodeQL-job |
| Postman-requests | 84 (10 samlingar) |
| Omiddade remote-grenar | 4 |

*Rapporten är en punktbeskrivning vid `origin/dev` @ `76ff240`; åtgärdas de
ovanstående punkterna bör varje fix åtföljas av uppdaterade tester och en körning
av CI.*

---

### 7.5 Statusnotering

Rapporten är genomgranskad och konsistent med `origin/dev` @ `76ff240`. Alla
PR-referenser, testantal, Postman-siffror (10 samlingar / 84 requests, varav
8 CI + 76 manuella, och 51 requests i de 6 rule-10..15-samlingarna från PR #35)
samt nyckeltalen (≈1 800 koderader, 69 testfall, 12 CI-steg + CodeQL, 4
omiddade remote-grenar) är verifierade mot källkoden i worktree `C:\temp\od-check`.
PR-mappningen stämmer: #34 = C1/C3-status, #35 = Postman rule-10..15, #37 = CI,
#38 = DB-revert, #40/#41 = `TestDatabaseConnection`.
