using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using WFAS.Update3;

// Real Update3 source; synthetic package bytes, no assembly load or Revit API.
internal static class Program
{
    static int checks;
    static void Check(bool ok,string label)
    {
        if(!ok)throw new Exception(label);
        checks++; Console.WriteLine("PASS "+label);
    }
    static void Reject(Action action,string label)
    {
        try{action();}
        catch(InvalidOperationException){Check(true,label);return;}
        catch(InvalidDataException){Check(true,label);return;}
        catch(IOException){Check(true,label);return;}
        throw new Exception("Expected rejection: "+label);
    }
    static byte[] D(string value)=>Encoding.ASCII.GetBytes("MZ-"+value);
    static UnifiedVerifiedPackage Package(string product,int year,PackageLayout layout,int contract,int patch,
        string loader="loader",string bootstrap="bootstrap",string addin="addin")
    {
        var files=new Dictionary<string,byte[]>(StringComparer.Ordinal){
            {layout.BootstrapPath,D(bootstrap)}, {layout.LoaderPath,D(loader)},
            {layout.CorePath,D("core-"+patch)}, {layout.AddinPath,Encoding.ASCII.GetBytes(addin)}
        };
        var hashes=files.ToDictionary(x=>x.Key,x=>PackageVerifier.Sha256(x.Value),StringComparer.Ordinal);
        files.Add(PackageLayout.ManifestPath,Encoding.ASCII.GetBytes(string.Concat(hashes.OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>x.Value+"|"+x.Key+"\n"))));
        byte[] zip;
        using(var m=new MemoryStream()){
            using(var z=new ZipArchive(m,ZipArchiveMode.Create,true)){
                foreach(var f in files){var e=z.CreateEntry(f.Key);using(var stream=e.Open())stream.Write(f.Value,0,f.Value.Length);}
            }
            zip=m.ToArray();
        }
        var id=new UnifiedReleaseDescriptor(product,year,new Version(5,0,patch),new string('a',40),
            PackageVerifier.Sha256(zip),hashes[layout.LoaderPath],hashes[layout.CorePath],
            PackageVerifier.NonHotDigest(layout,hashes),hashes[layout.BootstrapPath],contract);
        return id.Verify(zip,layout);
    }
    static void Run(string product,int year,int contract,PackageLayout l)
    {
        Console.WriteLine("TEST "+product+" / Revit "+year);
        var a=Package(product,year,l,contract,1);
        var b=Package(product,year,l,contract,2);
        var c=Package(product,year,l,contract,3,"loader-new");
        var d=Package(product,year,l,contract,4,"loader-new");
        var e=Package(product,year,l,contract,5,"loader-new");
        var migration=Package(product,year,l,contract,6,"loader-new","bootstrap-new");
        var dependency=Package(product,year,l,contract,6,"loader-new","bootstrap","addin-new");
        var changedContract=Package(product,year,l,contract+1,6,"loader-new");
        var A=a.Descriptor;var B=b.Descriptor;var C=c.Descriptor;var Dd=d.Descriptor;var E=e.Descriptor;
        Check(UnifiedUpdatePolicy.Evaluate(A,B,true,true)==UpdateKind.Hot,"compatible core-only hot");
        Check(UnifiedUpdatePolicy.Evaluate(A,B,true,false)==UpdateKind.NextStart,"runtime incompatibility defers");
        Check(UnifiedUpdatePolicy.Evaluate(A,B,false,true)==UpdateKind.Reject,"unverified rejected");
        Check(UnifiedUpdatePolicy.Evaluate(A,A,true,true)==UpdateKind.None,"identical version no-op");
        Check(UnifiedUpdatePolicy.Evaluate(B,A,true,true)==UpdateKind.Reject,"downgrade denied");
        Check(UnifiedUpdatePolicy.Evaluate(B,C,true,true)==UpdateKind.NextStart,"loader change next-start");
        Check(UnifiedUpdatePolicy.Evaluate(Dd,migration.Descriptor,true,true)==UpdateKind.MigrationRequired,"bootstrap change migration");
        Check(UnifiedUpdatePolicy.Evaluate(Dd,dependency.Descriptor,true,true)==UpdateKind.NextStart,"dependency change next-start");
        Check(UnifiedUpdatePolicy.Evaluate(Dd,changedContract.Descriptor,true,true)==UpdateKind.NextStart,"contract change next-start");
        var conflict=new UnifiedReleaseDescriptor(A.Product,A.RevitYear,A.Version,new string('b',40),A.ArchiveHash,A.LoaderHash,A.CoreHash,A.DependencyHash,A.BootstrapHash,A.Contract);
        Check(UnifiedUpdatePolicy.Evaluate(A,conflict,true,true)==UpdateKind.Reject,"same version other commit denied");
        var root=Path.Combine(Path.GetTempPath(),"wfas-update3-test-"+Guid.NewGuid().ToString("N"));
        try{
            var store=new UnifiedVersionStore(root,product,year,l);
            using(var tx=store.Open()){
                tx.Initialize(a,true);
                using(var oldPin=tx.Pin(A)){
                    Check(tx.Stage(b,true,true).PendingKind==UpdateKind.Hot,"hot staged");
                    Reject(()=>tx.BeginTrial(B,true,true,false,false),"unsafe idle denied");
                    Check(tx.ReadState().Active.Equals(A),"baseline unchanged while busy");
                    tx.BeginTrial(B,true,true,false,true);
                    using(var pin=tx.Pin(B)){
                        Check(tx.ReadState().Active.Equals(A),"trial does not replace accepted baseline");
                        Reject(()=>tx.RecoverInterruptedTrial(true),"running trial pin protects state");
                        tx.Confirm(B);
                        Check(tx.ReadState().Previous.Equals(A),"confirmed baseline retained");
                        Reject(()=>tx.Rollback(A,true,false,false),"unsafe hot rollback denied");
                        tx.Rollback(A,true,false,true);
                        Check(tx.ReadState().Active.Equals(A),"hot rollback accepted");
                        var sameVersionDifferentCommit=new UnifiedReleaseDescriptor(B.Product,B.RevitYear,B.Version,
                            new string('b',40),B.ArchiveHash,B.LoaderHash,B.CoreHash,B.DependencyHash,B.BootstrapHash,B.Contract);
                        Reject(()=>tx.ReadState().Stage(sameVersionDifferentCommit,true,true),"reinstall rejects different identity at same version");
                        Reject(()=>tx.Stage(b,false,true),"reinstall still requires verification");
                        var retry=tx.Stage(b,true,true);
                        Check(retry.Active.Equals(A)&&retry.Pending.Equals(B)&&retry.Previous==null&&retry.PendingKind==UpdateKind.Hot,
                            "repeat hot update after rollback stages exact accepted release");
                        Reject(()=>tx.BeginTrial(B,true,true,false,false),"repeat hot update waits for safe idle");
                        tx.BeginTrial(B,true,true,false,true);
                        using(var retryPin=tx.Pin(B))tx.Confirm(B);
                        Check(tx.ReadState().Active.Equals(B)&&tx.ReadState().Previous.Equals(A),
                            "repeat hot update restores rollback target");
                    }
                    Check(tx.Stage(c,true,true).PendingKind==UpdateKind.NextStart,"loader change staged next-start");
                    Reject(()=>tx.BeginTrial(C,true,true,false,true),"loader hot activation denied");
                    tx.BeginTrial(C,true,false,true,false);
                    using(var pin=tx.Pin(C))tx.Confirm(C);
                    Reject(()=>tx.Rollback(B,true,false,true),"changed loader hot rollback denied");
                    tx.Rollback(B,true,true,false);
                    Check(tx.Stage(c,true,true).PendingKind==UpdateKind.NextStart,"repeat update with different Loader requires restart");
                    tx.BeginTrial(C,true,false,true,false);
                    using(var retryPin=tx.Pin(C))tx.Confirm(C);
                    Check(tx.ReadState().Active.Equals(C)&&tx.ReadState().Previous.Equals(B),"repeat restart update retains rollback target");
                    tx.Stage(d,true,true);tx.DeferHot(Dd);
                    Check(tx.ReadState().PendingKind==UpdateKind.NextStart,"hot deferred safely");
                    tx.BeginTrial(Dd,true,false,true,false);
                    // Simulate process exit before acknowledgement; no live pin.
                    var recovered=tx.RecoverInterruptedTrial(true);
                    Check(recovered.Active.Equals(C)&&recovered.BlockedKeys.Contains(Dd.Key),"interrupted trial restores accepted release");
                    Reject(()=>tx.Stage(d,true,true),"failed version blocked");
                    tx.Stage(e,true,true);tx.BeginTrial(E,true,true,false,true);
                    using(var pin=tx.Pin(E))tx.Confirm(E);
                    Check(tx.ReadState().Active.Equals(E),"new independent version accepted");
                    Check(!tx.Cleanup().Contains(A.Key),"still-loaded old core retained");
                }
            }
            // A manually replaced Bootstrap must never approve an existing store
            // merely because the old release is internally intact.
            var incompatible=new UnifiedBootstrapCoordinator(store,migration.Descriptor.BootstrapHash,
                (id,path)=>throw new Exception("Mismatched Bootstrap reached approval callback"));
            bool mismatchRejected=false;
            try{using(var ignored=incompatible.Prepare()){}}
            catch(InvalidDataException ex){mismatchRejected=ex.Message=="Accepted startup version not approved";}
            Check(mismatchRejected,"replaced Bootstrap rejects accepted old store");
            using(var tx=store.Open()){
                var state=tx.ReadState();
                Check(state.Active.Equals(E)&&state.Previous.Equals(C)&&state.Pending==null&&state.Trial==null,
                    "Bootstrap mismatch leaves accepted and rollback state unchanged");
                Check(File.Exists(tx.VerifiedFile(E,l.CorePath))&&File.Exists(tx.VerifiedFile(C,l.CorePath)),
                    "Bootstrap mismatch preserves verified active and previous packages");
            }
            var originalBootstrap=new UnifiedBootstrapCoordinator(store,E.BootstrapHash,(id,path)=>File.Exists(path));
            using(var session=originalBootstrap.Prepare())
                Check(session.Mode==StartupMode.Accepted&&session.Selected.Equals(E),
                    "original Bootstrap can still select accepted release");
            using(var tx=store.Open()){
                Check(tx.ReadState().Active.Equals(E),"persisted active version");
                var path=tx.VerifiedFile(E,l.CorePath);
                File.WriteAllBytes(path,new byte[]{1,2,3});
                Reject(()=>tx.Pin(E).Dispose(),"tampered core denied");
                Reject(()=>tx.Cleanup(),"tampered protected files prevent cleanup");
            }
            var coordinator=new UnifiedBootstrapCoordinator(store,E.BootstrapHash,(id,path)=>File.Exists(path));
            using(var recovered=coordinator.Prepare())
                Check(recovered.Mode==StartupMode.Recovered&&recovered.Selected.Equals(C),"startup recovers verified previous after corruption");
        }finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
    static int Main(string[] args)
    {
        int year=int.Parse(args[0]);
        Run("WFAS_Tools",year,1,new PackageLayout("bootstrap/VKiPT.Utilities.Bootstrap.Update3.dll","version/VKiPT.Utilities.dll","version/VKiPT.Utilities.Core.dll","WFAS_Tools.addin"));
        Run("WFAS_Calculations",year,2,new PackageLayout("bootstrap/WFAS.Calculations.Bootstrap.dll","version/WFAS.Calculations.Loader.dll","version/WFAS.Calculations.Core.dll","WFAS_Calculations.addin"));
        Run("PBCord",year,2,new PackageLayout("bootstrap/PBCord.Bootstrap.dll","version/PBCord.Loader.dll","version/PBCord.dll","PBCord.addin"));
        Console.WriteLine("PASS "+checks+" Update3 policy/store assertions; synthetic packages, no live Revit.");
        return 0;
    }
}
