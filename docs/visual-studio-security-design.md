# Configuration, target selection and trust

[Distribution integrity](release-distribution-validation-matrix.md) compares a trusted external record and both archives. VS also reads BackendInventory inside its adapter before startup. A writable adapter and matching payload can be replaced together. Signing and trusted delivery remain open.

13C.2 includes the solution configuration name and platform in project revalidation. Authorization still expires with the solution. The local development certificate failed the trust check. Keep live remote retrieval restricted pending approved destination and proxy policy. See [host findings](release-host-defect-register.md).

The [0.5.0 trust boundaries](visual-studio-advanced-customization-architecture.md) distinguish solution, local file, HTTPS URL, template root and output plan. No approval grants project modifications. Untrusted URLs can resolve to private networks. Review each destination. Templates remain untrusted code producers. See [filesystem recovery](visual-studio-filesystem-safety.md) before creating files.

Version 0.4.0 reads only loaded hierarchies for target inference. No project XML, paths or credentials are sent as generation options. Revalidate inspection, revision and project before insertion. Descriptions are normalized, bounded and displayed as text. Treat the entire specification and generated source as untrusted. See [boundaries and limitations](visual-studio-intelligent-generation-architecture.md).

Completion preferences in 0.3.0 cannot enable a solution. Roslyn checks the snapshot locally. Only recognized query fields go to the authorized server. Candidate segments use bounded allowlists and descriptions are normalized plain text. Catalog identity, revision and editor position gate commit. See the [completion design](visual-studio-completion-architecture.md).

> The 13B.2 implementation stores no project or solution preferences. The picker pins a candidate before explicit confirmation. Reload rechecks fixed drive, path, each reparse attribute, file identity and size. Server external reference loading stays off. See [residual risks](visual-studio-mvp-report.md).

## Prompt 13B.1 · Windows x64 foundation

The implemented surface requires a named solution and an explicit default-No confirmation for the local child. Context changes revoke authorization. No project settings, executable overrides, specification paths, remote loads, templates or generated writes are exposed. File hashes are embedded in the adapter and checked from its assembly directory. There is no user-configurable development bypass. No IDE-wide trust signal was verified. See [limitations](visual-studio-foundation-report.md).

The original 13A assessment follows.

## Configuration proposal

After authorization merge per invocation → explicit project override → solution preferences → user Tools/Options → safe defaults. Security policy and hard limits override every layer. For MVP keep project and solution preferences in private per-user storage keyed to canonical solution and project identity. Allow later import of reviewed relative-path alias hints only. Do not deserialize arbitrary types or read .vscode/settings.json as instructions. A portable file would couple different trust, path and migration semantics. Reuse protocol options and defer a shared file until concrete cross-editor demand.

| Values | Scope and defaults | On change |
| --- | --- | --- |
| Alias and local specification | Authorized local solution, project or picker. Resolve relative to its owner. Reject case-insensitive collisions. | Explicit reload changed alias, unload removed alias, invalidate pending completions |
| HTTPS URL | Explicit session action only, disabled initially | Require new consent and policy transition. Never silently re-fetch |
| Generation profile, automatic detection, entry and pack | User defaults with reviewed overrides. Built-ins only initially. | Cancel previews and recheck compatibility |
| Custom roots | User-selected local paths with independent session permission | Revoke old grants, invalidate metadata, revalidate before reuse |
| Completion enabled, debounce, timeouts and logging | User options, conservative limits, diagnostics off by default | Refresh scheduling and cancel superseded work |
| Executable, remote launch and resource ceilings | Installation and host policy only | Restart for policy changes |

No layer accepts passwords, tokens, client secrets, arbitrary command lines or persisted grants. Never let a setting suppress a prompt.

## Framework detection

Resolve the active view to its document and owning project hierarchies. Capture active configuration and all applicable target contexts before leaving the UI thread. Use already available project system properties, with [IVsBuildPropertyStorage](https://learn.microsoft.com/en-us/dotnet/api/microsoft.visualstudio.shell.interop.ivsbuildpropertystorage?view=visualstudiosdk-2022) as a candidate for supported projects. Query TargetFramework, TargetFrameworks, TargetFrameworkVersion and LangVersion. Some systems return raw or incomplete values. Verify SDK-style and classic support separately. Never initiate a build, invoke a project target or evaluate untrusted imports for detection.

After trust, encode only known literal values using an XML writer into minimal Project/PropertyGroup strings. Call profile/detect with 1–32 strings within the advertised frame budget. Avoid transmitting whole project files. Preserve ambiguity if any configuration is conditional, unresolved, missing or omitted. Use profile/list for labels, serializers and dependencies. Recheck when active project or configuration changes.

| Context | Action |
| --- | --- |
| SDK net10.0, including platform-qualified target | Accept a single clean csharp-net10 suggestion. Show C# 14 profile and System.Text.Json. |
| Traditional v4.7.2 or SDK net472 | Accept clean csharp-net472. Show C# 7.3 and Newtonsoft.Json 13.0.4. |
| Multi-target, linked file or shared project | Gather consuming contexts. If results disagree or their applicability is unclear require explicit project and target selection. Warn that a shared insertion may fail elsewhere. |
| Unsaved, external, unsupported or unresolved | Ask for a profile or cancel. Never infer from the solution name. |
| Explicit override conflicts with known target or language | Show incompatibility and allow reviewed preview only until resolved. |

Core's literal detector checks a modern language floor of 12.0 while the profile advertises 14. Treat an older explicit language version as requiring confirmation and compile validation. Detection is advisory. Never change the project or install dependencies.

## Security controls

The [13C.1 security review](release-security-audit.md) records TLS evidence and network policy decisions. Explicit URL authorization cannot guarantee the network destination. Use only controlled loopback during host validation. No machine certificate changes or proxy overrides.

Visual Studio offers [trust prompts and trusted locations](https://learn.microsoft.com/en-us/visualstudio/ide/trust-settings?view=visualstudio). Their behavior depends on policy and settings. A universal, reliable equivalent to VS Code workspace.isTrusted was not established. Refuse an explicit IDE or enterprise denial. For unknown state keep the extension inert until a deliberate user action approves the displayed solution for this session under permitted policy. Never treat opening a file, a trusted parent, or an enabled command as consent. If policy requires a positive IDE signal and none is available, disable solution features. This extension cannot prevent the IDE itself from evaluating a project.

1. Before approval do not read settings from the solution, inspect project contents, discover packs, start a child or offer network-backed suggestions. Revoke on close, trust change, root change or explicit action. Approve each source and destination separately where outside the approved scope.
2. Treat OpenAPI, summaries, generated source and manifests as untrusted plain text. Disable active links and markup. Keep external references disabled. Respect server parsing and size guards. Require a final exact HTTPS address, visible normalized host, port and path, no credentials, query, fragment or redirect. Consent per fetch including reload. Enforce host allowlists where configured. Server policy does not block private addresses or DNS rebinding. Disable remote use where network policy cannot enforce required restrictions.
3. Show canonical local pack location before **any** pack RPC. Reject network, device, symlink and junction paths including ancestors. Use only approved stable directories. Revoke approval on detected content changes. Discovery and rendering are separate reads with residual race risk. Restrict mutable shared directories. [Scriban limits](template-packs.md#configuration-and-trust) are cooperative. Arbitrary third-party script isolation is unavailable. Never run generated code or acquire credentials.
4. Preflight every DTO, scaffold and support file. Require a selected local root and safe relative segments, reject rooted paths, traversal, alternate streams, reserved devices, trailing dots/spaces, reparse points, duplicate or case-folded collisions. Check final parent identity and containment including the separator immediately before each write. Use exclusive create by default. Existing targets require diff, explicit approval and unchanged identity/content. Use same-directory temporary files and atomic replacement where safe. If destination stability is doubtful disallow writes. Report partial results and clean owned temporary files. Never automatically add project entries.
5. [Lifecycle controls](visual-studio-backend-lifecycle.md) enforce private pipes, size limits, deadlines and process containment. Log operation names, duration, counts and safe diagnostic codes only. Never persist payloads, URLs, paths, project XML, stderr bodies, generated source or credential values. Sanitize user-visible diagnostics and cap their length. Require no secrets for generation. Runtime providers remain application-owned.

Host verification of revocation, process ownership and safe file operations gates enabling each corresponding capability. Default to local preview only if verification fails.
