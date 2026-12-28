# HospitalScheduler – Plánování služeb lékařů v nemocnici

Vícevláknová desktopová aplikace v jazyce **C# (.NET 9, Windows Forms)** pro generování, vyhledávání a analýzu přípustných rozpisů 12hodinových (denních a nočních) směn lékařů v nemocnici.

## Hlavní funkce
- **Skutečné paralelní zpracování:** Rozdělení startovacích větví do `ConcurrentQueue` a paralelní výpočet na více jádrech CPU bez GIL (`SolverCoordinator` + `ShiftWorker`).
- **Univerzální systém pravidel (`RuleEngine`):**
  - Matice dostupnosti (`AvailabilityMatrix`) – dovolené, konference, pouze denní/noční směny.
  - Požadavky na směny (`ShiftRequirement`) – počet lékařů a minimální/maximální počty atestací.
  - Limity a odpočinek (`DoctorLimit`) – min/max směn, zákaz denní po noční, volné víkendy, max dnů v řadě.
  - Vztahy mezi lékaři (`PairRule`) – zákazy společné služby, povinný dohled, víkendové výjimky.
  - Rozhraní `ICustomRule` pro vlastní jednorázové výjimky.
- **Režimy výpočtu:** `Unlimited` (všechna řešení), `Limit N` (prních N řešení), `Timeout X` (časový limit v sekundách).
- **Interaktivní ovládání za běhu:** Start, Pauza, Pokračovat (Resume), Restart, Ukončení výpočtu, živý přehled činnosti jednotlivých vláken.
- **Rozšířené funkce:**
  - Vyhledávání lékařů podle jména a úprava dostupnosti (`DoctorInspector` + `DoctorDetailForm`).
  - Živá správa pravidel za běhu (`RuleTutor` + `RuleTutorForm`).
  - Simulace krizového výpadku / náhlé nemoci (`CrisisSolver`).
  - Skóre únavy a férovosti rozpisů (`FairnessScorer`).
- **Persistence a logování:** Ukládání běhů, rozpisů a logů do SQLite (`hospital.db`) a per-worker logy s okamžitým zápisem na disk (`CrashLogger`).

## Struktura projektu
```text
├── bin/run.bat                        # Spuštění aplikace mimo IDE
├── doc/documentation.md               # Kompletní projektová dokumentace
├── scenarios/                         # Testovací scénáře (VO1, VT2, VU3, O4V, R5X)
├── src/HospitalScheduler/             # Zdrojové kódy aplikace
└── test/HospitalScheduler.Tests/      # Jednotkové testy (MSTest)
```

## Požadavky a spuštění mimo IDE
- **Požadavky:** .NET 9.0 SDK (`net9.0-windows`) na Windows.
- **Spuštění aplikace:** Spusťte `bin\run.bat` nebo v příkazové řádce:
  ```powershell
  dotnet run --project src/HospitalScheduler/HospitalScheduler.csproj --configuration Release
  ```
- **Spuštění testů:**
  ```powershell
  dotnet test
  ```

Podrobná technická dokumentace je v souboru [doc/documentation.md](doc/documentation.md).
