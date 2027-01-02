# Public release risks · 14A

Severity estimates impact on a first public release. They are separate from advisory ratings and confirmed defect severity. M = maintainer, A = administrator, R = rights reviewer, V = validation lead. Roles are proposed responsibilities. Yes means hold publication until resolved or explicitly dispositioned where appropriate. Missing legal authority cannot be waived by accepting risk. Conditional rows state the trigger. All references below refer to this [assessment](release-governance-report.md) and its supporting evidence.

| ID | Category and risk | Severity | Evidence and status | Mitigation | Owner / approval | Target | Blocks |
|---|---|---|---|---|---|---|---|
| R01 | Rights · publication authority | Critical | Two author labels, employment and outside sources unconfirmed | Document grants or remove disputed material | M + R / D01 | Before 14B grants | Yes |
| R02 | Policy · project license | High | No root grant, pending | Choose and package reviewed terms | M / D02 | 14B | Yes |
| R03 | Rights · output reuse | High | Fixed provider and transfer code, permission pending | Obtain template rights and specify output terms | M + R / D03 | 14B | Yes |
| R04 | Rights · redistribution | High | Notice mapping passes, native and channel review open | Verify apphost, nested notices and agreements | M + R / D04 | 14B | Yes |
| R05 | Evidence · unknown licenses | Medium | Seven unshipped package/version questions | Confirm permitted build use, replace or document scope | M + R / D04 | 14B | Yes for unresolved required uses |
| R06 | Servicing · bundled runtime | High | 10.0.16 current in query, no automatic patch uptake | Monitor feed and rebuild on servicing | M / D08 | Each release | If stale or unsupported |
| R07 | Exposure · dependency vulnerabilities | High | No advisories returned, future exposure possible | Audit both graphs and tools, hold relevant High or Critical | M / D08 | Each release | If finding or unavailable review |
| R08 | Policy · remote reachability | High | DNS, proxy, CLI HTTP and origin-only Code prompt confirmed | Shared local-only preview gate or approved equivalent | M / D05–06 | 14B | Yes |
| R09 | Policy · inaccurate privacy claims | High | Remote activity, trust and logs differ, draft | Validate statement against final bytes | M / D11 | 14B | Yes |
| R10 | Process · disclosure | High | No verified monitored channel | Establish private route, backup and scope | M + A / D09 | 14B | Yes |
| R11 | Supply chain · provenance | High | Overlay, unlocked restores and mutable actions | Verify clean inputs, pins, subjects and attestations | M + A / D07–08 | 14B | Yes |
| R12 | Identity · publisher authority | High | Placeholder IDs do not prove ownership | Review brand, account authority and terms | M / D13 | Pre-listing | Yes |
| R13 | Integrity · signing | High | Unsigned VSIX and unsigned hashes | Confirm custody and verify final subjects | M + A / D14 | Pre-listing | Yes |
| R14 | Defect · DIST-03 | Medium | Confirmed stale or missing VS commands on suffix servicing | Retest registration refresh and bundle guidance | V + M / D12 | 14B | Yes for VS |
| R15 | Evidence · clean installation | High | Development PC only | Test minimal authorized Windows x64 | V + M / D12 | 14B | Yes |
| R16 | Evidence · keyboard | Medium | No physical snippet or confirmation sign-off | Exercise actual keys and dialogs | V + M / D12 | 14B | Yes |
| R17 | Evidence · accessibility | High | Reader, contrast, scaling and focus open | Record actual results and remediate | V + M / D12 | 14B | Yes |
| R18 | Evidence · storage | Medium | No real exhaustion, mid-write failure or symlink | Use private bounded lab and validate recovery | V + M / D12 | 14B | Yes |
| R19 | Evidence · hosted CI | High | Local parsing only | Run reviewed nonpublishing job with admin authorization | A + M / D07, D12 | 14B | Yes |
| R20 | Evidence · upgrade permissions | High | Older grants and preferences insufficiently seeded | Rehearse migration, denial and ownership preservation | V + M / D12 | 14B | Yes |
| R21 | Evidence · installed HTTPS | High | Synthetic transport only | Verify disabled behavior under A, trusted installed path before re-enabling | V + M / D05 | 14B or later | If remote enabled |
| R22 | Process · contributions | Medium | No confirmed inbound model | Agree on terms, rights checks and attribution | M / D10 | Before outside PRs | If accepting contributions |
| R23 | Evidence · SBOM completeness | Medium | Schema pass, no edges or component hashes | Generate per-host BOMs and validate subjects | M / D04, D07 | 14B | Yes |

One Critical, sixteen High, six Medium and zero Low risk estimates. R01 is an authority gate. No infringement has been established. DIST-03 remains the one confirmed Medium distribution defect. No High/Critical package vulnerability was established.
