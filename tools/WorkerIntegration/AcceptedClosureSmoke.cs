using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using WFAS.HotUpdate;

// Windows, net48/x64. No Revit API and no product assembly execution.
// Usage: AcceptedClosureSmoke.exe <fixture root> <reviewed runtime> <new work directory>
// Old fixture DLLs exercise transport and gate only, not the new compiled product loaders.
internal static class AcceptedClosureSmoke
{
    static int checks;
    static void Check(bool value,string label)
    {
        if(!value)throw new InvalidOperationException("FAIL: "+label);
        checks++;Console.WriteLine("PASS: "+label);
    }
    static void Reject(Action action,string label)
    {
        try{action();}catch(InvalidDataException){Check(true,label);return;}
        throw new InvalidOperationException("Unexpected acceptance: "+label);
    }
    static byte[] Read(string path,string hash)
    {
        var info=new FileInfo(path);
        if(info.Length<=0||info.Length>64L*1024*1024)throw new InvalidDataException("Fixture size.");
        byte[] bytes=File.ReadAllBytes(path);
        if(MetadataWorkerClient.Hash(bytes)!=hash)throw new InvalidDataException("Fixture hash differs.");
        return bytes;
    }
    static MetadataWorkerClient.Result Finish(MetadataWorkerLoaderGate gate,string product,string loader,byte[] baseline,byte[] candidate,byte mode)
    {
        var clock=Stopwatch.StartNew();
        while(clock.ElapsedMilliseconds<40000)
        {
            try{return gate.Require(product,loader,baseline,candidate,mode);}
            catch(MetadataWorkerPendingException){Thread.Sleep(50);}
        }
        throw new TimeoutException("Gate test deadline.");
    }
    static void Start(MetadataWorkerLoaderGate gate,string product,string loader,byte[] baseline,byte[] candidate,byte mode,string label)
    {
        try{gate.Require(product,loader,baseline,candidate,mode);}
        catch(MetadataWorkerPendingException){Check(true,label);return;}
        throw new InvalidOperationException("Gate unexpectedly returned synchronous evidence.");
    }
    static void Test(string root,string runtime,string work,bool tools)
    {
        string product=tools?"WFAS_Tools":"PBCord",folder=tools?"VKiPT_Utilities":"PBCord";
        string loaderName=tools?"VKiPT.Utilities.dll":"PBCord.Loader.dll",coreName=tools?"VKiPT.Utilities.Core.dll":"PBCord.dll";
        string fixture=Path.Combine(root,folder);
        byte[] loaderBytes=Read(Path.Combine(fixture,loaderName),tools?
            "4137DF64563005AC8EF3FDB2C3C3C1C78B78131114663EC24E388AE4E5DEB528":
            "1780957A1A8F8AF66927F2E707AEC4CEED7117F30D07EE1A6E8988407AF39907");
        byte[] baseline=Read(Path.Combine(fixture,"baseline",coreName),tools?
            "A4700F6AD0EF384CB6F28DA2BC21F156F317A4D800228B0F46308F65DF2483F8":
            "2578C7F1D935EC953EE46C798D8669D04783261C224D2E7C43A526B9901B60D0");
        byte[] candidate=Read(Path.Combine(fixture,"candidate",coreName),tools?
            "D3B5339628D3649C67B6D0002C7A2F74B37D98C6D317031631004CCD1E99947E":
            "36DF21F5549990EA896F7BF8B6BE28261D8B86076C33E79004240F50C127B4CE");
        var pins=MetadataWorkerPackage.Approved(product,"2024");
        Check(pins.Count==8,product+" compiled closure");
        Check(MetadataWorkerPackage.Approved(product,"2027").Count==0,product+" no modern Worker");
        string stage=Path.Combine(work,"package-"+Guid.NewGuid().ToString("N"));
        string plugin=Path.Combine(stage,folder);Directory.CreateDirectory(plugin);
        string loader=Path.Combine(plugin,loaderName);File.WriteAllBytes(loader,loaderBytes);
        MetadataWorkerPackage.AttachReviewedRuntime(stage,runtime,product,"2024");
        Check(MetadataWorkerPackage.VerifyDirectory(stage,product,"2024",pins).Length==8,product+" native staged bytes");
        Reject(()=>MetadataWorkerPackage.AttachReviewedRuntime(stage,runtime,product,"2024"),product+" refuse existing stage");
        Reject(()=>MetadataWorkerPackage.AttachReviewedRuntime(stage,runtime,product,"2027"),product+" wrong year rejected");
        string zip=Path.Combine(work,product+".zip");
        ZipFile.CreateFromDirectory(stage,zip);
        using(var z=ZipFile.OpenRead(zip))
            Check(MetadataWorkerPackage.VerifyArchive(z,product,"2024",pins).Length==8,product+" ZIP closure verified");
        var gate=new MetadataWorkerLoaderGate();
        Check(gate.HasPins(product),product+" pinned gate");
        var empty=new byte[0];
        Start(gate,product,loader,empty,baseline,0,product+" first request defers");
        var initial=Finish(gate,product,loader,empty,baseline,0);
        Check(initial.MatchesCandidate(baseline)&&initial.LoaderHash==MetadataWorkerClient.Hash(loaderBytes),product+" initial result bound");
        Start(gate,product,loader,empty,baseline,0,product+" result consumed once");
        Check(Finish(gate,product,loader,empty,baseline,0).MatchesCandidate(baseline),product+" reinspection");
        Start(gate,product,loader,baseline,candidate,1,product+" newer request defers");
        var newer=Finish(gate,product,loader,baseline,candidate,1);
        Check(newer.Version>initial.Version&&newer.MatchesCandidate(candidate)&&newer.BaselineHash==MetadataWorkerClient.Hash(baseline),product+" newer bound result");
        Start(gate,product,loader,candidate,baseline,2,product+" rollback request defers");
        Check(Finish(gate,product,loader,candidate,baseline,2).MatchesCandidate(baseline),product+" rollback compatibility");
        string config=Path.Combine(plugin,"MetadataWorker",MetadataWorkerPackage.Exe+".config");
        byte[] saved=File.ReadAllBytes(config);
        try
        {
            File.AppendAllText(config," ");
            Reject(()=>MetadataWorkerPackage.VerifyDirectory(stage,product,"2024",pins),product+" tampered staged closure rejected");
            Start(gate,product,loader,empty,baseline,0,product+" tamper request defers");
            Reject(()=>Finish(gate,product,loader,empty,baseline,0),product+" tampered runtime rejected by gate");
        }
        finally{File.WriteAllBytes(config,saved);}
        Check(MetadataWorkerPackage.VerifyDirectory(stage,product,"2024",pins).Length==8,product+" restored stage verified");
        // New gate models a fresh session. The existing failed request is not silently retried.
        var restored=new MetadataWorkerLoaderGate();
        Start(restored,product,loader,baseline,candidate,1,product+" fresh gate defers");
        Check(Finish(restored,product,loader,baseline,candidate,1).MatchesCandidate(candidate),product+" fresh gate succeeds");
        string badRuntime=Path.Combine(work,"bad-"+folder);Directory.CreateDirectory(badRuntime);
        foreach(string file in Directory.GetFiles(runtime))File.Copy(file,Path.Combine(badRuntime,Path.GetFileName(file)),false);
        File.AppendAllText(Path.Combine(badRuntime,MetadataWorkerPackage.Exe+".config")," ");
        string badStage=Path.Combine(work,"package-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(badStage,folder));
        Reject(()=>MetadataWorkerPackage.AttachReviewedRuntime(badStage,badRuntime,product,"2024"),product+" native staging rejects tampered source");
        Check(!Directory.Exists(Path.Combine(badStage,folder,"MetadataWorker")),product+" failed attach leaves no closure");
    }
    static int Main(string[] args)
    {
        try
        {
            if(args.Length!=3||!Environment.Is64BitProcess)throw new ArgumentException("Expected fixture root, reviewed runtime, new private work directory (Windows x64).");
            string work=Path.GetFullPath(args[2]);
            if(Directory.Exists(work)||File.Exists(work))throw new InvalidDataException("Work directory must be new.");
            Directory.CreateDirectory(work);
            Test(Path.GetFullPath(args[0]),Path.GetFullPath(args[1]),work,true);
            Test(Path.GetFullPath(args[0]),Path.GetFullPath(args[1]),work,false);
            Check(MetadataWorkerPackage.Approved("WFAS_Calculations","2024").Count==0,"Calculations has no Worker");
            Console.WriteLine("PASS: "+checks+" checks; staged closure and asynchronous metadata gate only, no installation or release approval.");
            return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
