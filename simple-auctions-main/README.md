# Simple Auctions

Kursprojekt för *Test, integration, leverans* — ett API för en engelsk
(stigande) auktion på fordon: bilar, yrkesfordon, sportbilar och personbilar. Användare
registrerar sig, loggar in, auktionerar ut fordon, lägger bud och admin kan
avbryta auktioner.

**Stack:** C#/.NET 10 (Minimal API), MySQL 8 (MySqlConnector, parameteriserad
SQL), sessionsbaserad inloggning (PBKDF2), xUnit, GitHub Actions (tester +
CodeQL + dependency review), Docker → Render.

**Repo-innehåll:**

| Sökväg | Innehåll |
|---|---|
| `simple-auctions-main/` | API:t (denna README) |
| `simple-auctions-main.Tests/` | Enhets-, integrations- och API-tester |
| `postman/` | Postman-samlingar och -miljöer (manuella och för CI) |
| `docs/` | Regler, testplan, testmanus, säkerhet, AI/paritet, arbetsfördelning |
| `.github/workflows/` | `ci.yml` och `dependency-review.yml` |

## Krav

- .NET 10 SDK
- MySQL 8.0.16 eller nyare
- `Database/script.sql` körs med ett konto som har privilegiet CREATE USER (t.ex. root)

## Kom igång

Alla kommandon i avsnittet körs i mappen `simple-auctions-main/`.

1. Klonar repot.
2. Skapa databasen, tabellerna, fordonskategorierna och databaskontona:

   ```
   mysql -u root -p < Database/script.sql
   ```

   Skriptet är **idempotent och icke-destruktiv** (säkert att köra om;
   befintlig data bevaras). Det skapar databasen `simple_auctions` (5
   tabeller), 4 fordonskategorier samt två databaskonton:

   - `auctionadmin` – underhåll (schema, index, seed-data). Platshållarlösenord: `BytMigAdmin1!`
   - `auctionuser` – API:ets konto med minsta privilegier (endast SELECT/INSERT/UPDATE/DELETE). Platshållarlösenord: `BytMigApp1!`

   **Byt platshållarlösenorden innan användning utöver lokalt testande:**

   ```
   ALTER USER 'auctionuser'@'localhost' IDENTIFIED BY '<nytt-losenord>';
   ALTER USER 'auctionuser'@'%' IDENTIFIED BY '<nytt-losenord>';
   ```

   På en befintlig databas, kör i stället B3-migrationen med databasen
   vald i MySQL-klienten innan den nya API-versionen startas:

   ```
   mysql -u <anvandare> -p <databas> < Database/migrations/20261205_b3_personbil_category.sql
   ```

   `script.sql` uppdaterar inte befintliga tabellers kolumner. Migrationen
   bevarar befintliga minimipriser, även ett eventuellt pris för personbil.

3. (Valfritt) Ladda känd testdata – se avsnittet *Testdata (seed)*:

   ```
   mysql -u auctionadmin -p < Database/seed.sql
   ```

4. Spara connection string (med `auctionuser`-kontot). Checka aldrig in
   connection strings eller lösenord i repot:

   ```
   dotnet user-secrets set "ConnectionStrings:AuctionDatabase" "Server=localhost;Port=3306;Database=simple_auctions;User ID=auctionuser;Password=<eget-lösenord>"
   ```

   Alternativt via miljövariabeln `ConnectionStrings__AuctionDatabase`.

5. Starta API:et:

   ```
   dotnet run
   ```

   API:et lyssnar på **http://localhost:5000** (hälsokoll: `GET /`).

   För att **återställa databasen helt** körs `Database/reset.sql` (raderar
   all data – endast för testning) och sedan `script.sql` (+ `seed.sql`)
   på nytt.

## Testdata (seed)

`Database/seed.sql` skapar känd, reproducerbar testdata för manuell och
automatiserad testning. Skriptet är idempotent – datan ersätts vid
omkörning.

**Användare (alla med lösenordet `TestSecret1!`):**

- `admin@example.test` (id 1) – admin (`is_admin = 1`)
- `seller.anna@example.test` (id 2), `seller.bjorn@example.test` (id 3) – säljare
- `buyer.carl@example.test` (id 4), `buyer.diana@example.test` (id 5), `buyer.erik@example.test` (id 6) – budgivare

**Fordon:** 8 (ett per auktion). **Auktioner:** 8, som täcker hela
statusmatrizen:

| id | Status | Egenskaper |
|---|---|---|
| 1 | `active` | 3 bud, högsta 12500.50 (första budet exakt startpriset) |
| 2 | `active` | Inga bud (`currentPrice` är null) |
| 3 | `active` | Exakt ett bud |
| 4 | `upcoming` | Ej påbörjad (bud avslås med 400) |
| 5 | `ended` | Med bud, vinnare = användare 4 |
| 6 | `ended` | Utan bud, ingen vinnare |
| 7 | `cancelled` | Adminavbruten (ett bud före avbrottet) |
| 8 | `ended` | Likabud på 75000.00 (bara via direkt DB-skrivning) – vinnare = tidigare bud (användare 5) |

**Bud:** 11, alla konsekventa med budreglerna. Nya entiteter som skapas via
API:et får `id >= 7` (användare), `id >= 9` (fordon/auktioner) och
`id >= 12` (bud).

## Struktur

| Fil | Innehåll |
|---|---|
| `Program.cs` | Konfiguration, DI, session (cookie `SimpleAuctions.Session`, HttpOnly, SameSite=Strict, 30 min) och global felhantering |
| `ErrorHandling.cs` | Olassbar request-JSON ger **400** (inte 500) |
| `Endpoints/` | `UserEndpoints` (registrering, egen profil), `AuthEndpoints` (login/logout), `AuctionEndpoints` (lista/sortera/filtera, detalj, skapa, avbryta), `BidEndpoints` (bud, budhistorik) |
| `Repositories/` | Dataåtkomst med parameteriserad SQL: `UserRepository`, `AuctionRepository`, `BidRepository` |
| `Rules/` | `AuctionRules` och `BidRules` – alla affärsregler |
| `Models/`, `DTOs/` | Records för domänen och för request/svar |
| `Database/` | `script.sql` (databas, tabeller, kategorier, konton), `seed.sql` (testdata), `reset.sql` (full återställning – destruktiv) |
| `Dockerfile` | Multi-stage-build för driftsättning (port 10000) |

## Databas

Fem tabeller i databasen `simple_auctions` (InnoDB, utf8mb4):

| Tabell | Kolumner | Noteringar |
|---|---|---|
| `users` | `id`, `email` (UNIQUE), `first_name`, `last_name`, `password_hash`, `is_admin`, `created_at` | `is_admin` sätts via seed/direkt DB-arbete – **aldrig via API:et** |
| `vehicle_categories` | `id`, `name` (UNIQUE), `min_start_price` | bilar (10 000), yrkesfordon (25 000), sportbilar (50 000), personbil (inget konfigurerat minimipris) |
| `vehicles` | `id`, `brand`, `model`, `description`, `year`, `vehicle_category_id` (FK) | CHECK `year 1900–2100` |
| `auctions` | `id`, `name`, `vehicle_id` (UNIQUE FK), `start_time`, `end_time`, `start_price`, `seller_id` (FK), `cancelled_at`, `created_at` | Ett fordon = en auktion; CHECK `end_time > start_time`, `start_price ≥ 0`; index på tider och säljare |
| `bids` | `id`, `amount`, `time`, `buyer_id` (FK), `auction_id` (FK) | CHECK `amount > 0`; index för budhistorik |

**Databaskonton (minsta privilegier):** `auctionadmin` (underhåll: schema +
data) och `auctionuser` (API:t: endast dataoperationer), skapade för både
`@localhost` och `@%`.

**Status härleds** (sparas inte i databasen):

- `cancelled_at` satt → `cancelled`
- `nu < start_time` → `upcoming`
- `nu ≥ end_time` → `ended`
- annars → `active`

## Implementerade regler

**Auktioner** (`Rules/AuctionRules.cs`):

- Namn krävs, 1–200 tecken efter trim
- Starttid krävs och måste ligga före sluttid; sluttid i framtiden
- Startpris krävs, > 0 och högst 2 decimaler
- Beskrivning krävs, högst 2000 tecken efter trim
- Modell krävs, högst 100 tecken efter trim
- Årgång mellan 1900 och nästa år
- Kategori krävs: `Bilar`, `Yrkesfordon`, `Sportbil` eller `Personbil`.
  De är separata val även om fordonsgrupperna överlappar.
- Fordonets märke krävs, högst 100 tecken efter trim
- Nuvarande pris = högsta bud (null utan bud); vinnare = högst bud, visas bara när auktionen är `ended`
- Avbrytning: endast om ej redan avslutad eller avbruten – i transaktion med radlås (`FOR UPDATE`)

**Bud** (`Rules/BidRules.cs`):

- Belopp måste vara större än 0 (400) – D1
- Belopp högst 2 decimaler
- Endast bud när auktionen pågår (`start ≤ nu < slut`)
- Säljaren får inte buda på egen auktion (403)
- Första budet måste vara minst startpriset
- Lika bud: det tidigaste (lägsta id) vinner

**Admin:** `is_admin`-flaggan (seedad testdata; ignoreras vid
registrering – ingen self-promotion). Endast admin kan avbryta auktioner.

## Endpoints

| Metod & URL | Beskrivning | Svar |
|---|---|---|
| `GET /` | Hälsokoll | 200 |
| `POST /api/users` | Registrera användare | 201 + användare · 400 ogiltig inmatning · 409 e-posten finns redan |
| `GET /api/users/{id}` | Egen profil | 200 + användare · 401 · 403 (annans) · 404 |
| `POST /api/auth/login` | Logga in (sätter sessionscookie) | 200 + användare · 400 saknas/för långt · 401 fel uppgifter |
| `GET /api/auth/login` | Vem är inloggad | 200 + användare · 401 |
| `DELETE /api/auth/login` | Logga ut | 204 |
| `GET /api/auctions` | Lista auktioner (standard: bara `active`); `?sort=`, `?status=` och/eller `?category=` (`Bilar`, `Yrkesfordon`, `Sportbil`, `Personbil`) | 200 + lista · 400 okänt värde |
| `GET /api/auctions/mine` | Egna auktioner (alla statusar) | 200 + lista · 401 |
| `GET /api/auctions/my-bids` | Auktioner jag budat på (även avslutade) | 200 + lista · 401 |
| `GET /api/auctions/{id}` | Auktionsdetalj + budhistorik | 200 + auktion · 404 |
| `POST /api/auctions` | Skapa auktion (kräver inloggning) | 201 + auktion · 400 · 401 |
| `POST /api/auctions/{id}/cancel` | Avbryt auktion (endast admin) | 204 · 401 · 403 · 404 · 409 redan avslutad/avbruten |
| `GET /api/auctions/{id}/bids` | Budhistorik för en auktion | 200 + bud · 404 |
| `POST /api/auctions/{id}/bids` | Lägg bud (kräver inloggning) | 201 + bud · 400 · 401 · 403 säljaren · 404 |

**Sorteringsvärden (`?sort=`):** `newest` (standard), `endingSoon`,
`priceLow`, `priceHigh`, `mostBids`.
**Statusvärden (`?status=`):** `active` (standard), `upcoming`, `ended`, `cancelled`.
Okända värden ger 400.

**Förfrågningskroppar:**

Registrering / login:

```json
{ "email": "seller.anna@example.test", "password": "TestSecret1!" }
```

Skapa auktion:

```json
{
  "name": "Volvo V70 2.0 – privat",
  "startTime": "2026-12-16T08:00:00Z",
  "endTime": "2026-12-30T08:00:00Z",
  "startPrice": 10000,
  "description": "Välbevarad stationvagn, servicehistorik från ny",
  "brand": "Volvo",
  "model": "V70",
  "year": 2018,
  "category": "Personbil"
}
```

För manuell kontroll av B3, logga in och skicka exemplet till
`POST /api/auctions`: prova alla fyra kategorierna (201), en okänd
kategori (400) och utan `category` (400). Använd en testdatabas eftersom
giltiga anrop skapar auktioner och fordon.

Lägg bud:

```json
{ "amount": 11200.50 }
```

## Testa själv (Postman)

Importera samlingarna i `postman/` till Postman och välj miljö:
`local.postman_environment.json` (baseUrl `http://localhost:5000`) eller
`deployed.postman_environment.json` (baseUrl
`https://mai26-simple-auctions.onrender.com`) för att testa mot det
driftsatta API:et.

1. Ladda testdata (`seed.sql`) och starta API:et.
2. **Logga in** – t.ex. `buyer.carl@example.test` / `TestSecret1!` (eller admin). Sessionshanteringen sköts automatiskt av cookies.
3. **Lista** – `GET /api/auctions`; prova `?sort=endingSoon` och `?status=ended`.
4. **Detalj** – `GET /api/auctions/1` (status, nuvarande pris, budhistorik).
5. **Buda** – `POST /api/auctions/1/bids` med `{ "amount": 13000 }`.
6. **Avbryt** – logga in som `admin@example.test` och kör `POST /api/auctions/2/cancel`.

Djupare manuell regeltestning finns i de manuella samlingarna:
`rule-10..15-manual-test` (auktionsregler), `a1-admin-flag`,
`f1-admin-cancel` och `f2-cancel-open-auctions`.
För B3 och E1–E4 finns `b3-category-manual-test` och
`e1-e4-manual-test`. Följ instruktionerna i samlingarna och använd endast
en isolerad lokal testdatabas: seed-skriptet raderar befintlig testdata.

För B4/D2 finns den automatiserade samlingen
`postman/b4-d2-postman_collection.json`. Importera samlingen och
`postman/ci.postman_environment.json` i Postman, välj miljön och kontrollera
att `baseUrl` pekar på det lokala API:t (`http://127.0.0.1:5000`). Kör
samlingen sekventiellt med 2 sekunders fördröjning mellan anropen. API:t ska
vara anslutet till en isolerad testdatabas. Samlingen skapar unika
testanvändare och auktioner via API:t och tar inte bort dem efter körningen.
D2-testet för avbruten auktion loggar in med den seedade
`admin@example.test`-administratören, men avbryter endast en auktion som
samlingen själv har skapat. Kör inte samlingen mot skolans eller annan delad
databas.

Samlingen kan även köras lokalt med Newman:

```
newman run postman/b4-d2-postman_collection.json --environment postman/ci.postman_environment.json --reporters cli --delay-request 2000
```

## Automatiserade tester

```
dotnet test
```

- **Enhetstester** (`Tests/Unit/` + rot) – regler, DTO:er och adminflagga;
  kräver **ingen databas**.
- **Integrationstester** (`Tests/Integration/`) – mot **live MySQL** och kräver
  miljövariabeln `E1_TEST_CONNECTION_STRING`:
  - lokal test-DB: `mysql://auctionadmin:<password>@127.0.0.1:3307/simple_auctions`
  - godkänd fjärrtest-DB: kräver dessutom `E1_ALLOW_REMOTE_TEST_DATABASE=true`
  - vilken fjärr-DB som godkänns styrs av `E1_APPROVED_REMOTE_TEST_DATABASE`
    (format `host:port/databas`; utan variabeln gäller standardvärdet – byt
    miljö utan kodändring genom att sätta variabeln i CI/maskin)
  - utan connection string kastar integrationstesterna (de passerar inte tyst).
- **API-tester (Newman/Postman)** – körs automatiskt i CI; lokalt via
  samlingarna i `postman/`.
- **Regeltäckning:**
  - **B4:** `AuctionApiTests` och `postman/b4-d2-postman_collection.json`
    verifierar saknad starttid, start efter eller lika med sluttid (HTTP 400)
    och start före sluttid (HTTP 201).
  - **C1:** `AuctionRulesTests` och `AuctionListIntegrationTests` täcker
    statusarna upcoming, active, ended och cancelled samt statusfiltrering.
  - **D2:** `BidActiveWindowRuleTests` använder kontrollerad tid för att testa
    bud före start, exakt vid start, en sekund före slut, exakt vid/efter slut
    och på avbruten auktion. `BidActiveWindowIntegrationTests` verifierar
    HTTP-svar och att endast godkända bud sparas för före start, aktiv, avslutad
    och avbruten auktion. Postman-samlingen testar samma API-fall utan
    millisekundskänsliga gränser.

## CI/CD

**`ci.yml`** – körs vid PR mot `dev` eller `main` och push till dessa brancher:

1. Bygg (.NET 10)
2. `dotnet test` – enhets-, integrations- och API-tester mot databasen som
   anges i GitHub-secretet `MYSQL_CONNECTION_STRING`. Databastestklasserna
   körs i samma xUnit-collection för att minska samtidiga städningar, och
   CI-jobb med samma concurrency-grupp körs inte samtidigt.
3. Startar API:et lokalt och kör huvud-Postman-samlingen samt den separata
   B4/D2-samlingen med Newman (2 sekunders fördröjning mellan B4/D2-anropen)
4. Sparar testresultat som TRX-artifakt (bevaras 7 dagar)
5. CodeQL-statisk analys (separat jobb)

**`dependency-review.yml`** – körs vid PR mot `dev` eller `main` och
underkänns om PR:en introducerar beroenden med kända sårbarheter
(severity ≥ high). För att hindra merge måste kontrollen även vara
obligatorisk i branchens regler.

**Driftsättning:** `Dockerfile` (multi-stage, .NET 10, port 10000) byggs och
driftsätts till Render.

**Driftsatt API:** <https://mai26-simple-auctions.onrender.com/> (kan ta
några sekunder att svara på den första requesten efter inaktivitet).

## Säkerhet

- Lösenord hashas med PBKDF2 (`IPasswordHasher`); hashen skickas aldrig ut av API:et
- Session: cookie `SimpleAuctions.Session`, HttpOnly, SameSite=Strict, 30 minuters inaktivitetstid
- Parameteriserad SQL i alla repositories (ingen SQL-injection)
- Secrets endast via user-secrets, miljövariabler eller GitHub Secrets – aldrig committade
- Databaskonton med minsta privilegier (`auctionuser` saknar schema-behörigheter)
- CodeQL + dependency review i CI

## Kända avvikelser och avgränsningar

- Login svarar 200 med användarobjektet (spec-arket anger 204) –
  dokumenterad avvikelse.
- **Ej implementerade regler:** minimistartpris per
  kategori (B7), minsta budhöjning (D5/D7) och bud i transaktion med radlås
  (D6).
- **Avgränsningar (medvetna):** ingen uppdatering/radering av auktioner eller
  bud (endast skapande + admin-avbrytning), ingen rate limiting på
  inloggning, sessions i minnet (en instans).

## Individuella bidrag

Alla bidragsgivare/författare har följt en plan och ett manus som återfinnes i
excelfilen: `Planering_prioriterad_arbetsuppgifter-regler-tester`. Här finns
beskrivet den individuella arbetsfördelningen, vilka regler som implementerats,
motsvarande tester, och ansvarig person. Alla medförfattare har skrivit, läst,
och godkänt listan över individuella bidrag.

### Författare / Regler och tester

| Författare | Regler och tester |
|---|---|
| Arne Hagman | 10, 11, 12, 13, 14, 15, A2, B1, B2, B5, B6, D3, D4 |
| Daniel Norberg | 1, 2, 3, 5, 6, B7, C2, C3, D1, D5, D6, D7 |
| Gentiana | 4, 7, 8, 9, 16, 17, 18, 19, 20, 21, 22, B3, E1, E2, E3, E4 |
| Negar | B4, C1, D2 |
| Lara | A1, F1, F2 |

> Reglarna avser CP-arkets regel-ID:n (se `docs/regler.md` för beskrivningar).
> Varje författare bör verifiera att sin egen rad stämmer med det egna arbetet i
> repositoryt.

### Ytterligare underlag

- **Arbetsfördelning och individuella bidrag (detaljerad):**
  `docs/arbetsfordelning.md` – commitfördelning, PR-mappning och per-författarlista.
- **Testplan:** `docs/testplan.md`
- **Manuella testmanus med resultat:** `docs/testmanus.md`
- **Auktionsregler och gränsfall:** `docs/regler.md`
- **Säkerhetsfynd och åtgärder:** `docs/sakerhet.md`
- **AI-stöd och paritetstestning:** `docs/ai-och-paritet.md`

> **Om excelfilens ark:** `Arbetsuppgifter` (T1–T33) är gruppens plan och
> refereras av inlämningskraven; `Blad1` är en personlig arbetslogg och ersätter
> inte `Arbetsuppgifter`. Båda bladen speglas i Markdown-filerna ovan –
> excelfilen själv ligger utanför repot (SharePoint).
