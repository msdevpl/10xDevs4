---
project: Sasiad-Zgloszenia
version: 1
status: draft                    # draft | active | locked
created: 2026-12-05
updated: 2026-12-06
tracker: https://github.com/msdevpl/10xDevs4/milestone/1
prd_version: 1
main_goal: speed
top_blocker: time
milestone_id: mvp-ticket-flow
milestone_seq: 1
milestone_status: open           # open | done
---

# Roadmap: Sąsiad-Zgłoszenia (Zgłoszenia Wspólnoty)

> Derived from `context/foundation/prd.md` (v1) + `tech-stack.md` + auto-researched codebase baseline.
> Edit-in-place; the next milestone continues this file. Archive only when an independent roadmap replaces it.
> Slices below are listed in dependency order. The "At a glance" table is the index.

## Milestone

**M-01: Przepływ MVP 1–8 działa end-to-end** — Status: open

- **Intent:** Mieszkaniec zgłasza usterkę i od razu widzi potwierdzenie, priorytet P1–P4 (lub „Do oceny”) i termin docelowy, a zarządca obsługuje zgłoszenie z listy posortowanej według pilności terminu. Wszystkie wymagania konieczne (must-have) z PRD są dostępne w publicznie wdrożonej aplikacji.
- **Source materials:** `context/foundation/prd.md` (v1)
- **Done when:** every F-NN and S-NN below is `done`.
- **Scope anchors:** FR-001, FR-002, FR-003, FR-004, FR-005, FR-007, FR-009, FR-010, FR-013, FR-014, FR-015, FR-021, FR-023, FR-024, FR-025 (konieczne) + FR-022 (nice-to-have, w MVP po ścieżce głównej); US-01; Success Criteria „Przepływ MVP 1–8”.

## Vision recap

Zgłoszenia usterek we wspólnocie spływają dziś telefonicznie: gubią się, nie mają historii ani potwierdzenia, a o kolejności napraw decyduje natarczywość dzwoniącego, nie waga usterki. Produkt daje mieszkańcowi trwałe zgłoszenie z widocznym priorytetem i terminem docelowym, a zarządcy listę uporządkowaną według pilności. Najważniejszy element to deterministyczna reguła: katalog słów kluczowych i kategorii wyznacza priorytet P1–P4 i termin, a zarządca może go skorygować ze śladem zmian.

## North star

**S-02: Mieszkaniec wysyła zgłoszenie i od razu widzi potwierdzenie, priorytet P1–P4 lub „Do oceny” oraz termin docelowy** — to sprawdza najbardziej ryzykowną część produktu (regułę klasyfikacji i terminu), a przy celu „szybkość” każdy kolejny plaster jedynie pokazuje lub obsługuje zgłoszenia, które powstają właśnie tutaj.

> Gwiazda przewodnia (north star) oznacza tu najmniejszy przepływ end-to-end, którego działanie dowodzi, że produkt spełnia swoją główną obietnicę. Dlatego stoi tak wcześnie, jak pozwalają jego warunki wstępne: reszta ma znaczenie dopiero wtedy, gdy on działa.

## At a glance

| ID    | Change ID                  | Outcome (user can …)                                                                 | Prerequisites | PRD refs                         | Status   |
| ----- | -------------------------- | ------------------------------------------------------------------------------------ | ------------- | -------------------------------- | -------- |
| F-01  | sql-walking-skeleton       | (foundation) API łączy się z bazą lokalnie i w Azure; migracje wdrażane przez pipeline | —             | NFR (dostęp do danych wyłącznie dla uprawnionych ról), Success Criteria — Guardrails (nieusuwalność danych), Success Criteria (przepływ 1–8 działa end-to-end) | in-progress |
| S-01  | resident-login             | mieszkaniec/zarządca/administracja loguje się na konto startowe i widzi swój ekran   | F-01          | FR-002, NFR (ścieżka mieszkańca wykonalna na telefonie), NFR (dostęp tylko dla uprawnionych ról), Access Control | in-progress |
| S-02  | submit-ticket-with-priority| mieszkaniec wysyła zgłoszenie i widzi potwierdzenie, P1–P4/„Do oceny” oraz termin   | S-01          | US-01, FR-003, FR-004, FR-005, NFR (potwierdzenie akcji natychmiast), NFR (telefon) | blocked  |
| S-03  | safety-card-on-submit      | mieszkaniec widzi kartę bezpieczeństwa przy zgłoszeniu z atrybutem zagrożenia        | S-02          | US-01, FR-021 | proposed |
| S-04  | community-ticket-list      | mieszkaniec przegląda zgłoszenia wspólnoty ze statusami, bez tożsamości i miejsca   | S-02          | US-01, FR-007, FR-015, NFR (telefon), NFR (dostęp tylko dla uprawnionych ról) | proposed |
| S-05  | manager-ticket-queue       | zarządca widzi zgłoszenia posortowane wg pilności terminu, z danymi zgłaszającego   | S-02          | US-01, FR-009, FR-015 | proposed |
| S-06  | p1-email-alert             | zarządca dostaje e-mail o nowym zgłoszeniu P1 w ciągu ok. minuty                     | S-02          | FR-023, NFR (alert P1 w ciągu ok. 1 minuty; niedostępność e-maila nie blokuje zgłoszeń) | proposed |
| S-07  | manager-status-change      | zarządca zmienia status zgłoszenia, a mieszkaniec widzi nowy status                  | S-04, S-05    | US-01, FR-010, Success Criteria — Guardrails (nic nie zmienia stanu bez śladu) | proposed |
| S-08  | priority-correction        | zarządca koryguje priorytet lub ocenia „Do oceny”, ze śladem kto/kiedy/z czego na co | S-05          | FR-014, Success Criteria — Guardrails (przewidywalność SLA, nic bez śladu) | proposed |
| S-09  | assisted-ticket-entry      | pracownik administracji wprowadza zgłoszenie w imieniu mieszkańca                     | S-02          | FR-013 | proposed |
| S-10  | account-creation           | zarządca lub pracownik administracji zakłada konto mieszkańca i resetuje hasło; użytkownik resetuje hasło linkiem z e-maila | S-01          | FR-001, FR-024, FR-025, Access Control | proposed |
| S-11  | ai-triage-suggestion       | zarządca prosi o podpowiedź AI dla „Do oceny” i stosuje ją jednym kliknięciem         | S-08          | FR-022, NFR (niedostępność AI nie blokuje innych funkcji; postęp przy ~2 s) | proposed |

## Streams

Navigation aid — groups items that share a Prerequisites chain. Canonical ordering still lives in the dependency graph below; this table is the proposed reading order across parallel tracks.

| Stream | Theme                   | Chain                                            | Note                                                                                       |
| ------ | ----------------------- | ------------------------------------------------ | ------------------------------------------------------------------------------------------ |
| A      | Ścieżka mieszkańca      | `F-01` → `S-01` → `S-02` → `S-03` → `S-04` → `S-07` | Kroki 1–6 i 8 przepływu MVP; przy celu „szybkość” to ścieżka krytyczna. `S-07` dołącza też do B przy `S-05`. |
| B      | Obsługa zarządcy        | `S-05` → `S-08` → `S-11`                         | Dołącza do A przy `S-02`; `S-11` (AI) celowo na końcu, po ścieżce głównej (FR-022).         |
| C      | Alert P1                | `S-06`                                           | Dołącza do A przy `S-02`; czeka na konto SendGrid i weryfikację domeny nadawcy.            |
| D      | Kanał administracji     | `S-10`, `S-09`                                   | Niezależne od siebie: `S-10` dołącza do A przy `S-01`, `S-09` przy `S-02`. Dobre do równoległych przebiegów agentów. |

## Baseline

What's already in place in the codebase as of `2026-12-05` (auto-researched + user-confirmed).
Foundations below assume these are present and do NOT re-scaffold them.

- **Frontend:** absent — w repo jest tylko szablon Blazor WASM (strony Home/Counter/Weather, Bootstrap, `ApiStatusAlert`); użytkownik potwierdził, że to przypadkowy szablon do całkowitej wymiany. MudBlazor jeszcze niedodany.
- **Backend / API:** absent — `src/ZgloszeniaWspolnoty.Api/Program.cs` ma tylko konfigurację z szablonu (CORS, `/health`, demo `WeatherHub`, forwarded headers); Application/Domain/Infrastructure to puste `Class1.cs`. Użytkownik: do całkowitej wymiany.
- **Data:** absent w kodzie — Azure SQL Basic istnieje w Azure (swedencentral, Entra-only), ale brak EF Core, DbContext, migracji i lokalnego SQL Server w docker compose.
- **Auth:** absent — tylko `app.UseAuthorization()` bez schematu; brak Identity i JWT.
- **Deploy / infra:** present — `.github/workflows/ci.yml`, `.github/workflows/deploy.yml` (OIDC), API na Container Apps, klient na Static Web Apps, `infra/azure/provision.sh`, `context/deployment/runbook.md`.
- **Observability:** partial — `/health` jako readiness probe, domyślny `ILogger`, logi Container Apps; brak sprawdzenia bazy w `/health` i brak APM.

## Foundations

### F-01: Szkielet bazy danych od laptopa do produkcji

- **Outcome:** (foundation) API łączy się z bazą lokalnie (kontener SQL Server) i w Azure SQL, ma mechanizm migracji wdrażany przez istniejący pipeline i sprawdzenie bazy w `/health`; nie ma jeszcze żadnych tabel biznesowych.
- **Change ID:** sql-walking-skeleton
- **PRD refs:** NFR (dostęp do danych wyłącznie dla uprawnionych ról), Success Criteria — Guardrails (nieusuwalność danych), Success Criteria (przepływ 1–8 działa end-to-end)
- **Unlocks:** S-01 (konta i tokeny potrzebują trwałego magazynu), S-02 (zgłoszenia i katalog reguł); ścieżka weryfikacji: migracja dodana w PR trafia do Azure SQL przez `deploy.yml`, a `/health` to potwierdza.
- **Prerequisites:** —
- **Parallel with:** —
- **Blockers:** —
- **Unknowns:**
  - Jak Container App uwierzytelnia się do Azure SQL Entra-only (tożsamość zarządzana + użytkownik w bazie) i jak pipeline uruchamia migracje? Nadanie tożsamości lub ról w `rg-zgloszenia-mvp` wymaga Twojej zgody. — Owner: user. Block: no.
- **Risk:** Stoi pierwszy, bo połączenie z bazą Entra-only z Container Apps to największe ryzyko infrastrukturalne. Gdy wyjdzie dopiero przy pierwszym plastrze, zablokuje north star. Zakres ograniczony do połączenia, migracji i health checku, bez modelu danych.
- **Status:** in-progress

## Slices

### S-01: Logowanie na konto startowe

- **Outcome:** Mieszkaniec, pracownik administracji i zarządca logują się (także na telefonie) na konta przygotowane przy wdrożeniu i widzą ekran swojej roli w nowym układzie aplikacji, który zastępuje szablon.
- **Change ID:** resident-login
- **PRD refs:** FR-002, NFR (ścieżka mieszkańca wykonalna na telefonie), NFR (dostęp tylko dla uprawnionych ról), Access Control
- **Prerequisites:** F-01
- **Parallel with:** —
- **Blockers:** —
- **Unknowns:**
  - Jak przygotować konta startowe dla wdrożenia produkcyjnego (kto podaje listę mieszkańców, jak przekazać pierwsze hasła)? — Owner: user. Block: no.
- **Risk:** Pierwszy ekran użytkownika, więc tu wchodzą nowy układ UI i role. Zakładanie kont (FR-001) jest celowo osobno w S-10, żeby nie opóźniać north star.
- **Status:** in-progress

### S-02: Zgłoszenie z priorytetem i terminem docelowym (north star)

- **Outcome:** Zalogowany mieszkaniec wysyła zgłoszenie (opis, miejsce usterki, kategoria z listy) i od razu widzi potwierdzenie, priorytet P1–P4 lub „Do oceny” oraz termin docelowy liczony całą dobę, 7 dni w tygodniu, według katalogu wartości startowych.
- **Change ID:** submit-ticket-with-priority
- **PRD refs:** US-01, FR-003, FR-004, FR-005, NFR (potwierdzenie akcji natychmiast), NFR (telefon)
- **Prerequisites:** S-01
- **Parallel with:** S-10
- **Blockers:** —
- **Unknowns:**
  - Kiedy zgłoszenie dostaje „Do oceny”, skoro każda kategoria ma domyślny priorytet (kategoria obowiązkowa czy kategoria „Inne” bez priorytetu)? Reguła „wyższy wygrywa” przy obecnym brzmieniu nigdy nie da „Do oceny”, a to kryterium akceptacji US-01. — Owner: user. Block: yes.
  - Wartości startowe: kategorie z domyślnymi priorytetami, słowa kluczowe, czasy reakcji P1–P4, termin oceny „Do oceny”. Na czas developmentu wystarczą syntetyczne, prawdziwe są potrzebne przed wdrożeniem dla mieszkańców. — Owner: user. Block: no.
- **Risk:** Najbardziej ryzykowna reguła domenowa, dlatego idzie zaraz po logowaniu. Pytanie o „Do oceny” trzeba rozstrzygnąć przed `/10x-plan`, inaczej plan zaszyje sprzeczną regułę.
- **Status:** blocked

### S-03: Karta bezpieczeństwa przy zgłoszeniu

- **Outcome:** Mieszkaniec, którego zgłoszenie trafia w atrybut katalogu z przypisaną kartą (np. „dym”), widzi wszystkie pasujące karty razem z potwierdzeniem i w podglądzie swojego zgłoszenia. Karta nie blokuje wysłania.
- **Change ID:** safety-card-on-submit
- **PRD refs:** US-01, FR-021
- **Prerequisites:** S-02
- **Parallel with:** S-04, S-05, S-06, S-09, S-10
- **Blockers:** —
- **Unknowns:**
  - Które atrybuty dostają kartę, jaka jest treść każdej karty i kto ją zatwierdza? Do testów wystarczy tekst roboczy, prawdziwa treść jest potrzebna przed wdrożeniem. — Owner: user. Block: no.
- **Risk:** Krok 5 przepływu MVP i jedyna porada bezpieczeństwa w MVP. Treść jest deterministyczna i nigdy nie pochodzi z modelu, więc ryzyko leży w zatwierdzeniu treści, nie w kodzie.
- **Status:** proposed

### S-04: Wspólna lista zgłoszeń dla mieszkańca

- **Outcome:** Mieszkaniec przegląda wszystkie zgłoszenia swojej wspólnoty z ich statusami, priorytetami i terminami. Nie widzi tożsamości zgłaszających ani miejsca usterki, a własne zgłoszenia może rozpoznać.
- **Change ID:** community-ticket-list
- **PRD refs:** US-01, FR-007, FR-015, NFR (telefon), NFR (dostęp tylko dla uprawnionych ról)
- **Prerequisites:** S-02
- **Parallel with:** S-03, S-05, S-06, S-09, S-10
- **Blockers:** —
- **Unknowns:** —
- **Risk:** Pierwszy odczyt danych przez inną osobę niż autor, więc tu sprawdza się prywatność zgłaszającego (guardrail). Jeśli dane wyciekną do listy, zawodzi obietnica z FR-015.
- **Status:** proposed

### S-05: Kolejka zgłoszeń zarządcy według pilności terminu

- **Outcome:** Zarządca widzi zgłoszenia swojej wspólnoty posortowane według pilności terminu docelowego, wraz ze zgłaszającym i miejscem usterki.
- **Change ID:** manager-ticket-queue
- **PRD refs:** US-01, FR-009, FR-015
- **Prerequisites:** S-02
- **Parallel with:** S-03, S-04, S-06, S-09, S-10
- **Blockers:** —
- **Unknowns:** —
- **Risk:** Główna persona dostaje tu swój ekran pracy. Sortowanie niesie regułę terminu w codziennej obsłudze, a widok jest na komputer (NFR), więc nie trzeba go dopasowywać do telefonu.
- **Status:** proposed

### S-06: E-mail do zarządcy o zgłoszeniu P1

- **Outcome:** Zarządca dostaje e-mail (treść, priorytet, termin, link) w ciągu ok. minuty od utworzenia zgłoszenia, które przy utworzeniu dostało P1. Błąd wysyłki nie blokuje zgłoszenia i jest widoczny przy zgłoszeniu.
- **Change ID:** p1-email-alert
- **PRD refs:** FR-023, NFR (alert P1 w ciągu ok. 1 minuty; niedostępność e-maila nie blokuje zgłoszeń)
- **Prerequisites:** S-02
- **Parallel with:** S-03, S-04, S-05, S-07, S-08, S-09, S-10, S-11
- **Blockers:** Konto usługi e-mail i zweryfikowana domena nadawcy (SPF/DKIM) — poza repo, wymaga działania użytkownika.
- **Unknowns:**
  - Adres(y) odbiorcy alertu dla produkcji. — Owner: user. Block: no.
- **Risk:** Bez alertu zgłoszenie P1 złożone w nocy czeka niezauważone. Plaster jest niezależny od reszty, więc może iść równolegle, gdy tylko konto e-mail będzie gotowe.
- **Status:** proposed

### S-07: Zmiana statusu zgłoszenia przez zarządcę

- **Outcome:** Zarządca przeprowadza zgłoszenie przez statusy Nowe → Przyjęte → W realizacji → Zamknięte (lub Odrzucone), każda zmiana zostawia ślad, a mieszkaniec widzi nowy status na swojej liście i w podglądzie zgłoszenia.
- **Change ID:** manager-status-change
- **PRD refs:** US-01, FR-010, Success Criteria — Guardrails (nic nie zmienia stanu bez śladu)
- **Prerequisites:** S-04, S-05
- **Parallel with:** S-03, S-06, S-08, S-09, S-10, S-11
- **Blockers:** —
- **Unknowns:** —
- **Risk:** Domyka krok 8 i całe kryterium sukcesu. Zależy od obu list, bo efekt musi być widoczny po obu stronach.
- **Status:** proposed

### S-08: Korekta priorytetu i ocena „Do oceny”

- **Outcome:** Zarządca zmienia priorytet zgłoszenia lub nadaje go zgłoszeniu „Do oceny”. Termin przelicza się, a system zapisuje, kto, kiedy, z jakiego i na jaki priorytet go zmienił. Karty bezpieczeństwa się nie zmieniają.
- **Change ID:** priority-correction
- **PRD refs:** FR-014, Success Criteria — Guardrails (przewidywalność SLA, nic bez śladu)
- **Prerequisites:** S-05
- **Parallel with:** S-03, S-04, S-06, S-07, S-09, S-10
- **Blockers:** —
- **Unknowns:** —
- **Risk:** To ludzka naprawa błędnej klasyfikacji, bez której automat podważa zaufanie. Stanowi też podstawę S-11, bo zastosowanie podpowiedzi AI to zwykła korekta.
- **Status:** proposed

### S-09: Zgłoszenie wprowadzone w imieniu mieszkańca

- **Outcome:** Pracownik administracji wprowadza zgłoszenie usterki w imieniu wskazanego mieszkańca (kanał telefoniczny), a zgłoszenie dostaje priorytet, termin i ewentualny alert P1 tak samo jak zgłoszenie mieszkańca.
- **Change ID:** assisted-ticket-entry
- **PRD refs:** FR-013
- **Prerequisites:** S-02
- **Parallel with:** S-03, S-04, S-05, S-06, S-07, S-08, S-10, S-11
- **Blockers:** —
- **Unknowns:** —
- **Risk:** Zamyka obawę o adopcję wśród osób, które nie będą się logować. Korzysta z tej samej reguły co S-02, więc ryzyko jest głównie w uprawnieniach roli.
- **Status:** proposed

### S-10: Zakładanie kont mieszkańców i reset hasła

- **Outcome:** Zarządca lub pracownik administracji zakłada konto mieszkańca w aplikacji, a mieszkaniec może się na nie zalogować. Samodzielnej rejestracji nie ma. Administracja może zresetować hasło dowolnego mieszkańca. Użytkownik, który zapomniał hasła, podaje swój e-mail i dostaje unikatowy link do ustawienia nowego hasła, ważny 10 minut i jednorazowy.
- **Change ID:** account-creation
- **PRD refs:** FR-001, FR-024, FR-025, Access Control
- **Prerequisites:** S-01
- **Parallel with:** S-02, S-03, S-04, S-05, S-06, S-07, S-08, S-09, S-11
- **Blockers:** Link resetu wymaga konta usługi e-mail ze zweryfikowaną domeną nadawcy, tak samo jak S-06. Zakładanie kont i reset przez administrację tego nie potrzebują.
- **Unknowns:**
  - Link resetu wymaga trwałych kluczy Data Protection (np. w bazie), inaczej restart kontenera unieważnia wysłane linki. S-01 świadomie ich nie utrwala. — Owner: plan S-10. Block: no.
- **Risk:** Konta startowe z S-01 wystarczają do testów przepływu, więc ten plaster nie blokuje north star. Musi jednak zdążyć przed wdrożeniem dla prawdziwych mieszkańców, bo do tego czasu zapomniane hasło nie ma w produkcji ścieżki naprawy. Formularz „nie pamiętam hasła” musi odpowiadać tak samo dla istniejącego i nieistniejącego e-maila, żeby nie ujawniać, kto ma konto.
- **Status:** proposed

### S-11: Podpowiedź AI dla zgłoszeń „Do oceny”

- **Outcome:** Zarządca prosi o podpowiedź (kategoria, P1–P4, uzasadnienie) dla zgłoszenia „Do oceny” i stosuje ją jednym kliknięciem jako korektę oznaczoną „z AI” albo ją ignoruje. Niedostępność modelu pokazuje komunikat „podpowiedź niedostępna” i niczego nie blokuje.
- **Change ID:** ai-triage-suggestion
- **PRD refs:** FR-022, NFR (niedostępność AI nie blokuje innych funkcji; postęp przy ~2 s)
- **Prerequisites:** S-08
- **Parallel with:** S-03, S-04, S-06, S-07, S-09, S-10
- **Blockers:** Zasób Azure OpenAI w regionie UE nie jest jeszcze utworzony; to zmiana w Azure, która wymaga Twojej zgody.
- **Unknowns:** —
- **Risk:** Funkcja nice-to-have, w MVP dopiero po ścieżce głównej (PRD). Przy ryzyku „czas” jest pierwsza do przesunięcia, jeśli termin się zbliża.
- **Status:** proposed

## Backlog Handoff

| Roadmap ID | Issue | Change ID                   | Suggested issue title                                              | Ready for `/10x-plan` | Notes |
| ---------- | ----- | --------------------------- | ------------------------------------------------------------------ | --------------------- | ----- |
| F-01       | [#17](https://github.com/msdevpl/10xDevs4/issues/17) | sql-walking-skeleton        | Connect the API to SQL Server locally and Azure SQL with migrations | yes                   | Run `/10x-plan sql-walking-skeleton` |
| S-01       | [#18](https://github.com/msdevpl/10xDevs4/issues/18) | resident-login              | Sign in to seeded accounts with role-specific landing page          | no                    | Czeka na F-01 |
| S-02       | [#19](https://github.com/msdevpl/10xDevs4/issues/19) | submit-ticket-with-priority | Submit a ticket and see priority and target deadline               | no                    | Rozstrzygnij regułę „Do oceny” (PRD Otwarte pytanie 2); czeka na S-01 |
| S-03       | [#20](https://github.com/msdevpl/10xDevs4/issues/20) | safety-card-on-submit       | Show safety cards on ticket confirmation                           | no                    | Czeka na S-02 |
| S-04       | [#21](https://github.com/msdevpl/10xDevs4/issues/21) | community-ticket-list       | Browse community tickets without reporter identity                 | no                    | Czeka na S-02 |
| S-05       | [#22](https://github.com/msdevpl/10xDevs4/issues/22) | manager-ticket-queue        | Manager ticket queue sorted by deadline urgency                    | no                    | Czeka na S-02 |
| S-06       | [#23](https://github.com/msdevpl/10xDevs4/issues/23) | p1-email-alert              | E-mail the manager about new P1 tickets                            | no                    | Czeka na S-02 i konto e-mail z weryfikacją domeny |
| S-07       | [#24](https://github.com/msdevpl/10xDevs4/issues/24) | manager-status-change       | Manager changes ticket status, resident sees it                    | no                    | Czeka na S-04, S-05 |
| S-08       | [#25](https://github.com/msdevpl/10xDevs4/issues/25) | priority-correction         | Manager corrects priority with audit trail                         | no                    | Czeka na S-05 |
| S-09       | [#26](https://github.com/msdevpl/10xDevs4/issues/26) | assisted-ticket-entry       | Staff enters a ticket on behalf of a resident                      | no                    | Czeka na S-02 |
| S-10       | [#27](https://github.com/msdevpl/10xDevs4/issues/27) | account-creation            | Staff creates resident accounts; password reset by staff and by e-mail link | no                    | Czeka na S-01; reset e-mailem czeka na konto e-mail (jak S-06) |
| S-11       | [#28](https://github.com/msdevpl/10xDevs4/issues/28) | ai-triage-suggestion        | AI triage suggestion for unclassified tickets                      | no                    | Czeka na S-08 i zasób Azure OpenAI (EU) |

## Open Roadmap Questions

1. **Insight vs status quo** — dlaczego gotowe oprogramowanie dla wspólnot nie rozwiązuje tego problemu? — Owner: user. Block: roadmap-wide (nie blokuje planowania; dotyczy decyzji „kupić czy budować”). — Issue: [#29](https://github.com/msdevpl/10xDevs4/issues/29)
2. **Kiedy zgłoszenie dostaje „Do oceny”, skoro kategoria ma domyślny priorytet?** — czy kategoria jest obowiązkowa, czy istnieje kategoria bez priorytetu (np. „Inne”)? — Owner: user. Block: S-02 (pośrednio S-08, S-11). — Issue: [#30](https://github.com/msdevpl/10xDevs4/issues/30)
3. **Wartości startowe** — kategorie z domyślnymi priorytetami, katalog słów kluczowych, czasy reakcji P1–P4, termin oceny „Do oceny”. — Owner: user. Block: wdrożenie dla mieszkańców (nie planowanie S-02). — Issue: [#31](https://github.com/msdevpl/10xDevs4/issues/31)
4. **Zakres anonimizacji (FR-016, poza MVP)** — kto wywołuje anonimizację i co po niej zostaje. — Owner: user. Block: — (po MVP). — Issue: [#32](https://github.com/msdevpl/10xDevs4/issues/32)
5. **Treść kart bezpieczeństwa (FR-021)** — które atrybuty, jaka treść, kto zatwierdza. — Owner: user. Block: wdrożenie dla mieszkańców (nie planowanie S-03). — Issue: [#33](https://github.com/msdevpl/10xDevs4/issues/33)
6. **Zgody na zmiany w Azure** — tożsamość/role dla dostępu API do Azure SQL (F-01), zasób Azure OpenAI w UE (S-11) i konto usługi e-mail (S-06) wymagają Twojej decyzji przed wdrożeniem tych plastrów. — Owner: user. Block: F-01 (wdrożenie), S-06, S-11. — Issue: [#34](https://github.com/msdevpl/10xDevs4/issues/34)

## Parked

- **Duplikaty: alert przy zgłaszaniu i obsługa przez zarządcę (FR-006, FR-012)** — Why parked: PRD §Non-Goals, przy jednej wspólnocie niska wartość; wspólna lista (S-04) częściowo zastępuje sygnał.
- **Edycja własnego zgłoszenia z reklasyfikacją (FR-008)** — Why parked: PRD §Non-Goals, redukcja zakresu 2026-11-26.
- **Notatki serwisowe (FR-011)** — Why parked: PRD §Non-Goals.
- **Anonimizacja w aplikacji i harmonogram retencji (FR-016)** — Why parked: PRD §Non-Goals; w MVP ręczna procedura.
- **Podbicia zgłoszeń (FR-017)** — Why parked: PRD §Non-Goals, redukcja zakresu.
- **Panel konfiguracji katalogu reguł (FR-018)** — Why parked: PRD §Non-Goals; katalog jako wartości startowe przy wdrożeniu.
- **Rola pracownika serwisu (FR-019, FR-020)** — Why parked: PRD §Non-Goals; zarządca przekazuje kontakt poza aplikacją.
- **Wiele wspólnot** — Why parked: PRD §Non-Goals; MVP = jedna wspólnota, ale projekt ma tego nie blokować (shape-notes, Forward: technical-roadmap).
- **Powiadomienia wychodzące poza alertem P1 (np. zmiana statusu dla mieszkańca, SMS)** — Why parked: PRD §Non-Goals.
- **Komentarze i czaty pod zgłoszeniami** — Why parked: PRD §Non-Goals.
- **Raporty i analityka dla zarządu wspólnoty** — Why parked: PRD §Non-Goals.
- **Asystent AI (czat) przy zgłaszaniu** — Why parked: PRD §Non-Goals (pomysły po MVP); w MVP zastępuje go karta bezpieczeństwa (S-03).
- **Asystent głosowy (telefoniczny)** — Why parked: PRD §Non-Goals (kolejne fazy, po asystencie AI).
- **Odświeżanie list na żywo (push z serwera)** — Why parked: PRD tego nie wymaga; przy ryzyku „czas” listy odświeżają się przy wejściu i ręcznie. Technologia zostaje w stacku na później.

## Milestone History

## Done
