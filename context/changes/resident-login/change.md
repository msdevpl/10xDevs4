---
change_id: resident-login
title: Resident login
status: impl_reviewed
created: 2026-12-06
updated: 2026-12-06
archived_at: null
---

## Notes

<!-- Free-form notes for this change: links, ad-hoc context, decisions that don't belong in research/frame/plan. -->

- Production rollout (2026-12-06): PR #41 merged as `fee0d04`, deploy run 47699391195 green, `AddIdentityAndRefreshTokens` applied, revision `--0000008` healthy, seeder created accounts 0 (Resident), 1 (Staff), 2 (Manager). Secrets `jwt-signing-key` and `seed-password-0..2` plus `Jwt__SigningKey` and `SeedAccounts__0..2__*` were set before the merge.
- 5.7 deferred (user decision, 2026-12-06): the `seed-password-0..2` secrets and `SeedAccounts__*` env vars stay in the Container App. Reason: if the database is recreated, the seeder restores the accounts, and until S-10 it is the only way to add an account. Retire them (runbook, "Retiring the password secrets") when S-10 (`account-creation`) ships the password change and in-app account creation, and in any case before real residents use the app. Until then the secret holds the live password of any account whose password hasn't changed.
