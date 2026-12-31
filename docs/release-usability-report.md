# Usability and recovery · 13C.2

This is an engineering walkthrough in VS 2026 Community 18.13.2 and VS Code 1.151.1. It records the interaction steps exercised by automation. No novice user study or physical key timing was performed.

## From opening a solution to reviewed output

| Step | Observation and guidance |
|---|---|
| 1–2 · discover and enable | DTE exposed Tools commands. Status wrote Disabled. Local loading stayed unavailable until explicit Yes for the displayed solution. Denial was recoverable by running Enable again. The Output pane is the first diagnostic stop. |
| 3–4 · load and find | A picker, alias field and separate load approval made the selected path reviewable. Filtering and page ranges worked on 72 synthetic endpoints. After malformed JSON, the error suggested checking encoding, size and document. The previous catalog stayed usable. |
| 5 · choose a profile | Configure showed detected, manual session and request override sources, serializer and references. Ambiguous contexts asked for a choice. The 50-project fallback used the same wording as an unsaved file, which gives little explanation of the scan limit. |
| 6–7 · complete | Explicit lists and opt-in automatic suggestions delivered individual segments. The colon remains a deliberate separator. No result inserted generated code. Physical mapping and snippet navigation remain open. |
| 8–10 · configure and preview | The empty OR choice produced actionable guidance. Selecting anonymous allowed preview. Multi-source output disabled Insert. Source and metadata are separately named. Configuration changes now require fresh review. The editor probe verified Undo. Clipboard contents were left alone. |
| 11–12 · dependencies and files | Dependency and selected/all previews exposed text before output. Review folder and Authorize and create are separate actions. Five two-schema approvals succeeded. A changed destination required another review. Conflicts were listed by path. Check the per-file report even when the footer mentions Build Action. |
| 13–15 · recover and close | Reload, unload, backend fault, explicit restart, close and reopen were exercised. Restart restored an empty session. Reopen required authorization again. The next load uses the picker. |

## Follow-up

Preserve the solution, file, pack and creation decisions. They protect different resources. The load sequence needs both path selection and consent. Pack activation deliberately follows validation. No repeated consent appeared during ordinary browsing. Real confirmation fatigue remains a user-study question.

Future work could distinguish scan limits from missing ownership, focus the first actionable field after a transition and make unsuccessful output summaries more prominent. Keep these separate from the freeze. The template catalog remains modal. See the [accessibility assessment](release-accessibility-report.md) and [open manual checks](release-manual-signoff-checklist.md).
