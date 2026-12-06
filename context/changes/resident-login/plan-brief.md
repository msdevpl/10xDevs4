# Logowanie na konto startowe (S-01) — brief planu

> Pełny plan (po angielsku): `context/changes/resident-login/plan.md`

## Co i dlaczego

Mieszkaniec, pracownik administracji i zarządca logują się e-mailem i hasłem (także na telefonie) na konta przygotowane przy wdrożeniu i widzą ekran swojej roli. To krok 1 przepływu MVP (FR-002) i warunek dla north star (S-02): bez zalogowanego mieszkańca nie ma zgłoszenia. Przy okazji klient przechodzi z szablonu Bootstrap na MudBlazor, a demo Weather znika.

## Punkt wyjścia

W kodzie nie ma żadnego uwierzytelniania: `UseAuthorization()` działa bez schematu, a żaden endpoint nie jest chroniony. Baza (F-01) działa lokalnie i w Azure, ale nie ma tabel. Klient to szablon Blazor (Home, Counter, Weather, Bootstrap). Architekturę logowania rozstrzygnął już tech-stack.md: Identity, własny JWT, rotowany refresh token, tokeny w nagłówku zamiast cookies.

## Stan docelowy

- Niezalogowany użytkownik trafia na `/logowanie`. Po zalogowaniu mieszkaniec ląduje na `/zgloszenia`, zarządca na `/kolejka`, administracja na `/administracja`. Każdy ekran wita użytkownika danymi z chronionego `/api/me`.
- Cudzy ekran pokazuje „Brak dostępu”.
- Sesja trwa do zamknięcia karty, a token odświeża się po cichu.
- Każdy endpoint API poza `/health` i logowaniem wymaga zalogowania.
- Konta startowe tworzy seeder z konfiguracji.
- Wszystko działa w produkcji i jest sprawdzone na telefonie.

## Kluczowe decyzje

| Decyzja | Wybór | Dlaczego (1 zdanie) | Źródło |
| --- | --- | --- | --- |
| Sposób logowania | E-mail + hasło; Google jako osobny plaster po ścieżce głównej | Google to ok. 1–2 wieczory i konfiguracja w Google Cloud na ścieżce krytycznej, a hasła i tak muszą zostać. | Plan (Ty) |
| Architektura auth | Identity (`AddIdentityCore`) + JWT 15 min + rotowany refresh token z wykrywaniem ponownego użycia | Klient i API działają na różnych originach, bez cookies. | tech-stack.md |
| Zarządzanie kontami | Moduł kont w obecnym API (nie osobne API), tabele w schemacie SQL `identity`; S-01 buduje logowanie, a pełne zarządzanie kontami (S-10, S-12, S-13) powstaje w tym samym module | Osobne API wymagałoby drugiego wystawcy tokenów, kopii danych zgłaszającego i drugiego wdrożenia, bez korzyści przy jednej wspólnocie. Schemat teraz, bo przeniesienie tabel po wdrożeniu nie byłoby addytywne. | Ty (2026-12-06) |
| Konta startowe | Seeder z sekcji `SeedAccounts`: user-secrets lokalnie, sekrety Container Apps w produkcji; tworzy tylko brakujące konta, nie nadpisuje haseł | Jeden mechanizm dla dev, testów i produkcji, bez ręcznego dostępu do bazy. | Plan (Ty) |
| Trwałość sesji | sessionStorage: do zamknięcia karty; refresh token ważny 12 h od wydania | Mniejsze ryzyko na współdzielonym urządzeniu. | Plan (Ty) |
| Polityka haseł | Domyślna Identity: min. 6 znaków, wielka i mała litera, cyfra, znak specjalny; blokada 5 prób / 5 minut | Zero własnej konfiguracji. | Plan (Ty) |
| Demo Weather | Usunięte w całości (API, hub SignalR, kontrakty, strona, testy, dokumentacja) | Czysty kod bez pracy w tle na produkcji; wzorzec SignalR zostaje w historii git. | Plan (Ty) |
| Ekrany ról | Osobne trasy dla trzech ról, chronione rolą, z pustym stanem „wkrótce” | S-02, S-05 i S-10 dostają gotowe miejsca i sprawdzoną autoryzację end-to-end. | Plan (Ty) |
| Ochrona API | Domyślna polityka „wymagaj zalogowania”; anonimowe tylko `/health` i `/api/auth/*` | PRD: każdy punkt dostępu do danych chroniony, bez pamiętania o `[Authorize]`. | Plan |
| Biblioteka UI | MudBlazor przypięty na 9.14.0, bez Bootstrapa i zewnętrznych fontów | Decyzja z 2026-12-04. | tech-stack.md |

## Zakres

**W zakresie:**
- usunięcie demo Weather;
- tabele Identity i refresh tokenów (addytywna migracja), trzy role, seeder kont;
- `/api/auth/login`, `/refresh`, `/logout`, `/api/me` i domyślna polityka autoryzacji;
- testy integracyjne logowania, rotacji, blokady i seedera;
- klient na MudBlazor: układ, logowanie, sesja w sessionStorage, ciche odświeżanie, ekrany ról, „Brak dostępu”;
- sekrety w Container Apps (po Twojej zgodzie), dokumentacja i test na telefonie.

**Poza zakresem:**
- logowanie Google (nowy plaster do dopisania w roadmapie);
- zakładanie kont w aplikacji (S-10);
- zmiana i reset hasła, „zapamiętaj mnie”;
- model wspólnoty na koncie;
- prawdziwe funkcje ekranów ról;
- zmiany repliki, ingress, SKU i RBAC.

## Architektura

Klient (Blazor WASM, Static Web Apps) wysyła `POST /api/auth/login` i dostaje access token (JWT z rolą, 15 min) oraz refresh token. Oba trafiają do sessionStorage. `BearerTokenHandler` dokleja token do żądań wysyłanych przez klienta `"Api"`. Gdy token wygasa, handler raz go odświeża (jedno odświeżenie naraz) i powtarza żądanie. Jeśli odświeżenie się nie uda, użytkownik wraca na `/logowanie`. API (Container Apps) waliduje JWT, sprawdza role, a refresh tokeny trzyma w Azure SQL jako hash. Kontrakty (DTO, role, trasy) leżą w projekcie Contracts, logika w Infrastructure za interfejsem `IAuthService` z Application.

## Fazy

| Faza | Co dostarcza | Główne ryzyko |
| --- | --- | --- |
| 1. Usunięcie demo Weather | Czysty kod bez demo i SignalR | Przeoczona referencja w dokumentacji |
| 2. Konta i migracja | Tabele Identity, role, refresh tokeny, seeder z testami; poprawka: schemat `identity` i przegenerowana migracja | Role w migracji bez stałego `ConcurrencyStamp` psują check CI; lokalna baza ze starą migracją wymaga cofnięcia do `InitialCreate` |
| 3. API uwierzytelniania | Login, refresh, logout, `/api/me`, domyślna polityka, testy | Złe mapowanie claimów: role „niewidoczne” dla `[Authorize]` |
| 4. Klient MudBlazor | Logowanie, sesja, ciche odświeżanie, ekrany ról | Równoległe odświeżenia unieważniają rodzinę tokenów |
| 5. Wdrożenie produkcyjne | Sekrety, runbook, test na telefonie | Merge przed ustawieniem klucza JWT: deploy czerwony i rollback |

**Warunki wstępne:** F-01 gotowe (baza, migracje w `deploy.yml`). Na fazę 5: Twoja zgoda na sekrety Container Apps i lista kont startowych (e-maile, nazwy, role).
**Szacowany nakład:** ok. 4,5–5,5 wieczoru (faza 1: 0,5; faza 2: 1 + 0,5 na schemat `identity`; faza 3: 1–1,5; faza 4: 1,5; faza 5: 0,5).

## Otwarte ryzyka i założenia

- **Brak resetu hasła do czasu S-10.** Seeder nie nadpisuje haseł, a ręcznych zmian w bazie nie robimy. S-10 obejmuje reset hasła przez administrację (hasło tymczasowe), a S-13 link e-mailem ważny 10 minut (decyzje z 2026-12-06).
- **Domyślna polityka haseł** (wielkie litery i znaki specjalne) może być trudna dla starszych mieszkańców. Konfiguracja da się zmienić bez migracji.
- **Ujawnianie istnienia konta.** Komunikat o blokadzie zdradza, że konto o danym e-mailu istnieje. Przy jednej wspólnocie akceptujemy to ryzyko.
- **Hasła startowe w sekretach Container Apps.** Leżą tam, dopóki ich nie usuniesz; runbook zaleci usunięcie po utworzeniu kont.
- **Sesja tylko na jedną kartę.** Otwarcie linku w nowej karcie wymaga ponownego logowania.
- **Równoległe odświeżanie niesprawdzone w S-01.** Każdy ekran roli robi jedno chronione żądanie, więc serializacji odświeżania ani ścieżki 401 → ponowienie nie da się tu wywołać. Ręcznie sprawdzamy tylko wylogowanie po nieudanym odświeżeniu; test obu ścieżek doda pierwszy plaster z równoległymi wywołaniami.
- **Wylogowanie przy zgubionej odpowiedzi.** Gdy odpowiedź na odświeżenie nie dotrze (słaby zasięg w telefonie) albo karta zostanie zduplikowana („Duplikuj kartę” kopiuje sessionStorage), kolejne odświeżenie wygląda na ponowne użycie tokenu. Cała rodzina tokenów jest wtedy unieważniana i użytkownik loguje się ponownie. Akceptujemy to w MVP.

## Kryteria sukcesu

- Każda z trzech ról loguje się na telefonie w produkcji i widzi swój ekran; wylogowanie działa.
- Nikt niezalogowany ani z inną rolą nie dostaje danych z API ani cudzego ekranu.
- `deploy.yml` przechodzi na zielono z nową migracją, a testy integracyjne pokrywają logowanie, rotację, blokadę i seeder.
