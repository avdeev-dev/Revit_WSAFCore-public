using System;
using System.IO;
using System.Linq;
using System.Text;
using WFAS.HotUpdate;

internal static class Program
{
    static void Reject(Action action,string name)
    {
        try{action();}
        catch(InvalidDataException){Console.WriteLine("PASS: "+name);return;}
        catch(BadImageFormatException){Console.WriteLine("PASS: "+name);return;}
        throw new Exception("FAIL: "+name);
    }

    static int Main(string[] args)
    {
        try
        {
            if(args.Length!=9&&args.Length!=10)throw new ArgumentException("product year loader old new raw-hash receipt id fixture-package");
            string product=args[0],year=args[1],channel=product=="WFAS_Tools"?"Alpha":"main",receipt=args[6],id=args[7]; bool verifyOnly=args.Length==10&&args[9]=="--verify-existing";
            byte[] loader=File.ReadAllBytes(args[2]),baseline=File.ReadAllBytes(args[3]),candidate=File.ReadAllBytes(args[4]);
            byte[] raw=File.ReadAllBytes(args[5]);
            // Fixture package digest is calculated from an actual CI-created file.
            // This is not package validation or authorization of a release.
            string packageHash=SimpleUpdateApproval.Hash(File.ReadAllBytes(args[8]));
#if NET10_0
            if(!verifyOnly){
            var issued=SimpleUpdatePreflight.Check(product,year,channel,id,packageHash,"upgrade",loader,baseline,candidate);
            File.WriteAllBytes(receipt,Encoding.ASCII.GetBytes(issued.Canonical()));
            Console.WriteLine("PASS: external full PE preflight of real assemblies");
            Reject(()=>SimpleUpdatePreflight.Check(product,year,channel,id,packageHash,"upgrade",loader,baseline,baseline),"same version refused");
            Reject(()=>SimpleUpdatePreflight.Check(product,year,channel,id,packageHash,"upgrade",loader,candidate,baseline),"downgrade refused");
            Reject(()=>SimpleUpdatePreflight.Check(product,year,channel,id,packageHash,"rollback",loader,baseline,candidate),"rollback cannot upgrade");
            var rollback=SimpleUpdatePreflight.Check(product,year,channel,id,packageHash,"rollback",loader,candidate,baseline);
            if(rollback.CandidateVersion>=rollback.BaselineVersion)throw new Exception("Invalid rollback approval");
            Console.WriteLine("PASS: external rollback compatibility");
            Reject(()=>SimpleUpdatePreflight.Check(product,year=="2024"?"2025":"2024",channel,id,packageHash,"upgrade",loader,baseline,candidate),"wrong Revit year");
            Reject(()=>SimpleUpdatePreflight.Check(product=="PBCord"?"WFAS_Tools":"PBCord",year,channel,id,packageHash,"upgrade",loader,baseline,candidate),"wrong product");
            Reject(()=>SimpleUpdatePreflight.Check(product,year,channel,id,packageHash,"rollback",loader,candidate,raw),"changed AssemblyRef.HashValue rejected before approval");
            }
#endif
            var bytes=File.ReadAllBytes(receipt);
            var approval=SimpleUpdateApproval.Parse(bytes);
            if(approval.Canonical()!=Encoding.ASCII.GetString(bytes))throw new Exception("Receipt roundtrip");
            var current=approval.BaselineVersion;var requested=approval.CandidateVersion;
            void Verify(byte[] l,byte[] b,byte[] c,string request,string ch,string digest,string op,Version activeVersion,Version candidateVersion)
            {
                approval.Require(product,year,ch,request,digest,op,activeVersion,candidateVersion,l,b,c);
            }
            Verify(loader,baseline,candidate,id,channel,packageHash,"upgrade",current,requested);
            Console.WriteLine("PASS: exact-byte runtime approval ("+Environment.Version+")");
            byte[] Changed(byte[] b)=>b.Concat(new byte[]{1}).ToArray();
            Reject(()=>Verify(Changed(loader),baseline,candidate,id,channel,packageHash,"upgrade",current,requested),"changed loader bytes");
            Reject(()=>Verify(loader,Changed(baseline),candidate,id,channel,packageHash,"upgrade",current,requested),"changed baseline bytes");
            Reject(()=>Verify(loader,baseline,Changed(candidate),id,channel,packageHash,"upgrade",current,requested),"changed candidate bytes");
            Reject(()=>Verify(loader,baseline,raw,id,channel,packageHash,"upgrade",current,requested),"raw metadata mutation does not match approval");
            Reject(()=>Verify(loader,baseline,candidate,Guid.NewGuid().ToString("N"),channel,packageHash,"upgrade",current,requested),"different request id");
            Reject(()=>Verify(loader,baseline,candidate,id,"Stable",packageHash,"upgrade",current,requested),"cross channel");
            Reject(()=>Verify(loader,baseline,candidate,id,channel,SimpleUpdateApproval.Hash(new byte[]{1}),"upgrade",current,requested),"different package digest");
            Reject(()=>Verify(loader,baseline,candidate,id,channel,packageHash,"rollback",current,requested),"different operation");
            Reject(()=>Verify(loader,baseline,candidate,id,channel,packageHash,"upgrade",requested,requested),"stale active version");
            Reject(()=>Verify(loader,baseline,candidate,id,channel,packageHash,"upgrade",current,current),"different requested version");
            Reject(()=>SimpleUpdateApproval.Parse(bytes.Concat(new byte[]{10}).ToArray()),"trailing approval data");
            Reject(()=>SimpleUpdateApproval.Parse(new byte[1025]),"oversize approval");
            Reject(()=>SimpleUpdateApproval.Parse(new byte[]{255}),"non ASCII approval");
            string root=Path.Combine(Path.GetTempPath(),"WFAS-simple-"+Guid.NewGuid().ToString("N"));
            string job=Path.Combine(root,id);
            string other=Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(job);Directory.CreateDirectory(Path.Combine(root,other));
            try
            {
                Reject(()=>SimpleApprovalStore.Read(root,id),"missing local approval refused");
                SimpleApprovalStore.Write(root,approval);
                if(SimpleApprovalStore.Read(root,id).Canonical()!=approval.Canonical())
                    throw new Exception("Stored approval mismatch");
                Console.WriteLine("PASS: atomic receipt handoff");
                bool duplicateRefused=false;
                try {SimpleApprovalStore.Write(root,approval);}
                catch(IOException) {duplicateRefused=true;}
                if(!duplicateRefused||SimpleApprovalStore.Read(root,id).Canonical()!=approval.Canonical()||
                    Directory.GetFiles(job).Length!=1)
                    throw new Exception("Duplicate approval write or temporary file leak");
                Console.WriteLine("PASS: duplicate receipt cannot replace original");
                File.Copy(Path.Combine(job,"simple.approval"),Path.Combine(root,other,"simple.approval"));
                Reject(()=>SimpleApprovalStore.Read(root,other),"receipt moved to another request");
                Reject(()=>SimpleApprovalStore.Read(root,"../invalid"),"invalid request path");
                File.WriteAllBytes(Path.Combine(job,"simple.approval"),new byte[1025]);
                Reject(()=>SimpleApprovalStore.Read(root,id),"oversize stored receipt");
            }
            finally {Directory.Delete(root,true);}
            return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
