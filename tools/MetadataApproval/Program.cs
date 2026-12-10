using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using WFAS.HotUpdate;

internal static class Program
{
    const long MaxPackage = 100L * 1024 * 1024;
    static void Require(bool value, string message) { if (!value) throw new InvalidDataException(message); }
    static void Ordinary(string path)
    {
        for (string p=Path.GetFullPath(path); !string.IsNullOrEmpty(p); p=Path.GetDirectoryName(p))
            if (File.Exists(p)||Directory.Exists(p))
                Require((File.GetAttributes(p)&FileAttributes.ReparsePoint)==0,"Reparse point is not allowed.");
    }
    static byte[] ReadDll(string path)
    {
        Ordinary(path);
        using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
        {
            Require(stream.Length>0&&stream.Length<=SimpleUpdateApproval.MaxDll,"DLL size.");
            var bytes=new byte[(int)stream.Length];int offset=0;
            while(offset<bytes.Length){int n=stream.Read(bytes,offset,bytes.Length-offset);Require(n>0,"Incomplete DLL.");offset+=n;}
            Require(stream.ReadByte()==-1,"DLL changed during read.");return bytes;
        }
    }
    static string HashPackage(string path)
    {
        Ordinary(path);
        using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
        using(var sha=SHA256.Create())
        {
            Require(stream.Length>0&&stream.Length<=MaxPackage,"Package size.");
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
        }
    }
    static void RequirePackageCore(string zipPath,string product,byte[] candidate)
    {
        string expected=product=="WFAS_Tools"?"WFAS_Tools/VKiPT.Utilities.Core.dll":product=="PBCord"?"PBCord/PBCord.dll":product=="WFAS_Calculations"?"WFAS_Calculations/WFAS.Calculations.Core.dll":"";
        using(var zip=ZipFile.OpenRead(zipPath))
        {
            var entries=zip.Entries.Where(x=>string.Equals(x.FullName.Replace('\\','/'),expected,StringComparison.Ordinal)).ToArray();
            Require(entries.Length==1&&entries[0].Length>0&&entries[0].Length<=SimpleUpdateApproval.MaxDll,"Package core entry.");
            using(var input=entries[0].Open())
            using(var memory=new MemoryStream())
            {
                input.CopyTo(memory);
                Require(memory.Length==entries[0].Length&&memory.ToArray().SequenceEqual(candidate),
                    "Package core differs from approved candidate.");
            }
        }
    }
    static int Main(string[] args)
    {
        try
        {
            if(args.Length==1&&args[0]=="--version")
            {
                Console.WriteLine("WFAS MetadataApproval 1");
                return 0;
            }
            Require(args.Length==10&&args[0]=="--approve",
                "Usage: --approve product year channel requestId upgrade package.zip loader.dll active.dll candidate.dll");
            string product=args[1],year=args[2],channel=args[3],id=args[4],operation=args[5];
            string packagePath=args[6],loaderPath=args[7],activePath=args[8],candidatePath=args[9];
            string root=Environment.GetEnvironmentVariable("WFAS_SIMPLE_APPROVAL_ROOT");
            Require(!string.IsNullOrWhiteSpace(root),"Missing local approval root.");
            Require(operation=="upgrade","Only verified upgrade approvals are enabled; rollback needs trusted history.");
            Require((product=="WFAS_Tools"&&(channel=="Alpha"||channel=="Stable"))||
                (product=="PBCord"&&channel=="main"),"Product/channel mismatch.");
            string packageHash=HashPackage(packagePath);
            byte[] loader=ReadDll(loaderPath),active=ReadDll(activePath),candidate=ReadDll(candidatePath);
            RequirePackageCore(packagePath,product,candidate);
            string job=Path.Combine(Path.GetFullPath(root),id);Ordinary(job);
            Require(Directory.Exists(job),"Missing local request folder.");
            var approval=SimpleUpdatePreflight.Check(product,year,channel,id,packageHash,operation,loader,active,candidate);
            string baselinePath=Path.Combine(job,"baseline.dll");
            using(var output=new FileStream(baselinePath,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                output.Write(active,0,active.Length);
                output.Flush(true);
            }
            SimpleApprovalStore.Write(root,approval);
            Console.WriteLine("PASS: external PEReader approval created for exact package and DLL bytes.");
            return 0;
        }
        catch(Exception ex){Console.Error.WriteLine("FAIL: "+ex.GetType().Name+": "+ex.Message);return 1;}
    }
}