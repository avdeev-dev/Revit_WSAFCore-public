using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using WFAS.HotUpdate;

// Offline test host. Product DLLs are input bytes only; never loaded/executed.
// Review candidate pins are passed to the actual transport, never installed
// into the product policy. The production gate must remain closed.
internal static class IntegrationSmoke
{
    static int checks;
    static void Check(bool condition,string name)
    {
        if(!condition)throw new InvalidOperationException("FAIL: "+name);
        checks++;Console.WriteLine("PASS: "+name);
    }
    static void Reject(Action action,string expected,string name)
    {
        try{action();}
        catch(InvalidDataException ex)
        {
            if(!ex.Message.Contains(expected))throw new InvalidOperationException("Unexpected rejection: "+name,ex);
            Check(true,name);return;
        }
        throw new InvalidOperationException("Unexpected acceptance: "+name);
    }
    static byte[] Read(string path)
    {
        var info=new FileInfo(path);
        if(info.Length<=0||info.Length>64L*1024*1024)throw new InvalidDataException("Test DLL size");
        return File.ReadAllBytes(path);
    }
    static Dictionary<string,string> Pins(string path)
    {
        var result=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(string row in File.ReadAllLines(path))
        {
            var fields=row.Split('|');
            if(fields.Length!=2||result.ContainsKey(fields[1]))throw new InvalidDataException("Test pins");
            result.Add(fields[1],fields[0]);
        }
        MetadataWorkerPackage.Paths("WFAS_Tools","2024",result);
        return result;
    }
    sealed class Product
    {
        internal readonly string Name,Path,Directory;
        internal readonly byte Code;
        internal readonly byte[] Loader,Current,Next;
        internal readonly Version CurrentVersion,NextVersion;
        internal Product(string root,bool tools)
        {
            Name=tools?"WFAS_Tools":"PBCord";Code=(byte)(tools?1:2);
            Directory=System.IO.Path.Combine(root,tools?"VKiPT_Utilities":"PBCord");
            Path=System.IO.Path.Combine(Directory,tools?"VKiPT.Utilities.dll":"PBCord.Loader.dll");
            Loader=Read(Path);
            string core=tools?"VKiPT.Utilities.Core.dll":"PBCord.dll";
            Current=Read(System.IO.Path.Combine(Directory,"baseline",core));
            Next=Read(System.IO.Path.Combine(Directory,"candidate",core));
            CurrentVersion=new Version(tools?"4.5.12.0":"0.7.1.0");
            NextVersion=new Version(tools?"4.5.13.0":"0.7.2.0");
        }
        internal MetadataWorkerClient.Result Inspect(Dictionary<string,string> pins,byte mode,byte[] baseline,byte[] candidate)
        {
            return MetadataWorkerClient.InspectAsync(Path,pins,Code,mode,Loader,baseline,candidate,CancellationToken.None).GetAwaiter().GetResult();
        }
    }
    static void Accept(Product p,Dictionary<string,string> pins,byte mode,byte[] baseline,byte[] candidate,Version version,string name)
    {
        var result=p.Inspect(pins,mode,baseline,candidate);
        Check(result.Version==version&&result.LoaderHash==MetadataWorkerClient.Hash(p.Loader)&&
            result.BaselineHash==(baseline.Length==0?"-":MetadataWorkerClient.Hash(baseline))&&
            result.MatchesCandidate(candidate),p.Name+" "+name);
    }
    static void Test(Product p,Product other,Dictionary<string,string> pins)
    {
        var empty=new byte[0];
        // Positive calls go through actual MetadataWorkerClient, including held
        // closure, restricted process environment, framing, timeout and parser.
        Accept(p,pins,0,empty,p.Current,p.CurrentVersion,"initial metadata");
        Accept(p,pins,1,p.Current,p.Next,p.NextVersion,"strictly newer core");
        Accept(p,pins,2,p.Next,p.Current,p.CurrentVersion,"rollback metadata compatibility");
        const string workerRejected="Worker rejected or returned invalid output.";
        Reject(()=>p.Inspect(pins,1,p.Current,p.Current),workerRejected,p.Name+" equal version rejected");
        Reject(()=>p.Inspect(pins,1,p.Next,p.Current),workerRejected,p.Name+" downgrade rejected");
        Reject(()=>p.Inspect(pins,0,empty,other.Current),workerRejected,p.Name+" other product rejected");
        Reject(()=>p.Inspect(pins,0,empty,new byte[]{1,2,3}),workerRejected,p.Name+" invalid PE rejected");
        Reject(()=>p.Inspect(new Dictionary<string,string>(),0,empty,p.Current),"No accepted worker closure",p.Name+" no trusted pins");
        string dir=System.IO.Path.Combine(p.Directory,MetadataWorkerClient.Folder);
        string extra=System.IO.Path.Combine(dir,"unexpected.dll");
        File.WriteAllBytes(extra,new byte[]{1});
        try{Reject(()=>p.Inspect(pins,0,empty,p.Current),"Unexpected worker closure",p.Name+" extra component rejected");}
        finally{File.Delete(extra);}
        string config=System.IO.Path.Combine(dir,MetadataWorkerClient.Executable+".config");
        byte[] saved=File.ReadAllBytes(config);
        try
        {
            File.AppendAllText(config," ");
            Reject(()=>p.Inspect(pins,0,empty,p.Current),"Worker file hash mismatch",p.Name+" altered component rejected");
            File.Delete(config);
            Reject(()=>p.Inspect(pins,0,empty,p.Current),"Unexpected worker closure",p.Name+" missing component rejected");
        }
        finally{File.WriteAllBytes(config,saved);}
        var gate=new MetadataWorkerLoaderGate();
        Check(!gate.HasPins(p.Name),p.Name+" production trust gate closed");
        Reject(()=>gate.Require(p.Name,p.Path,empty,p.Current,0),"MetadataWorker",p.Name+" production gate refuses unapproved closure");
        Accept(p,pins,0,empty,p.Current,p.CurrentVersion,"closure restored");
    }
    static int Main(string[] args)
    {
        try
        {
            if(args.Length!=2)throw new ArgumentException("Expected private test root and review-only pin file");
            var pins=Pins(args[1]);
            var tools=new Product(args[0],true);var pb=new Product(args[0],false);
            Test(tools,pb,pins);Test(pb,tools,pins);
            Console.WriteLine("PASS: "+checks+" checks; metadata/transport only, no Revit installation or activation.");
            return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
