using System;
using System.IO;
using System.Linq;
using WFAS.Update;
using WFAS.Update.Metadata;
static class MetadataTests
{
    static int count;
    static void Check(bool value,string label){if(!value)throw new Exception(label);count++;Console.WriteLine("PASS "+label);}
    static void Reject(Action action,string label){
        try{action();}catch(InvalidDataException){Check(true,label);return;}
        catch(BadImageFormatException){Check(true,label);return;}
        throw new Exception(label);
    }
    static string H(byte[] bytes)=>PackageVerifier.Sha256(bytes);
    static ReleaseIdentity Id(string product,int year,int patch,byte[] loader,byte[] core,Channel channel=Channel.Alpha,
        char dep='d',char boot='e',int contract=1)
        =>new ReleaseIdentity(product,year,new Version(2,0,patch),channel,new string(patch==1?'a':'b',64),H(loader),H(core),
            new string(dep,64),new string(boot,64),contract);
    public static void Run(string root,int year)
    {
        foreach(string product in new[]{"WFAS_Tools","PBCord"}){
            string loaderName=product=="WFAS_Tools"?"VKiPT.Utilities.dll":"PBCord.Loader.dll";
            string coreName=product=="WFAS_Tools"?"VKiPT.Utilities.Core.dll":"PBCord.dll";
            var loader=File.ReadAllBytes(Path.Combine(root,product,"loader",loaderName));
            var baseline=File.ReadAllBytes(Path.Combine(root,product,"baseline",coreName));
            var candidate=File.ReadAllBytes(Path.Combine(root,product,"candidate",coreName));
            var a=Id(product,year,1,loader,baseline);var b=Id(product,year,2,loader,candidate);
            var result=MetadataCompatibility.VerifyUpgrade(a,b,loader,baseline,candidate);
            Check(result.Target.Equals(b)&&result.Active.Equals(a)&&!result.IsRollback&&result.CopyCandidate().SequenceEqual(candidate),product+" actual PE metadata upgrade");
            var copy=result.CopyCandidate();copy[0]^=1;
            Check(result.CopyCandidate().SequenceEqual(candidate),product+" exact candidate snapshot");
            var rollback=MetadataCompatibility.VerifyRollback(b,a,loader,candidate,baseline);
            Check(rollback.IsRollback&&rollback.CopyCandidate().SequenceEqual(baseline),product+" actual PE rollback");
            Reject(()=>MetadataCompatibility.VerifyUpgrade(b,a,loader,candidate,baseline),product+" downgrade denied");
            Reject(()=>MetadataCompatibility.VerifyRollback(a,b,loader,baseline,candidate),product+" rollback direction denied");
            Reject(()=>MetadataCompatibility.VerifyUpgrade(a,b,loader,candidate,candidate),product+" active bytes mismatch");
            Reject(()=>MetadataCompatibility.VerifyUpgrade(a,b,baseline,baseline,candidate),product+" actual loader bytes mismatch");
            Reject(()=>MetadataCompatibility.VerifyUpgrade(a,Id(product,year,3,loader,candidate),loader,baseline,candidate),product+" descriptor version mismatch");
            int wrong=year==2024?2025:2024;
            Reject(()=>MetadataCompatibility.VerifyUpgrade(Id(product,wrong,1,loader,baseline),Id(product,wrong,2,loader,candidate),loader,baseline,candidate),product+" PE Revit year mismatch");
            Reject(()=>MetadataCompatibility.VerifyUpgrade(a,Id(product,year,2,loader,candidate,Channel.Stable),loader,baseline,candidate),product+" channel mismatch");
            Reject(()=>MetadataCompatibility.VerifyUpgrade(a,Id(product,year,2,loader,candidate,dep:'0'),loader,baseline,candidate),product+" dependency mismatch");
            Reject(()=>MetadataCompatibility.VerifyUpgrade(a,Id(product,year,2,loader,candidate,boot:'0'),loader,baseline,candidate),product+" bootstrap mismatch");
            Reject(()=>MetadataCompatibility.VerifyUpgrade(a,Id(product,year,2,loader,candidate,contract:2),loader,baseline,candidate),product+" contract mismatch");
            byte[] damaged=new byte[]{0x4d,0x5a,0x01};
            Reject(()=>MetadataCompatibility.VerifyUpgrade(a,Id(product,year,2,loader,damaged),loader,baseline,damaged),product+" malformed PE denied even with matching digest");
            Reject(()=>MetadataCompatibility.VerifyUpgrade(Id(product,year,1,baseline,baseline),Id(product,year,2,baseline,candidate),baseline,baseline,candidate),product+" wrong loader PE identity");
            Check(!AppDomain.CurrentDomain.GetAssemblies().Any(x=>x.GetName().Name==Path.GetFileNameWithoutExtension(coreName)||x.GetName().Name==Path.GetFileNameWithoutExtension(loaderName)),product+" fixture assemblies never loaded");
        }
        Console.WriteLine("PASS "+count+" real PE metadata assertions; compiled synthetic product-shaped DLLs, no Revit.");
    }
}
