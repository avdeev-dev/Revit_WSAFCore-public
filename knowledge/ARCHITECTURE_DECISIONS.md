# Decisions and supersession

See [Update 2.0](../docs/UPDATE_2.md) for implementation details and pinned evidence.
- Independent products, shared source modules pinned to reviewed Core revisions; preserve engineering behavior and installation identities.
- Revit 2024 net48; 2025–2026 net8 Windows; 2027 net10 Windows. Verify project settings.
- Update 2.0: permanent Bootstrap selects verified versioned Loader/Core, atomic state, verified GitHub ZIP/descriptor/tag, one pending, active and previous; no separate executable in product update payload. Older MetadataWorker and external MetadataApproval paths are historical alternatives, not mandatory for the new route.
- Hot activation only for compatible core-only changes in safe host context; changed Loader/dependencies/contract or cross-channel switch require next startup. 2024 metadata isolation in temporary AppDomain does not unload engineering assemblies.
- Stable default, explicit Alpha, local product/year selection. Soft storage target 50 MiB, retain protected/pinned versions and report incomplete measurement.
- WPF Fluent-like shared window; background discovery, explicit installation, no surprise popup. UI does not call Revit API outside valid context.
- Release preparation is draft-only with exact successful CI provenance; Stable requires matching published Alpha commit and identical ZIP bytes. Live release and owner approval are separate gates.
