# Zgłoszenia Wspólnoty

Aplikacja webowa do zgłaszania i obsługi usterek we wspólnocie mieszkaniowej.

Dziś zgłoszenia trafiają do zarządcy głównie telefonicznie: nie zostawiają śladu, gubią się, ta sama awaria jest zgłaszana wiele razy, a mieszkaniec nie wie, kiedy ktoś się nią zajmie. Aplikacja daje każdemu zgłoszeniu trwały zapis, priorytet P1–P4, termin reakcji (SLA) i widoczny status.

> **Status:** wczesny etap MVP (termin: 2027-01-10). W repozytorium jest szkielet rozwiązania (Clean Architecture) oraz strona demonstracyjna *Weather* z aktualizacjami na żywo przez SignalR. Funkcje biznesowe opisane niżej są w trakcie realizacji.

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
| Komponenty UI | MudBlazor (MIT, Material Design), zastępuje Bootstrapa z szablonu *(planowane)* |
| Kontrakt API | projekt `Contracts`, wspólne DTO dla API i klienta |
| Aktualizacje na żywo | ASP.NET Core SignalR (silnie typowane huby) |
| Baza danych | Azure SQL / SQL Server, EF Core *(planowane)* |
| Uwierzytelnianie | ASP.NET Core Identity + własne tokeny JWT z odświeżaniem *(planowane)* |
| AI | Azure OpenAI (UE) przez `Microsoft.Extensions.AI`, podpowiedź triage; dostawca wybierany w konfiguracji, OpenRouter tylko lokalnie do porównywania modeli na danych syntetycznych *(planowane)* |
| E-mail | SendGrid, alert P1 *(planowane)* |
| Testy | xUnit, `WebApplicationFactory` (testy integracyjne API) |
| Hosting | API: Azure Container Apps; klient: Azure Static Web Apps |
| CI/CD | GitHub Actions: CI na PR, wdrożenie po merge do `main` (OIDC, bez haseł) |

Uzasadnienie wyboru: [`context/foundation/tech-stack.md`](context/foundation/tech-stack.md).

## Architektura

API i klient to **dwie niezależne usługi** działające pod różnymi adresami. Klient komunikuje się z API przez HTTP (CORS) i SignalR.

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
  ZgloszeniaWspolnoty.Api             Web API, kontrolery, huby SignalR, composition root
  ZgloszeniaWspolnoty.Application     przypadki użycia, interfejsy
  ZgloszeniaWspolnoty.Domain          encje i reguły domenowe
  ZgloszeniaWspolnoty.Infrastructure  EF Core, Identity, integracje zewnętrzne
  ZgloszeniaWspolnoty.Contracts       DTO i kontrakty wspólne dla API i klienta
  ZgloszeniaWspolnoty.Client          Blazor WebAssembly
tests/
  ZgloszeniaWspolnoty.Domain.Tests           testy jednostkowe domeny
  ZgloszeniaWspolnoty.Api.IntegrationTests   testy integracyjne API
context/                                   PRD, stack, notatki (dokumentacja projektu)
```

## Wymagania

- [.NET SDK 10.0.404](https://dotnet.microsoft.com/download/dotnet/10.0) lub nowszy 10.0.x (wersja przypięta w `global.json`)
- IDE: JetBrains Rider, Visual Studio 2026 lub VS Code z rozszerzeniem C# Dev Kit
  (Visual Studio 2022 nie obsługuje .NET 10)
- Docker Desktop, gdy dojdzie lokalny SQL Server (docker compose)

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

Przydatne adresy API:

| Adres | Opis |
|---|---|
| `GET /health` | stan API (`Healthy`), z niego korzysta klient |
| `GET /weatherforecast` | dane demonstracyjne |
| `/hubs/weather` | hub SignalR, co kilka sekund wysyła nowe dane |
| `/openapi/v1.json` | opis API (tylko w trybie Development) |

## Testy

```bash
dotnet test ZgloszeniaWspolnoty.slnx                                  # wszystkie
dotnet test tests/ZgloszeniaWspolnoty.Api.IntegrationTests            # tylko integracyjne
dotnet test ZgloszeniaWspolnoty.slnx --filter "FullyQualifiedName~WeatherHubTests"
```

Testy integracyjne uruchamiają API w pamięci, więc nie trzeba go wcześniej startować. Jeśli API działa z tego samego katalogu, zatrzymaj je przed buildem, bo blokuje pliki w `bin/`.

## Konfiguracja

| Klucz | Gdzie | Opis |
|---|---|---|
| `Cors:AllowedOrigins` | `Api/appsettings*.json` | adresy klienta, które mogą wywoływać API |
| `WeatherForecast:RefreshIntervalSeconds` | `Api/appsettings.json` | co ile sekund generowane są nowe dane demonstracyjne (domyślnie 5) |
| `ApiBaseAddress` | `Client/wwwroot/appsettings*.json` | adres API używany przez klienta |

Sekrety (klucz JWT, connection string, klucze SendGrid i Azure OpenAI) **nigdy nie trafiają do repozytorium**. Lokalnie przechowuje je `dotnet user-secrets`, a w produkcji sekrety Azure Container Apps.

## Wdrożenie

Po merge do `main` workflow `.github/workflows/deploy.yml` buduje obraz API, wdraża go do Azure Container Apps (z automatycznym wycofaniem przy nieudanym teście `/health`), a potem wdraża klienta do Azure Static Web Apps. Zmiany tylko w dokumentacji (`context/`, `*.md`, `infra/`) nie uruchamiają wdrożenia.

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
