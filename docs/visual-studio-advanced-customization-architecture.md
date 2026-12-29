# Advanced customization architecture · 0.5.0

## Integration

The Visual Studio 2026 adapter remains a classic VSSDK AsyncPackage and MEF component on Framework 4.7.2. The installed, inventory-checked self-contained .NET 10 server still owns parsing, resolution, DTO projection, Scriban evaluation and rendering. Commands 0x112–0x114 add pack management, HTTPS loading and scaffolding in the same modal workspace. The solution keeps one authorized private process. Each catalog belongs to one backend epoch. No grants are persisted.

## Pack boundary

The manifest picker selects a dedicated local folder. Explicit read authorization precedes validation. The backend returns the same descriptors used for template/packs, template/validate and template/reload. The user reviews metadata and separately activates the candidate. One custom pack is active at a time. Unloading restores built-ins. Reload requires another validation and load. A different root must be explicitly selected. The adapter never scans projects for templates.

[PackLease](../extensions/visualstudio/src/ApiEmmet.VisualStudio/Backend/Packs.cs) bounds traversal to 96 entries and depth 12. Only the root manifest.json and .sbn files are accepted. Each regular file must have a single link and fit 64 KiB. Handles prevent normal replacement during a read. A grant binds root identity and a snapshot of file paths, identities and SHA-256 digests. Reopening compares the snapshot at activation, generation, insertion and reviewed source output. An edit requires revalidation. A replaced directory requires unloading and new authorization. Loading and unloading advance the catalog revision. Generation binds the active ID and directory only inside the dedicated render path. General queries reject supplied pack and directories fields.

Core checks context version, unique IDs, built-in names, profiles, modes, dependencies, capabilities, fragment boundaries, script syntax and execution budgets. It constructs data-only Scriban objects without a CLR service or external loader. The adapter filters entries by profile and modes. The server checks operation-specific compatibility during generation. A valid pack may still generate dangerous or incorrect application code. This is not a sandbox. Do not authorize a writable folder controlled by another user.

## Remote boundary

The first HTTPS command explicitly restarts with --allow-remote. This discards all loaded APIs, pack and settings. The client verifies the expected remoteLoading handshake. The switch permits the transport, and each load or reload requires its own exact normalized URL confirmation. Unload is local. Remote reload compares the approved URL with the stored source for that alias before sending api/reload. The server replaces a snapshot only on success. An uncertain mutation retires the private job. Normal restart returns to local-only policy. No editor, explorer or completion read downloads a specification.

The URL must be a well-formed absolute HTTPS URL without user info, query, fragment, backslash, raw spaces or controls. The adapter accepts printable ASCII and caps input at 2,048 characters. The existing backend uses platform certificate validation with redirects, cookies and default credentials disabled. No authentication options are supplied for retrieval. The default HTTP timeout is 15 seconds, specification limit 16 MiB and client mutation deadline 30 seconds. Automatic decompression is not enabled. Content-Type is not an allowlist. The bounded stream goes through the existing parser. External references remain disabled.

This policy allows trusted private and localhost destinations. Approval binds a URL, not a resolved IP address. There is no DNS pinning or private-address exclusion. Reject untrusted destinations, including names that may resolve differently on reload. Do not put secrets in paths. Connection failures use fixed guidance.

## Batch and output

Endpoint and schema search remain paged. Alias changes clear the schema selection. Add or remove up to 64 schemas across pages. Generate selected sends exact schema keys to one shared dependency traversal. Generate all uses schema/generateAll with the engine's existing bounds. Individual, endpoint dependency and combined service modes use their original contracts. A single profile and pack apply to all files in a preview.

Two additive protocol changes were needed. The former single-schema method could not coalesce dependencies across a subset. The former scaffold accepted only an ID and profile. The new schema/generateSelected call and optional scaffold fields solve those gaps. Scaffold returns a complete dictionary without creating files. Restricted modes affect the manifest. Shared fragments and the full required template tree remain present.

See [filesystem safety](visual-studio-filesystem-safety.md). The writer does not update project files or assume default inclusion. The shell document path is checked independently of the last focused text view. Unknown or conflicting active document state can prevent writes. Use copy when uncertain. The generation dialog keeps explicit review and the original guarded undo transaction. Tab never generates code.

## Test separation

The [test fixture](../extensions/visualstudio/tests/HttpsFixture/Program.cs) compiles the real server sources with a test-only entry point. Kestrel listens on loopback using short-lived synthetic certificates. SocketsHttpHandler uses a client-local CustomRootTrust store containing only the designated test certificate and still checks the server name. The second listener uses a different certificate. No callback accepts arbitrary certificates. There is no machine trust change or repository key. VS Code selects this fixture only in its test file when both local settings match. The VS adapter tests speak the normal protocol over redirected pipes. This executable is absent from the VSIX.
