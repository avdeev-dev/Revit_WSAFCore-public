# WFAS Update 3 shared bootstrap source

Status: candidate source snapshot 3.0.0. This is a source contract, not a separately deployed runtime assembly.

## Purpose

This directory is the canonical WFAS_Core source snapshot for the host-independent Update 3 bootstrap/update implementation. Product repositories vendor the exact files into their own Bootstrap projects and compile them into independently versioned product assemblies.

## Product boundaries

- No product depends on another product at runtime.
- No shared DLL is installed beside the products.
- Product adapters retain their own Revit entry points, add-in identities, assembly names, package layouts, and installation locations.
- Product repositories must record the exact WFAS_Core commit in their `WFAS_CORE_SOURCE.txt` pin and must not auto-upgrade this source.
- Updating this source requires an explicit, reviewed source-copy change in each product, followed by its own build and compatibility checks.

## Source inventory

The snapshot contains the shared Update 3 state, package-verification, release-transport, version-store, and bootstrap-coordination source files. The legacy `BootstrapCoordinator` / `VersionStore` types are retained in this candidate because they remain part of the current source inventory; do not remove them until a complete reference and compatibility audit is recorded. Current product Update 3 adapters use the `Unified*` coordinator/store path.

## Validation boundary

The 13 shared runtime source files and the two Fluent Update3 WPF UI files were byte-identical in the WFAS_Tools, WFAS_Calculations, and PBCord `dev/unified-development-2.0` candidate branches when this snapshot was prepared. Products vendor these files into their own Bootstrap assemblies; no shared runtime DLL is installed. This confirms source parity only. It does not prove runtime compatibility, Revit startup, hot activation, rollback, or employee-install acceptance.

No Stable/Alpha branch, product version, release, or employee installation is changed by this source snapshot.
