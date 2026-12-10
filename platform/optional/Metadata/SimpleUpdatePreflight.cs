using System;
using System.IO;

namespace WFAS.HotUpdate
{
    // Compiled only into the external publisher/tooling, not the Revit loader.
    internal static class SimpleUpdatePreflight
    {
        // Caller must have validated the exact package, unchanged loader and
        // non-core files, official source/channel and explicit local approval.
        // Rollback must be authorized against verified history by the caller.
        internal static SimpleUpdateApproval Check(string product,string year,string channel,string requestId,
            string packageHash,string operation,byte[] installedLoader,byte[] active,byte[] candidate)
        {
            if(operation!="upgrade"&&operation!="rollback")
                throw new InvalidDataException("Operation.");
            var l=HotContractPeGate.Read(installedLoader);
            if(l.Name!=(product=="WFAS_Tools"?"VKiPT.Utilities":product=="PBCord"?"PBCord.Loader":product=="WFAS_Calculations"?"WFAS.Calculations.Loader":"")||
                l.Year!=year||l.Version.Revision!=0||l.Version<=new Version(0,0,0,0)||
                !HotContractPolicy.Matches(product,l.ContractSchema,l.ContractProduct,l.ContractRevision))
                throw new InvalidDataException("Loader identity.");
            var b=HotContractPeGate.InspectCore(active,product,year,l.ToolsContract,null,null);
            var c=HotContractPeGate.InspectCore(candidate,product,year,l.ToolsContract,b,
                operation=="upgrade"?b.Version:null);
            return new SimpleUpdateApproval(product,year,channel,requestId,packageHash,l.Digest,b.Digest,c.Digest,
                operation,b.Version,c.Version);
        }
    }
}
