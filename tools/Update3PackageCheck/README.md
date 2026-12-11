# Update3PackageCheck — administrative preflight
The checker compiles the exact WFAS.Update3 source snapshot used by the product Bootstrap projects, rather than the older WFAS.Update library. It is not installed on employee computers.

The --rehearse-folder mode verifies the archive, exercises the channel-free folder transaction in a unique temporary directory, and reads it back through the actual Update3 folder client. It accepts no server destination. CI's evidence tests use synthetic packages; these checks do not prove DLL compatibility or live Revit acceptance.

Target folder contract: LOCAL_UPDATE/<product>/Revit<year>/<version>/<product>-v<version>-Revit<year>.zip and matching -release.txt; latest.txt contains the exact descriptor and is replaced last. LOCAL_UPDATE is the root name, not a channel. Prior versions are immutable.

Production publication remains disabled. A future admin adapter must verify the exact main commit, successful four-year CI artifacts, reviewed layouts, explicit approval and live Revit acceptance. No candidate artifacts may be promoted as production releases.
