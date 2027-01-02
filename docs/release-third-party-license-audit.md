# Third-party review · 2027-01-01

The [license inventory](release-license-inventory.json) supplements the unchanged [13C.3 graph](release-dependencies.json). Join by NuGet package/version or npm lock path. Every row records host exposure, direct roots or projects, source, available rights metadata and text locations. The notice map is the consolidated shipped index. Full license and copyright wording remains in the actual notices. These are technical findings for review.

## Reading the inventory

| Ecosystem | Runtime | Host reference | Build | Packaging | Test | Total |
|---|---:|---:|---:|---:|---:|---:|
| NuGet restore | 14 | 65 | 65 | 1 | 22 | 167 |
| npm lock paths | 1 | 0 | 90 | 136 | 0 | 227 |

The additional runtime pack sits outside these totals. The Code API typings belong to the build group and have no implementation in the archive. Test and lint tools shared with builds retain the build classification. Each row inherits the applicable review rule below. In particular, nonshipping tools must remain excluded until a new review. Never substitute these metadata excerpts for actual license or copyright notices.

- Examined all 167 NuGet package/version records against cached nuspecs and top-level license/notice files. Content hashes matched .nupkg.metadata. Independently hashing each archive matched its .nupkg.sha512 sidecar. These are different hash domains. An initial direct comparison of archive bytes to restore content hashes mismatched throughout. Neither local comparison independently authenticates the source. System.Security.AccessControl 6.0.0 came from Microsoft's offline source, the other 166 from NuGet.org. Proof URLs identify exact package pages.
- Read all 227 npm lock-path archives including optional platform variants through npm's bundled archive tools without extraction or lifecycle scripts. SHA-512 integrity, version and declared license matched the lock. Paths, repository claims and notice names came from package metadata. Sixteen lacked a recognized top-level license or notice file. The ten vsce-sign entries refer to LICENSE.txt and carry Microsoft-specific terms. Review the actual platform variant before tooling changes. No build-only license is used as a project license.
- Scope is the primary role. Runtime takes precedence. VS host reference groups the SDK reference graph including interop and editor contracts. It does not imply every transitive package loads. Packaging includes vsce/yauzl reachability and VSSDK BuildTools. Build includes compilers, lint, sample support and shared development dependencies. Test includes test/probe-only roots. No standalone documentation dependency identified. Multiple roles can be traced through projects and roots, including optional and peer edges. A reference version may differ from a runtime version. Code-specific tools apply to Code builds. Both means shipped under backend in both VSIX files.
- **MIT** means retain copyright and permission text with copies/substantial portions, including existing disclaimer and companion notices. **BSD-2** means retain copyright, conditions and disclaimer, reproducing them with binary materials. **Nonshipping** means no package payload identified for that version in these VSIX files and no extension attribution inferred solely from tool use. Respect development and host use terms, retain source notices, review generated/copied content and reopen review before any rebundling. See [MIT](https://opensource.org/license/mit) and [BSD-2-Clause](https://opensource.org/license/bsd-2-clause).
- File-valued NuGet declarations were inspected separately. 73 point to VS Add-ons and Extensions terms. A filename is not an SPDX ID. Copyright fields are indicators from metadata or sampled notice lines, sometimes incomplete. Empty files lists mean no recognized top-level file. Unknown fields, upstream claims, incomplete notice matches, individual nested licenses, legal applicability and private contracts require human review. No permission inferred from absence.

## Thirteen previously unknown NuGet records

Exact nuspec URLs and package pages are in the inventory. No row below ships as that package/version.

| Exact package | Assessment and reasoning |
|---|---|
| Microsoft.NETCore.Platforms 1.1.1, Microsoft.NETCore.Targets 1.1.3, System.Private.Uri 4.3.2 | Each contains dotnet_library_license.txt with Microsoft .NET Library software terms. Preserve each version's actual agreement. No permissive SPDX inference. |
| System.ValueTuple 4.5.0 | Embedded LICENSE.TXT identifies MIT, alongside third-party notices. |
| Microsoft.VisualStudio.Telemetry 17.14.18 | Exact nuspec points to [VS Telemetry terms](https://www.visualstudio.com/en-us/support/legal/mt736442). Named Microsoft terms, verify revision on use. |
| Microsoft.VisualStudio.Utilities.Internal 16.3.90 | Exact nuspec points to [Internal Utilities terms](https://www.visualstudio.com/en-us/support/legal/mt736439). Same revision caveat. |
| Microsoft.VisualStudio.RemoteControl 16.3.52 | **Unknown.** Its URL resolves to the Telemetry agreement. Product scope mismatch needs vendor confirmation. |
| Microsoft.VisualStudio.Setup.Configuration.Interop 3.14.2075 | **Unknown.** [Package](https://www.nuget.org/packages/Microsoft.VisualStudio.Setup.Configuration.Interop/3.14.2075) points to an unverified legacy forwarding URL. Obtain exact agreement. |
| Microsoft.VisualStudio.TaskRunnerExplorer.14.0 14.0.0, Microsoft.VisualStudio.Web.BrowserLink.12.0 12.0.0 | **Unknown.** Shared legacy Microsoft EULA URL led to unrelated current web documentation. Obtain archived versions or remove the graph edge. |
| Microsoft.NETFramework.ReferenceAssemblies and Microsoft.NETFramework.ReferenceAssemblies.net472, both 1.0.3 | **Unknown.** Moving repository license and [targeting-pack instructions](https://github.com/microsoft/dotnet/tree/main/releases/reference-assemblies) do not settle version-specific reference binary rights. Verify separately for the metapackage and pack. |
| xunit.abstractions 2.0.3 | **Unknown.** Moving xunit license URL and [release tree](https://github.com/xunit/abstractions.xunit/tree/2.0.3) did not establish a package-specific grant. Obtain release evidence. |

Six records now have identified text or named terms, seven remain Unknown. Restrict to reviewed uses pending written disposition. The runtime pack is separately inventoried. See [redistribution review](release-redistribution-assessment.md).
