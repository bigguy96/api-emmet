# API Emmet stabilization report · 2026-12-27

## 1. Executive summary

**CONDITIONAL GO for Visual Studio 2026 integration.** The clean solution and both test suites passed. A new target-specific compile test exposed a legacy generator defect. It was corrected and retested. Trust, performance and interactive editor limitations remain. No critical or high integration blocker is open.

## 2. Repository and environment

The baseline was a clean ce2e2d2 checkout. This run covers the subsequent uncommitted stabilization changes. Earlier reports remain historical. Windows 11 Pro 10.0.26300 x64, Intel i5-1135G7, eight logical processors, 16,424,204 KiB visible memory, SDK 10.0.405, .NET 10.0.16, Node 22.22.0 and npm 10.9.4. Local evidence is under ignored artifacts/validation/before and artifacts/validation/after. The [regression matrix](regression-test-matrix.md) describes reproduction.

## 3. Build results

Clean, restore and build passed before and after. All seven projects compiled, including SampleApi and both consumers. Final build reported zero errors and zero warnings including nullable warnings. Locked npm install with scripts disabled, TypeScript, ESLint, CLI publish, Release server publish and VSIX verification passed. The deprecated packaging preset emitted an npm warning. See [dependencies](security-assessment.md#dependencies-and-distribution).

## 4. Automated test results

| Gate | Baseline | Final |
| --- | --- | --- |
| .NET | 153 passed in 21.6031 s | 167 passed in 36.1633 s |
| Node | 24 passed, optional HTTPS skipped | 26 passed in 8.1703 s with approved public HTTPS |
| Development host | Historical evidence only here | Trusted, restricted, compatibility and multi-root profile runs passed |
| Published CLI | Published | Command families, Unicode working directory, linked roots and conflicts passed |
| Windows consumers | Separate from xUnit | Both passed against live loopback SampleApi |
| Installed Windows VSIX | Archive verified | Trusted and restricted hosts, uninstall and process cleanup passed |

Final counted suites total **193 passed, 0 failed, 0 skipped**. Host scenarios and executable checks are separate. The local-only installed run intentionally omitted remote access. A separate HTTPS run exposed a stale empty-catalog test assertion. After correcting the driver, denial preserved all local aliases and approved Petstore loading passed. VS Code emitted mutex and AgentHost disposal messages during the restricted development run. Its assertions passed and the isolated installed test also confirmed no backend startup in Restricted Mode.

## 5. OpenAPI compatibility matrix

| Source | Outcome |
| --- | --- |
| 3.0 JSON and YAML | Courier and Imaging passed |
| 3.1 YAML and JSON | Archive and Policy supported cases passed. Typed unions and recursive collection unsupported |
| Swagger 2.0 YAML | Ledger fixture passed |
| Live local SampleApi | 27 primary and 11 transfer operations covered |
| Public HTTPS | Approved Swagger Petstore load and reload passed in Node |
| Large local document | 2,000 transit operations indexed, searched and sampled |

See the [operation counts and unsupported cases](api-compatibility-report.md). Negative tests verify diagnostics. The counts are fixture coverage, not complete specification conformance.

## 6. Framework compatibility matrix

| Target | Compile | Runtime |
| --- | --- | --- |
| csharp-net10 | .NET 10 reference assemblies, System.Text.Json | Controlled handlers, serialization, live transfer tests and consumer passed |
| csharp-net472 | C# 7.3, actual 4.7.2 references, Json.NET | Windows compatible runtime passed the shared upload and download. Original runtime version untested |

[Framework evidence](framework-validation-report.md) includes matching byte counts and SHA-256 results, dependency constraints and runtime gaps.

## 7. Feature coverage matrix

| Group | Result |
| --- | --- |
| Abbreviations, ambiguity, schemas and DTO dependencies | Passed supported cases |
| Authentication, headers, streaming and cancellation | Passed representative handler and live tests |
| Profiles, packs, legacy targeting and reload | Passed after fixes |
| CLI, v1 framing, negotiation, concurrency, EOF and recovery | Passed |
| VS Code command-driven editor and installed scenarios | Passed |
| Architecture, trust settings and workflow | Manually verified by inspection |
| Physical keyboard, actual IntelliSense coexistence, other platforms | Not tested |

[Detailed coverage](regression-test-matrix.md) distinguishes unsupported functionality from untested behavior.

## 8. Security findings

Fixed inconsistent linked-root checks, implicit redirect and cookie handling, ignored validation arguments and avoidable oversized frame disconnects. Defensive tests passed. Keep packs explicitly trusted and constrain remote origins. No general-purpose sandbox or unrestricted network safety claim is supported. See the [security assessment](security-assessment.md).

## 9. Performance measurements

Repeated service expansion median improved from 15.05 to 4.72 ms. Cached 100-result transit search rose from 11.01 to 24.21 ms. A 200-model batch rose from 94.09 to 140.55 ms. Repeat warm-system process startup median was 317.24 ms. The [baseline](performance-baseline.md) includes both post-change runs, tails, memory observations and measurement limitations.

## 10. Defect register summary

[Nine findings](defect-register.md) cover one high, six medium and two low issues. No critical finding. All nine were addressed. Performance variance is tracked separately.

## 11. Remediation results

Two new legacy compilation cases initially failed with CS0136. Reserving nested helper names restored compilation and preserved wire names. Pack reuse, path validation, client capability and message checks, CLI usage validation and remote reader defaults were retested. No test was removed to clear the failures. No new protocol version or major dependency upgrade was introduced.

## 12. Packaging validation

[Windows x64 package](packaging.md) verified at artifacts/vsix/api-emmet-0.1.0-win32-x64.vsix, 39,677,148 bytes, 336 entries. Installation ran outside the repository with dotnet absent from PATH. Both packs and notices were checked. The six-target workflow was inspected, not executed.

## 13. Remaining limitations

Untrusted scripts, full polymorphic DTOs and OAuth login remain outside support. No exact 4.7.2 runtime, physical network isolation, exhaustive CLI flag combinations, long-run leak testing or manual UI certification. Project licensing remains a public distribution concern.

## 14. Technical debt summary

The [register](technical-debt-register.md) covers duplicated contracts, response memory, template isolation, large classes, legacy projection, dependency lifecycle, project detection and validation gaps. Core remains independent of IDE APIs.

## 15. Visual Studio 2026 readiness assessment

Reuse the process and v1 protocol. Bind trust, UI, buffer lifetime, undo and solution lifecycle in the new host. The [readiness decision](visual-studio-readiness-assessment.md) is conditional on retaining the documented restrictions and completing host-specific validation before distribution. No Visual Studio implementation was added.

## 16. Recommended next steps

1. Record shared v1 contract fixtures and establish host response budgets.
2. Profile repeated large-catalog search, reload and batch generation on an isolated machine.
3. Validate the future adapter in Visual Studio with real IntelliSense, solution changes and trust transitions. Resolve licensing and signing before public distribution.
