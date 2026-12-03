# Offline managed metadata inspection — candidate

Developer/build machine only, .NET 8 SDK; not a dependency of Revit or Developer Center. No extra NuGet package or runtime installation on employee PCs.

Run the self-test:
`dotnet run --project tools/MetadataInspection -- --self-test`

Diagnostic:
`dotnet run --project tools/MetadataInspection -- Tools 2024 "<installed loader DLL>" "<current core DLL>" "<candidate core DLL>"`
Use PBCord for that product. Exit 0 = the four metadata comparison predicates match, 1 = at least one mismatch, 2 = invalid input or inspection failed. Output includes hashes of the exact inspected bytes and booleans, not file paths. A matching report never authorizes installation.

PEReader reads managed assembly metadata and embedded resources without loading candidate assemblies or resolving their dependencies. Tools requires the same normalized VKiPT.HotContract as the installed loader/current core, including Revit year; PBCord compares the current and candidate PBCordHotContract=2. RevitVersion metadata is required in all three binaries. Compare direct assembly-reference identities (name/version/culture/flags/key-or-token/hash) between current and candidate core. Attribute parsing is intentionally restricted to SDK-style metadata constructors; this is not a security proof of type origin. Malformed/unsupported metadata fails the diagnostic. No recursive dependency resolution, API method/interface/constructor compatibility verification, loaded-session identity proof, signature verification, installation or queue publication. Current core on disk may differ from active session. Input files must independently come from trusted sources and verified snapshot; this CLI is not yet connected to the product handoff. Recheck real compiled binaries across 2024–2027; tests not executed in the current environment.

Unified contract declarations are now mandatory on all three inspected binaries; schema/product/revision must match the supported product policy. Legacy product-specific contract checks remain mandatory as well. Missing declarations require full-install migration for the public route. See docs/HOT_CONTRACT.md.
