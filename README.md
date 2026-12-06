# Zgłoszenia Wspólnoty

Aplikacja webowa do zgłaszania i obsługi usterek we wspólnocie mieszkaniowej.

Dziś zgłoszenia trafiają do zarządcy głównie telefonicznie: nie zostawiają śladu, gubią się, ta sama awaria jest zgłaszana wiele razy, a mieszkaniec nie wie, kiedy ktoś się nią zajmie. Aplikacja daje każdemu zgłoszeniu trwały zapis, priorytet P1–P4, termin reakcji (SLA) i widoczny status.

> **Status:** wczesny etap MVP (termin: 2027-01-10). W repozytorium jest szkielet rozwiązania (Clean Architecture) wdrożony w Azure, z bazą danych Azure SQL. Funkcje biznesowe opisane niżej są w trakcie realizacji.

## Najważniejsze funkcje (MVP)

**Mieszkaniec**
- loguje się (konta zakłada administracja, bez samodzielnej rejestracji),
- zgłasza usterkę z opisem i miejscem,
- od razu widzi potwierdzenie, priorytet P1–P4 lub „Do oceny” oraz termin docelowy,
- przy zagrożeniu (np. dym, gaz, zalanie) dostaje kartę bezpieczeństwa z instrukcją, co zrobić od razu,
- przegląda wspólną listę zgłoszeń wspólnoty (bez danych zgłaszającego) i ich statusy.

**Zarządca**
- widzi zgłoszenia posortowane według pilności terminu SLA,
- zmienia statusy (Nowe → Przyjęte → W realizacji → Zamknięte, plus Odrzucone),
- koryguje priorytet i ocenia zgłoszenia „Do oceny”, opcjonalnie z podpowiedzią AI,
- dostaje e-mail natychmiast po pojawieniu się zgłoszenia P1.

**Pracownik administracji**
- zakłada konta użytkowników,
- wprowadza zgłoszenie w imieniu mieszkańca, który zadzwonił.

Pełne wymagania: [`context/foundation/prd.md`](context/foundation/prd.md).

## Technologie

| Obszar | Wybór |
|---|---|
| Backend | ASP.NET Core Web API (.NET 10), kontrolery |
| Frontend | Blazor WebAssembly (standalone) |
| Komponenty UI | MudBlazor (MIT, Material Design), jedyna biblioteka komponentów klienta |
| Kontrakt API | projekt `Contracts`, wspólne DTO dla API i klienta |
| Aktualizacje na żywo | ASP.NET Core SignalR (silnie typowane huby) *(planowane)* |
| Baza danych | Azure SQL / SQL Server, EF Core *(planowane)* |
| Uwierzytelnianie | ASP.NET Core Identity + własne tokeny JWT (15 min) z rotowanym tokenem odświeżania (12 h) |
| AI | Azure OpenAI (UE) przez `Microsoft.Extensions.AI`, podpowiedź triage; dostawca wybierany w konfiguracji, OpenRouter tylko lokalnie do porównywania modeli na danych syntetycznych *(planowane)* |
| E-mail | SendGrid, alert P1 *(planowane)* |
| Testy | xUnit, `WebApplicationFactory` (testy integracyjne API) |
| Hosting | API: Azure Container Apps; klient: Azure Static Web Apps |
| CI/CD | GitHub Actions: CI na PR, wdrożenie po merge do `main` (OIDC, bez haseł) |

Uzasadnienie wyboru: [`context/foundation/tech-stack.md`](context/foundation/tech-stack.md).

## Architektura

API i klient to **dwie niezależne usługi** działające pod różnymi adresami. Klient komunikuje się z API przez HTTP (CORS). Aktualizacje na żywo przez SignalR są planowane.

Rozwiązanie stosuje pragmatyczną Clean Architecture, a zależności wskazują do środka:

```
Api ──► Application ──► Domain
 │           ▲
 └──► Infrastructure
Client ──► Contracts ◄── Application, Api
```

- bez MediatR, bez pełnego CQRS i bez generycznego repozytorium nad EF Core,
- reguły domenowe (priorytety, SLA, duplikaty) trafiają do `Domain`, bez zależności zewnętrznych.

## Struktura repozytorium

```
src/
  ZgloszeniaWspolnoty.Api             Web API, kontrolery, composition root
  ZgloszeniaWspolnoty.Application     przypadki użycia, interfejsy
  ZgloszeniaWspolnoty.Domain          encje i reguły domenowe
  ZgloszeniaWspolnoty.Infrastructure  EF Core, Identity, integracje zewnętrzne
  ZgloszeniaWspolnoty.Contracts       DTO i kontrakty wspólne dla API i klienta
  ZgloszeniaWspolnoty.Client          Blazor WebAssembly
tests/
  ZgloszeniaWspolnoty.Domain.Tests           testy jednostkowe domeny
  ZgloszeniaWspolnoty.Api.IntegrationTests   testy integracyjne API
  ZgloszeniaWspolnoty.Client.Tests           testy jednostkowe logiki klienta (bez renderowania komponentów)
context/                                   PRD, stack, notatki (dokumentacja projektu)
```

## Wymagania

- [.NET SDK 10.0.404](https://dotnet.microsoft.com/download/dotnet/10.0) lub nowszy 10.0.x (wersja przypięta w `global.json`)
- IDE: JetBrains Rider, Visual Studio 2026 lub VS Code z rozszerzeniem C# Dev Kit
  (Visual Studio 2022 nie obsługuje .NET 10)
- Docker Desktop: lokalny SQL Server 2022 działa w kontenerze (docker compose), a testy integracyjne uruchamiają własny kontener SQL Server (Testcontainers). Na Macu z Apple Silicon obraz `linux/amd64` uruchamia się przez Rosettę, więc w Docker Desktop musi być włączona opcja „Use Rosetta for x86_64/amd64 emulation on Apple Silicon”

Windows:

```bash
winget install Microsoft.DotNet.SDK.10
```

## Konfiguracja na nowej maszynie

```bash
git clone https://github.com/msdevpl/10xDevs4.git
cd 10xDevs4
dotnet dev-certs https --trust     # potrzebne tylko dla profilu https
dotnet build ZgloszeniaWspolnoty.slnx
```

Repozytorium wymusza końce linii LF (`.gitattributes`) i wspólny styl kodu (`.editorconfig`), więc działa tak samo na Windows i macOS.

## Uruchomienie

API i klienta uruchamia się w dwóch osobnych terminalach:

```bash
# Terminal 1: API, http://localhost:5103
dotnet run --project src/ZgloszeniaWspolnoty.Api --launch-profile http

# Terminal 2: klient, http://localhost:5127 (otworzy przeglądarkę)
dotnet run --project src/ZgloszeniaWspolnoty.Client --launch-profile http
```

Zamiast `dotnet run` można użyć `dotnet watch`, który przeładowuje aplikację po zmianach w kodzie.

### Baza danych (lokalnie)

Lokalnie API korzysta z SQL Server 2022 w kontenerze. Jednorazowa konfiguracja, taka sama na macOS i Windows:

```bash
# 1. Hasło administratora (sa) bazy. Plik .env nie trafia do repozytorium.
cp .env.example .env               # potem ustaw w .env MSSQL_SA_PASSWORD

# 2. Start kontenera (dane przetrwają restart w wolumenie sqlserver-data)
docker compose up -d

# 3. Connection string dla API, w user-secrets (to samo hasło co w .env)
dotnet user-secrets set ConnectionStrings:Default "Server=localhost,1433;Database=ZgloszeniaWspolnoty;User Id=sa;Password=<hasło>;TrustServerCertificate=True" --project src/ZgloszeniaWspolnoty.Api

# 4. Narzędzie dotnet-ef w wersji przypiętej w .config/dotnet-tools.json
dotnet tool restore

# 5. Utworzenie bazy i zastosowanie migracji
dotnet ef database update --project src/ZgloszeniaWspolnoty.Infrastructure --startup-project src/ZgloszeniaWspolnoty.Api
```

Hasło musi spełniać politykę SQL Server (co najmniej 8 znaków z trzech z czterech grup: wielkie litery, małe litery, cyfry, symbole). Przy słabszym haśle kontener kończy pracę zaraz po starcie, a `docker compose logs sqlserver` pokazuje przyczynę.

Na co dzień wystarczy `docker compose up -d` przed uruchomieniem API i `docker compose stop` po pracy. `docker compose down -v` usuwa także wolumen z danymi.

Nowa migracja po zmianie modelu EF Core:

```bash
dotnet ef migrations add <NazwaMigracji> --project src/ZgloszeniaWspolnoty.Infrastructure --startup-project src/ZgloszeniaWspolnoty.Api --output-dir Persistence/Migrations
dotnet ef database update --project src/ZgloszeniaWspolnoty.Infrastructure --startup-project src/ZgloszeniaWspolnoty.Api
```

Migracje trafiają do `src/ZgloszeniaWspolnoty.Infrastructure/Persistence/Migrations`. `.editorconfig` oznacza ten katalog jako kod generowany, więc `dotnet format` go pomija i po `migrations add` nie trzeba niczego poprawiać ręcznie. Migracje mają być wyłącznie addytywne: wycofanie wdrożenia uruchamia starszy kod na nowym schemacie.

Tabele kont (ASP.NET Core Identity i `RefreshTokens`) leżą w schemacie `identity`, pozostałe tabele i `__EFMigrationsHistory` w `dbo`. Migracja `AddIdentityAndRefreshTokens` została wygenerowana ponownie pod tą samą nazwą, już ze schematem `identity`. Kto zastosował lokalnie jej wcześniejszą wersję (tabele kont w `dbo`), najpierw ją wycofuje, a potem stosuje migracje od nowa (lokalne konta zostaną usunięte, seeder założy je przy następnym starcie API):

```bash
dotnet ef database update InitialCreate --project src/ZgloszeniaWspolnoty.Infrastructure --startup-project src/ZgloszeniaWspolnoty.Api
dotnet ef database update --project src/ZgloszeniaWspolnoty.Infrastructure --startup-project src/ZgloszeniaWspolnoty.Api
```

Alternatywnie można usunąć lokalną bazę (`docker compose down -v`, potem `docker compose up -d`) i zastosować migracje od zera.

### Klucz JWT (lokalnie)

API podpisuje tokeny dostępu kluczem `Jwt:SigningKey` i bez niego nie wystartuje (błąd walidacji konfiguracji przy starcie). Klucz musi mieć co najmniej 32 znaki i trafia wyłącznie do user-secrets, nigdy do `appsettings*.json`:

```bash
# macOS / Linux
dotnet user-secrets set Jwt:SigningKey "$(openssl rand -base64 48)" --project src/ZgloszeniaWspolnoty.Api

# Windows (PowerShell)
dotnet user-secrets set Jwt:SigningKey ([Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))) --project src/ZgloszeniaWspolnoty.Api
```

Zmiana klucza unieważnia wydane tokeny dostępu, ale nie tokeny odświeżania (te są w bazie).

### Konta startowe (lokalnie)

Konta do logowania tworzy API przy starcie, na podstawie sekcji `SeedAccounts` w konfiguracji. Brakujące konta zakłada, a istniejących nie zmienia (ani hasła, ani roli, ani nazwy). Role: `Resident` (mieszkaniec), `Staff` (pracownik administracji), `Manager` (zarządca). Najpierw trzeba zastosować migracje (`dotnet ef database update`, krok 5 wyżej).

Konta wczytuje się do user-secrets jednym poleceniem z pliku JSON. Plik trzymaj **poza repozytorium** (np. w katalogu domowym), bo zawiera hasła. Przykład z danymi syntetycznymi, po jednym koncie na rolę (zamiast `<hasło>` wpisz własne hasła):

```json
{
  "SeedAccounts": [
    { "Email": "mieszkaniec@example.test", "DisplayName": "Anna Mieszkanka", "Role": "Resident", "Password": "<hasło>" },
    { "Email": "pracownik@example.test", "DisplayName": "Piotr Pracownik", "Role": "Staff", "Password": "<hasło>" },
    { "Email": "zarzadca@example.test", "DisplayName": "Zofia Zarządczyni", "Role": "Manager", "Password": "<hasło>" }
  ]
}
```

```bash
# dotnet user-secrets set czyta JSON ze standardowego wejścia; pozostałe sekrety (np. connection string) zostają
cat ~/seed-accounts.json | dotnet user-secrets set --project src/ZgloszeniaWspolnoty.Api
dotnet user-secrets list --project src/ZgloszeniaWspolnoty.Api   # kontrola: klucze SeedAccounts:0:Email itd.
```

Hasło musi mieć co najmniej 6 znaków, wielką i małą literę, cyfrę oraz znak niealfanumeryczny. Wpis ze zbyt słabym hasłem albo nieznaną rolą API pomija i zapisuje błąd w logu (z numerem wpisu, bez e-maila i hasła), a pozostałe konta tworzy. Przy pierwszym starcie log pokazuje `Seed account 0 (Resident) created.`, przy kolejnych `... already exists; skipped.`

### Logowanie w aplikacji (lokalnie)

Przy działającym API i kliencie (sekcja „Uruchomienie”) otwórz `http://localhost:5127` i zaloguj się e-mailem i hasłem jednego z kont startowych z user-secrets. Każda rola trafia po zalogowaniu na swój ekran:

| Adres | Kto | Co pokazuje |
|---|---|---|
| `/logowanie` | każdy | formularz logowania; zalogowanego użytkownika od razu przekierowuje dalej |
| `/` | każdy | przekierowanie: mieszkaniec na `/zgloszenia`, zarządca na `/kolejka`, pracownik administracji na `/administracja`, niezalogowany na `/logowanie` |
| `/zgloszenia` | mieszkaniec (`Resident`) | powitanie z `GET /api/me` i zapowiedź zgłaszania usterek |
| `/kolejka` | zarządca (`Manager`) | powitanie z `GET /api/me` i zapowiedź kolejki zgłoszeń według SLA |
| `/administracja` | pracownik administracji (`Staff`) | powitanie z `GET /api/me` i zapowiedź zakładania kont |
| `/brak-dostepu` | zalogowany | informacja o braku uprawnień z odnośnikiem do własnego ekranu |

Ekran innej roli pokazuje „Brak dostępu”. Niezalogowany użytkownik, który otworzy chroniony adres, trafia na `/logowanie`, a po zalogowaniu wraca pod ten adres.

Sesja (tokeny i dane użytkownika) jest w `sessionStorage` przeglądarki: przetrwa odświeżenie strony (F5), a kończy się z zamknięciem karty. Klient sam dołącza token dostępu do żądań, odświeża go 30 s przed wygaśnięciem, a po odrzuconym odświeżeniu wylogowuje i wraca do `/logowanie`. Odświeżanie można sprawdzić, skracając lokalnie ważność tokenu dostępu do minuty:

```bash
dotnet run --project src/ZgloszeniaWspolnoty.Api --launch-profile http -- --Jwt:AccessTokenMinutes=1
```

Po zalogowaniu i odczekaniu dwóch minut ekran roli nadal pobiera dane, a w zakładce Network jest jedno żądanie `refresh`.

### Sprawdzenie logowania

Logowanie najprościej sprawdzić plikiem `.http` w `src/ZgloszeniaWspolnoty.Api`, przy działającym API. Plik wysyła po kolei: logowanie, `/api/me`, odświeżenie tokenu, wylogowanie i odświeżenie po wylogowaniu (401). Edytory przekazują tokeny między żądaniami różną składnią, dlatego są dwa pliki z tymi samymi żądaniami. Zmieniając żądania, popraw oba.

| Plik | Edytor | Skąd bierze e-mail i hasło |
|---|---|---|
| `ZgloszeniaWspolnoty.Api.http` | Visual Studio (17.12+), VS Code z rozszerzeniem REST Client | `src/ZgloszeniaWspolnoty.Api/.env` |
| `ZgloszeniaWspolnoty.Api.rider.http` | Rider | `src/ZgloszeniaWspolnoty.Api/http-client.private.env.json`, środowisko `dev` |

Oba pliki z danymi są w `.gitignore`. Wpisz do nich e-mail i hasło jednego z kont startowych z user-secrets. Nigdy nie wpisuj tych danych w same pliki `.http`.

`src/ZgloszeniaWspolnoty.Api/.env` (Visual Studio, VS Code):

```
HTTP_LOGIN_EMAIL=mieszkaniec@example.test
HTTP_LOGIN_PASSWORD=<hasło>
```

`src/ZgloszeniaWspolnoty.Api/http-client.private.env.json` (Rider; przy uruchamianiu wybierz środowisko `dev`):

```json
{
  "dev": {
    "email": "mieszkaniec@example.test",
    "password": "<hasło>"
  }
}
```

Przydatne adresy API:

| Adres | Opis |
|---|---|
| `GET /health` | stan API i połączenia z bazą danych (`Healthy` albo `Unhealthy` z kodem 503), z niego korzysta klient; bez logowania |
| `POST /api/auth/login` | logowanie e-mailem i hasłem; zwraca token dostępu, token odświeżania i dane użytkownika. Błędne dane i blokada konta (5 nieudanych prób, 5 minut): 401 z komunikatem w `title` |
| `POST /api/auth/refresh` | nowa para tokenów za token odświeżania; stary token przestaje działać, a jego ponowne użycie unieważnia całą sesję (401) |
| `POST /api/auth/logout` | wylogowanie: unieważnia token odświeżania i całą jego sesję; zawsze 204 |
| `GET /api/me` | zalogowany użytkownik (e-mail, nazwa, rola); wymaga nagłówka `Authorization: Bearer <token>` |
| `/openapi/v1.json` | opis API (tylko w trybie Development); bez logowania |

Każdy inny adres API wymaga zalogowania (polityka domyślna). Adres dostępny bez logowania musi mieć jawnie `[AllowAnonymous]`.

## Testy

```bash
dotnet test ZgloszeniaWspolnoty.slnx                                  # wszystkie
dotnet test tests/ZgloszeniaWspolnoty.Api.IntegrationTests            # tylko integracyjne
dotnet test tests/ZgloszeniaWspolnoty.Client.Tests                    # tylko klient
dotnet test ZgloszeniaWspolnoty.slnx --filter "FullyQualifiedName~HealthEndpointTests"
```

Testy integracyjne uruchamiają API w pamięci, więc nie trzeba go wcześniej startować. Wymagają za to działającego Dockera: na czas przebiegu startują jeden kontener SQL Server (Testcontainers), wspólny dla wszystkich testów, które dlatego wykonują się po kolei. Bazy z docker compose nie dotykają. Jeśli API działa z tego samego katalogu, zatrzymaj je przed buildem, bo blokuje pliki w `bin/`.

## Konfiguracja

| Klucz | Gdzie | Opis |
|---|---|---|
| `Cors:AllowedOrigins` | `Api/appsettings*.json` | adresy klienta, które mogą wywoływać API |
| `ApiBaseAddress` | `Client/wwwroot/appsettings*.json` | adres API używany przez klienta |
| `ConnectionStrings:Default` | lokalnie `dotnet user-secrets`, w produkcji sekret Container Apps (`ConnectionStrings__Default`) | connection string do bazy SQL Server / Azure SQL |
| `Jwt:Issuer`, `Jwt:Audience` | `Api/appsettings.json` | wystawca i odbiorca tokenów dostępu |
| `Jwt:SigningKey` | lokalnie `dotnet user-secrets`, w produkcji sekret Container Apps `jwt-signing-key` w zmiennej `Jwt__SigningKey=secretref:jwt-signing-key` | klucz podpisu HS256, co najmniej 32 znaki; bez niego API nie startuje |
| `RateLimiting:LoginPermitLimit` | domyślnie 10 (w kodzie), można nadpisać konfiguracją | liczba prób logowania na minutę z jednego adresu IP; ponad nią API zwraca 429 |
| `Jwt:AccessTokenMinutes`, `Jwt:RefreshTokenHours` | domyślnie 15 i 12 (w kodzie), można nadpisać konfiguracją | czas ważności tokenu dostępu i tokenu odświeżania |
| `SeedAccounts` | lokalnie `dotnet user-secrets`, w produkcji zmienne `SeedAccounts__N__Email`, `__DisplayName`, `__Role` oraz `SeedAccounts__N__Password=secretref:seed-password-N` (hasło jako sekret Container Apps) | konta startowe zakładane przy starcie API (sekcja „Konta startowe”) |

Sekrety (klucz JWT, connection string, klucze SendGrid i Azure OpenAI) **nigdy nie trafiają do repozytorium**. Lokalnie przechowuje je `dotnet user-secrets`, a w produkcji sekrety Azure Container Apps. Nowy sekret lub zmienną, której wymaga zmiana, ustawia się w produkcji **przed** merge jej PR-a; polecenia, rotacja klucza JWT i wycofanie haseł kont startowych: [`context/deployment/runbook.md`](context/deployment/runbook.md), sekcja „Secrets and startup accounts”.

## Wdrożenie

Po merge do `main` workflow `.github/workflows/deploy.yml` buduje obraz API, wdraża go do Azure Container Apps (z automatycznym wycofaniem przy nieudanym teście `/health`), a potem wdraża klienta do Azure Static Web Apps. Równolegle z budowaniem obrazu job `migrate` stosuje oczekujące migracje EF Core w Azure SQL, a nowy obraz API trafia do produkcji dopiero po ich powodzeniu. Zmiany tylko w dokumentacji (`context/`, `*.md`, `infra/`) nie uruchamiają wdrożenia.

| Co | Adres |
|---|---|
| Klient | https://lemon-wave-089137b0f.3.azurestaticapps.net |
| API (`/health`) | https://ca-zgloszenia-api-mvp.thankfulplant-64cb81ea.polandcentral.azurecontainerapps.io/health |

```bash
source infra/azure/env.sh                                     # nazwy zasobów (zsh: używaj ${ZMIENNA} przed dwukropkiem)
gh workflow run deploy.yml --ref main                         # ręczne wdrożenie
az containerapp update -n $APP -g $RG --image ${IMAGE}:<poprzedni-sha>   # wycofanie API
az containerapp logs show -n $APP -g $RG --tail 50 --format text        # logi aplikacji
```

Szczegóły (wycofanie klienta, logi systemowe, pułapki): [`context/deployment/runbook.md`](context/deployment/runbook.md). Stan wdrożenia i użyte zasoby: [`context/deployment/deploy-plan.md`](context/deployment/deploy-plan.md).

### Uwagi

- **SignalR w Azure Container Apps:** przy jednej replice API nic więcej nie trzeba. **Przy więcej niż jednej replice trzeba włączyć sticky sessions (session affinity) na ingressie albo przejść na Azure SignalR Service.** Bez tego klient podłączony do jednej repliki nie dostanie wiadomości wysłanych z innej. Otwarte połączenia SignalR utrzymują też replikę przy życiu, więc aplikacja nie wyłączy się do zera instancji, dopóki klienci są podłączeni.
- Baza produkcyjna działa w Azure SQL, nigdy w kontenerze.
