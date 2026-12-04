using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace WFAS.Update
{
    // Layout comes from the installed product adapter, never from the ZIP.
    // Every allowed file, including dependencies and data, must be explicit.
    public sealed class PackageLayout
    {
        public const string ManifestPath="SHA256SUMS.txt";
        public string BootstrapPath { get; }
        public string LoaderPath { get; }
        public string CorePath { get; }
        public string AddinPath { get; }
        public IReadOnlyList<string> OtherPaths { get; }
        public IReadOnlyList<string> Files { get; }
        public PackageLayout(string bootstrap,string loader,string core,string addin,IEnumerable<string> otherPaths=null)
        {
            BootstrapPath=RequirePath(bootstrap,".dll");LoaderPath=RequirePath(loader,".dll");
            CorePath=RequirePath(core,".dll");AddinPath=RequirePath(addin,".addin");
            var other=(otherPaths??Enumerable.Empty<string>()).ToArray();
            foreach(var p in other)RequirePath(p,".dll",".json",".txt",".xml",".png",".ico");
            var all=new[]{bootstrap,loader,core,addin}.Concat(other).ToArray();
            if(all.Length>127||all.Contains(ManifestPath,StringComparer.OrdinalIgnoreCase)||
                all.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=all.Length||
                all.Any(a=>all.Any(b=>b.StartsWith(a+"/",StringComparison.OrdinalIgnoreCase))))
                throw new ArgumentException("Ambiguous package layout");
            OtherPaths=Array.AsReadOnly(other);Files=Array.AsReadOnly(all);
        }
        static string RequirePath(string path,params string[] extensions)
        {
            if(path==null||path.Length>200||!Regex.IsMatch(path,@"\A[A-Za-z0-9_-][A-Za-z0-9_.-]*(/[A-Za-z0-9_-][A-Za-z0-9_.-]*)*\z")||
                !extensions.Contains(Path.GetExtension(path),StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException("Unsafe or disallowed package path");
            foreach(var part in path.Split('/'))
                if(part.EndsWith(".",StringComparison.Ordinal)||part.Length>100||
                    Regex.IsMatch(part,@"\A(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])(\.|\z)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))
                    throw new ArgumentException("Unsafe Windows path component");
            // Reject double extensions like payload.exe.dll rather than allow
            // potentially confusing filenames; ordinary .Loader.dll is fine.
            if(Regex.IsMatch(path,@"\.(exe|bat|cmd|ps1|msi|vbs|js|scr|com)(\.|/|\z)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))
                throw new ArgumentException("Executable or script path");
            return path;
        }
        public IEnumerable<string> NonHotPaths()=>Files.Where(p=>p!=BootstrapPath&&p!=LoaderPath&&p!=CorePath);
    }

    public sealed class VerifiedPackage
    {
        readonly Dictionary<string,byte[]> files;
        public ReleaseIdentity Identity { get; }
        public IReadOnlyList<string> Paths { get; }
        internal VerifiedPackage(ReleaseIdentity identity,Dictionary<string,byte[]> validated)
        {
            Identity=identity;files=validated;
            Paths=Array.AsReadOnly(validated.Keys.OrderBy(p=>p,StringComparer.Ordinal).ToArray());
        }
        // Future storage adapter stages these exact private bytes; callers
        // cannot mutate the validated buffer via the returned array.
        public byte[] CopyFile(string path)
        {
            if(!files.TryGetValue(path,out var bytes))throw new ArgumentException("Unknown package file");
            return (byte[])bytes.Clone();
        }
    }

    public static class PackageVerifier
    {
        public const int MaxArchiveBytes=64*1024*1024;
        public const int MaxEntryBytes=64*1024*1024;
        public const long MaxExpandedBytes=128L*1024*1024;
        public const int MaxManifestBytes=64*1024;
        public static string Sha256(byte[] bytes)
        {
            if(bytes==null)throw new ArgumentNullException(nameof(bytes));
            using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
        }
        // Includes addin, dependencies and all non-core data: a difference is
        // a next-start update, never classified as core-only.
        public static string NonHotDigest(PackageLayout layout,IReadOnlyDictionary<string,string> hashes)
        {
            if(layout==null||hashes==null)throw new ArgumentNullException();
            var rows=layout.NonHotPaths().OrderBy(p=>p,StringComparer.Ordinal)
                .Select(p=>RequireHash(hashes[p])+"|"+p+"\n");
            return Sha256(Encoding.ASCII.GetBytes(string.Concat(rows)));
        }
        static string RequireHash(string hash)
        {
            if(hash==null||!Regex.IsMatch(hash,@"\A[0-9a-f]{64}\z"))throw new InvalidDataException("Noncanonical SHA256");
            return hash;
        }
        static byte[] ReadEntry(ZipArchiveEntry entry,int limit)
        {
            if(entry.Length<=0||entry.Length>limit)throw new InvalidDataException("ZIP entry size");
            var bytes=new byte[(int)entry.Length];
            using(var stream=entry.Open()){
                int pos=0;while(pos<bytes.Length){int n=stream.Read(bytes,pos,bytes.Length-pos);if(n==0)throw new EndOfStreamException();pos+=n;}
                if(stream.ReadByte()!=-1)throw new InvalidDataException("ZIP length mismatch");
            }
            return bytes;
        }
        // Validate exact downloaded bytes against an independently obtained
        // expected release descriptor. This is integrity/layout verification,
        // not proof of publisher identity, PE contract or Revit compatibility.
        public static VerifiedPackage Verify(byte[] downloaded,ReleaseIdentity expected,PackageLayout layout)
        {
            if(downloaded==null||expected==null||layout==null)throw new ArgumentNullException();
            if(downloaded.Length==0||downloaded.Length>MaxArchiveBytes)throw new InvalidDataException("ZIP size");
            var snapshot=(byte[])downloaded.Clone();
            if(Sha256(snapshot)!=expected.ArchiveHash)throw new InvalidDataException("ZIP SHA256");
            var data=new Dictionary<string,byte[]>(StringComparer.Ordinal);
            var allowed=new HashSet<string>(layout.Files.Concat(new[]{PackageLayout.ManifestPath}),StringComparer.Ordinal);
            using(var stream=new MemoryStream(snapshot,false))
            using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)){
                if(zip.Entries.Count!=allowed.Count)throw new InvalidDataException("ZIP file count");
                long total=0;
                foreach(var entry in zip.Entries){
                    string p=entry.FullName;
                    // The producer uses canonical slash-separated file entries,
                    // never directory placeholders or alternate path spellings.
                    if(!allowed.Contains(p)||data.ContainsKey(p))throw new InvalidDataException("Unexpected or duplicate ZIP entry");
                    int unixType=(entry.ExternalAttributes>>16)&0xF000;
                    if((unixType!=0&&unixType!=0x8000)||(entry.ExternalAttributes&0x410)!=0)
                        throw new InvalidDataException("Special ZIP entry");
                    total=checked(total+entry.Length);
                    if(total>MaxExpandedBytes)throw new InvalidDataException("ZIP expanded size");
                    data.Add(p,ReadEntry(entry,p==PackageLayout.ManifestPath?MaxManifestBytes:MaxEntryBytes));
                }
            }
            var manifest=data[PackageLayout.ManifestPath];
            if(manifest.Any(b=>b>127))throw new InvalidDataException("Manifest encoding");
            string text=Encoding.ASCII.GetString(manifest);
            if(!text.EndsWith("\n",StringComparison.Ordinal)||text.IndexOf('\r')>=0)
                throw new InvalidDataException("Manifest format");
            var hashes=new Dictionary<string,string>(StringComparer.Ordinal);
            string previous=null;
            foreach(var line in text.Substring(0,text.Length-1).Split('\n')){
                var fields=line.Split('|');
                if(fields.Length!=2||fields[1]==PackageLayout.ManifestPath||!data.ContainsKey(fields[1])||
                    (previous!=null&&StringComparer.Ordinal.Compare(previous,fields[1])>=0))
                    throw new InvalidDataException("Manifest path or order");
                string hash=RequireHash(fields[0]);
                if(Sha256(data[fields[1]])!=hash)throw new InvalidDataException("File SHA256");
                hashes.Add(fields[1],hash);previous=fields[1];
            }
            if(hashes.Count!=layout.Files.Count||layout.Files.Any(p=>!hashes.ContainsKey(p)))
                throw new InvalidDataException("Incomplete file manifest");
            if(hashes[layout.BootstrapPath]!=expected.BootstrapHash||hashes[layout.LoaderPath]!=expected.LoaderHash||
                hashes[layout.CorePath]!=expected.CoreHash||NonHotDigest(layout,hashes)!=expected.DependencyHash)
                throw new InvalidDataException("Release descriptor differs from verified package");
            foreach(var p in layout.Files.Where(x=>x.EndsWith(".dll",StringComparison.OrdinalIgnoreCase))){
                var b=data[p];if(b.Length<2||b[0]!=0x4d||b[1]!=0x5a)throw new InvalidDataException("DLL header");
            }
            data.Remove(PackageLayout.ManifestPath);
            return new VerifiedPackage(expected,data);
        }
    }
}
