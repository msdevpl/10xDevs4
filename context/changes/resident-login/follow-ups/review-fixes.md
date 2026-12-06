# Review fixes: resident-login

Follow-ups queued during triage of `reviews/impl-review.md` (2026-12-06).

- [ ] **F4: add the Google sign-in slice to the roadmap.** Run `/10x-roadmap` and add a slice after S-01 for signing in with Google, deferred in the plan ("What We're NOT Doing"). It reuses `ITokenService.IssueAsync`, so a future `/api/auth/google` issues the same token pair. Accounts are matched by e-mail; no self-registration.
