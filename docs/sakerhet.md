# Säkerhet – fynd och åtgärder – Simple Auctions

**Granskad:** 18 december 2026 (statisk kodgranskning + paritet mot README/Teknisk-skuld)

## Genomförda skyddsåtgärder (verifierade i kod)

| Åtgärd | Bevis |
|---|---|
| PBKDF2-hashning av lösenord; hash lämnar aldrig API:t | `IPasswordHasher<User>`, `UserResponseDto` |
| Parameteriserad SQL i alla repositories (ingen SQL-injection) | `UserRepository`, `AuctionRepository`, `BidRepository` |
| Sessionscookie HttpOnly + SameSite=Strict, 30 min | `Program.cs` |
| Adminflagga kan inte sättas via API (ingen self-promotion) | `UserRepository.Create` (is_admin=0 alltid) + `AdminFlagTests` |
| Minsta privilegier: `auctionuser` saknar schema-behörigheter | `Database/script.sql` |
| Secrets utanför källkoden: user-secrets, miljövariabler, GitHub Secrets | README, `ci.yml` |
| CodeQL (C#, autobuild) + dependency review (severity ≥ high) i CI | `.github/workflows/` |
| Transaktion + radlås vid avbrytning | `AuctionRepository.Cancel` (`FOR UPDATE`) |

## Fynd och föreslagna åtgärder

| # | Fynd | Allvar | Åtgärd | Status |
|---|---|---|---|---|
| S1 | **Ingen rate limiting/lockout** på `POST /api/auth/login` och `/api/users` – brute-force möjligt | Medel | `AddRateLimiter` (t.ex. 5 misslyckade inloggningar/min per IP) | Föreslagen, ej implementerad |
| S2 | **Timing-läckage i login**: okänd e-post kortsluts innan hashverifiering → användarupptäckning via svarstid | Medel | Verifiera mot dummy-hash även när användaren saknas | Föreslagen, ej implementerad |
| S3 | **Lösenordspolicy 1–128 tecken** mot specs 8–255; `"a"` godtas | Medel | Minsta längd 8 enligt spec | Föreslagen, ej implementerad |
| S4 | **Dockerfile körs som root** (inget `USER`-direktiv) | Låg | Lägg till non-root-användare i Dockerfile | Föreslagen, ej implementerad |
| S5 | **Remote-DB-koordinater hårkodade** i `TestDatabaseConnection.cs` (`77.42.0.155:3366/user04`) i publikt repo. Koordinaterna är ingen hemlighet i sig (lösenord kommer via secret), men adressen publiceras och miljöbyte kräver kodändring | Låg | **Åtgärdad 18 dec:** godkänd fjärr-DB styrs nu av `E1_APPROVED_REMOTE_TEST_DATABASE` (format `host:port/databas`) med standardvärdet som fallback – miljöbyte utan kodändring. Återstående risk: standardadressen ligger kvar i kod (medvetet, så CI fungerar out-of-the-box) | Delvis åtgärdad |
| S6 | **Delad test-DB i CI utan isolering** – testdata kan kvarstå/påverka andra körningar | Låg | Testcontainers eller dedikerad DB per körning; mildrat av `DatabaseTestCollection` + concurrency-grupp | Delvis åtgärdad (serialisering), isolering saknas |
| S7 | `reset.sql` (`DROP DATABASE`) och `seed.sql` (`TRUNCATE`) är destruktiva – skyddet är endast text | Låg | Kräv explicit flagga/bekräftelse | Föreslagen, ej implementerad |

## Säkerhetsrisk i leveransflödet (identifierad, åtgärdad)

Den tidigare `ci-root-password`-hardkodingen i CI togs bort i PR #37;
databasanslutning sker numera uteslutande via `secrets.MYSQL_CONNECTION_STRING`.

## Slutsats

API:t har inga kända kritiska svagheter (ingen injection, inga committade
hemligheter, hashade lösenord). De kvarvarande fynden (S1–S3) är
standardhårda för ett autentiserings-API och bör åtgärdas innan
produktionsbruk; de är dokumenterade och prioriterade i `Teknisk-skuld.md`.