<!-- IMPL-REVIEW-REPORT -->
# Implementation Review: Sign in to seeded accounts (S-01)

- **Plan**: context/changes/resident-login/plan.md
- **Scope**: Full plan
- **Reviewed phases**: 1, 2, 3, 4, 5
- **Date**: 2026-12-06
- **Verdict**: NEEDS ATTENTION
- **Findings**: 0 critical, 4 warnings, 5 observations

Diff reviewed: `c6705ea..fee0d04` (main before S-01 → merge of PR #41). Automated criteria re-run on 2026-12-06: build, `dotnet format --verify-no-changes`, `dotnet test` (27 integration + 1 domain, all green), `has-pending-model-changes` (no changes), client `dotnet publish`, and the three trace greps (weather / SignalR.Client / bootstrap) all pass. Production checks 5.1–5.3 passed after the merge (deploy run 47699391195).

## Verdicts

| Dimension | Verdict |
|-----------|---------|
| Plan Adherence | WARNING |
| Scope Discipline | PASS |
| Safety & Quality | WARNING |
| Architecture | PASS |
| Pattern Consistency | PASS |
| Success Criteria | PASS |

Notes: every planned file and contract bullet matches. Unplanned code additions (`AuthClaimTypes`, `AppPaths`, `RoleLabels`, `UserGreeting`, `ApiHttpClients`, `ITokenService`, the `Microsoft.IdentityModel.JsonWebTokens` package, the Rider `.http` file, stricter validation in the seeder, JwtOptions and `ValidAlgorithms`) support or harden planned work. The PRD/roadmap expansion (FR-024–FR-031, S-12, S-13) came from commit 81cc875 and is recorded in the plan as a deliberate decision. No "What We're NOT Doing" boundary was crossed. Growth of `RefreshTokens` is accepted in the plan's Performance Considerations and is not listed.

## Findings

### F1 — Open redirect through control characters in returnUrl

- **Severity**: ⚠️ WARNING
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Safety & Quality
- **Location**: src/ZgloszeniaWspolnoty.Client/Auth/AppPaths.cs:38
- **Detail**: `SafeReturnUrl` rejects only the `//` and `/\` prefixes. `[SupplyParameterFromQuery]` decodes the value, so `?returnUrl=/%09/evil.com` arrives as `"/\t/evil.com"` and passes. Blazor's JS `navigateTo` resolves it through the browser URL parser, which strips tab, CR and LF, so the result is `//evil.com`: an external navigation. `Login.razor:55-57` redirects an already signed-in user straight away, so a crafted link sends them to a phishing page without any interaction.
- **Fix**: Also return `Home` when `returnUrl` contains any control character or a backslash (`returnUrl.Any(c => char.IsControl(c) || c == '\\')`). With no client test project, cover it with a small test or a manual check of `/%09/`, `/%0a/` and `/%0d/`.
- **Decision**: FIXED — `SafeReturnUrl` rejects a backslash or control character anywhere (replaces the `/\` prefix check)

### F2 — Login reveals whether an e-mail has an account (timing and lockout message)

- **Severity**: ⚠️ WARNING
- **Impact**: 🔎 MEDIUM — real tradeoff; pause to reason through it
- **Dimension**: Safety & Quality
- **Location**: src/ZgloszeniaWspolnoty.Infrastructure/Identity/AuthService.cs:24-38
- **Detail**: An unknown e-mail returns `InvalidCredentials` before any password hashing. A known e-mail runs PBKDF2 in `CheckPasswordSignInAsync` (tens of ms), so response time reveals whether the account exists. In addition, the 5th failed attempt on an existing account returns the lockout message, which an unknown e-mail never gets. The comment in `AuthResult.cs:15` ("indistinguishable on purpose") doesn't hold. Resident e-mails are personal data.
- **Fix A ⭐ Recommended**: For an unknown user, verify the password against a static dummy hash (`IPasswordHasher<AppUser>.VerifyHashedPassword`) to even out the timing, keep the lockout message (planned in Phase 3 and tested in 4.7), and correct the `AuthResult` comment to describe the accepted trade-off.
  - Strength: Removes the cheap timing oracle with a few lines, and keeps the lockout feedback that users and the plan expect.
  - Tradeoff: The lockout message still confirms an account after 5 attempts (slow, and it locks the account as it does so).
  - Confidence: HIGH — standard mitigation; `IPasswordHasher<AppUser>` is already registered by Identity.
  - Blind spot: Timing differences from the DB lookup itself (`FindByEmailAsync` hit vs. miss) are small but not measured.
- **Fix B**: Fix A plus the same generic 401 title for lockout and wrong credentials.
  - Strength: No enumeration through messages at all.
  - Tradeoff: A locked-out resident doesn't learn why sign-in fails; contradicts the plan's response table and manual check 4.7.
  - Confidence: MED — a product call more than a technical one.
  - Blind spot: Effect on support requests from residents.
- **Decision**: FIXED via Fix A — unknown e-mails are verified against a per-process dummy hash; the lockout message stays as an accepted trade-off, stated in the `AuthResult` comment

### F3 — A duplicated tab shares the refresh-token family, and reuse detection signs both tabs out

- **Severity**: ⚠️ WARNING
- **Impact**: 🔎 MEDIUM — real tradeoff; pause to reason through it
- **Dimension**: Safety & Quality
- **Location**: src/ZgloszeniaWspolnoty.Client/Auth/SessionStore.cs, src/ZgloszeniaWspolnoty.Client/Auth/AuthSession.cs:109-142
- **Detail**: Browsers copy sessionStorage into a duplicated tab (and into a `window.open` without noopener). The `SemaphoreSlim` serializes refreshes only within one tab. The first tab that refreshes rotates the token; the second then presents the revoked one, the API treats it as reuse (`AuthService.cs:55-58`) and revokes the family, so both tabs land on `/logowanie` within 15 minutes. A manager working in two tabs will hit this.
- **Fix A ⭐ Recommended**: Give each tab its own identity: on start, if sessionStorage holds a session but `window.name` lacks this tab's marker (it isn't copied on duplication), drop the copied session so the new tab asks to sign in, then set the marker.
  - Strength: Keeps strict reuse detection on the server; the fix is client-only and small (one JS interop call).
  - Tradeoff: A duplicated tab needs its own sign-in, which users may find surprising.
  - Confidence: MED — `window.name` behaviour on duplication varies slightly between browsers; needs a manual check in Chrome, Safari (iOS) and Firefox.
  - Blind spot: Not verified how mobile Safari handles "open in new tab" for sessionStorage.
- **Fix B**: Accept and document it (CLAUDE.md, client sign-in bullet) and revisit when users report it.
  - Strength: Zero code now, before the 2027-01-10 deadline.
  - Tradeoff: Surprising sign-outs for anyone using two tabs.
  - Confidence: HIGH — behaviour is understood.
  - Blind spot: How often managers and staff actually work in several tabs.
- **Decision**: FIXED via Fix A — `SessionStore` ties the session to a tab marker kept in sessionStorage and `window.name` (`wwwroot/js/tab-marker.js`); a copied session is dropped locally without a server sign-out; a session without a marker (from before the fix) is kept. Needs a manual check: Chrome duplicate tab (new tab asks to sign in, the original keeps working), F5 keeps the session.

### F4 — Google sign-in slice not added to the roadmap

- **Severity**: ⚠️ WARNING
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Plan Adherence
- **Location**: context/foundation/roadmap.md
- **Detail**: Plan "What We're NOT Doing" says the deferred Google sign-in slice "must be added to the roadmap via `/10x-roadmap`". No foundation document mentions Google (`grep -i google context/foundation/` is empty), so the deferral can get lost.
- **Fix**: Run `/10x-roadmap` to add a Google sign-in slice after S-01 (it reuses `ITokenService`).
- **Decision**: FIXED — recorded in roadmap `## Parked` (2026-12-07): no PRD anchor, so not a slice; returns via a new PRD version in a later milestone

### F5 — No rate limiting on the auth endpoints; lockout can be kept up indefinitely

- **Severity**: 💡 OBSERVATION
- **Impact**: 🔎 MEDIUM — real tradeoff; pause to reason through it
- **Dimension**: Safety & Quality
- **Location**: src/ZgloszeniaWspolnoty.Api/Program.cs
- **Detail**: Lockout is per account (5 attempts, 5 min). Anyone who knows the manager's e-mail can keep the account locked by retrying every 5 minutes; password spraying across many accounts isn't throttled either. `ForwardedHeaders` already yields the client IP behind the Container Apps ingress.
- **Fix**: Add `AddRateLimiter` with a per-IP fixed or sliding window on `/api/auth/*` (e.g. 10 requests/minute), returning 429 with a Polish ProblemDetails title.
  - Strength: Built into ASP.NET Core; small, testable change.
  - Tradeoff: Residents behind one NAT (same building network) share a limit; choose a generous window.
  - Confidence: MED — the per-IP partition depends on `ForwardedHeaders` being right in production (it is tested).
  - Blind spot: Behaviour with `maxReplicas > 1` (in-memory limiter is per replica); fine at `maxReplicas=1`.
- **Decision**: FIXED — `LoginRateLimit` (Api): fixed 1-minute window per client IP on `POST /api/auth/login` only (refresh tokens can't be guessed, and residents behind one NAT refresh often), default 10 (`RateLimiting:LoginPermitLimit`), 429 with a Polish ProblemDetails title that the client shows; `LoginRateLimitTests` cover the limit and per-IP partitioning; `ApiFactory` raises the limit for the other tests

### F6 — Refresh-token family has no absolute lifetime

- **Severity**: 💡 OBSERVATION
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Safety & Quality
- **Location**: src/ZgloszeniaWspolnoty.Infrastructure/Identity/TokenService.cs:58
- **Detail**: Each rotation sets `ExpiresAt = now + 12 h` (as the plan says: "valid 12 h from issue"), so a family that refreshes at least every 12 h lives forever, including a stolen token that is never replayed against its owner. The client session ends with the tab, but the server doesn't enforce a cap.
- **Fix**: Decide the intent and record it in tech-stack.md (`auth_strategy`): either keep sliding, or carry the family's first `ExpiresAt` over on rotation for a hard 12 h cap.
- **Decision**: FIXED — hard cap: `RefreshAsync` passes the old token's `ExpiresAt` to `ITokenService.IssueAsync`, so a session ends 12 h after sign-in; the expiry test now asserts this (`Refresh_TwelveHoursAfterSignIn_IsRejectedEvenAfterRotation`); recorded in tech-stack.md `auth_strategy`

### F7 — Client sign-in and refresh let some exceptions escape

- **Severity**: 💡 OBSERVATION
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Safety & Quality
- **Location**: src/ZgloszeniaWspolnoty.Client/Auth/AuthApiClient.cs:40, :50-62
- **Detail**: `LoginAsync` catches only `HttpRequestException`. A `TaskCanceledException` from `HttpClient.Timeout` (a hanging cold start) or a `JsonException` (a 200 with HTML, e.g. a wrong `ApiBaseAddress` hitting the SWA fallback) escapes `Login.razor:70` and shows `#blazor-error-ui`. A timeout in `RefreshAsync` reaches `UserGreeting.razor:39`, which treats it as navigation away and leaves the skeleton forever.
- **Fix**: Catch `TaskCanceledException` not caused by the caller's token, and `JsonException`, and map both to the connection-error result.
- **Decision**: FIXED — `AuthApiClient.LoginAsync` maps a timeout and `JsonException` to the connection-error message; `RefreshAsync` rethrows both as `HttpRequestException` (its documented contract); `UserGreeting` treats cancellation as navigation only when it disposed, otherwise a timeout or bad JSON shows the failed state

### F8 — Refresh timing depends on the device clock

- **Severity**: 💡 OBSERVATION
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Safety & Quality
- **Location**: src/ZgloszeniaWspolnoty.Client/Auth/AuthSession.cs:146-147
- **Detail**: The client compares the server's absolute `AccessTokenExpiresAt` with the browser clock. A device clock running more than ~14.5 minutes fast refreshes before every API call (a rotation per request). A slow clock is covered by the 401 → refresh → retry path.
- **Fix**: On receipt, store a local expiry computed from the token's lifetime (`expiresAt - issuedAt`, or an `ExpiresIn` field) instead of the server's absolute time.
- **Decision**: FIXED — `AuthSession.SetAsync` stores `AccessTokenExpiresAt` as device time + the token's `exp - iat` (read from the JWT payload); falls back to the server value if the token can't be read; no contract change

### F9 — Concurrent-refresh path and SafeReturnUrl have no tests

- **Severity**: 💡 OBSERVATION
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Safety & Quality
- **Location**: src/ZgloszeniaWspolnoty.Infrastructure/Identity/AuthService.cs:83-89; tests/ZgloszeniaWspolnoty.Api.IntegrationTests/AuthEndpointsTests.cs
- **Detail**: The `DbUpdateConcurrencyException` branch (two refreshes with the same token at once), the core of the rotation race-safety claim, isn't tested. `SafeReturnUrl` has no tests either (there's no client test project), and F1 shows it needs some.
- **Fix**: Add a `Task.WhenAll` integration test with two refreshes of one token (expect one 200, one 401, and the new token revoked); cover `SafeReturnUrl` when F1 is fixed.
- **Decision**: FIXED — `AuthEndpointsTests.Refresh_SameTokenTwiceAtOnce_OneWinsThenTheFamilyIsRevoked` (stable over 3 runs); new project `tests/ZgloszeniaWspolnoty.Client.Tests` (in the solution, so CI runs it) with `AppPathsTests` for `SafeReturnUrl`, including the F1 control-character cases
