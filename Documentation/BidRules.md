# Auktionsregler – Simple Auctions

Denna dokumentation är **specifikation** för auktionsreglerna. Den ska stämma med
källkoden, testerna och README:en. Vid avvikelser gäller beslutet som är
dokumenterat i `test-plan.md` (avvikelser A1–A4).

**Auktionstyp: engelsk auktion (stigande, öppen budgivning).** Högsta giltiga bud
vinner när sluttiden passerar. Inga dolda bud, inga reservationspriser, ingen
köp nu-pris och ingen förlängning (anti-sniping) i denna version.

## Roller och behörighet

| Åtgärd | Krav |
| --- | --- |
| Registrera användare | Allmän (e-post + lösenord) |
| Logga in / ut | Inloggad respektive ej inloggad |
| Lista/visa auktioner och bud | Allmän (öppen budgivning) |
| Skapa auktion | Inloggad användare |
| Lägg bud | Inloggad användare |
| Avbryta auktion | **Admin** (`users.is_admin = 1`) |

## Auktion

- En auktion har namn (titel, 1–200 tecken), sluttid (framtida, UTC) och säljare.
- Statusen härleds alltid, den lagras inte separat:

| Status | Definition |
| --- | --- |
| `active` | `UtcNow < end_time` och inte avbruten |
| `ended` | `UtcNow >= end_time` |
| `cancelled` | `cancelled_at` är satt |

- Säljaren kan inte se "dolda" data – all budgivning är öppen.
- Auktion utan bud vid avslut är **osåld** och har ingen vinnare.

## Budgivning

| # | Regel | Status |
| --- | --- | --- |
| B1 | Bud kräver inloggning (annars `401`). | Implementerad |
| B2 | Beloppet måste vara `> 0`. | Implementerad |
| B3 | Beloppet får ha högst två decimaler. | Implementerad |
| B4 | Första budet: godtyckligt positivt belopp (reglerna B2/B3 gäller). | Implementerad |
| B5 | Senare bud: minst `högsta bud + minsta höjning` enligt prisklassen (tabellen nedan). | Implementerad |
| B6 | Dublettbud (exakt samma belopp som högsta bud) avslås – en följd av B5. | Implementerad |
| B7 | Bud godtas **endast medan auktionen är pågående** (`active`). Bud mot avslutad eller avbruten auktion avslås med `400`. | Implementerad (TDD, commit 2) |
| B8 | Bud kontrolleras och sparas i en transaktion med låsning av auktionsraden (`FOR UPDATE`) + låsande läsning av högsta bud (`LOCK IN SHARE MODE`), så samtidiga bud serialiseras. | Implementerad |
| B9 | Budets tid sätts av servern (UTC). | Implementerad |

### Prisklasstabell (tillståndet i `bid_raise_classes`, seedad i `Database/script.sql`)

Prisklassen bestäms av det aktuella högsta budet: första raden där
`högsta bud < upper_bound` gäller. Sista raden täcker alla högre belopp.

| `upper_bound` | `min_raise` |
| --- | --- |
| 25 000,00 | 100,00 |
| 50 000,00 | 250,00 |
| 100 000,00 | 500,00 |
| 250 000,00 | 1 000,00 |
| 999 999 999 999,99 | 5 000,00 |

Gränsfall: exakt på `upper_bound` (t.ex. 25 000,00) gäller **nästa** klass
(strikt `<` i uppslagningen).

## Avslut och vinst

| # | Regel | Status |
| --- | --- | --- |
| S1 | Vid `UtcNow >= end_time` är auktionen avslutad; ytterligare bud avslås (B7). | Implementerad (TDD, commit 2) |
| S2 | Vinnare = budgivare med högst giltiga bud. Slutpris = vinnarens eget bud (förstapris). | Implementerad |
| S3 | Likabud: den **tidigaste** av de lika buden visas som högsta (budhistoriken ordnas `amount DESC, id ASC`); vinnare blir den tidigare budgivaren. | Implementerad (härledd) |
| S4 | Inga bud vid avslut → `sold = false`, `winnerId = null`. | Implementerad |
| S5 | Avbruten auktion har aldrig vinnare, oavsett bud. | Implementerad |
| S6 | `sold = avslutad && !avbruten && minst ett bud`. | Implementerad |

## Admin: avbrytning

| # | Regel | Status |
| --- | --- | --- |
| A1 | Endast administratör (`is_admin = 1`) får avbryta (annars `403`; ej inloggad `401`). | **Ny – commit 3** |
| A2 | Avbrytning kräver inloggning och att auktionen finns (`404` om saknad). | **Ny – commit 3** |
| A3 | Bara pågående (`active`) auktioner kan avbrytas; avslutad eller redan avbruten → `409 Conflict`. | **Ny – commit 3** |
| A4 | Avbrytning sätter `cancelled_at = nu (UTC)`; budgivningen stängs (B7); tidigare bud behålls men ger ingen vinnare (S5). | **Ny – commit 3** |

## Gränsfall och samtidiga anrop (dokumenterade)

- **Exakt vid sluttiden**: gränsen är `UtcNow >= end_time` – ett bud som
  anländer exakt på sluttidsstämpeln (UTC, serverklockan) avslås.
- **Samtidiga bud**: serialiseras via radlåset (B8); det senaste budet valideras
  mot det nyligen commitade högsta budet.
- **Ett enda bud**: vinnare = budgivaren, slutpris = budbeloppet.
- **Inga bud**: osåld, ingen vinnare, `currentPrice = null`.
- **Belopp med tre eller fler decimaler**: `400` (B3). **Noll/negativt**: `400` (B2).
- **Auktion saknas**: `404` vid visa, lista bud och lägg bud.

## Kända avvikelser från uppgiftsformuleringen

- **Startpris**: uppgiften nämner "startpris" vid auktionsskapande. Denna version
  har inget startpris i API:et (första budet är godtyckligt positivt). Tabellen
  har en `start_price`-kolumn som ej används av API:et. Se avvikelse A2 i
  `test-plan.md` för beslutet.
- **Kategorier**: schemat har `vehicles`/`vehicle_categories` som ej är kopplade
  till API:et i denna version; filtrering på kategori är därför ej tillgänglig.
  Filtrering på status (`status=active|ended|cancelled`) och sortering
  (`sort=endingSoonest|endingLatest|newest`) på auktionslistan är planerad.
  Se avvikelse A2 i `test-plan.md` för beslutet.