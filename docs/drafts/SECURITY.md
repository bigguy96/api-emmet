# Draft security policy · no reporting channel established

No public version is currently designated supported. The VS 0.5.0 and Code 0.1.0 internal candidates are assessment builds. Confirm supported versions and maintenance boundaries before adopting this policy.

Please report suspected vulnerabilities privately using the maintainer-confirmed security channel once available. Proposed route is GitHub's Report a vulnerability control if enabled and monitored. If unavailable, request a private route without disclosing the issue. Do not post sensitive details in a public issue. No address or deadline is authorized.

Include affected version and hash, IDE and OS, trust state, configuration, minimal synthetic reproduction, expected and observed behavior, impact and safe workarounds. Omit tokens, private specifications, company names, paths, dumps and customer data. Test only with permission. Please coordinate public disclosure after a mitigation is available.

Scope includes parsing, remote access, templates, generated-code safety, credentials, authorization, RPC, output writes, package integrity and dependencies. Proposed maintainers acknowledge privately, limit access, reproduce on isolated inputs, assess severity and affected versions, coordinate upstream fixes, prepare regression tests and replacement artifacts, verify signatures and hashes where applicable and publish an advisory with workarounds and credit by consent.

Pending approval of reporting channel, backup contact, monitoring responsibility, support window, coordination and disclosure process. See [GitHub reporting documentation](https://docs.github.com/en/code-security/security-advisories/guidance-on-reporting-and-writing-information-about-vulnerabilities/privately-reporting-a-security-vulnerability).
