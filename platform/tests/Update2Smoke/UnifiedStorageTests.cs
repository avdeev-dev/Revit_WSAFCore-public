using System;
using System.IO;
using System.Linq;
using WFAS.Update;
static class UnifiedStorageTests
{
    static int count;
    static void Check(bool value,string name){if(!value)throw new Exception(name);count++;Console.WriteLine("PASS "+name);}
    static void Reject(Action a,string name){try{a();}catch(InvalidDataException){Check(true,name);return;}catch(IOException){Check(true,name);return;}catch(InvalidOperationException){Check(true,name);return;}catch(ArgumentException){Check(true,name);return;}throw new Exception(name);}
    public static void Run()
    {
        string root=Path.Combine(Path.GetTempPath(),"wfas-update-store-"+Guid.NewGuid().ToString("N"));
        try{
            var l=PackageTests.L();
            UnifiedVerifiedPackage Package(int version,int loader=2){
                var files=PackageTests.Files(l);files[l.CorePath]=PackageTests.D(version);files[l.LoaderPath]=PackageTests.D(loader);
                var z=PackageTests.Zip(files);var hashes=PackageTests.Hashes(files);
                var id=new UnifiedReleaseDescriptor("WFAS_Tools",2024,new Version(5,0,version),new string('a',40),PackageVerifier.Sha256(z),
                    hashes[l.LoaderPath],hashes[l.CorePath],PackageVerifier.NonHotDigest(l,hashes),hashes[l.BootstrapPath],1);
                return id.Verify(z,l);
            }
            var a=Package(1);var b=Package(2);var c=Package(3,9);var d=Package(4,9);
            var store=new UnifiedVersionStore(root,"WFAS_Tools",2024,l);
            var basePath=Path.Combine(root,"Update3","WFAS_Tools","2024");
            var versions=Path.Combine(basePath,"Versions");
            IDisposable oldPin;
            using(var t=store.Open()){
                Reject(()=>t.Initialize(a,false),"initial approval required");
                t.Initialize(a,true);
                Check(t.ReadState().Active.Equals(a.Descriptor),"initial state persisted");
                Reject(()=>store.Open().Dispose(),"exclusive transaction");
                oldPin=t.Pin(a.Descriptor);
                t.Stage(b,true,true);
                Check(t.ReadState().Pending.Equals(b.Descriptor),"pending persisted");
                Check(t.Cleanup().Count==0,"protected staged versions");
                t.BeginTrial(b.Descriptor,true,true,false,true);
                Check(t.ReadState().Active.Equals(a.Descriptor),"trial retains accepted baseline");
                t.Confirm(b.Descriptor);
            }
            using(var t=store.Open()){
                Check(t.ReadState().Active.Equals(b.Descriptor)&&t.ReadState().Previous.Equals(a.Descriptor),"state round trip across transactions");
                t.Stage(c,true,true);
                Reject(()=>t.DeferHot(c.Descriptor),"non-hot package cannot be deferred again");
                Reject(()=>t.BeginTrial(c.Descriptor,true,true,false,true),"loader update deferred");
                t.BeginTrial(c.Descriptor,true,true,true,false);
                using(var pin=t.Pin(c.Descriptor)){
                    Reject(()=>t.RecoverInterruptedTrial(true),"running trial pin prevents recovery");
                }
                var recovered=t.RecoverInterruptedTrial(true);
                Check(recovered.Active.Equals(b.Descriptor)&&recovered.BlockedKeys.Contains(c.Descriptor.Key),"interrupted trial recorded");
                Reject(()=>t.Stage(c,true,true),"failed release cannot restage");
                t.Stage(d,true,true);
                t.BeginTrial(d.Descriptor,true,true,true,false);t.Confirm(d.Descriptor);
                var unknown=Path.Combine(versions,"personal");Directory.CreateDirectory(unknown);File.WriteAllText(Path.Combine(unknown,"notes.txt"),"keep");
                var result=t.Cleanup();
                Check(result.Contains(c.Descriptor.Key)&&!result.Contains(a.Descriptor.Key),"cleanup deletes failed unused but preserves pinned version");
                Check(Directory.Exists(unknown)&&Directory.Exists(Path.Combine(versions,a.Descriptor.Key)),"unknown and pinned folders preserved");
                oldPin.Dispose();oldPin=null;
                Check(t.Cleanup().SequenceEqual(new[]{a.Descriptor.Key}),"cleanup removes obsolete unpinned version");
                Reject(()=>t.Rollback(b.Descriptor,true,false,true),"loader rollback at next start only");
                t.Rollback(b.Descriptor,true,true,false);
                Check(t.ReadState().Active.Equals(b.Descriptor),"rollback persisted");
                string file=t.VerifiedFile(b.Descriptor,l.CorePath);
                var correct=File.ReadAllBytes(file);File.WriteAllBytes(file,new byte[]{1,2,3});
                Reject(()=>t.Pin(b.Descriptor).Dispose(),"tampered stored core cannot pin");
                Reject(()=>t.Cleanup(),"tampered protected version blocks cleanup");
                File.WriteAllBytes(file,correct);
                Check(t.Cleanup().Count==0,"two accepted versions retained");
                var state=t.ReadState();
                Check(UnifiedStateCodec.Encode(UnifiedStateCodec.Decode(UnifiedStateCodec.Encode(state))).SequenceEqual(UnifiedStateCodec.Encode(state)),"canonical state roundtrip");
            }
            var stateFile=Path.Combine(basePath,"state.txt");
            var cleanState=File.ReadAllBytes(stateFile);
            Check(!System.Text.Encoding.ASCII.GetString(cleanState).Contains("Alpha")&&!System.Text.Encoding.ASCII.GetString(cleanState).Contains("Stable"),"channel-free stored state");
            Reject(()=>StateCodec.Decode(cleanState),"legacy reader rejects new state");
            Reject(()=>UnifiedStateCodec.Decode(StateCodec.Encode(new VersionState(b.Descriptor.VerificationIdentity))),"new reader rejects old state");
            using(var t=store.Open()){
                var changed=new UnifiedReleaseDescriptor(b.Descriptor.Product,b.Descriptor.RevitYear,b.Descriptor.Version,new string('b',40),
                    b.Descriptor.ArchiveHash,b.Descriptor.LoaderHash,b.Descriptor.CoreHash,b.Descriptor.DependencyHash,b.Descriptor.BootstrapHash,b.Descriptor.Contract);
                Check(!changed.Equals(b.Descriptor),"stored descriptor equality includes commit");
                Reject(()=>t.Pin(changed).Dispose(),"different commit cannot pin same bytes");
            }
            Check(!Directory.Exists(Path.Combine(root,"WFAS_Tools")),"isolated Update3 root");
            var good=File.ReadAllBytes(stateFile);File.WriteAllText(stateFile,"damaged");
            using(var t=store.Open()){Reject(()=>t.ReadState(),"corrupted state fails closed");Reject(()=>t.Cleanup(),"corrupted state cannot delete versions");}
            File.WriteAllBytes(stateFile,good);
            using(var t=store.Open())Check(t.ReadState().Active.Equals(b.Descriptor),"restored valid state");
            Check(!Directory.GetFiles(basePath,"*.tmp").Any(),"no temporary state left after normal writes");
            Check(!Directory.GetFiles(basePath,"*.zip",SearchOption.AllDirectories).Any(),"no archive retained");
            Console.WriteLine("PASS "+count+" unified disk storage assertions; synthetic host, no Revit.");
        }finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
}
