<!-- IMPL-REVIEW-REPORT -->
# Przegląd implementacji: SQL walking skeleton (F-01)

> Polskie tłumaczenie raportu `impl-review.md` z 2026-12-06. Oba pliki zawierają te same ustalenia. Triage można wznowić z każdego z nich, ale decyzje trzeba wpisać w obu, żeby się nie rozjechały.

- **Plan**: context/changes/sql-walking-skeleton/plan.md
- **Zakres**: cały plan
- **Przejrzane fazy**: 1, 2, 3
- **Data**: 2026-12-06
- **Werdykt**: NEEDS ATTENTION
- **Ustalenia**: 0 critical, 3 warnings, 7 observations

Przejrzany diff: `2048d86^..c6705ea` (PR-y #36, #37, #38). Pliki czytane w stanie z `c6705ea`. Pominięty `.claude/**`, czyli commit fd3f9fa z narzędziami 10x. Każde ustalenie sprawdziłem też na obecnym `main` (`fee0d04`) i każde nadal tam występuje.

Kryteria automatyczne uruchomione ponownie 2026-12-06:

- graf jobów deployu: test → image ∥ migrate → deploy-api → deploy-client;
- bundle migracji buduje się tak samo jak w jobie;
- `docker compose config` jest poprawny, a kontener `healthy`;
- testy health i blokady startu: 5/5;
- firewall Azure SQL ma tylko `AllowAzureServices`;
- startup probe ma `timeoutSeconds` 10, readiness 3;
- CI na PR-ze zielone na 2339ca3 i 129a0dd.

## Werdykty

| Wymiar | Werdykt |
|-----------|---------|
| Plan Adherence | WARNING |
| Scope Discipline | PASS |
| Safety & Quality | WARNING |
| Architecture | PASS |
| Pattern Consistency | PASS |
| Success Criteria | PASS |

Uwagi: każdy kontrakt z trzech faz zgadza się z kodem i pipeline'em. Dodatki spoza planu są nieszkodliwe:

- `efbundle` w `.gitignore`;
- wiersz o 503 w tabeli endpointów w README;
- dodatkowe diagnozy w runbooku (40615 i `AuthorizationFailed`);
- `--max-time 10` przy curl po IP runnera.

Granice z „What We're NOT Doing” zostały zachowane:

- `Migrate` wywołuje tylko kod testów;
- tożsamość aplikacji nie ma uprawnień DDL;
- liczba replik, ingress i SKU bez zmian;
- brak Data Protection;
- brak interfejsu w Application nad `AppDbContext`.

## Ustalenia

### F1 — Sprzątanie reguły firewalla może ją zostawić i mimo to przejść

- **Waga**: ⚠️ WARNING
- **Wpływ**: 🏃 LOW — szybka decyzja; poprawka oczywista i wąska
- **Wymiar**: Safety & Quality
- **Miejsce**: .github/workflows/deploy.yml:148-156 (job migrate w :93)
- **Szczegóły**: Krok sprzątający wywołuje `firewall-rule show … 2>/dev/null` i każdy błąd traktuje jako „nie ma reguły”. Gdy token az wygaśnie, Azure ograniczy żądania albo zawiedzie sieć, krok wypisze „No firewall rule … to delete” i zakończy się kodem 0, a stderr zostanie ukryty. Żaden job nie ma `timeout-minutes`, więc zawieszony `./efbundle` (zablokowany token albo połączenie) może działać do domyślnych 360 minut GitHuba. Sprzątanie uruchomi się wtedy ze starymi poświadczeniami i po cichu zostawi otwartą regułę `gh-<run>`. Nikt się o tym nie dowie, bo runbook opisuje tylko reguły po anulowanych runach.
- **Poprawka**: Dodać `timeout-minutes: 15` do `migrate` (i do `deploy-api`). W sprzątaniu tylko `ResourceNotFound` traktować jako „nie ma reguły”: wywołać `delete`, a przy każdym innym błędzie zakończyć krok niepowodzeniem.
- **Decyzja**: SKIPPED

### F2 — Port `sa` lokalnego SQL Servera jest otwarty na wszystkich interfejsach

- **Waga**: ⚠️ WARNING
- **Wpływ**: 🏃 LOW — szybka decyzja; poprawka oczywista i wąska
- **Wymiar**: Safety & Quality
- **Miejsce**: docker-compose.yml:13
- **Szczegóły**: `"1433:1433"` nasłuchuje na 0.0.0.0. Na laptopie we wspólnym albo publicznym Wi-Fi konto `sa` z hasłem wybranym przez dewelopera jest osiągalne z sieci. Na Linuksie reguły iptables Dockera dodatkowo omijają ufw. Connection string w README i tak używa `localhost`.
- **Poprawka**: Nasłuchiwać tylko na loopbacku: `"127.0.0.1:1433:1433"`.
- **Decyzja**: FIXED — `docker-compose.yml` mapuje `127.0.0.1:1433:1433`

### F3 — Plan i runbook nie wymieniają kroku restore dodanego w a2b773d

- **Waga**: ⚠️ WARNING
- **Wpływ**: 🏃 LOW — szybka decyzja; poprawka oczywista i wąska
- **Wymiar**: Plan Adherence
- **Miejsce**: context/deployment/runbook.md:37; context/changes/sql-walking-skeleton/plan.md:316-324; context/changes/deployment/deployment-plan.md:333
- **Szczegóły**: `dotnet ef migrations bundle` buduje bez restore. Dlatego pierwszy deploy po merge (run 47600882666) padł na świeżym runnerze z NETSDK1004. Commit a2b773d dodał do joba `migrate` krok `dotnet restore src/ZgloszeniaWspolnoty.Api` (`deploy.yml:114-117`) i kod jest poprawny. Trzy dokumenty nadal przechodzą od `dotnet tool restore` prosto do bundle:
  - linia „Steps” w runbooku, czyli dokument dla operatora;
  - lista kroków fazy 3 w planie;
  - szkic w deployment-plan.

  Kryterium 3.2 („bundle buduje się lokalnie tak samo jak w jobie”) sprawdzało checkout po restore, więc nie mogło tego wychwycić. Do tego w deployment-plan, w fazie 7, zostało nieaktualne zdanie „Production verification follows the merge of that change's PR”.
- **Poprawka**: Dopisać krok restore do linii „Steps” w runbooku i notatkę o odstępstwie do zmiany 2 fazy 3 w planie. Odświeżyć nieaktualne zdanie w deployment-plan. Kandydat na wpis w lessons: lokalne sprawdzenie kroku CI na przygotowanym checkoucie nie dowodzi, że zadziała na świeżym runnerze.
- **Decyzja**: FIXED — linia „Steps” i lokalne polecenie bundle w runbooku mają `dotnet restore`; w planie (faza 3, zmiana 2) jest notatka o odstępstwie; szkic w deployment-plan zaktualizowany, nieaktualne zdanie o weryfikacji zastąpione

### F4 — Timeout readiness probe jest krótszy niż sprawdzenie bazy

- **Waga**: 💡 OBSERVATION
- **Wpływ**: 🔎 MEDIUM — realny kompromis; warto się zastanowić
- **Wymiar**: Safety & Quality
- **Miejsce**: infra/azure/containerapp.probes.yaml:17-23; src/ZgloszeniaWspolnoty.Api/Program.cs (Timeout sprawdzenia bazy: 8 s)
- **Szczegóły**: Plan celowo zostawił timeout readiness na 3 s, bo po starcie pula połączeń jest już rozgrzana. Przy 0–1 replice trzy kolejne wywołania `/health` dłuższe niż 3 s oznaczą jedyną replikę jako niegotową. Przyczyną może być ograniczanie DTU w planie Basic, połączenie z puli otwarte ponownie ze świeżym tokenem Entra albo opóźnienie między regionami. Całe API, łącznie z `/api/auth`, odpowiada wtedy 503, dopóki replika nie wróci.
- **Poprawka A ⭐ Zalecana**: Za Twoją zgodą podnieść `timeoutSeconds` readiness do 10 (więcej niż 8 s sprawdzenia), w działającej aplikacji i w `containerapp.probes.yaml`.
  - Zaleta: każdy zewnętrzny timeout jest wtedy dłuższy od sprawdzenia. Tę samą zasadę plan zastosował do startup probe i smoke testu.
  - Koszt: naprawdę zawieszona replika zostanie zauważona kilka sekund później.
  - Pewność: MED, bo nie zaobserwowano jeszcze żadnych błędów readiness; to poprawka zapobiegawcza.
  - Niesprawdzone: rzeczywisty rozkład czasów `/health` w produkcji.
- **Poprawka B**: Zostawić 3 s, opisać ten kompromis w runbooku i wrócić do tematu, gdy logi pokażą błędy readiness.
  - Zaleta: bez zmian w Azure.
  - Koszt: pierwszym sygnałem może być przerwa widoczna dla użytkowników.
  - Pewność: HIGH, bo zachowanie jest zrozumiałe.
  - Niesprawdzone: to samo co w A.
- **Decyzja**: FIXED (Poprawka A) — readiness `timeoutSeconds` 10 w działającej aplikacji za zgodą (rewizja `--0000011` Healthy, wszystkie 5 sekretów zostało) i w `containerapp.probes.yaml`; runbook i deploy-plan zaktualizowane

### F5 — Tożsamość CI może czytać wszystkie dane produkcyjne

- **Waga**: 💡 OBSERVATION
- **Wpływ**: 🏃 LOW — szybka decyzja; poprawka oczywista i wąska
- **Wymiar**: Safety & Quality
- **Miejsce**: infra/azure/sql/ci-migrations-user.sql:19-20
- **Szczegóły**: Oprócz `db_ddladmin` aplikacja CI dostaje `db_datareader` i `db_datawriter`, więc może czytać dane mieszkańców, w tym dane osobowe. Zapis do `__EFMigrationsHistory` i przyszłe migracje danych wymagają prawa zapisu. Odczyt każdej tabeli to więcej, niż potrzeba. Ta sama aplikacja jest Contributorem na grupie zasobów i w praktyce może zmienić administratora Entra serwera SQL, więc dodatkowe ryzyko jest niewielkie.
- **Poprawka**: Opisać ten kompromis w runbooku (sekcja o użytkowniku bazy dla CI) albo odebrać `db_datareader`, dopóki migracja danych go nie wymaga.
- **Decyzja**: FIXED — kompromis opisany w runbooku (sekcja o użytkowniku bazy dla CI); role bez zmian

### F6 — IP runnera z zewnętrznej usługi trafia do reguły bez walidacji

- **Waga**: 💡 OBSERVATION
- **Wpływ**: 🏃 LOW — szybka decyzja; poprawka oczywista i wąska
- **Wymiar**: Safety & Quality
- **Miejsce**: .github/workflows/deploy.yml:135
- **Szczegóły**: `IP=$(curl -sf --max-time 10 https://api.ipify.org)` trafia prosto do reguły firewalla. Dziwna albo podmieniona odpowiedź otworzyłaby serwer na inny adres. Samo w sobie nie da się tego wykorzystać, bo serwer przyjmuje tylko logowanie Entra.
- **Poprawka**: Sprawdzić `$IP` wzorcem IPv4, a przy niezgodności zakończyć krok błędem.
- **Decyzja**: SKIPPED

### F7 — Tag obrazu SQL Server nie jest przypięty

- **Waga**: 💡 OBSERVATION
- **Wpływ**: 🏃 LOW — szybka decyzja; poprawka oczywista i wąska
- **Wymiar**: Safety & Quality
- **Miejsce**: docker-compose.yml:6; tests/ZgloszeniaWspolnoty.Api.IntegrationTests/ApiFactory.cs:17
- **Szczegóły**: Nowa aktualizacja zbiorcza `mssql/server:2022-latest` może bez żadnego commita zmienić zachowanie testów albo zepsuć `/opt/mssql-tools18`, z którego korzysta healthcheck w compose.
- **Poprawka**: Przypiąć w obu miejscach jeden tag CU, np. `2022-CU<n>-ubuntu-22.04`.
- **Decyzja**: FIXED + ACCEPTED-AS-RULE: Floating SQL Server image tag in compose and tests — przypięty `2022-CU27-GDR2-ubuntu-22.04` (ten sam digest co `2022-latest` 2026-12-06) w docker-compose.yml i ApiFactory; testy integracyjne 30/30

### F8 — Anulowanie deployu pomija wycofanie obrazu

- **Waga**: 💡 OBSERVATION
- **Wpływ**: 🏃 LOW — szybka decyzja; poprawka oczywista i wąska
- **Wymiar**: Safety & Quality
- **Miejsce**: .github/workflows/deploy.yml:208
- **Szczegóły**: Problem istniał przed tą zmianą, która dotknęła tylko curl w smoke teście. Warunek `if: failure() && env.PREV != ''` nie zadziała przy anulowaniu. Anulowanie w trakcie smoke testu zostawia więc nowy, niesprawdzony obraz w produkcji.
- **Poprawka**: `if: (failure() || cancelled()) && env.PREV != ''`.
- **Decyzja**: FIXED — krok wycofania działa przy `(failure() || cancelled()) && env.PREV != ''`

### F9 — Dokumentacja nie mówi, że testy wymagają Dockera

- **Waga**: 💡 OBSERVATION
- **Wpływ**: 🏃 LOW — szybka decyzja; poprawka oczywista i wąska
- **Wymiar**: Safety & Quality
- **Miejsce**: README.md (sekcje „Testy” i „Wymagania”)
- **Szczegóły**: Od fazy 2 `dotnet test` uruchamia przez Testcontainers kontener SQL Server, więc Docker musi działać. „Wymagania” wspominają Dockera tylko przy lokalnej bazie, a „Testy” wcale.
- **Poprawka**: Jedno zdanie w „Testy” (i w „Wymaganiach”) README: testy integracyjne wymagają uruchomionego Dockera i współdzielą jeden kontener SQL Server.
- **Decyzja**: FIXED — README („Wymagania” i „Testy”) mówi, że testy integracyjne wymagają działającego Dockera i współdzielą jeden kontener SQL Server z Testcontainers

### F10 — ApiFactory zamyka kontener przed hostami testowymi

- **Waga**: 💡 OBSERVATION
- **Wpływ**: 🏃 LOW — szybka decyzja; poprawka oczywista i wąska
- **Wymiar**: Safety & Quality
- **Miejsce**: tests/ZgloszeniaWspolnoty.Api.IntegrationTests/ApiFactory.cs:44-48
- **Szczegóły**: `IAsyncLifetime.DisposeAsync` najpierw zamyka kontener SQL, a dopiero potem wywołuje `base.DisposeAsync()`, czyli zamyka hosty. Usługi w tle, które jeszcze działają przy zamykaniu hosta, trafią na nieistniejącą bazę i zapiszą w logu niepotrzebne błędy.
- **Poprawka**: Najpierw wywołać `base.DisposeAsync()`, potem zamknąć kontener.
- **Decyzja**: FIXED — `ApiFactory` zamyka najpierw hosty (`base.DisposeAsync()`), potem kontener
