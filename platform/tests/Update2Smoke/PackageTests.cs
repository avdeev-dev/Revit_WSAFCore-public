using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using WFAS.Update;
static class PackageTests
{
    static int count;
    static void Check(bool yes,string name){if(!yes)throw new Exception(name);count++;Console.WriteLine("PASS "+name);}
    static void Reject(Action a,string name){try{a();}catch(InvalidDataException){Check(true,name);return;}catch(ArgumentException){Check(true,name);return;}throw new Exception(name);}
    internal static byte[] D(int x)=>new byte[]{0x4d,0x5a,(byte)x};
    static string H(byte[] b)=>PackageVerifier.Sha256(b);
    internal static PackageLayout L()=>new PackageLayout("bootstrap/Tools.Bootstrap.dll","version/Tools.Loader.dll","version/Tools.Core.dll","Tools.addin",new[]{"version/Dependency.dll"});
    internal static Dictionary<string,byte[]> Files(PackageLayout l)=>new Dictionary<string,byte[]>{
        {l.BootstrapPath,D(1)},{l.LoaderPath,D(2)},{l.CorePath,D(3)},{l.AddinPath,Encoding.ASCII.GetBytes("<RevitAddIns/>")},{"version/Dependency.dll",D(4)}};
    internal static Dictionary<string,string> Hashes(Dictionary<string,byte[]> f)=>f.ToDictionary(x=>x.Key,x=>H(x.Value),StringComparer.Ordinal);
    internal static byte[] Zip(Dictionary<string,byte[]> f,string extra=null,string missing=null,string manifestOverride=null,bool symlink=false,bool duplicate=false)
    {
        using(var ms=new MemoryStream()){
            using(var zip=new ZipArchive(ms,ZipArchiveMode.Create,true)){
                void Add(string name,byte[] data){var e=zip.CreateEntry(name);using(var s=e.Open())s.Write(data,0,data.Length);}
                foreach(var p in f.Where(x=>x.Key!=missing))Add(p.Key,p.Value);
                if(extra!=null)Add(extra,new byte[]{1});
                if(duplicate)Add("version/Tools.Core.dll",D(3));
                string manifest=manifestOverride??string.Concat(Hashes(f).OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>x.Value+"|"+x.Key+"\n"));
                Add(PackageLayout.ManifestPath,Encoding.ASCII.GetBytes(manifest));
            }
            var result=ms.ToArray();
            if(symlink){
                // Modify only the external-attributes field of the first
                // central-directory entry; do not rely on newer ZipArchive APIs.
                int p=BitConverter.ToInt32(result,result.Length-22+16);
                result[p+38]=0;result[p+39]=0;result[p+40]=0;result[p+41]=0xA0;
            }
            return result;
        }
    }
    static ReleaseIdentity Id(byte[] z,PackageLayout l,Dictionary<string,byte[]> f,string loaderHash=null)
    {
        var hashes=Hashes(f);
        return new ReleaseIdentity("WFAS_Tools",2024,new Version(2,0,0),Channel.Alpha,H(z),loaderHash??hashes[l.LoaderPath],hashes[l.CorePath],
            PackageVerifier.NonHotDigest(l,hashes),hashes[l.BootstrapPath],1);
    }
    public static int Run()
    {
        var l=L();var f=Files(l);var zip=Zip(f);var id=Id(zip,l,f);
        var p=PackageVerifier.Verify(zip,id,l);
        Check(p.Paths.Count==5&&p.Identity.Equals(id),"package exact layout");
        var copy=p.CopyFile(l.CorePath);copy[0]=0;
        Check(p.CopyFile(l.CorePath)[0]==0x4d,"verified bytes immutable to caller");
        void Bad(byte[] z,string n){Reject(()=>PackageVerifier.Verify(z,Id(z,l,f),l),n);}
        Bad(Zip(f,extra:"extra.exe"),"extra exe denied");
        Bad(Zip(f,extra:"../evil.dll"),"traversal denied");
        Bad(Zip(f,extra:"version/tools.core.dll",missing:l.CorePath),"case alias denied");
        Bad(Zip(f,missing:l.CorePath),"missing file denied");
        Bad(Zip(f,duplicate:true),"duplicate file denied");
        Bad(Zip(f,symlink:true),"symlink denied");
        Bad(Zip(f,manifestOverride:new string('a',64)+"|"+l.CorePath+"\n"),"bad inner hash denied");
        var wrong=Zip(f,manifestOverride:string.Concat(Hashes(f).OrderByDescending(x=>x.Key,StringComparer.Ordinal).Select(x=>x.Value+"|"+x.Key+"\n")));
        Bad(wrong,"noncanonical manifest order");
        Reject(()=>PackageVerifier.Verify(zip,Id(zip,l,f,new string('0',64)),l),"descriptor loader hash mismatch");
        var corrupt=(byte[])zip.Clone();corrupt[0]^=1;
        Reject(()=>PackageVerifier.Verify(corrupt,id,l),"outer digest mismatch");
        Reject(()=>new PackageLayout("bootstrap/B.dll","version/L.dll","version/C.dll","X.addin",new[]{"version/CON.dll"}),"Windows reserved path");
        Reject(()=>new PackageLayout("bootstrap/B.dll","version/L.dll","version/C.dll","X.addin",new[]{"version/tool.exe.dll"}),"executable alias denied");
        Reject(()=>new PackageLayout("bootstrap/B.dll","version/L.dll","version/C.dll","X.addin",new[]{"version/c.dll"}),"case-insensitive layout duplicates");
        f["version/Dependency.dll"]=D(9);
        Check(PackageVerifier.NonHotDigest(l,Hashes(f))!=id.DependencyHash,"dependency change forces different digest");
        Console.WriteLine("PASS "+count+" archive integrity assertions; synthetic DLL bytes, no PE/Revit test.");
        return count;
    }
}
