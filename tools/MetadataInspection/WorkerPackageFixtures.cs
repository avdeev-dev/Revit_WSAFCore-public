using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using WFAS.HotUpdate;

internal static class WorkerPackageFixtures
{
    static int checks;
    static void Check(bool value){if(!value)throw new InvalidOperationException("Worker package fixture.");checks++;}
    static void Reject(Action action)
    {
        try{action();}catch(InvalidDataException){checks++;return;}
        throw new InvalidOperationException("Invalid worker closure accepted.");
    }
    static string[] Inspect(string product,string year,IDictionary<string,string> pins,params (string Name,byte[] Bytes)[] rows)
    {
        using var buffer=new MemoryStream();
        using(var z=new ZipArchive(buffer,ZipArchiveMode.Create,true))
            foreach(var row in rows){using var stream=z.CreateEntry(row.Name).Open();stream.Write(row.Bytes);}
        buffer.Position=0;
        using var zip=new ZipArchive(buffer,ZipArchiveMode.Read);
        return MetadataWorkerPackage.VerifyArchive(zip,product,year,pins);
    }
    internal static void Run()
    {
        checks=0;
        string exe=MetadataWorkerPackage.Exe,config=exe+".config";
        byte[] a={1,2},b={3,4},c={5};
        var pins=new Dictionary<string,string>{{exe,MetadataWorkerClient.Hash(a)},{config,MetadataWorkerClient.Hash(b)}};
        var empty=new Dictionary<string,string>();
        string p=MetadataWorkerPackage.Prefix("PBCord")+"/";
        var good=new[]{(p+exe,a),(p+config,b)};
        Check(Inspect("PBCord","2024",pins,good).Length==2);
        Check(Inspect("PBCord","2024",pins,(p,Array.Empty<byte>()),good[0],good[1]).Length==2);
        Check(Inspect("PBCord","2024",empty,("PBCord/PBCord.dll",a)).Length==0);
        Reject(()=>Inspect("PBCord","2024",empty,good));
        Reject(()=>Inspect("PBCord","2025",pins,good));
        Reject(()=>Inspect("WFAS_Calculations","2024",pins));
        Reject(()=>Inspect("PBCord","2024",pins,good[0]));
        Reject(()=>Inspect("PBCord","2024",pins,good[0],(p+config,c)));
        Reject(()=>Inspect("PBCord","2024",pins,good[0],good[1],(p+"extra.dll",c)));
        Reject(()=>Inspect("PBCord","2024",pins,good[0],good[1],good[0]));
        Reject(()=>Inspect("PBCord","2024",pins,(p+exe.ToLowerInvariant(),a),good[1]));
        Reject(()=>Inspect("PBCord","2024",empty,(p,Array.Empty<byte>())));
        Reject(()=>Inspect("PBCord","2024",pins,good[0],good[1],(p,Array.Empty<byte>()),(p,Array.Empty<byte>())));
        Reject(()=>Inspect("PBCord","2024",pins,Enumerable.Range(0,81).Select(i=>("x"+i,a)).ToArray()));
        string root=Path.Combine(Path.GetTempPath(),"wfas-deployment-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Check(MetadataWorkerPackage.VerifyDirectory(root,"PBCord","2024",empty).Length==0);
            string dir=Path.Combine(root,"PBCord","MetadataWorker");Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir,exe),a);
            File.WriteAllBytes(Path.Combine(dir,config),b);
            Check(MetadataWorkerPackage.VerifyDirectory(root,"PBCord","2024",pins).Length==2);
            Reject(()=>MetadataWorkerPackage.VerifyDirectory(root,"PBCord","2024",empty));
            File.WriteAllBytes(Path.Combine(dir,config),c);
            Reject(()=>MetadataWorkerPackage.VerifyDirectory(root,"PBCord","2024",pins));
            File.WriteAllBytes(Path.Combine(dir,config),b);
            File.WriteAllBytes(Path.Combine(dir,"extra.dll"),c);
            Reject(()=>MetadataWorkerPackage.VerifyDirectory(root,"PBCord","2024",pins));
            File.Delete(Path.Combine(dir,"extra.dll"));
            File.Delete(Path.Combine(dir,config));
            Reject(()=>MetadataWorkerPackage.VerifyDirectory(root,"PBCord","2024",pins));
            MetadataWorkerPackage.RemoveEmpty(root,"PBCord");Check(Directory.Exists(dir));
            File.Delete(Path.Combine(dir,exe));MetadataWorkerPackage.RemoveEmpty(root,"PBCord");Check(!Directory.Exists(dir));
        }
        finally{Directory.Delete(root,true);}
        Console.WriteLine("Worker package fixtures: "+checks);
    }
}
