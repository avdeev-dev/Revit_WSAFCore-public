using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using WFAS.HotUpdate;

internal static class ClientFixtures
{
    static void Require(bool ok){if(!ok)throw new InvalidOperationException("Worker client fixture.");}
    static void Reject(Action action)
    {
        try{action();}catch(InvalidDataException){return;}
        throw new InvalidOperationException("Worker client accepted bad evidence.");
    }
    internal static void Run()
    {
        byte[] loader={1,2,3}, baseline={4}, candidate={5,6};
        string l=MetadataWorkerClient.Hash(loader),b=MetadataWorkerClient.Hash(baseline),c=MetadataWorkerClient.Hash(candidate);
        byte[] Line(string value)=>Encoding.ASCII.GetBytes(value);
        string good="WFASPE1 OK "+l+" "+b+" "+c+" 4.5.13.0\r\n";
        var result=MetadataWorkerClient.ParseResponse(Line(good),Array.Empty<byte>(),0,l,b,c);
        Require(result.Version==new Version(4,5,13,0)&&result.MatchesCandidate(candidate));
        Require(!result.MatchesCandidate(new byte[]{5,7}));
        Reject(()=>MetadataWorkerClient.ParseResponse(Line(good),Array.Empty<byte>(),1,l,b,c));
        Reject(()=>MetadataWorkerClient.ParseResponse(Line(good),Line("warning"),0,l,b,c));
        Reject(()=>MetadataWorkerClient.ParseResponse(Line(good+"extra\n"),Array.Empty<byte>(),0,l,b,c));
        Reject(()=>MetadataWorkerClient.ParseResponse(Line(good.Replace(c,new string('A',64))),Array.Empty<byte>(),0,l,b,c));
        Reject(()=>MetadataWorkerClient.ParseResponse(Line(good.Replace(b,"-")),Array.Empty<byte>(),0,l,b,c));
        Reject(()=>MetadataWorkerClient.ParseResponse(Line(good.Replace("4.5.13.0","04.5.13.0")),Array.Empty<byte>(),0,l,b,c));
        Reject(()=>MetadataWorkerClient.ParseResponse(new byte[513],Array.Empty<byte>(),0,l,b,c));
        using(var stream=new MemoryStream())
        {
            MetadataWorkerClient.WriteRequest(stream,1,1,loader,baseline,candidate);
            stream.Position=0;
            using(var reader=new BinaryReader(stream))
            {
                Require(Encoding.ASCII.GetString(reader.ReadBytes(8))=="WFASPE1\n"&&reader.ReadByte()==1&&reader.ReadByte()==1);
                foreach(var frame in new[]{loader,baseline,candidate})
                    Require(reader.ReadInt32()==frame.Length&&reader.ReadBytes(frame.Length).SequenceEqual(frame));
                Require(stream.ReadByte()==-1);
            }
        }
        using(var stream=new MemoryStream())
        {
            Reject(()=>MetadataWorkerClient.WriteRequest(stream,1,0,loader,baseline,candidate));
            Reject(()=>MetadataWorkerClient.WriteRequest(stream,1,1,loader,Array.Empty<byte>(),candidate));
            Reject(()=>MetadataWorkerClient.WriteRequest(stream,3,1,loader,baseline,candidate));
            Require(stream.Length==0);
        }
        string root=Path.Combine(Path.GetTempPath(),"wfas-worker-fixture-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            string exe=MetadataWorkerClient.Executable,config=exe+".config";
            File.WriteAllBytes(Path.Combine(root,exe),loader);
            File.WriteAllBytes(Path.Combine(root,config),baseline);
            var pins=new Dictionary<string,string>{{exe,l},{config,b}};
            using(MetadataWorkerClient.OpenClosure(root,pins))Require(true);
            Reject(()=>MetadataWorkerClient.OpenClosure(root,new Dictionary<string,string>()));
            File.WriteAllBytes(Path.Combine(root,"extra.dll"),candidate);
            Reject(()=>MetadataWorkerClient.OpenClosure(root,pins));
            File.Delete(Path.Combine(root,"extra.dll"));
            File.WriteAllBytes(Path.Combine(root,config),candidate);
            Reject(()=>MetadataWorkerClient.OpenClosure(root,pins));
            File.WriteAllBytes(Path.Combine(root,config),baseline);
            pins.Add("../escape.dll",c);
            Reject(()=>MetadataWorkerClient.OpenClosure(root,pins));
            pins.Remove("../escape.dll");
            File.Delete(Path.Combine(root,config));
            Reject(()=>MetadataWorkerClient.OpenClosure(root,pins));
            File.WriteAllBytes(Path.Combine(root,config),baseline);
            pins[config]="invalid";
            Reject(()=>MetadataWorkerClient.OpenClosure(root,pins));
            pins[config]=b;
            pins.Add("CON.dll",c);
            Reject(()=>MetadataWorkerClient.OpenClosure(root,pins));
        }
        finally{Directory.Delete(root,true);}
    }
}
