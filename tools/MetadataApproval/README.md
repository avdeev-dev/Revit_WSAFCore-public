# WFAS Metadata Approval

A developer-side, self-contained .NET 10 command-line verifier. It runs only in the trusted local Developer Center workflow, never inside Revit and never ships in product packages.

The publisher first validates the complete official package, source/channel/provenance, archive structure and manifest, and owns the product's single-writer queue lease. It creates an immutable request folder and copies the exact ZIP there. The helper independently hashes that ZIP, checks that the candidate core bytes are exactly the core entry inside it, and performs the full PEReader inspection against the installed loader and exact active baseline bytes. It writes a canonical WFAS-SIMPLE-1 receipt next to the request. The caller publishes pending.txt only after the receipt is created.

Usage (approval root is supplied via the environment):
WFAS_SIMPLE_APPROVAL_ROOT=<queue-root> MetadataApproval.exe --approve <WFAS_Tools|PBCord> <year> <Alpha|Stable|main> <request-guid-N> upgrade <package.zip> <installed-loader.dll> <active-core.dll> <candidate-core.dll>

Only upgrades are enabled. Rollback approval remains closed until the caller binds an independently verified history/snapshot entry. The receipt is local integrity evidence, not a signature, publisher authentication, or protection against a malicious process running as the same user. Do not read receipts from downloaded archives. A missing, stale or mismatched receipt must force closed-Revit installation.

The helper does not install files, publish queue pointers, load candidate assemblies or invoke Revit API. Its self-contained runtime is for Developer Center only. Actual loader/queue integration and Windows/Revit acceptance are separate gates.
