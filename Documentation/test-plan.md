# Testplan – Simple Auctions

Kursprojekt i Test, integration, leverans. Tyngdpunkten är att undersöka,
verifiera och kvalitetssäkra auktions-API:t med parallell testutveckling.

## 1. Vad som ska verifieras och riskprioritering

| Risk | Varför prioriteras | Verifieras med |
| --- | --- | --- |
| Felaktiga budregler (belopp, höjning, prisklasser) | Direkt ekonomisk orimlighet i auktionsprocessen | Enhetstester (`BidRulesTests`), gränsvärden |
| Samtidiga bud godkänns felaktigt | Race condition → två budgivare "vinner" eller felaktig höjningskontroll | Enhetstest av reglerna + integrationstest av transaktionen |
| Bud accepteras efter sluttid/avbrytning (A1) | Brott mot auktionsmodellen | Enhetstest (ny regel) + API-test (regression) |
| Felaktig behörighet (admin-avbrytning) | Obehörig åtgärd på andras auktioner | API-tester för 401/403/409 |
| Svar/fält felaktiga vid avslut (sold, vinnare, likabud) | Felaktigt utslag i auktionen | API-tester mot testdatabas |
| Kodschemadivergens (A2) | Ny test-/produktionsdatabas fungerar inte → CI kan inte köras | Skript verifieras i pipeline |
| Kulturberoende felmeddelanden (A3) | Olika beteende mellan miljöer | Enhetstester med prefix-kontroll + beslut om InvariantCulture |

## 2. Testmetoder och varför

- **Enhetstester** (`SimpleAuctions.Tests`, xUnit): rena regler i
  `Rules/BidRules.cs` – snabba, inga beroenden, mockar ej behövda eftersom
  reglerna är statiska metoder med explicita indata. Gränsvärdesanalys
  (ekvivalensklasser + gränsvärden) för belopp, decimaler och prisklassgränser.
- **Integrationstester** (planerad, separat testdatabas): repositories mot riktig
  MySQL med återställbar testdata (`Database/reset.sql` + `seed.sql`), bl.a.
  budtransaktionen med låsning.
- **API-tester** (planerad): statuskoder, svar och dataeffekter för alla
  endpoints, inkl. inloggning, utloggning, tillåten/nekad åtkomst. Testmanus
  från den manuella testningen används som underlag.
- **Manuell/utforskande testning** (`manual-test-scripts.md`): ekvivalensklasser
  och gränsvärden på anrop, felaktiga payloads, sessioner. Observationer →
  testmanus → automatisering.

## 3. Testdata och testmiljö

- **Lokal utveckling**: MySQL 8.4 (Docker eller server), databas
  `simple_auctions`, skapad med `Database/script.sql`.
- **Testdatabas**: separat databas `simple_auctions_test` med
  `reset.sql` (hård återställning) + `seed.sql` (känd, idempotent testdata).
  Integrationstesterna återställer data före varje testrunda.
- **Användare**: påhittade (t.ex. `seller@example.test`,
  `buyer1@example.test`, `admin@example.test` med `is_admin = 1`).
- Anslutningsscheman: `ConnectionStrings:AuctionDatabase` (app) och
  `ConnectionStrings:AuctionTestDatabase` (test) via user-secrets/miljövariabler –
  aldrig i koden.
- **Miljönot (2026-12-04)**: utvecklingsmaskinen saknar MySQL och Docker.
  Manuella testmanus och integrationstester körs därför i CI (GitHub Actions
  med MySQL-servicecontainer) eller mot en lokalt startad MySQL-server när den
  finns tillgänglig. Manuella resultat markeras "ej utfört" härintill dess.

## 4. Resultat (rörlig lista)

| Datum | Resultat |
| --- | --- |
| 2026-12-04 | 24 enhetstester i `BidRulesTests` – **alla klara** (beloppsvalidering, prisklasser med gränsvärden, likabud vid höjningskontroll, catch-all-prisklass). |
| 2026-12-04 | TDD av ny regel B7/S1 (tidskontroll för bud): **röd fas** – 5 nya enhetstester misslyckades (metod saknades); **grön fas** – `BidRules.ValidateTiming` + anslutning i `BidRepository.Create` (mot låst rad i transaktionen). Totalt **29/29 klara**. Regression på API-nivå: testmanus M-05 steg 3 (väntar på MySQL) samt framtida API-testprojekt. |

## 5. Avvikelser och beslut

| # | Avvikelse | Orsak | Beslut/åtgärd | Status |
| --- | --- | --- | --- | --- |
| A1 | Bud accepteras även när auktionen är avslutad eller avbruten – ingen tidskontroll i `BidRepository.Create`. | Regeln B7 saknades i implementeringen (hittat genom utforskande kodläsning + testplanering, innan manuell testning kunde köras). | Ny regel B7 implementerad TDD: enhetstest först (röd), sedan `BidRules.ValidateTiming` och låsande läsning av `end_time`/`cancelled_at` i samma transaktion (grön). 5 nya enhetstester, bl.a. gränsfallet exakt vid sluttid. | **Åtgärdad i commit 2**; API-regression kvar i M-05/API-tester |
| A2 | **Schemat och koden stämmer inte överens**: `script.sql` kräver `first_name`/`last_name` (users) samt `vehicle_id`/`start_time`/`start_price` NOT NULL (auctions), men repositories INSERT utan dem. Ny databas från det checkade in skriptet gör att registrering och auktionsskapande **felar**. | Skriptet har utvecklats mot en framtida fordon/kategori-modell som API:t ej implementerar. | Beslut: i denna version förenklas schemat (sömliga kolumner: `first_name`/`last_name`/`vehicle_id`/`start_time` nullable, `start_price` default 0) så att koden och skriptet stämmer överens och CI kan bygga en reproducerbar testdatabas. Den fullständiga fordon/kategori-modellen (inkl. startpris och kategorifiltrering) dokumenteras som framtida arbete. Uppgiftens "startpris" hanteras inte i denna version (första budet är godtyckligt positivt, B4). | Åtgärdas i commit 4 |
| A3 | Felmeddelanden formateras med `Convert.ToDecimal`-fel som använder serverkulturen (sv-SE → "10,005" i meddelandet); testerna verifierar därför bara meddelandets prefix. | Kulturberoende strängformatering i undantagstext. | Enhetstesterna är skrivta kulturet oberoende (prefix). Produktionsbeslut: byta till `CultureInfo.InvariantCulture` i `Program.cs` (planerat). | Dokumenterat |
| A4 | README:en var föråldrad: tablillistan, "inga adminroller" (schemat har `is_admin`) och `Documentation/BidRules.md` refererades men fanns inte. | Dokumentationen uppdaterades inte vid kodändringar. | README uppdaterad; `BidRules.md` och denna testplan skapade. Detta är kursuppgiftens konkreta exempel på "parallella källor till sanning": spec (BidRules.md), kod, README och test hänvisar nu till varandra och jämförs vid varje commit. | Åtgärdat i commit 1 |

## 6. Mutationstest (avsiktliga feländringar)

- Genomförd 2026-12-04: prisklassgränsen ändrad till `<=` i
  `BidRules.MinimumRaise` → `MinimumRaise_ReturnsRaiseForMatchingPriceClass`
  misslyckades (25 000,00 gav 100,00 istället för 250,00) → ändringen återställd
  och alla 24 tester klara igen. Testen upptäcker alltså faktiska regressionsfel.

## 7. Kända begränsningar (ej fel i denna version)

- Sessionslagring i minnet: sessioner försvinner vid omstart och delas inte
  mellan instanser (pedagogiskt val enligt kursens exempel).
- Ingen CSRF-skydd, ingen inloggningsbegränsning, ingen session rotation.
- Inga betalningar eller kontohantering (uttryckligen avgränsat i uppgiften).
- Endast en instans: `FOR UPDATE`-låsning kräver en gemensam MySQL-server
  (vilket test- och produktionsmiljöerna har).