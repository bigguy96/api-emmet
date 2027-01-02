# Draft contribution guide · pending approval

Discuss scope before major work. Keep changes focused, follow AGENTS.md, maintain IDE independence, nullable C#, asynchronous I/O and cancellation. Submit a PR with purpose, compatibility, tests, docs and known limitations. Use only synthetic fixtures. Handle security reports privately under the eventual disclosure process.

For changed code run applicable .NET build and tests, TypeScript checks and lint. Validate generated C# with Roslyn and representative consumers for both profiles. Review template output for secrets and unsafe literals. Document any changes to permissions, networking, writes, dependencies or packaging. Include lock and license impact, source provenance, redistribution terms and regressions. Request focused security review before merging sensitive changes.

Provide attribution, permission and origin for imported material. Disclose material AI-assisted contributions, review and test them yourself, and avoid submitting confidential or unlicensed content to external tools. Only contribute work you have authority to offer under the eventual project and output terms.

**Proposed model.** After license approval use inbound terms matching the project and explicit coverage for output permissions, with a short rights declaration in the PR and contributor credit by consent. A [DCO](https://developercertificate.org/) adds recorded origin certification and sign-off overhead. A CLA may support broader grants or relicensing but introduces agreement administration and contributor friction. Revisit for external organizational contributions or uncertain patent rights. Neither mechanism is imposed. Do not solicit external contributions before deciding inbound terms.
