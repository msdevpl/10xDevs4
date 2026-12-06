# Roadmap → GitHub Issues: session summary

> Session date: 2026-12-05. Source: `context/foundation/roadmap.md` (v1, milestone M-01).
> Result: the roadmap is tracked as GitHub Issues in `msdevpl/10xDevs4` under milestone M-01.
> `roadmap.md` stays the source of truth for scope and sequencing. GitHub Issues track execution.

## 1. Goal

Convert `context/foundation/roadmap.md` into GitHub issues in three steps:

1. Identify the task management system.
2. Propose an issue format.
3. After approval, migrate the roadmap with the GitHub CLI (`gh`).

## 2. Discovery: which task management system

| Check | Finding |
| --- | --- |
| Git remote | `https://github.com/msdevpl/10xDevs4.git`, so GitHub is the tracker |
| `gh` auth | Logged in as `msdevpl`, scopes `repo`, `workflow`, `read:org`, `gist`, `write:packages` |
| Repo | **Public**, Issues enabled, Projects enabled |
| Existing issues | None (numbers #1–#16 were used by pull requests, so issues started at #17) |
| Milestones | None |
| Labels | GitHub defaults only (`bug`, `enhancement`, `question`, …) |
| Issue templates | None (`.github/` holds only `workflows/`) |
| Issue types | Available at org level: `Task`, `Bug`, `Feature` |
| Projects (v2) | Not readable: the token lacks the `read:project`/`project` scope. Not needed for the migration. To add a board later, run `gh auth refresh -s project`. |

Conclusion: **GitHub Issues** + **Milestones** + **labels** + **issue types** + **native "blocked by" dependencies**.

## 3. Decisions (approved by the user)

| # | Question | Decision |
| --- | --- | --- |
| 1 | Language of issues | **English title, Polish body.** The title comes from the roadmap's Backlog Handoff table, prefixed with the roadmap ID. The body is the Polish roadmap text. |
| 2 | Open roadmap questions as issues? | **Yes.** All 6 questions became issues labelled `question`. |
| 3 | Write the issue numbers back into `roadmap.md`? | **Yes**, through a feature branch and PR (never directly to `main`). |
| — | Milestone due date | 2027-01-10, the real MVP deadline from the project. Individual issues have no dates, and no estimates were invented. |

## 4. Issue format

### Roadmap items (F-01, S-01 … S-11)

- **Title:** `[<Roadmap ID>] <English title from the Backlog Handoff>`, for example `[S-02] Submit a ticket and see priority and target deadline`.
- **Type:** `Task` for the foundation (F-01) and `Feature` for slices.
- **Milestone:** `M-01: Przepływ MVP 1–8 działa end-to-end`.
- **Body sections**, copied from the roadmap item:
  - Header line: Roadmap ID · Change ID · Stream · Roadmap status
  - Slice heading (Polish)
  - `## Outcome`
  - `## PRD refs`
  - `## Prerequisites`, as `#N` links, plus `Parallel with`
  - `## Unlocks` (F-01 only)
  - `## Blockers`
  - `## Unknowns`, as a task list (`- [ ]`) so they can be ticked off
  - `Related open questions`, as `#N` links to Q-issues
  - `## Risk`
  - `## Next step`: `/10x-plan <change-id>` plus the handoff note
  - Footer: `Source: context/foundation/roadmap.md (v1)`

### Open-question issues (Q-1 … Q-6)

- **Title:** `[Q-<n>] <English summary of the question>`
- **Type:** `Task`; **label:** `question`; **milestone:** none
- **Body:** the original Polish question text, then `Blocks:` and `Related:` links to roadmap issues, then the source footer.

### Labels created

| Label | Colour | Meaning | Applied to |
| --- | --- | --- | --- |
| `foundation` | `#0e8a16` | Bounded enabler for a vertical slice | F-01 |
| `slice` | `#1d76db` | Vertical end-to-end slice | S-01 … S-11 |
| `stream:A` | `#c5def5` | Ścieżka mieszkańca | F-01, S-01, S-02, S-03, S-04, S-07 |
| `stream:B` | `#c5def5` | Obsługa zarządcy | S-05, S-07, S-08, S-11 |
| `stream:C` | `#c5def5` | Alert P1 | S-06 |
| `stream:D` | `#c5def5` | Kanał administracji | S-09, S-10, S-12, S-13 |
| `status:ready` | `#2ea44f` | Ready for `/10x-plan` | F-01 |
| `status:blocked` | `#b60205` | Blocked by an open decision | S-02 |
| `north-star` | `#fbca04` | Roadmap north star | S-02 |
| `nice-to-have` | `#bfdadc` | Nice-to-have, after the main path | S-11 |
| `external-blocker` | `#d93f0b` | Waits on an account or resource outside the repo | S-06 (e-mail service), S-11 (Azure OpenAI), S-13 (e-mail service) |

The roadmap status "proposed" is the default, so it has no label. The existing `question` label is reused for Q-issues.

## 5. Result: issue map

Milestone: [M-01: Przepływ MVP 1–8 działa end-to-end](https://github.com/msdevpl/10xDevs4/milestone/1) (#1, due 2027-01-10)

| Roadmap ID | Issue | Type | Labels | Blocked by (native) |
| --- | --- | --- | --- | --- |
| F-01 | [#17](https://github.com/msdevpl/10xDevs4/issues/17) | Task | foundation, stream:A, status:ready | — |
| S-01 | [#18](https://github.com/msdevpl/10xDevs4/issues/18) | Feature | slice, stream:A | #17 |
| S-02 | [#19](https://github.com/msdevpl/10xDevs4/issues/19) | Feature | slice, stream:A, status:blocked, north-star | #18, #30 (Q-2) |
| S-03 | [#20](https://github.com/msdevpl/10xDevs4/issues/20) | Feature | slice, stream:A | #19 |
| S-04 | [#21](https://github.com/msdevpl/10xDevs4/issues/21) | Feature | slice, stream:A | #19 |
| S-05 | [#22](https://github.com/msdevpl/10xDevs4/issues/22) | Feature | slice, stream:B | #19 |
| S-06 | [#23](https://github.com/msdevpl/10xDevs4/issues/23) | Feature | slice, stream:C, external-blocker | #19, #34 (Q-6) |
| S-07 | [#24](https://github.com/msdevpl/10xDevs4/issues/24) | Feature | slice, stream:A, stream:B | #21, #22 |
| S-08 | [#25](https://github.com/msdevpl/10xDevs4/issues/25) | Feature | slice, stream:B | #22 |
| S-09 | [#26](https://github.com/msdevpl/10xDevs4/issues/26) | Feature | slice, stream:D | #19 |
| S-10 | [#27](https://github.com/msdevpl/10xDevs4/issues/27) | Feature | slice, stream:D | #18 |
| S-11 | [#28](https://github.com/msdevpl/10xDevs4/issues/28) | Feature | slice, stream:B, nice-to-have, external-blocker | #25, #34 (Q-6) |
| S-12 | [#39](https://github.com/msdevpl/10xDevs4/issues/39) | Feature | slice, stream:D | #27, #19 |
| S-13 | [#40](https://github.com/msdevpl/10xDevs4/issues/40) | Feature | slice, stream:D, external-blocker | #27, #34 (Q-6) |
| Q-1 | [#29](https://github.com/msdevpl/10xDevs4/issues/29) | Task | question | — |
| Q-2 | [#30](https://github.com/msdevpl/10xDevs4/issues/30) | Task | question | — (blocks #19) |
| Q-3 | [#31](https://github.com/msdevpl/10xDevs4/issues/31) | Task | question | — |
| Q-4 | [#32](https://github.com/msdevpl/10xDevs4/issues/32) | Task | question | — |
| Q-5 | [#33](https://github.com/msdevpl/10xDevs4/issues/33) | Task | question | — |
| Q-6 | [#34](https://github.com/msdevpl/10xDevs4/issues/34) | Task | question | — (blocks #23, #28) |

Totals: 1 milestone, 11 new labels, 18 issues (12 roadmap + 6 questions), 15 native "blocked by" links.

Update 2026-12-06 (full account management): #27 (S-10) retitled and rescoped; new #39 (S-12) and #40 (S-13) with 4 native "blocked by" links; #34 (Q-6) now also blocks S-13. Total: 20 issues, 19 native links.

### Question titles (English)

| Q | Title |
| --- | --- |
| Q-1 | Explain why off-the-shelf community software does not solve the problem |
| Q-2 | Decide when a ticket gets “Do oceny” if every category has a default priority |
| Q-3 | Provide seed values: categories, keywords, P1–P4 response times |
| Q-4 | Define the anonymization scope (FR-016, post-MVP) |
| Q-5 | Provide safety card content and approver (FR-021) |
| Q-6 | Approve Azure changes: SQL identity, Azure OpenAI in the EU, e-mail service |

Questions linked only in the body text (no native link, because they don't block planning): Q-2 → S-08, S-11; Q-3 → S-02; Q-5 → S-03; Q-6 → F-01.

## 6. How the migration was executed

A single Python script (`migrate.py`, kept in the session scratchpad and not committed) did the work:

1. **Parse** `roadmap.md`:
   - the `### F-NN` / `### S-NN` sections and their `- **Field:**` bullets, with sub-bullets for Unknowns
   - the Backlog Handoff table (change ID, English title, notes)
   - the milestone Intent and Done when
   - the Open Roadmap Questions list
   - Streams were mapped by hand from the Streams table.
2. **Dry run** (the default): printed the plan (titles, types, labels, dependencies) and wrote every issue body to Markdown files for review. Nothing was sent to GitHub.
3. **Apply** (`--apply`), in passes, saving issue numbers and IDs to `state.json` after each step so the script can be rerun safely:
   - create missing labels (`gh label create`)
   - create the milestone (`gh api repos/msdevpl/10xDevs4/milestones`, with `due_on`)
   - **pass 1:** create every issue with a placeholder body (`gh issue create --label … --milestone …`) to get its number
   - **pass 2:** fill the real bodies once all numbers were known, so `#N` cross-links resolve (`gh issue edit --body-file -`), and set the issue type (`gh api -X PATCH repos/…/issues/N -f type=Feature|Task`)
   - **pass 3:** add native dependencies (`gh api repos/…/issues/N/dependencies/blocked_by -F issue_id=<database id>`)

The script ran twice. The first run created everything. My output filter (BSD `sed` alternation) hid its log, so I ran it again. Because of `state.json`, the second run skipped the existing issues and links and only rewrote the bodies to the same content. **No duplicates were created.**

### Verification performed

- `gh issue list`: all 18 issues present, with the expected titles, labels and milestone (roadmap issues only).
- `gh api …/dependencies/blocked_by` on #19, #23, #24, #28: links as expected.
- Issue types: #17 and #29–#34 are `Task`; #18–#28 are `Feature`.
- Body of #19: placeholders resolved (`- #18 S-01`, `#30 (Q-2), #31 (Q-3)`).

## 7. Deviation from the proposal

- **Q-6 does not natively block F-01.** The proposal said "Q-6 blocks F-01's deploy, S-06 and S-11". The roadmap marks F-01's Azure-identity unknown as `Block: no`, and F-01 is the only `status:ready` item. A native link would have shown F-01 as blocked, so the link was left out. F-01 ↔ Q-6 are still cross-referenced in both bodies.

## 8. Write-back to the roadmap (PR #35)

- Branch `docs/roadmap-github-issues`, [PR #35](https://github.com/msdevpl/10xDevs4/pull/35) "Link the roadmap to its GitHub issues". Left open for the user to review and merge.
- Changes to `context/foundation/roadmap.md`:
  - front matter: `tracker: https://github.com/msdevpl/10xDevs4/milestone/1`
  - Backlog Handoff table: new **Issue** column (F-01, S-01 … S-11 → #17–#28)
  - Open Roadmap Questions: `— Issue: [#N](…)` appended to Q-1 … Q-6 (#29–#34)

## 9. Keeping GitHub and the roadmap in sync

- **Scope or sequencing changes:** edit `roadmap.md` first (with `/10x-roadmap`), then mirror the change on the issue (title, body, labels, blocked-by links).
- **Slice becomes ready:** swap the labels, for example `gh issue edit 19 --remove-label status:blocked --add-label status:ready`, and set `Status: ready` in `roadmap.md`.
- **Question answered:** close the Q-issue with the decision as a comment. Its native "blocked by" link then stops blocking the dependent slice. Record the answer in the PRD or roadmap.
- **Slice done:** the implementation PR closes the issue (`Closes #N`). Mark the item `done` in `roadmap.md`. When every M-01 issue is closed, close the milestone and run `/10x-roadmap` to close M-01.
- **Change folder:** when `/10x-new <change-id>` creates `context/changes/<change-id>/`, reference the issue number there.
- **Visibility:** the repo is public, so never put resident personal data or secrets into issues.

## 10. Next steps

1. Review and merge PR #35.
2. Start F-01 (#17), the only ready item: `/10x-plan sql-walking-skeleton`.
3. Answer Q-2 (#30). It blocks the north star S-02 (#19).
4. Optional: `gh auth refresh -s project` and create a Projects board (Status, Stream) from milestone M-01.
