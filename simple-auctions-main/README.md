# Simple Auctions

En liten startpunkt för kursprojektet i **Test, integration, leverans**. C#/.NET 10 Minimal API, MySQL och explicita SQL-frågor med MySqlConnector. Strukturen följer [MovieAPI](https://github.com/no92one/MovieAPI) och kursguiderna om REST och sessionsinloggning.

## Kom igång

- Du behöver **.NET 10 SDK** och **MySQL 8.0.16** eller senare (t.ex. MySQL 8.4). Om du kör i Docker så kan du använda den med `docker-compose`‑filen som följer med.

1. Klona repositoryt och gå till projektmappen.
2. Kör **`Database/script.sql`** i din SQL‑klient. Skriptet skapar databas, tabeller och konton utan att radera befintlig data; det är idempotent. För full återställning (endast för testning) kör du först `Database/reset.sql` som tar bort databasen helt.
3. Skapa ett eget användarkonto med minst läs/skrivbehörighet: 

```sql
CREATE USER 'auctionuser'@'%' IDENTIFIED BY 'byt-till-eget-losenord';
GRANT SELECT, INSERT, UPDATE, DELETE ON simple_auctions.* TO 'auctionuser'@'%';
```

Anpassa host om MySQL körs i exempelvis Docker.

4. Konfigurera lokal anslutning via **User‑Secrets** eller miljövariabeln `ConnectionStrings__AuctionDatabase`.

```bash
dotnet user-secrets set "ConnectionStrings:AuctionDatabase" "Server=localhost;Port=3306;Database=simple_auctions;User ID=auctionuser;Password=byt-till-eget-losenord;"
dotnet run
```

API:et kör på **`http://localhost:5000`** i utvecklingsläge. Du kan också sätta samma connection string som en miljövariabel.
## Struktur

| Del | Ansvar |
|---|---|
| `Program.cs` | Konfiguration, DI, session och registrering av endpoints |
| `Models/` | Datamodeller (`User`, `Auction`, `Bid`) – endast records |
| `DTOs/` | Data‑transfer‑objekt för API‑anrop (exempelvis `CreateAuctionDto`, `LoginDto`, `UserResponseDto`) |
| `Endpoints/` | Minimal‑API‑endpoints, sessionhantering och validering |
| `Repositories/` | Parameteriserad SQL mot MySQL samt mappning till modeller |
| `Rules/` | Affärslogik: `AuctionRules.cs` (namn‑/tidsregler, kan-cancel) och `BidRules.cs` (bud‑validering, högsta‑bid‑rule) |
| `Database/script.sql` | Skapar databasen, tabellerna, seed-data för fordon & kategorier samt användarkonton |
| `Database/seed.sql` | Testdata (inkl. auktioner, bud och fordon) – idempotent |
| `Database/reset.sql` | Fullständig återställning av databasen för testning |
| `Database/reset.sql` | Full återställning, raderar databasen (endast testning) |

En budläggning går från endpoint till BidRepository, som kontrollerar att auktionen finns, anropar `BidRules.Validate(amount)` och sparar budet. Budreglerna är avsiktligt ofullständiga: studenterna ska undersöka och vidareutveckla dem.

## Databas och regler

| Tabell | Kolumner |
| --- | --- |
| users | id, email (unik), password_hash |
| auctions | id, name, end_time, seller_id |
## Databas och regler

| Tabell | Kolumner |
|---|---|
| `users` | id, email (unik), password_hash, first_name, last_name, is_admin, created_at |
| `vehicle_categories` | id, name (unik), min_start_price |
| `vehicles` | id, brand, model, description, year, vehicle_category_id |
| `auctions` | id, name, vehicle_id (UNIQUE), start_time, end_time, start_price, seller_id, cancelled_at, created_at |
| `bids` | id, amount, time, buyer_id, auction_id |

Regler:
- **AuctionRules** – namn måste vara 1–200 tecken (trimmet), slutid i framtiden och en auktion kan bara avbrytas om den inte redan är avslutad eller avbruten.
- **BidRules** – beloppet får högst två decimaler, starttid måste ha passerat, auktionen ska vara aktiv, budgivaren kan inte vara säljare, budet måste vara högre än nuvarande högsta och minst lika med startpriset. Det finns en regel för att avgöra vilken budgivare som vinner vid likabud (tidsstämplar används).

**Admin** – endast användare med `is_admin` = 1 kan avbryta auktioner via `DELETE /api/auctions/{id}`.

`GET /api/auctions/{id}` visar även `ended`, `currentPrice`, `winnerId` och `bids`. Pris är `null` före första budet och vinnare är `null` före avslut eller om bud saknas. Dessa värden lagras inte separat.

Listans status beräknas från auktionens starttid, sluttid och avbokningstid. En avbokad auktion har status `cancelled`, en auktion före start är `upcoming`, en avslutad auktion är `ended` och övriga auktioner är `active`. Status sparas inte i en separat kolumn.
## Endpoints

| Metod | URL | Funktion |
|---|---|---|
| **POST** | `/api/users` | Registrera ny användare (inkl. hashning av lösenord) |
| **GET** | `/api/users/{id}` | Visa egen användare (behövs session, ingen lösenordshash i svaret) |
| **POST** | `/api/auth/login` | Logga in och skapa en session |
| **GET** | `/api/auth/login` | Kontrollera om du är inloggad |
| **DELETE** | `/api/auth/login` | Logga ut (rensa session) |
| **GET** | `/api/auctions` | Lista auktioner med valbara `status` (`active`, `upcoming`, `ended`, `cancelled`) och `sort` (`newest`, `endingSoon`, `priceLow`, `priceHigh`, `mostBids`) |
| **GET** | `/api/auctions/mine` | Lista auktioner som du (säljare) äger |
| **GET** | `/api/auctions/my-bids` | Lista auktioner där du har lagt bud |
| **GET** | `/api/auctions/{id}` | Visa detaljer för en auktion, inklusive högsta bud, vinnare och budhistorik |
| **POST** | `/api/auctions` | Skapa ny auktion (behövs session; kräver namn, `vehicleId`, start‑ och sluttid samt startpris) |
| **DELETE** | `/api/auctions/{id}` | Avbryt en auktion – endast admin får detta (returnerar 404 om inte hittad eller 409 om redan avslutad/avbruten) |
| **GET** | `/api/auctions/{id}/bids` | Lista alla bud för en auktion |
| **POST** | `/api/auctions/{id}/bids` | Lägg ett nytt bud (behövs session; valideras mot `BidRules`) |
| POST | /api/auctions/{id}/bids | Lägg bud |

Exempel på request bodies:

```json
{ "email": "seller@example.test", "password": "DemoPassword123!" }
```

Samma format används för registrering och inloggning.

```json
{ "name": "En gammal synt", "endTime": "2030-01-01T12:00:00Z" }
```

## Avgränsningar & pågående utveckling

* **Ingen startpris‑validering** – startpriset sätts vid skapande men ingen server‑side‑kontroll mot minsta pris för fordonskategori. Detta är avsett som en utmaning för studenter.
* **Admin‑funktionalitet** – endast `is_admin`-användare kan avbryta auktioner; API‑endpoints och UI för detta finns ännu inte.
* **Ingen uppdatering/radering av auktion eller bud** – enbart skapande, läggning och avbokning (admin) är implementerade.
* **Ingen stöd för bid‑tied‑outs eller reserverade priser** – allt hanteras via de grundläggande reglerna i `BidRules`.

Detta projekt är ett startpunkt för kursuppgifter kring *Test, integration och leverans*. För fullständig funktionalitet rekommenderas att utöka `AuctionRepository`, lägga till `CreateAuctionDto` med fler fält samt skapa en admin‑panel.

Vidareutveckla startpunkten med testning, dokumentation och små funktionella steg enligt projektuppgiften.
