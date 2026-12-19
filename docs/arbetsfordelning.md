# Arbetsfördelning och individuella bidrag – Simple Auctions

**Underlag:** `git shortlog -sn origin/dev` + PR-historik (PR #9–#61) +
CP-arket `Planering_prioriterad_arbetsuppgifter-regler-tester` (arket *Regler*,
kolonnen *Ansvarig*), sammanställd 18 december 2026.

## Författare / Regler och tester

Enligt CP-arkets *Ansvarig*-kolumn (samma lista som i README:n, sektion
*Individuella bidrag*). Varje författare verifierar sin egen rad.

| Författare | Regler och tester |
|---|---|
| Arne Hagman | 10, 11, 12, 13, 14, 15, A2, B1, B2, B5, B6, D3, D4 |
| Daniel Norberg | 1, 2, 3, 5, 6, B7, C2, C3, D1, D5, D6, D7 |
| Gentiana Haliti | 4, 7, 8, 9, 16, 17, 18, 19, 20, 21, 22, B3, E1, E2, E3, E4 |
| Negar Shilanan | B4, C1, D2 |
| Lara Berg | A1, F1, F2 |

> Regel 9 (logout) är osäker i arket (Ansvarig-cellen tom) – tilldelad Gentiana
> utifrån grannraderna 7–8; gruppen verifierar.
> Regeldokumentation: `docs/regler.md`. Testmappning: `docs/testplan.md` och
> `docs/testmanus.md`.

## Om excelfilens ark (Arbetsuppgifter vs Blad1)

[Planering_prioriterad_arbetsuppgifter-regler-tester.xlsx](https://backendshare-my.sharepoint.com/:x:/g/personal/arne_hagman_student_nbi-handelsakademin_se/cQpieSJc3JxlQItrE3A5wnY0EgUBp3tJaQbv1_cZPSFLzQwR2Q) är gruppens planeringsunderlag. Arket **Regler** visar regelbeteckningar och ansvariga, medan **Arbetsuppgifter** visar uppgifter, prioriteringar och ansvarsfördelning. Länken är tillgänglig för organisationen.

- **`Arbetsuppgifter` (T1–T33)** är gruppens plan – prioriteringar, beroenden
  och leverabler – och refereras av inlämningskraven. **Behålls.**
- **`Blad1`** är en personlig arbetslogg (avklarade poster) och **ersätter
  inte** `Arbetsuppgifter`.
- Båda bladen speglas i Markdown-filerna i `docs/`; excelfilen själv ligger
  utanför repot (SharePoint).

## Commitfördelning (origin/dev)

| GitHub-konto | Commits | Huvudområden |
|---|---|---|
| Arne Hagman (ArneHagman / nhagman-creator) | 72 | Auktionsregler B1/B2/B5/B6, D2/D3/D4, integrationstester, Postman-samlingar (PR #52, #61)|
| Gentianahaliti | 52 | Repoägar/admin: B3-kategori, E1–E4-tester, E2 kategorifilter, B4/D2 Postman + CI, rule-API-tester, CI-härdning |
| danielnorberg1990-creator | 32 | Databas (script/seed/reset), testinfrastruktur (`TestDatabaseConnection`), CI (PR #37), `Teknisk-skuld.md`, Postman-samlingar (PR #53), README/Render (PR #54), D1-fix + docs (18 dec) |
| negarsh | 23 | Bidrag i feature-grenar (B4 m.fl.) |
| LaraBerg / LaraBerr | 11 | A1 admin-flagga, F1/F2 avbrytning, bid-tie/auth-tester, CI-indentation (PR #24–#28) |

## Individuella bidrag (PR-mappning)

| PR | Gren | Innehåll |
|---|---|---|
| #23 | `fix/registration-nullable-names` | Registreringsfix `first_name`/`last_name` (Daniel) |
| #24–#28 | A1/F1/F2/bid-tie/CI | Adminflagga, avbrytning, tie break, CI-fix (Lara) |
| #30, #37, #40/#41, #46, #53, #54, #55 | README/CI/TestDatabaseConnection/Teknisk-skuld/Postman | Daniel |
| #34 | C1/C3 auktionsstatus | Gentianahaliti |
| #35, #36, #42 | Rule-10–15 manuella + integrationstester | Arne Hagman (ArneHagman / nhagman-creator) |
| #45, #47, #48, #49, #50, #51, #52 | B2, D4, B1, B5, B6, D3 | Arne Hagman (ArneHagman / nhagman-creator) |
| #56 | B3-kategori + P0-fix (`vehicle_id`) | Gentianahaliti |
| #57 | E1–E4 testredo | Gentianahaliti |
| #59 | B4/D2 Postman + Newman i CI + fönsterintegrationstester | Gentianahaliti |
| #60 | E2 kategorifilter | Gentianahaliti |
| #61 | Rule-API-tester + Postman cloud | Arne Hagman (ArneHagman / nhagman-creator) |
| (18 dec) | `fix/d1-bid-amount-validation` | D1 + `BidAmountRuleTests` (Daniel) |
| (18 dec) | `docs/inlamningsdokumentation` | `docs/` – regler, testplan, testmanus, säkerhet, AI/paritet, arbetsfördelning (Daniel) |

### Infrastruktur och gemensamma uppgifter

| Område | Bidrag |
|---|---|
| GitHub och hosting | Gentiana satte upp Render-tjänsten och uppdaterade GitHub Rulesets efter gruppens gemensamma samtycke. |
| CI/CD | Gentiana skapade grundläggande CI för bygg, tester och Newman samt en Dockerfile för driftsättning på Render. |
| Databas och säkerhet | Gentiana och Daniel kopplade tillsammans projektet till skolans databas och arbetade med anslutningssträngar och GitHub Secrets. |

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