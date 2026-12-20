# Analys: duplicerad kod – Simple Auctions

**Datum:** 18 december 2026
**Metod:** read-only statisk analys (grep/sed/awk/diff/find) av hela kodbasen – inga ändringar
**Omfattning:** `simple-auctions-main/`, `simple-auctions-main.Tests/`, `postman/`, `docs/`

## Sammanfattning

Ingen *skadlig aktiv* duplicering orsakar fel idag. Huvudriskerna är
underhållsrelaterade: (a) testhjälpmetoder duplicerade i 12 filer, (b) en
`DeleteTestDataAsync` som divergerat i tre varianter (skört men ingen aktiv
läcka), och (c) statuslogik som finns både i C# och SQL (tyst drift-risk).

## 1. Testkod – 12-fil-duplicering

Fyra hjälpmedel är duplicerade i **12 av 13** integrationstestfiler (alla utom
`VehicleCategoryIntegrationTests`):

| Medlem | Filer | Identisk? |
|---|---|---|
| `StartApiAsync` | 12 | Nästan – skiljer bara på `Map*Endpoints()`-anropet (`AuctionList`-versionen avviker något) |
| `GetTestConnectionString` | 12 | Ja (blott indragning skiljer) |
| `LoginAsync` | 12 | Ja (ord för ord) |
| `TestPassword` (konstant) | 12 | Ja |
| `DeleteTestDataAsync` | 12 | Nej – tre varianter (se nedan) |

`Teknisk-skuld.md` 3.8 flaggar `StartApiAsync` men **underskattar** omfattningen
("två integrationstestfilerna" – i verkligheten 12). P3-rekommendation 16
föreslår redan utbrytning till ett delat testhjälpmedel.

### `DeleteTestDataAsync` – tre varianter (2/3/4 DELETEs)

- **4 DELETEs** (bids, auctions, vehicles, users): `AdminCancel`, `AuctionList`,
  `BidActiveWindow`, `BidFirstBid`, `BidSeller`, `BidTieBreak` (6 filer)
- **3 DELETEs** (auctions, vehicles, users – inga bids): `AuctionEndTime`, `AuctionSeller` (2 filer)
- **2 DELETEs** (auctions, users – inga vehicles/bids): `AuctionDescription`,
  `AuctionModel`, `AuctionStartPrice`, `AuctionYear` (4 filer)
- `VehicleCategoryIntegrationTests` använder ID-baserad städning i `finally` (annan approach).

**Verifierad nyans:** 2-DELETE-filerna testar enbart *ogiltiga* inmatningar
(0 ställen assertar 201/Created), så de skapar aldrig auktioner/fordon – **ingen
aktiv läcka** i den delade test-DB:t. Varianterna är anpassade efter vad
respektive fil skapar. Det är dock skört: om något 201-fall läggs till i en
2-DELETE-fil utan att städningen uppdateras, läcker `vehicles`-rader.

## 2. Main-kod – upprepad logik och mönster

| # | Duplicering | Var | Allvar |
|---|---|---|---|
| M1 | `connectionString`-fält (identiska 2 rader inkl. throw) | `User`/`Auction`/`BidRepository` | Låg |
| M2 | `new MySqlConnection` + `OpenAsync`-mönster | ~10 metoder över 3 repositories | Låg |
| M3 | SELECT-projektion + dubbel JOIN (`auctions ⋈ vehicles ⋈ vehicle_categories`) | `AuctionRepository` GetAll/GetBySeller/GetById (identisk), GetByBidder (DISTINCT) | Medel |
| M4 | `while (reader.ReadAsync()) auctions.Add(ReadAuction(reader))` | GetAll, GetBySeller, GetByBidder | Låg |
| M5 | `DateTime.SpecifyKind(..., DateTimeKind.Utc)`-konvertering | `AuctionRepository` 5 ggr (3 i `ReadAuction` + 2 inline i `Cancel`), `BidRepository` 4 ggr | Medel |
| M6 | Session-check `GetInt32("UserId")` + `if null → Unauthorized` | 7 ställen: `AuctionEndpoints` ×4, `AuthEndpoints`, `BidEndpoints`, `UserEndpoints` | Medel |
| M7 | Valideringsvakt `if (X is not null) return BadRequest(new { message = X })` | `AuctionEndpoints` create: 6 upprepade block; Brand valideras **inline** (inkonsekvent placering) | Låg–medel |
| M8 | `ValidateName`/`ValidateDescription`/`ValidateModel` – identisk form (required + trim + max length) | `AuctionRules` | Låg |
| M9 | Kategorie-mappning definierad **två gånger** (ordbok API→DB + switch DB→API) | `VehicleCategoryRules` | Medel |
| M10 | `GetByEmail`/`GetById` – identisk kropp utom WHERE/param | `UserRepository` | Låg |

## 3. Parallell logik C# ↔ SQL (tyst drift-risk)

Samma regel uttryckt i två språk – kod och SQL måste hållas synkade:

- **Status:** `AuctionRules.GetStatus` (C#: cancelled > upcoming > active > ended)
  vs SQL-`statusFilter` i `AuctionRepository.GetAll` (`UTC_TIMESTAMP(6)`-jämförelser).
- **Tie break:** `BidRules.HighestBid` (C#: `OrderByDescending(Amount).ThenBy(Id)`)
  vs `BidRepository.GetByAuction` SQL `ORDER BY amount DESC, id`. *Denna är
  dokumenterad som medveten* (rapport §2.2 / `Teknisk-skuld.md`).
- **Kategori:** se M9 (mappning två gånger inbördes i C#).

## 4. Postman – förväntad, ej skadlig

Manuella samlingar upprepar inloggnings-/skapa-anrop (t.ex. `rule-d4-api-test`
14 requests, `e1-e4-manual-test` 33). Normalt för Postman utan delade
bibliott; inte skadligt.

## 5. Dokumentation – redan åtgärdad duplicering

- `docs/regler.md`: duplicerad rad (regel 18) – borttagen.
- `docs/testplan.md`: duplicerad mutationskontroll – borttagen.

## 6. Bedömning och rekommendationer (valfria)

Ingen skadlig aktiv duplicering orsakar fel idag. Prioriterade förbättringar:

1. **P1:** Extrahera `StartApiAsync`/`GetTestConnectionString`/`LoginAsync`/`TestPassword`
   till en delad `TestHelpers`-klass (eliminerar 12-fil-dupliceringen).
2. **P1:** Konsolidera `DeleteTestDataAsync` till en variant som alltid städar alla
   fyra tabeller (tar bort divergensrisken).
3. **P2:** Överväg att hämta auctionstatus från en enda källa (C# eller SQL) för att
   undvika tyst drift mellan `GetStatus` och `statusFilter`.
4. **P3:** Generalisera M8 (required + max length) och flytta Brand-validering (M7)
   till `AuctionRules` för konsekvent placering.
5. **P3:** Uppdatera `Teknisk-skuld.md` 3.8 med korrekt filantal (12, inte 2).

---

*Denna analys är read-only – inga ändringar gjordes i koden. Dokumentet är
ren informationsinsamling enligt beställning.*