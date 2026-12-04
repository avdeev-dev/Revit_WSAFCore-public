using System;
using System.IO;
using System.Linq;
using WFAS.Update;
static class StorageTests
{
    static int count;
    static void Check(bool value,string name){if(!value)throw new Exception(name);count++;Console.WriteLine("PASS "+name);}
    static void Reject(Action a,string name){try{a();}catch(InvalidDataException){Check(true,name);return;}catch(IOException){Check(true,name);return;}catch(InvalidOperationException){Check(true,name);return;}catch(ArgumentException){Check(true,name);return;}throw new Exception(name);}
    public static void Run()
    {
        string root=Path.Combine(Path.GetTempPath(),"wfas-update-store-"+Guid.NewGuid().ToString("N"));
        try{
            var l=PackageTests.L();
            VerifiedPackage Package(int version,int loader=2){
                var files=PackageTests.Files(l);files[l.CorePath]=PackageTests.D(version);files[l.LoaderPath]=PackageTests.D(loader);
                var z=PackageTests.Zip(files);var hashes=PackageTests.Hashes(files);
                var id=new ReleaseIdentity("WFAS_Tools",2024,new Version(2,0,version),Channel.Alpha,PackageVerifier.Sha256(z),
                    hashes[l.LoaderPath],hashes[l.CorePath],PackageVerifier.NonHotDigest(l,hashes),hashes[l.BootstrapPath],1);
                return PackageVerifier.Verify(z,id,l);
            }
            var a=Package(1);var b=Package(2);var c=Package(3,9);var d=Package(4,9);
            var store=new VersionStore(root,"WFAS_Tools",2024,l);
            var basePath=Path.Combine(root,"WFAS_Tools","2024");
            var versions=Path.Combine(basePath,"Versions");
            IDisposable oldPin;
            using(var t=store.Open()){
                Reject(()=>t.Initialize(a,false),"initial approval required");
                t.Initialize(a,true);
                Check(t.ReadState().Active.Equals(a.Identity),"initial state persisted");
                Reject(()=>store.Open().Dispose(),"exclusive transaction");
                oldPin=t.Pin(a.Identity);
                t.Stage(b,Channel.Alpha,true,true);
                Check(t.ReadState().Pending.Equals(b.Identity),"pending persisted");
                Check(t.Cleanup().Count==0,"protected staged versions");
                t.BeginTrial(b.Identity,Channel.Alpha,true,true,false,true);
                Check(t.ReadState().Active.Equals(a.Identity),"trial retains accepted baseline");
                t.Confirm(b.Identity);
            }
            using(var t=store.Open()){
                Check(t.ReadState().Active.Equals(b.Identity)&&t.ReadState().Previous.Equals(a.Identity),"state round trip across transactions");
                t.Stage(c,Channel.Alpha,true,true);
                Reject(()=>t.DeferHot(c.Identity),"non-hot package cannot be deferred again");
                Reject(()=>t.BeginTrial(c.Identity,Channel.Alpha,true,true,false,true),"loader update deferred");
                t.BeginTrial(c.Identity,Channel.Alpha,true,true,true,false);
                using(var pin=t.Pin(c.Identity)){
                    Reject(()=>t.RecoverInterruptedTrial(true),"running trial pin prevents recovery");
                }
                var recovered=t.RecoverInterruptedTrial(true);
                Check(recovered.Active.Equals(b.Identity)&&recovered.BlockedKeys.Contains(c.Identity.Key),"interrupted trial recorded");
                Reject(()=>t.Stage(c,Channel.Alpha,true,true),"failed release cannot restage");
                t.Stage(d,Channel.Alpha,true,true);
                t.BeginTrial(d.Identity,Channel.Alpha,true,true,true,false);t.Confirm(d.Identity);
                var unknown=Path.Combine(versions,"personal");Directory.CreateDirectory(unknown);File.WriteAllText(Path.Combine(unknown,"notes.txt"),"keep");
                var result=t.Cleanup();
                Check(result.Contains(c.Identity.Key)&&!result.Contains(a.Identity.Key),"cleanup deletes failed unused but preserves pinned version");
                Check(Directory.Exists(unknown)&&Directory.Exists(Path.Combine(versions,a.Identity.Key)),"unknown and pinned folders preserved");
                oldPin.Dispose();oldPin=null;
                Check(t.Cleanup().SequenceEqual(new[]{a.Identity.Key}),"cleanup removes obsolete unpinned version");
                Reject(()=>t.Rollback(b.Identity,true,false,true),"loader rollback at next start only");
                t.Rollback(b.Identity,true,true,false);
                Check(t.ReadState().Active.Equals(b.Identity),"rollback persisted");
                string file=t.VerifiedFile(b.Identity,l.CorePath);
                var correct=File.ReadAllBytes(file);File.WriteAllBytes(file,new byte[]{1,2,3});
                Reject(()=>t.Pin(b.Identity).Dispose(),"tampered stored core cannot pin");
                Reject(()=>t.Cleanup(),"tampered protected version blocks cleanup");
                File.WriteAllBytes(file,correct);
                Check(t.Cleanup().Count==0,"two accepted versions retained");
                var state=t.ReadState();
                Check(StateCodec.Encode(StateCodec.Decode(StateCodec.Encode(state))).SequenceEqual(StateCodec.Encode(state)),"canonical state roundtrip");
            }
            var stateFile=Path.Combine(basePath,"state.txt");
            var good=File.ReadAllBytes(stateFile);File.WriteAllText(stateFile,"damaged");
            using(var t=store.Open()){Reject(()=>t.ReadState(),"corrupted state fails closed");Reject(()=>t.Cleanup(),"corrupted state cannot delete versions");}
            File.WriteAllBytes(stateFile,good);
            using(var t=store.Open())Check(t.ReadState().Active.Equals(b.Identity),"restored valid state");
            Check(!Directory.GetFiles(basePath,"*.tmp").Any(),"no temporary state left after normal writes");
            Check(!Directory.GetFiles(basePath,"*.zip",SearchOption.AllDirectories).Any(),"no archive retained");
            Console.WriteLine("PASS "+count+" disk storage assertions; synthetic host, no Revit.");
        }finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
}
