# Decisions before Prompt 14B

**All pending.** Each row requires explicit approval before implementing its recommendation. IDs can be answered individually. Publication requires a separate final decision. M means maintainer, A means repository administrator. Obtain qualified review where rights are uncertain.

| ID and context | Alternatives | Recommendation and benefit | Cost or risk | Consequence and prerequisite |
|---|---|---|---|---|
| D01 · authority | Confirm, replace disputed parts, stay private | M documents rights for code, assets, work obligations and contributions | Time and possible exclusions. Wrong grant could expose third-party work | Complete [checklist](release-ownership-checklist.md) before grants or listing |
| D02 · project terms | MIT, Apache, BSD, MPL, GPL, private | M prefers Apache-2.0 for express contributor patent terms | More change and notice tracking than MIT | After D01 add approved text and package metadata, rebuild |
| D03 · output | Project terms alone, separate permission, separate template license | M authorizes broad first-party rendered-output reuse without attribution | Requires all rightsholders. Cannot cover inputs | D01–02, review [wording](drafts/generated-output.md) and examples |
| D04 · redistribution | Approve audited set, obtain further evidence, remove components | M with reviewer disposes each gap and verifies native terms | Delays release. Incorrect attribution or grants | Reconcile seven unknowns, vendor texts and apphost before approval |
| D05 · remote policy | A local, B public, C managed, D current | M chooses A for preview. Smallest transport exposure | Breaks URL workflows and CLI HTTP | Approve migration, shared enforcement and explicit revalidation |
| D06 · enterprise routes | None, managed exceptions, unmanaged private access | M defers exceptions. Consider C after B | Internal developers need exports | Requires D05 and future admin policy, proxy and socket evidence |
| D07 · reproducibility | Existing restores, partial locks, all-root locks | M pilots SDK pin and eleven locks with locked CI | RID and classic project drift | Compare SDKs and matrix first, approve resulting graph |
| D08 · maintenance | Manual, review PRs, automatic merges | M/A use monitored alerts and grouped review PRs | Triage workload and update churn | Assign reviewer and backup. D07 informs lock updates |
| D09 · disclosure | GitHub private reporting, monitored private mailbox | M/A verify a private GitHub channel and backup | Requires monitoring and access continuity | Confirm eligibility, support versions and owner before publishing SECURITY |
| D10 · contributions | Simple declaration, DCO, CLA, closed | M uses inbound matching terms and rights declaration | Less formal evidence than signed agreement | D01–03 before accepting outside work |
| D11 · privacy | Approve corrected statement, restrict features, defer | M approves data flows specific to final build | Re-review after network, logging or host changes | D05, D09 and contact details before adoption |
| D12 · maturity | Internal, restricted preview, stable | M keeps internal now, targets Windows x64 preview | Lower reach and explicit limitations | Require documented closure or accepted disposition of gates |
| D13 · identity | Individual, organization, defer | M verifies authorized publisher, listing name and recovery owner | Account and trademark risk | D01, D04, D09, D11 and terms review before account action |
| D14 · authenticity | Channel signing, protected publisher signing, defer | M/A confirm supported path per host and protected key custody | Cost, recovery and digest changes | D13, trusted CI, final signed-byte checks and independent release consent |

The [risk register](release-risk-register.md) separates confirmed behavior from governance, exposure and missing tests. [Implementation order](release-14b-implementation-backlog.md).
