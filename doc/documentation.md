# Dokumentace projektu: HospitalScheduler

**Název projektu:** HospitalScheduler – Plánování služeb lékařů v nemocnici  
**Autor:** berkort (doplňte celé jméno a školní e-mail)  
**Datum vypracování:** 28. 12. 2026  
**Škola:** SPŠE Ječná  
**Typ projektu:** Školní projekt (Programové vybavení)

---

## 1. Specifikace požadavků

Aplikace řeší univerzální plánování 12hodinových denních a nočních služeb lékařů v nemocnici s využitím vícevláknového paralelního výpočtu.

### Funkční požadavky
- Konfigurace nemocnice, lékařů, jejich kvalifikací, dostupnosti a pravidel přes JSON soubory i za běhu v UI.
- Podpora tří režimů výpočtu: `Unlimited` (všechna řešení), `Limit N` (maximálně N řešení), `Timeout X` (časový limit v sekundách).
- Žádné automatické spuštění výpočtu po startu – čeká na pokyn uživatele.
- Interaktivní ovládání během výpočtu: Start, Pauza, Pokračovat (Resume), Restart, Ukončit.
- Živé zobrazení stavu jednotlivých výpočetních vláken.
- Odolné logování činnosti vláken na disk a ukládání výsledků do SQLite databáze.
- Rozšířené funkce: vyhledávání podle jména lékaře, živá správa pravidel, simulace krizového výpadku a hodnocení férovosti rozpisů.

### Nefunkční požadavky
- Samostatná spustitelnost na školním PC mimo vývojové prostředí (`bin/run.bat`).
- Čitelná a modulární architektura (KISS, SRP, DRY).
- Ověření správnosti pomocí automatizovaných jednotkových testů.

---

## 2. Architektura aplikace

Aplikace je rozdělena do vrstev podle odpovědnosti (SRP):
- **UI vrstva (`UI/`):** `HospitalForm`, `DoctorDetailForm`, `RuleTutorForm` – komunikuje s uživatelem a pomocí `Timer` (200 ms) čte aktuální stav z koordinátora.
- **Řešič (`Solver/`):** `SolverCoordinator` (vzor Coordinator–Worker) rozděluje startovací větve do `ConcurrentQueue` a řídí vlákna `ShiftWorker`.
- **Pravidla (`Rules/`):** `RuleEngine`, `AvailabilityMatrix`, `ICustomRule` (rozšiřitelné rozhraní pro vlastní pravidla).
- **Datové modely (`Models/`):** `Doctor`, `ShiftRequirement`, `DoctorLimit`, `PairRule`, `HospitalConfig`, `ScheduleResult`.
- **Úložiště a databáze (`Database/`, `Storage/`):** `DatabaseManager` (SQLite), `ConfigLoader` (JSON), `CrashLogger` (souborové logy).
- **Rozšířené funkce (`Features/`):** `CrisisSolver`, `FairnessScorer`, `DoctorInspector`, `RuleTutor`.

```mermaid
classDiagram
    class HospitalForm {
        -SolverCoordinator _coordinator
        -DatabaseManager _databaseManager
        +OnStartClick()
        +OnPauseClick()
        +OnResumeClick()
        +OnStopClick()
    }
    class SolverCoordinator {
        -ConcurrentQueue~WorkBranch~ _taskQueue
        -ManualResetEventSlim _pauseEvent
        -CancellationTokenSource _cts
        +Start()
        +Pause()
        +Resume()
        +Stop()
    }
    class ShiftWorker {
        -HospitalConfig _config
        -RuleEngine _ruleEngine
        +GenerateInitialBranches()
        +SolveBranch()
    }
    class RuleEngine {
        +CheckAvailability()
        +CheckShiftRequirements()
        +CheckDoctorLimits()
        +CheckPairRules()
        +IsShiftValid()
    }
    class DatabaseManager {
        +Initialize()
        +CreateRun()
        +SaveSchedule()
        +SaveWorkerLog()
    }
    class CrashLogger {
        +LogEvent()
    }

    HospitalForm --> SolverCoordinator
    HospitalForm --> DatabaseManager
    SolverCoordinator --> ShiftWorker
    SolverCoordinator --> DatabaseManager
    SolverCoordinator --> CrashLogger
    ShiftWorker --> RuleEngine
```

---

## 3. Běh aplikace a synchronizace vláken

```mermaid
sequenceDiagram
    participant U as Uzivatel (HospitalForm)
    participant C as SolverCoordinator
    participant Q as ConcurrentQueue
    participant W as ShiftWorker (Thread 1..N)
    participant DB as DatabaseManager

    U->>C: Start(config, mode, workers)
    C->>DB: CreateRun()
    C->>Q: Enqueue(startovaci vetve)
    C->>W: Spusteni N vlaken
    loop Dokud jsou vetve a neni Cancel
        W->>Q: TryDequeue(vetev)
        W->>W: Backtrack + RuleEngine
        opt Nalezen platny rozpis
            W->>C: HandleSolutionFound()
            C->>DB: SaveSchedule()
        end
    end
    U->>C: Pause()
    C->>W: ManualResetEventSlim.Reset()
    U->>C: Resume()
    C->>W: ManualResetEventSlim.Set()
    U->>C: Stop()
    C->>W: CancellationTokenSource.Cancel()
```

---

## 4. Databázová struktura (SQLite)

Databáze `hospital.db` je definována v DDL skriptu `src/HospitalScheduler/Database/schema.sql`.

```mermaid
erDiagram
    runs ||--o{ schedules : "obsahuje"
    runs ||--o{ worker_logs : "zaznamenava"
    schedules ||--o{ shift_assignments : "ma prirazeni"

    runs {
        INTEGER id PK
        TEXT hospital_name
        TEXT run_mode
        TEXT started_at
        TEXT status
    }
    schedules {
        INTEGER id PK
        INTEGER run_id FK
        REAL fairness_score
        TEXT created_at
    }
    shift_assignments {
        INTEGER id PK
        INTEGER schedule_id FK
        INTEGER day
        TEXT shift_type
        TEXT doctor_name
    }
    worker_logs {
        INTEGER id PK
        INTEGER run_id FK
        INTEGER worker_id
        TEXT event_type
        TEXT message
        TEXT created_at
    }
```

---

## 5. Závislosti a použité technologie

- **Cílová platforma:** .NET 9.0 (`net9.0-windows`), Windows Forms.
- **Standardní knihovna .NET:** `System.Threading`, `System.Collections.Concurrent`, `System.Text.Json`, `System.IO`, `System.Windows.Forms`.
- **NuGet balíčky:**
  - `Microsoft.Data.Sqlite` (`9.0.1`) – práce s lokální SQLite databází.
  - `MSTest.TestFramework` / `MSTest.TestAdapter` (v testovacím projektu `HospitalScheduler.Tests`) – jednotkové testy.

---

## 6. Konfigurace aplikace

Vstupní scénáře jsou uloženy ve formátu **JSON** (např. ve složce `scenarios/`):
- `name` (`string`): název nemocnice / scénáře.
- `total_days` (`int`): počet plánovaných dnů (např. 2, 7, 28).
- `doctors` (`array`): seznam objektů `{ "name", "qualifications", "preferred_shift" }`.
- `shift_requirements` (`array`): `{ "day", "shift_type", "required_count", "min_qualifications", "max_qualifications" }`.
- `doctor_limits` (`array`): `{ "doctor_name", "start_day", "end_day", "min_shifts", "max_shifts", "shift_type_filter", "max_consecutive_days", "max_shifts_per_day", "no_day_after_night", "no_consecutive_nights", "rest_days_after_night", "min_free_weekends" }`.
- `pair_rules` (`array`): `{ "rule_type", "doctors", "allowed_partners", "day_filter" }`.
- `availability_rules` (`array`): `{ "doctor_name", "day", "shift_type", "is_available" }`.

Konfigurace v UI před spuštěním:
- **Režim (`RunMode`):** `Unlimited`, `Limit`, `Timeout`.
- **Hodnota (`N / sek`):** cílový počet řešení pro `Limit` nebo časový limit v sekundách pro `Timeout`.
- **Počet vláken:** výchozí hodnota odpovídá počtu logických jader CPU (`Environment.ProcessorCount`).

---

## 7. Instalace a spuštění

1. Nainstalujte **.NET 9.0 SDK** (Windows x64).
2. Naklonujte repozitář z GitHubu.
3. Pro spuštění **bez IDE** spusťte `bin\run.bat` nebo v terminálu:
   ```powershell
   dotnet run --project src/HospitalScheduler/HospitalScheduler.csproj --configuration Release
   ```

---

## 8. Chybové stavy a jejich ošetření

- **Neplatný nebo chybějící JSON soubor:** `ConfigLoader` vyhodí `FileNotFoundException` nebo `InvalidOperationException`, UI zobrazí chybovou hlášku bez pádu aplikace.
- **Neplatné hodnoty v konfiguraci:** `InputValidator` kontroluje `null`, prázdné řetězce a záporné hodnoty (`ArgumentException`, `ArgumentOutOfRangeException`).
- **Nesplnitelná situace (např. R5X):** Metoda `HasEnoughAvailableDoctorsForAllDays()` odhalí nedostatek personálu ještě před spuštěním backtrackingu a výpočet okamžitě vrátí 0 řešení.
- **Pád systému uprostřed výpočtu:** `CrashLogger` zapisuje události a pravidelné heartbeat záznamy každého vlákna do samostatných souborů (`logs/run_.../worker_<id>.log`) s voláním `Flush(flushToDisk: true)` a `DatabaseManager` používá transakce.

---

## 9. Testování a validace

Testy jsou implementovány v projektu `test/HospitalScheduler.Tests` pomocí frameworku **MSTest** (`dotnet test`):
- **`RuleEngineTests` (6 testů):** validace modelů, blokování v `AvailabilityMatrix`, kvalifikace a párová pravidla, zákaz denní směny po noční, načtení JSON, uložení a dotazování v SQLite.
- **`SolverTests` (5 testů):** ověření všech 5 modelových scénářů (`VO1` = 4 rozpisy, `VT2` = platné rozpisy, `VU3` = 10 rozpisů, `O4V` = 1 měsíční rozpis, `R5X` = 0 rozpisů).
- **`CoordinatorTests` (3 testy):** paralelní běh `VO1`, dodržení `Limit` na `VU3`, funkčnost `Pause`, `Resume` a `Stop`.
- **`FeaturesTests` (4 testy):** `CrashLogger` zápis na disk, `FairnessScorer` řazení, `CrisisSolver` hledání záskoku, `DoctorInspector` a `RuleTutor`.

**Poslední výsledek `dotnet test`:** 18 / 18 testů úspěšných (0 neúspěšných).

---

## 10. Přehled verzí, známé chyby a licence

- **Verze 1.0 (28. 12. 2026):** Kompletní funkční verze s WinForms UI, paralelním řešičem, SQLite databází, logováním a rozšířenými funkcemi.
- **Známá omezení:**
  - V režimu `Unlimited` na velkých scénářích s miliony kombinací je nutné počítat s dlouhou dobou výpočtu (doporučeno použít `Limit` nebo `Timeout`).
  - Seznam v UI zobrazuje prvních 200 nalezených rozpisů pro zachování plynulosti uživatelského rozhraní (všechny nalezené rozpisy jsou však uloženy v databázi).
- **Licence:** Školní projekt vytvořený pro výukové účely na SPŠE Ječná.
