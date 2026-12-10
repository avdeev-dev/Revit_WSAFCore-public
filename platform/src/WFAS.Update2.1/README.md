# WFAS Update 2 shared bootstrap source

Status: candidate source snapshot 2.1.0. These files are compiled into each product's independent Bootstrap assembly; they are not a shared runtime DLL.

## Product boundaries

- Product repositories remain independent and have no runtime dependency on one another.
- Product adapters retain their own Revit entry points, add-in identities, package layouts, assembly names, installation roots, and user settings.
- Product repositories vendor these exact shared source files and pin the WFAS_Core commit in `src/Bootstrap/WFAS_CORE_SOURCE.txt`.
- Source upgrades are explicit per-product changes; no automatic dependency upgrade is permitted.

## Deliberate product-specific boundary

`UpdatePolicy.cs` is excluded from this common snapshot because its current implementation differs between product candidates. It contains channel/update eligibility policy and must remain a product-level adapter until the policy differences are reviewed and approved. Do not replace product copies with a common file as part of a mechanical source sync.

Current candidate divergence: WFAS_Tools rejects Calculations hot activation unconditionally, while WFAS_Calculations and PBCord permit it for contract revision 2. This is recorded as an open compatibility decision, not an approved final policy.

## Validation boundary

The seven files in this directory were byte-identical across the WFAS_Tools, WFAS_Calculations, and PBCord `dev/unified-development-2.0` candidate branches when this snapshot was prepared. This confirms source parity only; live Revit, installation, hot activation, rollback, and employee acceptance remain separate gates.
