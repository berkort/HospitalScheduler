# 🏥 Implementační plán: Plánování služeb lékařů v nemocnici (C# / .NET 9)

> **Cíl dokumentu:** Přehledný návrh architektury, struktury souborů, logiky výpočtu a časového harmonogramu projektu v jazyce C#.  
> **Termín odevzdání:** 1. 1. 2027 ve 23:59  
> **Technologie:** C# (.NET 9.0, Windows Forms, SQLite)  
> **Jazyk identifikátorů:** 100 % angličtina (soubory, třídy, metody, proměnné, vlastnosti)  
> **Jazyk komentářů a UI:** Čeština pro rychlou orientaci v kódu i při ovládání

---

## 1. Architektonické a implementační zásady

Projekt je navržen s důrazem na silné typování, čistotu a okamžitou srozumitelnost každého modulu:

1. **KISS:**
   - Preferujeme přímočaré a čitelné konstrukce (standardní cykly `for`, `foreach` a `while`, přehledné větvení `if / else`, jasně pojmenované proměnné).
   - Vyhýbáme se zhuštěným jednořádkovým zápisům (komplexní LINQ řetězce, vnořené lambda výrazy), aby byl tok programu na první pohled zřejmý.
2. **SRP:**
   - Každý soubor a každá třída má jednu jasně vymezenou odpovědnost, která je patrná přímo z názvu.
   - `Program.cs` slouží výhradně jako vstupní bod aplikace (`Application.Run(new HospitalForm())`).
3. **DRY:**
   - Opakovanou logiku (např. validaci vstupů v modelech a formulářích) vyčleňujeme do sdílených pomocných tříd.
4. **Spustitelnost mimo IDE na školním PC:**
   - Aplikaci lze sestavit i jako samostatný spustitelný balíček (`dotnet publish`) do složky `bin/`, takže na školním PC poběží jedním kliknutím bez otevřeného IDE.
5. **Projektové standardy:**
   - Verzování v Gitu (GitHub) s průběžnými commity.
   - Standardizovaná struktura složek: `src/`, `test/`, `doc/`, `bin/` a kořenový `README.md`.

---

## 2. Struktura složek a souborů

```text
Mala Nemocnice/
├── README.md                          # Úvod projektu a návod ke spuštění mimo IDE
├── IMPLEMENTACNI_PLAN.md              # Implementační plán projektu
├── HospitalScheduler.sln              # Solution pro propojení src a test projektů
├── bin/
│   └── run.bat                        # Spuštěcí skript pro Windows mimo IDE
├── doc/
│   └── documentation.md               # Kompletní projektová dokumentace + E-R model
├── scenarios/                         # Připravené JSON konfigurace pro testovací scénáře
│   ├── vo1_simple.json
│   ├── vt2_availability.json
│   ├── vu3_qualifications.json
│   ├── o4v_month_changes.json
│   └── r5x_staff_shortage.json
├── test/                              # Jednotkové testy (MSTest / dotnet test)
│   └── HospitalScheduler.Tests/
│       ├── HospitalScheduler.Tests.csproj
│       ├── RuleEngineTests.cs
│       ├── SolverTests.cs
│       ├── CrisisSolverTests.cs
│       └── FairnessScorerTests.cs
└── src/
    └── HospitalScheduler/
        ├── HospitalScheduler.csproj
        ├── Program.cs                 # Vstupní bod aplikace (pouze spuštění hlavního okna)
        ├── Models/
        │   ├── Doctor.cs              # Třída Doctor – jméno, kvalifikace, preference
        │   ├── ShiftRequirement.cs    # Třída ShiftRequirement – počet lékařů a min/max atestace
        │   ├── DoctorLimit.cs         # Třída DoctorLimit – min/max směn, odpočinek, víkendy
        │   ├── PairRule.cs            # Třída PairRule – vztahy mezi lékaři na směně
        │   ├── HospitalConfig.cs      # Třída HospitalConfig – kompletní konfigurace zadání
        │   └── ScheduleResult.cs      # Třída ScheduleResult – nalezený rozpis + skóre férovosti
        ├── Validation/
        │   └── InputValidator.cs      # Třída InputValidator – validace vstupů (DRY)
        ├── Rules/
        │   ├── AvailabilityMatrix.cs  # Třída AvailabilityMatrix – tabulka [doctor][day][shift]
        │   ├── ICustomRule.cs         # Rozhraní ICustomRule – pojistka pro specifické výjimky
        │   └── RuleEngine.cs          # Třída RuleEngine – 4 univerzální kontrolní metody + ICustomRule
        ├── Solver/
        │   ├── WorkerStatus.cs        # Třída WorkerStatus – aktuální stav jednoho vlákna/workeru
        │   ├── SolverCoordinator.cs   # Třída SolverCoordinator – řízení vláken, fronty, pauza/stop
        │   └── ShiftWorker.cs         # Třída ShiftWorker – paralelní backtracking
        ├── Database/
        │   ├── schema.sql             # DDL skript pro SQLite
        │   └── DatabaseManager.cs     # Třída DatabaseManager – ukládání rozpisů a logů do SQLite
        ├── Features/
        │   ├── DoctorInspector.cs     # Třída DoctorInspector – vyhledávání podle jména a úprava pravidel
        │   ├── RuleTutor.cs           # Třída RuleTutor – přidávání/odebírání pravidel za běhu
        │   ├── CrisisSolver.cs        # Extra #1: Třída CrisisSolver – záskok při výpadku lékaře
        │   └── FairnessScorer.cs      # Extra #2: Třída FairnessScorer – skóre únavy a férovosti
        ├── Storage/
        │   ├── ConfigLoader.cs        # Třída ConfigLoader – načtení/uložení JSON scénářů
        │   └── CrashLogger.cs         # Třída CrashLogger – zápis logů s Flush(flushToDisk: true)
        └── UI/
            ├── HospitalForm.cs        # Hlavní okno (Start, Pause, Resume, Restart, Stop, tabulky)
            ├── RuleTutorForm.cs       # Jednoduché okno pro živou správu pravidel
            └── DoctorDetailForm.cs    # Okno pro detail lékaře a krizový výpadek
```

---

## 3. Architektura a princip fungování

### A) Univerzální systém pravidel (`Rules/RuleEngine.cs`)
Každé omezení ze zadání se mapuje na **4 univerzální stavební kameny + rozhraní `ICustomRule`**:

1. **`AvailabilityMatrix`:** Matice `bool[doctor, day, shift]` – dovolené, konference, pouze denní/noční směny, změny dostupnosti v průběhu měsíce.
2. **`ShiftRequirement`:** Požadovaný počet lékařů a minimální/maximální počty kvalifikací pro konkrétní den a směnu.
3. **`DoctorLimit`:** Číselné limity pro lékaře v intervalu dnů `[StartDay, EndDay]` (`MinShifts`, `MaxShifts`, `MaxConsecutiveDays`, `MaxShiftsPerDay`, `NoDayAfterNight`, `NoConsecutiveNights`, `RestDaysAfterNight`, `MinFreeWeekends`).
4. **`PairRule`:** Vztah mezi skupinou lékařů (`ForbiddenTogether`, `RequiresOneOf`, `OnlyTogetherOn`) s filtrem dnů (`Any`, `Weekday`, `Weekend`).
5. **`ICustomRule`:** Rozhraní s metodou `bool IsSatisfied(...)` pro jakékoli specifické pravidlo bez nutnosti měnit jádro řešiče.

---

### B) Skutečný paralelismus v C# (`Solver/SolverCoordinator.cs` + `ShiftWorker.cs`)

1. **Skutečná vícevláknovost bez GIL:**
   - Na rozdíl od Pythonu nemá C#/.NET globální zámek interpretu (GIL). Každé vlákno (`Thread`) běží fyzicky paralelně na samostatném jádře CPU a zároveň bezpečně sdílí paměť.
   - UI zůstává v hlavním vlákně Windows Forms a nikdy nezamrzá. Pro aktualizaci UI slouží jednoduchý `System.Windows.Forms.Timer` (každých 250 ms si přečte aktuální stavy workerů a překreslí tabulku).

2. **Rozdělení práce bez duplicit:**
   - `SolverCoordinator` vygeneruje startovací větve pro úvodní 1–2 dny a vloží je do `ConcurrentQueue`.
   - Každý `ShiftWorker` si z fronty bezpečně odebírá unikátní větve a dopočítává je do konce.

3. **Synchronizační primitiva v .NET:**
   - `ConcurrentQueue<PartialSchedule>` – bezlocková vláknově bezpečná fronta úkolů.
   - `Interlocked.Increment(ref foundCount)` – atomické počítadlo nalezených rozpisů.
   - `ManualResetEventSlim` – okamžité pozastavení (`Pause`) a obnovení (`Resume`) všech vláken.
   - `CancellationTokenSource` – čisté okamžité ukončení (`Stop`, `Restart`, `TIMEOUT`).
   - `ConcurrentDictionary<int, WorkerStatus>` – sdílený stav jednotlivých workerů pro zobrazení v UI.

4. **Režimy běhu (`RunMode`):**
   - `Unlimited` – vyhledání všech přípustných rozpisů.
   - `Limit` (`N`) – zastavení po nalezení `N` různých řešení.
   - `Timeout` (`X` sekund) – ukončení výpočtu po uplynutí časového limitu.

---

### C) Databáze SQLite a Crash-safe logování
- **Vstupní scénáře:** přehledné **JSON** soubory (`System.Text.Json`, vestavěno v .NET).
- **Výsledky a logy:** SQLite databáze (`hospital.db` přes `Microsoft.Data.Sqlite`) v transakcích.
- **Per-worker crash-safe logování (`CrashLogger.cs`):**
  - Každý worker zapisuje klíčové události a heartbeat do vlastního logu (`logs/worker_<id>.log`) přes `FileStream` s okamžitým zápisem na fyzický disk (`writer.Flush(); fileStream.Flush(flushToDisk: true);`).

---

## 4. Rozšířené funkce (`Features/`)

| Funkce | Třída | Popis funkcionality |
| :--- | :--- | :--- |
| **1. Vyhledávání a úprava podle jména** | `DoctorInspector` | Vyhledání lékaře podle jména v UI, výpis jeho směn a aktivních pravidel, přímá úprava dostupnosti či limitů. |
| **2. Živá správa pravidel** | `RuleTutor` + `RuleTutorForm` | Formulář pro přidání, úpravu nebo odebrání pravidel za běhu před restartem výpočtu. |
| **3. Krizový výpadek** | `CrisisSolver` | Na základě vybraného rozpisu a zadaného výpadku (lékař + den) najde minimální náhradu bez nutnosti přepočítávat celý rozpis. |
| **4. Skóre férovosti a únavy** | `FairnessScorer` | Ohodnotí nalezené rozpisy podle rovnoměrnosti zátěže (denní/noční/víkendy a preference) a seřadí je v tabulce. |

---

## 5. Časový plán (16. 12. 2026 – 1. 1. 2027)

| Termín | Fáze | Náplň práce |
| :--- | :--- | :--- |
| **16. – 18. 12.** | **Fáze 0 & 1: Kostra, Git, DB a modely** | Solution + `.csproj`, `Models/`, `InputValidator`, `Database/` (`schema.sql`, `DatabaseManager`), `AvailabilityMatrix`, `RuleEngine`, `ConfigLoader` + testy. |
| **19. – 21. 12.** | **Fáze 2: Základní řešič** | Backtracking v `ShiftWorker` (1 vlákno) + ověření na všech 5 scénářích VO1–R5X. |
| **22. – 25. 12.** | **Fáze 3: Paralelismus a WinForms UI** | `SolverCoordinator` (`ConcurrentQueue`, `ManualResetEventSlim`, `CancellationTokenSource`), `HospitalForm` s živým stavem workerů a ovládáním. |
| **26. – 28. 12.** | **Fáze 4: Logger a rozšířené funkce** | `CrashLogger`, `DoctorInspector`, `RuleTutorForm`, `CrisisSolver`, `FairnessScorer` + testy. |
| **29. – 30. 12.** | **Fáze 5: Dokumentace a `dotnet publish`** | Kompletní `doc/documentation.md`, `README.md`, vytvoření samostatného spuštění v `bin/` a test mimo IDE. |
| **31. 12. – 1. 1.** | **Fáze 6: Finální revize** | Kontrola kódu, hraničních stavů a finální push na GitHub. |
