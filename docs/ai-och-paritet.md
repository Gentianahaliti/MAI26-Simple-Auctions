# AI-stöd och paritetstestning – Simple Auctions

**Giltig från:** 18 december 2026

## 1. Hur AI har använts

AI (Cline) har använts för: implementation av kod och tester, generering av
Postman-samlingar, kodgranskning, felsökning och paritetstestning mellan
källor till sanning. Alla AI-genererade resultat har kontrollerats mot kod
och körts innan de antagits (se avsnitt 3).

## 2. Parallella källor till sanning

Vi har arbetat med fyra källor och jämfört dem löpande:

1. **Kravspecifikationen** (CP-arket: Regler 47 rader + Arbetsuppgifter T1–T33)
2. **Källkoden** (`simple-auctions-main/`, `simple-auctions-main.Tests/`)
3. **Testerna** (198 testfall + Postman-samlingar)
4. **Dokumentationen** (README, `Teknisk-skuld.md`, `docs/`)

## 3. Konkret exempel: paritetstestning som ledde till uppdaterade underlag

**Granskningen 18 december 2026** jämförde CP-arket mot koden vid
`origin/dev @ 31ba00d` och avslöjade systematiska fel i arket:

| Arkets påstående | Kodens verklighet | Hantering |
|---|---|---|
| D1, D5, D6, D7, B7 markerade **"Finns / Klar för testning"** | Saknades i koden (D1 fixades 18 dec; D5/D6/D7/B7 formellt avgränsade i `docs/regler.md` 5) | Status korrigerad i `docs/regler.md`; D1 implementerad + testad |
| B1, B2, B4, B5, B6, C1, D2, D3, D4 markerade **"Saknas"** | Var implementerade (PR #45–#52) | Markerade i `Teknisk-skuld.md` regelregister |
| "Yrkesfordon 20 000" / "Minimum för Bilar saknas" (B7) | Seed har 25 000 / 10 000 | Kanoniska värden = seed (`docs/regler.md` 5.1); motsägelsen dokumenterad |
| T1 "Klar" med leverabel `docs/regler.md` | Filen fanns inte i repot | Skapad 18 dec (detta dokument-set) |
| 47 (arket) vs 46 (Teknisk-skuld) regler | Arket har 47 reglrader | Avstämt till 47 i `Teknisk-skuld.md` |
| Databasändringar-arket planerar kolumner på `auctions` (description, model, year, category_id) + tabell `categories` | Implementationen använder i stället `vehicles` + `vehicle_categories` (det ursprungliga WeeHorse-schemat) – fordonsskapet sköts av `AuctionRepository.Create` i en transaktion (PR #56) | Koden gäller; arket är en tidigare plan som åsidosatts till förmån för befintligt schema |
| T8 anger leverabeln `Database/test-data.sql` | Repot har `Database/seed.sql` (samma syfte: känd, återställbar testdata) | Namnavvikelse dokumenterad; `seed.sql` gäller |
| Arkets filnamn `docs/utforskning.md`, `docs/manualtest.md`, `docs/ai-användning.md` | Skapade filer heter `testmanus.md` (täcker T2/T9/T24) och `ai-och-paritet.md` (T25) | Mappning dokumenterad här; innehållet är detsamma |

**Underlag som uppdaterades till följd av granskningen:** `Teknisk-skuld.md`
(P0 stängd, B3/E1–E4/E2 klara, 198 testfall, 39/3/5), `docs/regler.md`
(nytt), `docs/testplan.md` (nytt), `docs/testmanus.md` (nytt), README
(D1 dokumenterad) samt den individuella rapporten. Detta är kravet "dokumentera
ett exempel där en förändring eller granskning lett till att ni uppdaterat
flera underlag" uppfyllt.

**Lektion:** samstämmiga underlag kan dela ett felaktigt antagande – arket
och README:et var båda felaktiga på olika sätt; endast kodkörning
(`dotnet test`, `git log`, `grep`) avgjorde sanningen.

## 4. Kontroll av AI-genererad kod och tester

- **Postman-samlingar (PR #53):** AI-genererade, men varje request
  kontrollerades mot faktiska endpoints/DTO:er; felaktiga förväntningar
  (t.ex. D5/D7 som inte finns i koden) togs bort eller dokumenterades som
  avvikelser.
- **D1-fixen (18 dec):** testerna skrevs före/med koden (TDD);
  mutationskontroll visade att testerna faktiskt upptäcker felet (se `docs/testplan.md` avsnitt 2).
- **Allt AI-genererat** har körts i `dotnet test` och/eller Newman innan
  merge; ingen ändring antagits enbart på AI:s ord.
- **Paritet verifieras löpande:** `Teknisk-skuld.md` uppdateras vid varje
  merge till `dev` (senast 18 dec, PR #55–#61 + D1-fix).