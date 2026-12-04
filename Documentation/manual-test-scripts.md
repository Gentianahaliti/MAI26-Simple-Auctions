# Manuella testmanus – Simple Auctions

Utforskande testning med ekvivalensklasser och gränsvärden. Varje manus har
förutsättningar, testdata, steg och förväntat resultat. Fältet **Faktiskt
resultat** fylls i vid genomförande; avvikelser registreras i
`test-plan.md` (avsnitt 5) och överflyttas dit de passar som automatiserade
API-tester.

**Miljö**: API:et körs lokalt (`http://localhost:5000`), testdatabas
`simple_auctions_test` återställd med `reset.sql` + `seed.sql`. Verktyg:
`curl` (eller ett API-testverktyg). Sessionshanteras med cookie-jar
(`curl -c jar -b jar`).

---

## M-01 Registrera användare

**Förutsättningar**: API:et är uppe, databasen återställd.
**Testdata**:
| Klass | Exempel |
| --- | --- |
| Giltig | `seller@example.test` / `SellerPass123!` |
| Dubblett | e-post som redan är registrerad |
| Saknat fält | `{"email": "x@example.test"}` (inga lösenord) |
| För långt e-post | 255 tecken |
| Tom e-post | `""` |

**Steg**:
1. `POST /api/users` med giltig payload.
2. `POST /api/users` med dubblett-e-post.
3. `POST /api/users` med payload saknat lösenord.

**Förväntat resultat**:
1. `201 Created`, svar innehåller `id` och `email`, inget lösenord/hash.
2. `409 Conflict` (eller `400`) – e-posten är unik.
3. `400 Bad Request` med felmeddelande.

**Faktiskt resultat**: *ej utfört*

---

## M-02 Inloggning, sessionscheck, utloggning

**Förutsättningar**: användare `seller@example.test` registrerad (M-01).
**Testdata**: rätt e-post/lösenord; fel lösenord; obefintlig e-post.

**Steg**:
1. `POST /api/auth/login` med giltiga uppgifter.
2. `GET /api/auth/login` med cookie-jar.
3. `DELETE /api/auth/login`.
4. `GET /api/auth/login` med samma cookie-jar.
5. `POST /api/auth/login` med fel lösenord.
6. `POST /api/auth/login` med obefintlig e-post.

**Förväntat resultat**:
1. `200` + cookie `SimpleAuctions.Session`, svar utan lösenordshash.
2. `200`, `authenticated: true`, korrekt e-post.
3. `204`.
4. `401` – sessionen är rensad.
5–6. `401` (samma svar för fel lösenord och obefintlig användare – ingen
   användaridentifiering).

**Faktiskt resultat**: *ej utfört*

---

## M-03 Skapa auktion

**Förutsättningar**: inloggad som seller (M-02).
**Testdata**:
| Klass | Exempel |
| --- | --- |
| Giltig | `{"name": "En gammal synt", "endTime": "<nu + 2 min, Z>"}` |
| Förfluten sluttid | `endTime` i går |
| Tomt namn | `""` eller `>200` tecken |
| Ej inloggad | utan cookie |

**Steg**:
1. `POST /api/auctions` (giltig, ej inloggad).
2. `POST /api/auctions` (giltig, inloggad).
3. `POST /api/auctions` (förfluten `endTime`).
4. `GET /api/auctions/{nyId}`.

**Förväntat resultat**:
1. `401`.
2. `201`, svar med `id`, `name`, `endTime`, `sellerId`.
3. `400`.
4. `200`, `ended: false`, `sold: false`, `bids: []`.

**Faktiskt resultat**: *ej utfört*

---

## M-04 Budgivning – validering och gränsvärden

**Förutsättningar**: auktion `A` pågående (M-03), inloggad som köpare
`buyer1`, auktionen har inga bud.
**Testdata** (ekvivalensklasser + gränsvärden kring reglerna B2–B6):
| Klass | Belopp (efter högsta bud H) |
| --- | --- |
| Giltigt första bud | 100,00 |
| Noll / negativt | 0,00 / −5,00 |
| Tre decimaler | 100,005 |
| Under minsta höjning | H + 99,99 |
| Exakt minsta höjning | H + 100,00 (H < 25 000) |
| Dublettbud | H |
| Över gränsen 25 000 | H = 24 999,99 → H + 100; H = 25 000,00 → H + 250 |

**Steg**:
1. `POST /api/auctions/A/bids` med 100,00 (första budet).
2. Upprepa tabellens rader i tur och ordning; notera statuskod + `currentPrice`
   efter varje godkänd rad via `GET /api/auctions/A`.
3. Upprepa rad 1 **utan inloggning**.

**Förväntat resultat**:
1. `201`.
2. Giltiga rader → `201`; övriga → `400` med motiverande meddelande
   (t.ex. "Beloppet måste vara större än 0."). `currentPrice` uppdateras
   endast vid godkända bud.
3. `401`.

**Faktiskt resultat**: *ej utfört*

---

## M-05 Avslut, såld och vinnare

**Förutsättningar**: auktion `S` skapad med sluttid ~60 s fram, två köpare
har lagd giltiga bud (Högst: `buyer1` 250,00).
**Steg**:
1. Vänta till sluttiden passerats.
2. `GET /api/auctions/S`.
3. `POST /api/auctions/S/bids` med giltigt belopp.

**Förväntat resultat**:
1. –
2. `200`: `ended: true`, `sold: true`, `currentPrice: 250,00`,
   `winnerId` = `buyer1` id, `bids` fullständig i ordning `amount DESC`.
3. `400` – auktionen är avslutad (regel B7/S1; avvikelse A1 innan commit 2).

**Faktiskt resultat**: *ej utfört*

---

## M-06 Admin avbryter auktion (planerat efter commit 3)

**Förutsättningar**: pågående auktion `C` med minst ett bud; inloggade
konton: `admin` (`is_admin = 1`) och `buyer1` (ordinarie).
**Steg**:
1. `POST /api/auctions/C/cancel` som `buyer1`.
2. `POST /api/auctions/C/cancel` ej inloggad.
3. `POST /api/auctions/C/cancel` som `admin`.
4. `GET /api/auctions/C`.
5. `POST /api/auctions/C/cancel` igen som `admin`.
6. `POST /api/auctions/C/bids` med giltigt belopp.

**Förväntat resultat**:
1. `403`. 2. `401`. 3. `204`. 4. `cancelled: true`, `sold: false`,
   `winnerId: null`. 5. `409`. 6. `400` (B7).

**Faktiskt resultat**: *ej utfört*