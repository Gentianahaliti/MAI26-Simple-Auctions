# Flödesdiagram – Simple Auctions

Diagrammen nedan visar hur projektets delar hänger ihop. De är skrivna i
[Mermaid](https://mermaid.js.org/) och ritas automatiskt av GitHub.

1. [Helhetsbild – arkitektur](#1-helhetsbild--arkitektur)
2. [Flöde: lägga ett bud](#2-flöde-lägga-ett-bud)
3. [Flöde: skapa auktion](#3-flöde-skapa-auktion)
4. [Flöde: admin avbryter en auktion](#4-flöde-admin-avbryter-en-auktion)
5. [Auktionens status och vinnare](#5-auktionens-status-och-vinnare)
6. [Inloggning och session](#6-inloggning-och-session)
7. [Utvecklingsflöde: från kod till driftsatt API](#7-utvecklingsflöde-från-kod-till-driftsatt-api)
8. [Testlager](#8-testlager)

---

## 1. Helhetsbild – arkitektur

En förfrågan går alltid i samma riktning: klient → endpoint → regler → repository → databas.
Reglerna är rena funktioner utan databas, så de går att enhetstesta.

```mermaid
flowchart LR
    K["Klient<br/>Postman / webbläsare"]

    subgraph API["Simple Auctions API (ASP.NET Core Minimal API, .NET 10)"]
        direction TB
        P["Program.cs<br/>DI, session, felhantering"]
        S[("Sessionscache<br/>cookie SimpleAuctions.Session<br/>30 min inaktivitet")]
        E["Endpoints<br/>Auth · User · Auction · Bid<br/>HTTP, session, svarskoder"]
        R["Rules<br/>AuctionRules · BidRules<br/>ren logik utan databas"]
        RE["Repositories<br/>User · Auction · Bid<br/>parameteriserad SQL"]
        M["Models och DTOs<br/>User, Auction, Bid"]
        P --> E
        E <--> S
        E --> R
        E --> RE
        RE --> R
        E -.-> M
        RE -.-> M
    end

    DB[("MySQL 8.4<br/>users · vehicles · vehicle_categories<br/>auctions · bids")]

    K -->|"HTTP + sessionscookie"| E
    RE -->|"MySqlConnector"| DB
    E -->|"JSON-svar"| K
```

---

## 2. Flöde: lägga ett bud

`POST /api/auctions/{id}/bids`

```mermaid
flowchart TD
    A(["POST /api/auctions/id/bids"]) --> B{"Inloggad?<br/>session har UserId"}
    B -- Nej --> B1["401 Unauthorized"]
    B -- Ja --> C{"Finns auktionen?"}
    C -- Nej --> C1["404 Not Found"]
    C -- Ja --> D{"Är köparen<br/>säljaren? D3"}
    D -- Ja --> D1["403 Forbidden"]
    D -- Nej --> E{"Är auktionen pågående? D2<br/>start ≤ nu &lt; slut, inte avbruten"}
    E -- Nej --> E1["400 Bad Request<br/>ej påbörjad / avslutad / avbruten"]
    E -- Ja --> F{"Högst två decimaler?"}
    F -- Nej --> F1["400 Bad Request"]
    F -- Ja --> G{"Första budet? D4"}
    G -- Ja --> H{"Belopp ≥ startpris?"}
    H -- Nej --> H1["400 Bad Request"]
    H -- Ja --> I
    G -- Nej --> I["Spara bud i tabellen bids<br/>tiden sätts av servern"]
    I --> J["201 Created"]
```

---

## 3. Flöde: skapa auktion

`POST /api/auctions` – valideringsreglerna ligger i `AuctionRules`.

```mermaid
flowchart TD
    A(["POST /api/auctions"]) --> B{"Inloggad?"}
    B -- Nej --> B1["401 Unauthorized"]
    B -- Ja --> C{"Namn 1–200 tecken<br/>och sluttid i framtiden?"}
    C -- Nej --> X["400 Bad Request<br/>med felmeddelande"]
    C -- Ja --> D{"Starttid finns och<br/>före sluttid?"}
    D -- Nej --> X
    D -- Ja --> E{"Startpris &gt; 0,<br/>högst två decimaler? B2"}
    E -- Nej --> X
    E -- Ja --> F{"Beskrivning krävs,<br/>högst 2000 tecken? B1"}
    F -- Nej --> X
    F -- Ja --> G{"Modell krävs,<br/>högst 100 tecken? B5"}
    G -- Nej --> X
    G -- Ja --> H{"Årgång 1900 till<br/>nästa år? B6"}
    H -- Nej --> X
    H -- Ja --> I["Spara fordon och auktion<br/>säljaren = inloggad användare"]
    I --> J["201 Created"]
```

---

## 4. Flöde: admin avbryter en auktion

`POST /api/auctions/{id}/cancel` (krav A1, F1 och F2)

```mermaid
flowchart TD
    A(["POST /api/auctions/id/cancel"]) --> B{"Inloggad?"}
    B -- Nej --> B1["401 Unauthorized"]
    B -- Ja --> C{"Är användaren admin?<br/>users.is_admin = 1"}
    C -- Nej --> C1["403 Forbidden"]
    C -- Ja --> D["Starta transaktion<br/>SELECT ... FOR UPDATE"]
    D --> E{"Finns auktionen?"}
    E -- Nej --> E1["404 Not Found"]
    E -- Ja --> F{"Kan avbrytas?<br/>inte avbruten och nu &lt; sluttid"}
    F -- Nej --> F1["409 Conflict<br/>redan avslutad eller avbruten"]
    F -- Ja --> G["UPDATE auctions<br/>cancelled_at = nu"]
    G --> H["204 No Content"]
```

Admin skapas aldrig via API:et. Flaggan `is_admin` sätts bara i testdata (`seed.sql`).

---

## 5. Auktionens status och vinnare

Statusen sparas inte i databasen. Den räknas ut från `start_time`, `end_time` och `cancelled_at`.

```mermaid
stateDiagram-v2
    [*] --> ej_paborjad : skapas
    ej_paborjad --> pagaende : nu ≥ start_time
    pagaende --> avslutad : nu ≥ end_time
    ej_paborjad --> avbruten : admin avbryter
    pagaende --> avbruten : admin avbryter
    avslutad --> [*]
    avbruten --> [*]

    state "ej påbörjad" as ej_paborjad
    state "pågående" as pagaende
```

Vinnare (visas bara när auktionen är avslutad):

```mermaid
flowchart TD
    A{"Auktionen avslutad?"} -- Nej --> N1["Ingen vinnare visas"]
    A -- Ja --> B{"Finns bud?"}
    B -- Nej --> N2["Osåld – ingen vinnare"]
    B -- Ja --> C["Välj högsta budet"]
    C --> D{"Flera lika höga bud?"}
    D -- Nej --> W["Högsta budgivaren vinner"]
    D -- Ja --> T["Det tidigaste budet vinner<br/>lägst id, regel 19"]
```

---

## 6. Inloggning och session

```mermaid
sequenceDiagram
    actor K as Klient
    participant A as API
    participant S as Sessionscache
    participant D as MySQL

    K->>A: POST /api/users (e-post, lösenord)
    A->>A: Validera, hasha lösenord
    A->>D: INSERT users (is_admin = 0)
    A-->>K: 201 Created

    K->>A: POST /api/auth/login
    A->>D: SELECT användare via e-post
    A->>A: Verifiera hash
    A->>S: Spara UserId
    A-->>K: 200 OK + Set-Cookie (HttpOnly, SameSite=Strict)

    K->>A: POST /api/auctions/1/bids + cookie
    A->>S: Läs UserId
    A-->>K: 201 Created

    K->>A: DELETE /api/auth/login
    A->>S: Rensa session
    A-->>K: 204 No Content
```

---

## 7. Utvecklingsflöde: från kod till driftsatt API

```mermaid
flowchart LR
    L["Lokal utveckling<br/>VS Code, DataGrip<br/>MySQL i Docker"] --> BR["Egen gren<br/>feature/... eller fix/..."]
    BR --> PR["Pull request mot dev"]
    PR --> CI

    subgraph CI["GitHub Actions"]
        direction TB
        C1["Bygg lösningen"] --> C2["xUnit-tester<br/>enhet och integration"]
        C2 --> C3["Newman<br/>Postman API-tester"]
        C3 --> C4["CodeQL<br/>säkerhetsanalys"]
    end

    CI -->|"gröna kontroller"| MG["Merge till dev"]
    MG --> DK["Dockerfile<br/>multi-stage, port 10000"]
    DK --> RN["Render<br/>driftsatt API"]
```

---

## 8. Testlager

```mermaid
flowchart TD
    subgraph U["Enhetstester (xUnit) – ingen databas"]
        U1["Rules: AuctionRules, BidRules"]
    end
    subgraph I["Integrationstester (xUnit) – riktig MySQL på port 3307"]
        I1["API startas i testet,<br/>data läggs in direkt i databasen"]
    end
    subgraph A["API-tester (Postman / Newman)"]
        A1["CI-samlingen kör utan databas"]
        A2["Övriga samlingar kräver databas och seed.sql"]
    end
    subgraph M["Manuella tester"]
        M1["Postman-samlingar per regel,<br/>t.ex. 30 minuters sessionstid"]
    end

    U --> I --> A --> M
```
