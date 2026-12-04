using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using WFAS.Update;
static class BootstrapTests
{
    static int count;
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);count++;Console.WriteLine("PASS "+label);}
    static void Reject(Action action,string label){try{action();}catch(InvalidDataException){Check(true,label);return;}catch(InvalidOperationException){Check(true,label);return;}throw new Exception(label);}
    static VerifiedPackage Package(int version,int loader=2,Channel channel=Channel.Alpha)
    {
        var l=PackageTests.L();var f=PackageTests.Files(l);f[l.CorePath]=PackageTests.D(version);f[l.LoaderPath]=PackageTests.D(loader);
        var z=PackageTests.Zip(f);var hashes=PackageTests.Hashes(f);
        var id=new ReleaseIdentity("WFAS_Tools",2024,new Version(2,1,version),channel,PackageVerifier.Sha256(z),hashes[l.LoaderPath],hashes[l.CorePath],PackageVerifier.NonHotDigest(l,hashes),hashes[l.BootstrapPath],1);
        return PackageVerifier.Verify(z,id,l);
    }
    static VersionStore Store(string root)=>new VersionStore(root,"WFAS_Tools",2024,PackageTests.L());
    static BootstrapCoordinator Coordinator(VersionStore s,Func<ReleaseIdentity,string,bool> policy=null)
        =>new BootstrapCoordinator(s,Channel.Alpha,Package(1).Identity.BootstrapHash,policy??((id,path)=>File.Exists(path)));
    // Child process is CI-only; the client library never spawns a process.
    public static int Child(string root,string ready)
    {
        using(var trial=Coordinator(Store(root)).Prepare()){
            if(trial.Mode!=StartupMode.Trial)throw new Exception("Expected trial in child");
            File.WriteAllText(ready,trial.Selected.Key);
            Thread.Sleep(TimeSpan.FromMinutes(2));
        }
        return 2;
    }
    static Process StartChild(string root,string ready)
    {
        string executable=Process.GetCurrentProcess().MainModule.FileName;
        string hostArg=Path.GetFileNameWithoutExtension(executable).Equals("dotnet",StringComparison.OrdinalIgnoreCase)?
            "\""+Assembly.GetEntryAssembly().Location+"\" ":"";
        return Process.Start(new ProcessStartInfo(executable,hostArg+"--bootstrap-child \""+root+"\" \""+ready+"\""){UseShellExecute=false});
    }
    public static void Run()
    {
        string root=Path.Combine(Path.GetTempPath(),"wfas-bootstrap-"+Guid.NewGuid().ToString("N"));
        try{
            var a=Package(1);var b=Package(2,9);var c=Package(3,10);var d=Package(4,11);var e=Package(5,12);
            var store=Store(root);var coordinator=Coordinator(store);
            using(var tx=store.Open())tx.Initialize(a,true);
            using(var start=coordinator.Prepare()){
                Check(start.Mode==StartupMode.Accepted&&start.Selected.Equals(a.Identity),"accepted startup without update");
                Check(start.LoaderPath.EndsWith("Tools.Loader.dll",StringComparison.Ordinal),"fixed loader selected");
                start.ConfirmInitialized(a.Identity);Check(start.Confirmed,"accepted startup acknowledgement");
                Reject(()=>start.ConfirmInitialized(a.Identity),"duplicate acknowledgement rejected");
            }
            Reject(()=>new BootstrapCoordinator(store,Channel.Stable,a.Identity.BootstrapHash,(i,p)=>true).Prepare(),"stable cannot start accepted alpha");
            Reject(()=>new BootstrapCoordinator(store,Channel.Alpha,new string('0',64),(i,p)=>true).Prepare(),"installed bootstrap mismatch");
            using(var tx=store.Open())tx.Stage(b,Channel.Alpha,true,false);
            using(var deferred=Coordinator(store,(id,p)=>id.Equals(a.Identity)).Prepare()){
                Check(deferred.Mode==StartupMode.Deferred&&deferred.Selected.Equals(a.Identity),"unapproved candidate deferred");
            }
            using(var trial=coordinator.Prepare()){
                Check(trial.Mode==StartupMode.Trial&&trial.Selected.Equals(b.Identity),"full update selected at startup");
                using(var tx=store.Open())Check(tx.ReadState().Active.Equals(a.Identity)&&tx.ReadState().Trial.Equals(b.Identity),"active not committed before initialization");
                using(var concurrent=coordinator.Prepare()){
                    Check(concurrent.Mode==StartupMode.Deferred&&concurrent.Selected.Equals(a.Identity),"second host uses accepted baseline during trial");
                    concurrent.ConfirmInitialized(a.Identity);
                }
                Reject(()=>trial.ConfirmInitialized(a.Identity),"wrong loader acknowledgement");
                trial.ConfirmInitialized(b.Identity);
                Check(trial.Confirmed,"exact trial acknowledged");
            }
            using(var tx=store.Open()){
                Check(tx.ReadState().Active.Equals(b.Identity)&&tx.ReadState().Previous.Equals(a.Identity),"full version promoted on acknowledgement");
                tx.Stage(c,Channel.Alpha,true,false);
            }
            using(var failure=coordinator.Prepare()){
                failure.ReportFailure();Check(failure.Failed,"failed startup marked in host");
                Reject(()=>failure.ConfirmInitialized(c.Identity),"failure cannot confirm");
                using(var concurrent=coordinator.Prepare())Check(concurrent.Selected.Equals(b.Identity)&&concurrent.Mode==StartupMode.Deferred,"failed host pin prevents premature recovery");
            }
            using(var recovered=coordinator.Prepare()){
                Check(recovered.Mode==StartupMode.Recovered&&recovered.Selected.Equals(b.Identity),"next startup recovers baseline");
                recovered.ConfirmInitialized(b.Identity);
            }
            using(var tx=store.Open()){
                Check(tx.ReadState().BlockedKeys.Contains(c.Identity.Key),"failed exact version quarantined");
                Reject(()=>tx.Stage(c,Channel.Alpha,true,false),"failed package cannot repeat");
                tx.Stage(d,Channel.Alpha,true,false);
                string path=tx.VerifiedLoader(d.Identity);File.WriteAllBytes(path,new byte[]{1,2,3});
            }
            using(var deferred=coordinator.Prepare())Check(deferred.Mode==StartupMode.Deferred&&deferred.Selected.Equals(b.Identity),"corrupt pending does not prevent accepted startup");
            using(var tx=store.Open()){
                Check(tx.ReadState().Pending==null&&tx.ReadState().BlockedKeys.Contains(d.Identity.Key),"corrupt pending quarantined without manual discard");
                Reject(()=>tx.Stage(d,Channel.Alpha,true,false),"corrupt pending cannot be staged again");
                tx.Stage(e,Channel.Alpha,true,false);
            }
            string ready=Path.Combine(root,"child-ready.txt");
            using(var child=StartChild(root,ready)){
                try{
                    var clock=Stopwatch.StartNew();
                    while(!File.Exists(ready)&&!child.HasExited&&clock.Elapsed<TimeSpan.FromSeconds(30))Thread.Sleep(50);
                    Check(File.Exists(ready)&&File.ReadAllText(ready)==e.Identity.Key,"separate process holds trial pin");
                    using(var concurrent=coordinator.Prepare())Check(concurrent.Mode==StartupMode.Deferred&&concurrent.Selected.Equals(b.Identity),"live child cannot be recovered");
                }finally{
                    if(!child.HasExited)child.Kill();
                    if(!child.WaitForExit(10000))throw new Exception("Child did not terminate");
                }
            }
            using(var recovered=coordinator.Prepare()){
                Check(recovered.Mode==StartupMode.Recovered&&recovered.Selected.Equals(b.Identity),"killed process recovered on next startup");
                recovered.ConfirmInitialized(b.Identity);
            }
            using(var tx=store.Open())Check(tx.ReadState().BlockedKeys.Contains(e.Identity.Key),"crashed candidate quarantined");
            // Damage an already accepted version in a separate store. A live
            // pin prevents recovery; after it is released the exact previous
            // accepted version is restored without retaining the bad one.
            var damageStore=Store(Path.Combine(root,"accepted-damage"));
            IDisposable activePin;
            string badPath;
            using(var tx=damageStore.Open()){
                tx.Initialize(a,true);tx.Stage(b,Channel.Alpha,true,false);
                tx.BeginTrial(b.Identity,Channel.Alpha,true,false,true,false);tx.Confirm(b.Identity);
                activePin=tx.Pin(b.Identity);badPath=tx.VerifiedLoader(b.Identity);
            }
            try{
                File.WriteAllBytes(badPath,new byte[]{1,2,3});
                bool conflict=false;
                try{using(var ignored=Coordinator(damageStore).Prepare()){}}
                catch(IOException){conflict=true;}
                Check(conflict,"live accepted pin prevents corruption recovery");
            }finally{activePin.Dispose();}
            using(var restored=Coordinator(damageStore).Prepare()){
                Check(restored.Mode==StartupMode.Recovered&&restored.Selected.Equals(a.Identity),"damaged active restores verified previous");
                restored.ConfirmInitialized(a.Identity);
            }
            using(var tx=damageStore.Open()){
                var s=tx.ReadState();
                Check(s.Active.Equals(a.Identity)&&s.Previous==null&&s.BlockedKeys.Contains(b.Identity.Key),"damaged active quarantined not retained for rollback");
                Reject(()=>tx.Stage(b,Channel.Alpha,true,false),"damaged active cannot automatically restage");
            }
            // Count even unknown and partial files; never remove them to satisfy quota.
            string usageRoot=Path.Combine(root,"usage");
            var usageStore=Store(usageRoot);
            using(var tx=usageStore.Open()){
                tx.Initialize(a,true);
                var initial=tx.MeasureStorage();
                Check(initial.Complete&&initial.WithinSoftLimit&&initial.MeasuredBytes>0,"initial complete storage measurement");
                string productRoot=Path.Combine(usageRoot,"WFAS_Tools","2024");
                string partial=Path.Combine(productRoot,"Versions","staging-abandoned");
                Directory.CreateDirectory(partial);
                string unknown=Path.Combine(partial,"unknown.bin");
                using(var f=File.Create(unknown))f.SetLength(CleanupPlan.SoftLimitBytes-initial.MeasuredBytes);
                var exact=tx.MeasureStorage();
                Check(exact.Complete&&exact.WithinSoftLimit&&exact.MeasuredBytes==CleanupPlan.SoftLimitBytes,"exact 50 MiB accepted");
                using(var f=File.OpenWrite(unknown))f.SetLength(f.Length+1);
                var excess=tx.MeasureStorage();
                Check(excess.Complete&&excess.OverSoftLimit&&!excess.WithinSoftLimit,"one byte over quota detected");
                tx.Cleanup();
                Check(File.Exists(unknown)&&tx.MeasureStorage().OverSoftLimit,"unknown partial file retained above quota");
                File.Delete(unknown);Directory.Delete(partial);
                Check(tx.MeasureStorage().WithinSoftLimit,"measurement returns below quota after removal");
            }
            // Explicit channel switch preserves accepted baseline until acknowledgement.
            var switchStore=Store(Path.Combine(root,"switch"));
            var stable=Package(1,2,Channel.Stable);var alpha=Package(2,2,Channel.Alpha);
            using(var tx=switchStore.Open()){
                tx.Initialize(stable,true);
                Reject(()=>tx.StageChannelSwitch(alpha,true,false),"channel switch requires explicit approval");
                tx.StageChannelSwitch(alpha,true,true);
                Check(tx.ReadState().PendingKind==UpdateKind.ChannelSwitch,"channel switch persisted");
                Reject(()=>tx.BeginTrial(alpha.Identity,Channel.Alpha,true,true,false,true),"channel switch cannot hot activate");
            }
            using(var unchanged=new BootstrapCoordinator(switchStore,Channel.Stable,stable.Identity.BootstrapHash,(id,p)=>true).Prepare())
                Check(unchanged.Selected.Equals(stable.Identity),"legacy startup never switches channel");
            using(var trial=new BootstrapCoordinator(switchStore,Channel.Stable,stable.Identity.BootstrapHash,(id,p)=>true,true).Prepare()){
                Check(trial.Selected.Equals(alpha.Identity)&&trial.Mode==StartupMode.Trial,"explicit alpha startup trial");
                trial.ConfirmInitialized(alpha.Identity);
            }
            using(var tx=switchStore.Open()){
                Check(tx.ReadState().Active.Equals(alpha.Identity)&&tx.ReadState().Previous.Equals(stable.Identity),"accepted alpha retains stable backup");
                tx.StageChannelSwitch(stable,true,true);
            }
            using(var trial=new BootstrapCoordinator(switchStore,Channel.Alpha,alpha.Identity.BootstrapHash,(id,p)=>true,true).Prepare()){
                Check(trial.Selected.Equals(stable.Identity),"explicit lower stable version allowed on restart");
                trial.ReportFailure();
            }
            using(var recovered=new BootstrapCoordinator(switchStore,Channel.Alpha,alpha.Identity.BootstrapHash,(id,p)=>true,true).Prepare())
                Check(recovered.Selected.Equals(alpha.Identity),"failed channel trial restores original accepted channel");
            Console.WriteLine("PASS "+count+" bootstrap startup/recovery assertions; actual child process crash, no Revit assembly load.");
        }finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
}
