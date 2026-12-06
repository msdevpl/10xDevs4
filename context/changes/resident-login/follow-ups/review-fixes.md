# Review fixes: resident-login

Follow-ups queued during triage of `reviews/impl-review.md` (2026-12-06).

- [x] **F4: add the Google sign-in slice to the roadmap.** Run `/10x-roadmap` and add a slice after S-01 for signing in with Google, deferred in the plan ("What We're NOT Doing"). It reuses `ITokenService.IssueAsync`, so a future `/api/auth/google` issues the same token pair. Accounts are matched by e-mail; no self-registration.
  - Done 2026-12-07 as a `## Parked` entry, not a slice: the PRD (v1) doesn't include Google sign-in and `tech-stack.md` rules out an external identity provider, so the roadmap can't sequence it (every slice must trace to a PRD ID). It returns through a new PRD version in a later milestone.
