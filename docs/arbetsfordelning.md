# Arbetsfördelning och individuella bidrag – Simple Auctions

**Underlag:** `git shortlog -sn origin/dev` + PR-historik (PR #9–#61),
sammanställd 18 december 2026.

## Commitfördelning (origin/dev)

| GitHub-konto | Commits | Huvudområden |
|---|---|---|
| ArneHagman | 58 | Auktionsregler B1/B2/B5/B6, D2/D3/D4, integrationstester, Postman-samlingar |
| Gentianahaliti | 52 | Repoägar/admin: B3-kategori, E1–E4-tester, E2 kategorifilter, B4/D2 Postman + CI, rule-API-tester, CI-härdning |
| danielnorberg1990-creator | 32 | Databas (script/seed/reset), testinfrastruktur (`TestDatabaseConnection`), CI (PR #37), `Teknisk-skuld.md`, Postman-samlingar (PR #53), README/Render (PR #54), D1-fix + docs (18 dec) |
| negarsh | 23 | Bidrag i feature-grenar (B4 m.fl.) |
| nhagman-creator | 14 | D3, B5, B6, rule-10–15, Postman integrationstester (PR #52, #61) |
| LaraBerg / LaraBerr | 11 | A1 admin-flagga, F1/F2 avbrytning, bid-tie/auth-tester, CI-indentation (PR #24–#28) |

## Individuella bidrag (PR-mappning)

| PR | Gren | Innehåll |
|---|---|---|
| #23 | `fix/registration-nullable-names` | Registreringsfix `first_name`/`last_name` (Daniel) |
| #24–#28 | A1/F1/F2/bid-tie/CI | Adminflagga, avbrytning, tie break, CI-fix (Lara) |
| #30, #37, #40/#41, #46, #53, #54, #55 | README/CI/TestDatabaseConnection/Teknisk-skuld/Postman | Daniel |
| #34 | C1/C3 auktionsstatus | Gentianahaliti |
| #35, #36, #42 | Rule-10–15 manuella + integrationstester | nhagman-creator/ArneHagman |
| #45, #47, #48, #49, #50, #51, #52 | B2, D4, B1, D2, B5, B6, D3 | nhagman-creator |
| #56 | B3-kategori + P0-fix (`vehicle_id`) | Gentianahaliti |
| #57 | E1–E4 testredo | Gentianahaliti |
| #59 | B4/D2 Postman + Newman i CI + fönsterintegrationstester | Gentianahaliti |
| #60 | E2 kategorifilter | Gentianahaliti |
| #61 | Rule-API-tester + Postman cloud | Gentianahaliti/nhagman-creator |
| (18 dec) | `fix/d1-bid-amount-validation` | D1 + `BidAmountRuleTests` (Daniel) |
| (18 dec) | `docs/inlamningsdokumentation` | `docs/` – regler, testplan, testmanus, säkerhet, AI/paritet, arbetsfördelning (Daniel) |

## Hur bidragen kan identifieras

1. `git shortlog -sn origin/dev` – antal commits per person.
2. `git log --author=<konto> --oneline` – personens commits.
3. PR-beskrivningar på GitHub – varje PR refererar till gren och innehåll.
4. Kodkommentarer med kravkoder (t.ex. `// Rule D3:` i `BidEndpoints.cs`)
   gör det lätt att se vem som implementerat vilken regel.

## Samarbetsform

Allt arbete har gått via feature-grenar och PR mot `dev` (CI körs på varje
PR). Merge-konflikter har lösts i feature-grenarna innan merge. Individuell
rapport respektive person beskriver sin egen roll (se respektive
individuella rapportfil).