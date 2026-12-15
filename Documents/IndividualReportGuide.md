# Guide till din individuella rapport

Denna fil är en mall du kan använda för att strukturera och skriva din individuella rapport.
Copiera innehållet nedan, klistra in det i ett Markdown‑redigeringsverktyg (VS Code, Typora etc.)
och anpassa texten efter dina egna erfarenheter och bidrag till projektet.

---

## 1. Introduktion
- Kort presentation av dig själv och din roll i gruppen.
- Översikt över vad du kommer att beskriva i rapporten.

## 2. Teststrategi & TDD
### 2.1 Val av testmetoder
- Beskriv hur du prioriterade vilka delar av systemet som skulle testas först (t.ex. kritiska affärsregler, API‑endpoints).
- Redogör för varför du valde enhetstester, integrationstester och/eller API‑tester i den ordning.

### 2.2 Exempel på ett TDD-scenario
- Välj ett konkret testfall (t.ex. `BidRules.Validate` eller auktionens startprisvalidering).
- Beskriv:
  * **Test** – vad du skrev i testet, vilka förväntningar.
  * **Code** – hur koden förändrades efter att testen kördes.
  * **Resultat** – hur det valda testet ledde till en fungerande eller förbättrad implementation.

## 3. Manuella tester
### 3.1 Testmanual
- Lista av 5–10 testscenarier (inklusive både förväntade och felaktiga anrop).
- För varje scenario:
  * **Beskrivning** – vad som testas.
  * **Förväntat resultat** – statuskod, svarsfel eller data.

### 3.2 Resultat & Observationer
- Dokumentera eventuella buggar du hittade under manuella tester.
- Beskriv hur dessa buggar åtgärdades och vad som lärdes av dem.

## 4. CI/CD‑pipeline
- **Översikt** – en kort beskrivning av pipeline‑flödet (build, test, kodanalys, deployment).
- **Säkerhetsrisker & åtgärder** – hur secrets hanteras, vilka policy‑checks som finns och eventuella förbättringar du föreslog.

## 5. AI‑stöd
### 5.1 Exempel på AI-genererad kod/test
- Beskriv ett konkret fall där du använde en AI-modell (t.ex. ChatGPT) för att generera kod eller tester.
- Förklara hur du verifierade koden, vilka justeringar som gjordes och vad du lärde dig av processen.

## 6. Ditt bidrag
- **Kodändringar** – antal commits, filer som berördes och varför.
- **Designbeslut** – exempelvis varför du föreslog en ny kolumn i databasen eller ett nytt API‑endpoint.
- **Resultat** – hur ditt arbete påverkat projektets funktionalitet och kvalitet.

## 7. Slutsats & reflektion
- Sammanfatta vad som fungerade bra, vilka utmaningar du stötte på och hur du hanterade dem.
- Reflektera över hur det här arbetet har stärkt din förståelse för testning, CI/CD och samarbetsprocesser i ett större projekt.

---

> **Tips:** Använd gärna kod‑snuttar, diagram eller skärmdumpar där de underlättar förståelsen. Se till att varje sektion är tydligt markerad med Markdown‑rubriker (##) så att läsaren enkelt kan navigera i rapporten.
