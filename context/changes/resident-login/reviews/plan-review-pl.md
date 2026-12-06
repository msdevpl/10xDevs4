<!-- PLAN-REVIEW-REPORT -->
# Przegląd planu: Logowanie na konto startowe (S-01)

> Polskie tłumaczenie raportu `plan-review.md` z 2026-12-06. Oba pliki zawierają te same uwagi. Triage można wznowić z każdego z nich, ale decyzje trzeba wpisać w obu, żeby się nie rozjechały.

- **Plan**: context/changes/resident-login/plan.md
- **Tryb**: Deep
- **Data**: 2026-12-06
- **Werdykt**: REVISE (przed triage) → SOUND (po poprawkach)
- **Uwagi**: 0 critical, 4 warnings, 2 observations

## Werdykty

| Wymiar | Werdykt |
|--------|---------|
| End-State Alignment | PASS |
| Lean Execution | PASS |
| Architectural Fitness | PASS |
| Blind Spots | WARNING |
| Plan Completeness | WARNING |

## Grounding
36/36 ścieżek ✓ (nowych plików słusznie jeszcze nie ma), 9/9 symboli ✓ (dwa numery linii przesunięte o 1–2: `Program.cs:84` to faktycznie linia 82, a `Client/Program.cs:20` to linia 19), 5/5 wersji pakietów ✓, brief↔plan ✓, Progress ✓ (5 faz, 36 kroków, po jednym na kryterium sukcesu).

Sprawdzone i poprawne:
- `AddIdentityCore` z `CheckPasswordSignInAsync` działa bez cookies. `MapInboundClaims = false` razem z `RoleClaimType = "role"` pasuje do JwtBearer.
- Stały `ConcurrencyStamp` jest konieczny. `IdentityRole` losuje GUID (`IdentityRole.cs:75`), a od EF Core 9 `MigrateAsync` w `ApiFactory` rzuca wyjątek, gdy model różni się od migracji.
- `deploy.yml` zmienia tylko obraz, więc ręcznie ustawione zmienne środowiskowe i sekrety przetrwają wdrożenia. Bez klucza JWT smoke test się nie uda i job wycofa obraz, tak jak opisuje plan.
- Sondy i smoke test korzystają z `/health`, więc `/health` potrzebuje `AllowAnonymous()` i testu. Plan ma jedno i drugie.
- `navigationFallback` jest, a nagłówka CSP nie ma, więc nowe trasy i style inline MudBlazora zadziałają.
- Stan sesji w kliencie słusznie jest singletonem, bo `IHttpClientFactory` tworzy handlery we własnym scope DI.
- NuGet: MudBlazor 9.14.0 to najnowsza wersja i ma grupę net10.0. JwtBearer, Identity.EntityFrameworkCore, Components.Authorization i Extensions.Http w wersji 10.0.15 to najnowsze 10.0.x.
- `AGENTS.md` to symlink do `CLAUDE.md`, więc nie trzeba go aktualizować osobno.

Drobiazgi (bez osobnej uwagi):
- `SeedAccounts` to tablica w korzeniu sekcji, więc klasa opcji z właściwością-listą jej nie zbinduje. Najprościej użyć `GetSection("SeedAccounts").Get<List<SeedAccount>>()`, co pasuje do poprawki F1.
- Klucz `Jwt:SigningKey` czytaj w callbacku `AddJwtBearer`, a nie przy rejestracji. W CI `has-pending-model-changes` i `migrations bundle` z wdrożenia budują hosta bez sekretów, a lokalny krok 3.3 tego nie wykryje, bo klucz leży w user-secrets.
- `Microsoft.Extensions.TimeProvider.Testing` nie ma w planie wersji, a csproj testów nie ma na liście plików fazy 3. Najnowsza stabilna wersja to 11.0.1 (ma net10.0), a najnowsza z linii 10.x to 10.11.1.
- Plan zakłada jeden PR („before the PR is merged”), a `/10x-implement` tylko commituje, więc warto to napisać wprost. Przy osobnych PR-ach dla faz sekret JWT musi być ustawiony przed scaleniem PR z fazą 3.

## Uwagi

### F1 — Testy seedera ścigają się z hosted service i czytają user-secrets

- **Waga**: ⚠️ WARNING
- **Wpływ**: 🔎 MEDIUM — realny kompromis; warto się zastanowić
- **Wymiar**: Blind Spots
- **Miejsce**: Faza 2 §4–5; Key Discoveries
- **Szczegóły**: Plan ustawia konfigurację testów seedera przez `WithWebHostBuilder` i twierdzi, że nie ma wyścigu z hosted service („no race against the hosted service”). `WithWebHostBuilder` buduje jednak i startuje nowy host, a jego `AccountSeederHostedService` od razu seeduje te same wpisy w tle. Gdy dwa `CreateAsync` na ten sam e-mail biegną równolegle, przegrany dostaje nieobsłużony `DbUpdateException`: `UserValidator` sprawdza nazwę przed zapisem, a `UserStore.CreateAsync` nie łapie wyjątku. Asercja roli może też wyprzedzić `AddToRoleAsync` hosta. Testy będą niestabilne, a job `test` w `deploy.yml` blokuje wdrożenie. Drugi problem: `ApiFactory` działa w Development (`ApiFactory.cs:10-13`, `UserSecretsId` w `Api.csproj`), więc lokalnie każdy host testowy czyta `SeedAccounts` z user-secrets, a README z fazy 2 każe je tam wpisać. Tablice konfiguracji łączą się po indeksie (odtworzone: wpisy 1–2 z user-secrets dochodzą do wpisu 0 z testu), więc test „pusta lista” lokalnie nie jest pusty. Hosty z nieosiągalną bazą w `HealthEndpointTests` też seedują w tle, czego Key Discoveries miały uniknąć. `UserManager` przekazuje do magazynu `CancellationToken.None`, więc taki host nie zatrzyma seedera szybko przy zamykaniu. W CI user-secrets nie ma, więc lokalnie i w CI testy sprawdzają co innego.
- **Poprawka**: `ApiFactory` usuwa rejestrację `AccountSeederHostedService` (`ConfigureTestServices`, tylko ten deskryptor). Seeder dostaje listę jawnie: `SeedAsync(IReadOnlyList<SeedAccount>, ct)`. Hosted service podaje listę z konfiguracji, a testy swoją, bez `WithWebHostBuilder`. Do kontraktu dopisać `UserName = Email` (unikalny jest tylko `UserNameIndex`, `EmailIndex` nie).
  - Zaleta: Testy są deterministyczne, user-secrets nie wyciekają, a hosty bez bazy jej nie dotykają.
  - Koszt: Sam start seedera przy uruchomieniu nie ma testu automatycznego (zostają ręczne kroki 2.7 i 5.6).
  - Pewność: HIGH — scalanie tablic odtworzono, a wyjątek przegranego potwierdzono w źródłach Identity.
  - Nie sprawdzono: Nic istotnego.
- **Decyzja**: FIXED (poprawka w planie). Faza 2 §4–5: `SeedAsync` dostaje listę, `ApiFactory` usuwa hosted service, `UserName = Email`.

### F2 — Równoległy refresh, główne ryzyko fazy 4, nie ma testu

- **Waga**: ⚠️ WARNING
- **Wpływ**: 🔎 MEDIUM — realny kompromis; warto się zastanowić
- **Wymiar**: Blind Spots
- **Miejsce**: Faza 4 §2; Critical Implementation Details („One refresh at a time”); Testing Strategy
- **Szczegóły**: Brief nazywa równoległe odświeżenia głównym ryzykiem fazy 4, a plan przewiduje `SemaphoreSlim`. Sprawdza je tylko ręczny krok 4.10, a w S-01 nie da się ich wywołać: każdy ekran roli robi jedno chronione żądanie (`GET /api/me`), a `ApiStatusAlert` używa zwykłego klienta. Krok 4.10 sprawdza tylko odświeżenie przed wysłaniem żądania. Przed produkcją ani razu nie wykonają się: serializacja, ścieżka 401 → refresh → ponowienie oraz „nieudany refresh → wylogowanie”. Błąd wyjdzie dopiero w S-02/S-04 jako losowe wylogowania, trudne do zdiagnozowania.
- **Poprawka A ⭐ Zalecana**: Mały projekt `tests/ZgloszeniaWspolnoty.Client.Tests` (xUnit) z trzema testami `BearerTokenHandler`/`AuthSession` na stubowym `HttpMessageHandler` i fałszywym `IJSRuntime`: trzy równoległe żądania z wygasłym tokenem → dokładnie jeden refresh; 401 → jeden refresh i jedno ponowienie, bez pętli; nieudany refresh → sesja wyczyszczona i nawigacja na `/logowanie`.
  - Zaleta: Pokrywa ryzyko nazwane w briefie i działa w CI na każdym PR.
  - Koszt: Nowy projekt w slnx, ok. 1 h pracy.
  - Pewność: HIGH — to zwykłe klasy C#, bez renderowania.
  - Nie sprawdzono: Referencji z projektu testów do projektu WASM w tym repo (w bUnit to standard).
- **Poprawka B**: Świadomie odłożyć. W fazie 4 zapisać, że serializacji nie da się sprawdzić w S-01. Dodać ręczny krok „nieudany refresh”: logout przez plik `.http` z refresh tokenem skopiowanym z przeglądarki, potem akcja w aplikacji → `/logowanie`. Test równoległości przenieść do pierwszego plastra z równoległymi wywołaniami.
  - Zaleta: Zero dodatkowej pracy teraz.
  - Koszt: Najtrudniejszy kod idzie na produkcję bez testu serializacji.
  - Pewność: MED.
  - Nie sprawdzono: Który plaster pierwszy zrobi równoległe wywołania.
- **Decyzja**: FIXED (poprawka B). Faza 4 §2: notatka o granicy weryfikacji, ręczny krok i wiersz 4.13 w Progress, ryzyko w briefie.

### F3 — Rekord pozycyjny LoginRequest psuje EditForm

- **Waga**: ⚠️ WARNING
- **Wpływ**: 🏃 LOW — szybka decyzja; poprawka oczywista i wąska
- **Wymiar**: Plan Completeness
- **Miejsce**: Faza 3 §1 (kontrakt) ↔ Faza 4 §3 (`/logowanie`)
- **Szczegóły**: Zapis `LoginRequest(Email, Password)` z `[Required]` i `[EmailAddress]` wskazuje na rekord pozycyjny, jak pozostałe DTO. Faza 4 binduje go w `EditForm` z `DataAnnotationsValidator`. Wszystkie trzy warianty zawodzą (sub-agent je odtworzył): `@bind-Value` do właściwości init się nie kompiluje (CS8852); walidator Blazora nie widzi atrybutu z parametru (Email = null przechodzi); MVC odrzuca `[property: Required]` na rekordzie (500, `InvalidOperationException`). Kontrakt z fazy 3 trzeba by zmieniać w fazie 4.
- **Poprawka**: Zapisać w kontrakcie, że `LoginRequest` to klasa z właściwościami `{ get; set; }` i atrybutami na właściwościach (jak dzisiejszy `WeatherForecast`). Pozostałe DTO mogą zostać rekordami.
- **Decyzja**: FIXED (poprawka w planie). Faza 3 §1: `LoginRequest` to klasa z właściwościami `{ get; set; }`.

### F4 — Faza 5: hasła w rozmowie, niepełne procedury sekretów

- **Waga**: ⚠️ WARNING
- **Wpływ**: 🏃 LOW — szybka decyzja; poprawka oczywista i wąska
- **Wymiar**: Blind Spots
- **Miejsce**: Faza 5 §1–2; Faza 2 §4 (logi seedera)
- **Szczegóły**:
  1. Plan proponuje `! az containerapp secret set …`, żeby hasła nie trafiły do rozmowy. Prefiks `!` uruchamia polecenie w tej sesji, więc cała linia razem z hasłem trafia właśnie do rozmowy.
  2. Wycofanie sekretów `seed-password-N`: zmienne środowiskowe wciąż się do nich odwołują. Learn (manage-secrets) każe najpierw wdrożyć rewizję bez odwołania i zdezaktywować stare rewizje, a dopiero potem usunąć sekret. Plan nie podaje tej kolejności.
  3. Zdanie „rotating the key invalidates every active session” jest nieprawdziwe. Refresh tokeny nie zależą od klucza, więc klient po 401 po cichu się odświeży. Rotacja unieważnia tylko access tokeny.
  4. API skaluje do zera (`runbook.md:103`), więc seeder działa przy każdym zimnym starcie. Jeśli przy „exists → skip” loguje e-mail, adresy mieszkańców trafiają do Log Analytics za każdym razem.
- **Poprawka**: Użytkownik wpisuje hasła w osobnym terminalu, bez echa (np. `read -s PW`, potem `--secrets seed-password-0="$PW"`). Runbook dostaje kolejność wycofania (usunąć wszystkie `SeedAccounts__*` → nowa rewizja → usunąć sekrety, za zgodą) i poprawny opis rotacji. Seeder loguje indeks wpisu i rolę, nie e-mail.
- **Decyzja**: FIXED (poprawka w planie). Faza 5 §1 (`read -s` w osobnym terminalu), faza 5 §2 (rotacja, kolejność wycofania), faza 2 §4 (bez e-maili w logach).

### F5 — Brzegowe przypadki rotacji refresh tokenów

- **Waga**: 💡 OBSERVATION
- **Wpływ**: 🏃 LOW — szybka decyzja; poprawka oczywista i wąska
- **Wymiar**: Blind Spots
- **Miejsce**: Faza 3 §2 (Refresh); Faza 2 §2 (`RefreshToken`)
- **Szczegóły**:
  1. Dwa jednoczesne refreshe tym samym ważnym tokenem (np. po „Duplikuj kartę”, które kopiuje sessionStorage) oba przejdą sprawdzenie „nieunieważniony” i wydadzą dwa żywe tokeny. Model nie ma tokenu współbieżności.
  2. Odpowiedź na refresh może się zgubić (słaby zasięg w telefonie), a karta może być zduplikowana. Wtedy kolejny refresh wygląda na reuse: cała rodzina tokenów zostaje unieważniona, a użytkownik zostaje wylogowany. Brief nie wymienia tego ryzyka.
  3. Refresh odrzuca zablokowane konto. Każdy, kto zna e-mail zarządcy, pięcioma błędnymi próbami zakończy jego aktywną sesję (przy najbliższym refreshu, najpóźniej po 15 min) i może to powtarzać co 5 minut. W S-01 nie ma kont wyłączonych, więc ten warunek niczego nie chroni.
- **Poprawka**: `RevokedAt` jako concurrency token, a konflikt traktować jak reuse. Usunąć warunek blokady z Refresh (S-10 może dodać „konto wyłączone”). Punkt 2 dopisać do ryzyk w briefie.
- **Decyzja**: FIXED (poprawka w planie). Faza 2 §2 (`RevokedAt` jako concurrency token), faza 3 §2 (refresh nie sprawdza blokady; konflikt to reuse), ryzyko w briefie.

### F6 — W dokumentacji zostaną ślady Weather/SignalR

- **Waga**: 💡 OBSERVATION
- **Wpływ**: 🏃 LOW — szybka decyzja; poprawka oczywista i wąska
- **Wymiar**: Plan Completeness
- **Miejsce**: Faza 1 §4; kryterium 1.4
- **Szczegóły**: Kontrakt fazy 1 pomija te miejsca:
  - `CLAUDE.md:5` (opis projektu z demo Weather i SignalR);
  - `CLAUDE.md:10` (przykład commita o weather);
  - `README.md:51` („…przez HTTP (CORS) i SignalR”);
  - `README.md:69` („huby SignalR”);
  - `context/deployment/runbook.md:101` (karta z WebSocketem SignalR trzyma replikę);
  - `context/foundation/tech-stack.md:21` („first use: WeatherHub”).

  Kryterium 1.4 przeszukuje tylko `src` i `tests`, więc tego nie złapie. Dokumenty historyczne (`deploy-plan.md`, `infrastructure.md`, baseline w `roadmap.md`) mogą zostać.
- **Poprawka**: Dopisać te miejsca do fazy 1 §4 (runbook i tech-stack do listy plików) i rozszerzyć kryterium 1.4 o `git grep -n -i weather -- CLAUDE.md README.md context/deployment/runbook.md`.
- **Decyzja**: FIXED (poprawka w planie). Faza 1 §4: kontrakt i lista plików; nowe kryterium i wiersz 1.6 w Progress zamiast zmiany 1.4, bo tytułów w Progress po przeglądzie się nie zmienia.
