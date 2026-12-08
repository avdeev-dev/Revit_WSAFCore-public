using System;
using System.IO;
using System.Linq;
using WFAS.Update;

static class UnifiedLoaderHostTests
{
    static int count;
    static void Check(bool ok,string label)
    {
        if(!ok)throw new Exception(label);
        count++;
        Console.WriteLine("PASS "+label);
    }
    static void Reject(Action action,string label)
    {
        try{action();}catch(ArgumentNullException){Check(true,label);return;}
        catch(InvalidOperationException){Check(true,label);return;}
        throw new Exception(label);
    }
    static UnifiedVerifiedPackage Package(int version)
    {
        var layout=PackageTests.L();
        var files=PackageTests.Files(layout);
        files[layout.CorePath]=PackageTests.D(version);
        var zip=PackageTests.Zip(files);
        var hashes=PackageTests.Hashes(files);
        var descriptor=new UnifiedReleaseDescriptor("WFAS_Tools",2024,new Version(5,2,version),
            new string('b',40),PackageVerifier.Sha256(zip),hashes[layout.LoaderPath],
            hashes[layout.CorePath],PackageVerifier.NonHotDigest(layout,hashes),
            hashes[layout.BootstrapPath],1);
        return descriptor.Verify(zip,layout);
    }
    static UnifiedVersionStore Store(string root)
        =>new UnifiedVersionStore(root,"WFAS_Tools",2024,PackageTests.L());
    static UnifiedBootstrapCoordinator Coordinator(UnifiedVersionStore store)
        =>new UnifiedBootstrapCoordinator(store,Package(1).Descriptor.BootstrapHash,
            (id,path)=>File.Exists(path));

    static bool PinHeld(string root,UnifiedReleaseDescriptor id)
    {
        string path=Path.Combine(root,"Update3","WFAS_Tools","2024","Locks",id.Key+".lock");
        try{using(var f=new FileStream(path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){}return false;}
        catch(IOException){return true;}
    }

    public static void Run()
    {
        string root=Path.Combine(Path.GetTempPath(),"wfas-loader-host-"+Guid.NewGuid().ToString("N"));
        try
        {
            var a=Package(1);var b=Package(2);
            var store=Store(root);
            using(var tx=store.Open())tx.Initialize(a,true);

            var host=new UnifiedLoaderHost(Coordinator(store));
            UnifiedReleaseDescriptor activated=null;
            string loader=null;
            var selected=host.Start((path,id)=>{loader=path;activated=id;});
            Check(selected.Equals(a.Descriptor)&&activated.Equals(a.Descriptor),"host activates exact accepted descriptor");
            Check(File.Exists(loader)&&host.Started&&host.Confirmed&&host.Mode==StartupMode.Accepted,
                "accepted loader acknowledged after callback");
            Check(PinHeld(root,a.Descriptor),"host retains accepted file pin for Revit lifetime");
            Reject(()=>host.Start((path,id)=>{}),"host cannot start twice");
            host.OnShutdown();
            Check(!PinHeld(root,a.Descriptor)&&host.IsShutdown,"shutdown releases accepted pin");
            Reject(()=>host.Start((path,id)=>{}),"shutdown host cannot restart");
            host.OnShutdown();
            Check(true,"shutdown is idempotent");

            using(var tx=store.Open())tx.Stage(b,true,false);
            var failedHost=new UnifiedLoaderHost(Coordinator(store));
            bool threw=false;
            try
            {
                failedHost.Start((path,id)=>{
                    Check(id.Equals(b.Descriptor)&&File.Exists(path),"trial loader selected before activation");
                    throw new InvalidOperationException("synthetic partial startup failure");
                });
            }
            catch(InvalidOperationException){threw=true;}
            Check(threw&&failedHost.Failed&&!failedHost.Confirmed,"failed loader is not acknowledged");
            Check(PinHeld(root,b.Descriptor),"failed trial remains pinned until Revit shutdown");
            using(var blocked=Coordinator(store).Prepare())
                Check(blocked.Mode==StartupMode.Deferred&&blocked.Selected.Equals(a.Descriptor),
                    "second startup cannot recover while failed host is alive");
            failedHost.OnShutdown();
            Check(!PinHeld(root,b.Descriptor),"failed trial pin released only at shutdown");
            using(var recovered=Coordinator(store).Prepare())
                Check(recovered.Mode==StartupMode.Recovered&&recovered.Selected.Equals(a.Descriptor),
                    "next process recovers accepted version after failed trial");
            using(var tx=store.Open())
                Check(tx.ReadState().BlockedKeys.Contains(b.Descriptor.Key),"failed trial is quarantined");

            var nullHost=new UnifiedLoaderHost(Coordinator(store));
            Reject(()=>nullHost.Start(null),"null activation rejected before startup");
            Check(!nullHost.Started,"null callback does not consume startup");
            nullHost.OnShutdown();
            Console.WriteLine("PASS "+count+" unified loader lifecycle assertions; callback simulated, no Revit API or assembly load.");
        }
        finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
}
