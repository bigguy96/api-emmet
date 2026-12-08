
# API Emmet 0.1.0 release checklist

## Build and local installation

- [x] Review the Core, VS Code integration, and API compatibility reports.
- [x] Keep the publisher identifier and repository metadata explicit.
- [x] Define all six platform targets and stage only runtime files, templates, and notices.
- [x] Configure the artifact-only workflow with minimal permissions.
- [x] Record build and tests, Windows x64 archive verification, and isolated installation results in the [packaging validation report](packaging-validation-report.md).

## Remaining release checks

- [ ] Validate Windows ARM64, Linux x64 and ARM64, and macOS x64 and ARM64 on their target systems.
- [ ] Exercise the Windows x64 package on a clean machine with no .NET SDK or shared runtime installed.
- [ ] Validate the minimum supported VS Code version.
- [ ] Complete physical keyboard and preview checks and verify the interactive remote authorization prompt.
- [ ] Confirm the publisher account and project licensing decision before any public distribution.
