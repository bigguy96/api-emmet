# Publication authority · owner review required

At 365437d the reachable 36 commits have two author labels (35 and 1), including two initial histories joined by a merge. This establishes neither distinct people nor ownership. The root license history check (LICENSE, LICENSE.md, COPYING) returned no grant. No project license field in the Code package or license asset in the VS manifest. The Code private flag and development description are packaging choices. A tracked-file scan for copyright, SPDX, copied/adapted markers in src, extensions, samples and tests located the vendor license snapshots. No separate tracked logo, icon or font was found in the common asset extensions checked. This is a screening exercise, not a similarity or title search.

| Material to reconcile | Evidence and open question |
|---|---|
| Core engine, CLI and JSON-RPC server | src/ApiEmmet.Core, ApiEmmet.Cli and ApiEmmet.Server. Establish origin of parsing, transformations and protocol examples. Distinguish linked libraries from authored code. |
| IDE adapters | extensions/visualstudio and extensions/vscode. Compare scaffolding, sample-derived commands, editor and protocol snippets with original SDK examples and terms. |
| Templates and output | 24 Scriban files plus two profile manifests. Trace copied helpers and any generated examples to their authors. See [output review](release-generated-code-licensing.md). |
| SampleApi, SampleConsumer, LegacyConsumer | Check starter boilerplate, generated sources, schema names, example contracts and test data for external or employer origin. |
| Fixtures and tools | tests, extension tests, HTTPS fixtures and probe. Confirm specifications, synthetic identities and response examples may be distributed. Keep private captures and machine logs excluded. |
| Documentation, build scripts and CI | Verify prose, diagrams, excerpts and borrowed automation. extensions/vscode/scripts/licenses is third-party material with pinned origins. Preserve those rights separately. |
| Name, publisher IDs and future art | Check API Emmet naming, Emmet references, marks and listing imagery for permission and confusion. Host branding does not imply affiliation. |

## Evidence the maintainer should record privately

- [ ] Map both author labels, merges, coauthors and outside patches to rights holders. Record permission scope including sublicensing, patent terms and generated output.
- [ ] Confirm authority to publish each source and binary, docs, samples, templates and assets. Collect written grants or replace disputed material.
- [ ] Check employment, invention assignment, consulting, confidentiality and client obligations, including work time, equipment, repositories, employer resources and subject matter. Obtain appropriate clearance if required.
- [ ] Identify external SDK examples, adapted code, assisted contributions and fixture sources. Record version, terms, attribution and permission for each. Review for secrets and private business information.
- [ ] Confirm the publisher can authorize Marketplace distribution, name use and signing. Record copyright holders and dates with supporting evidence before adding notices.

All items remain open. No outside contact made. Escalate ambiguous rights to a qualified reviewer before granting rights.
