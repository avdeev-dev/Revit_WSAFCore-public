using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Text;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Security.Cryptography;

internal static class Program
{
    static object Require(Type gateType,object gate,string product,string loader,byte[] baseline,byte[] candidate,byte mode)
    {
        var method=gateType.GetMethod("Require",BindingFlags.Instance|BindingFlags.NonPublic);
        if(method==null)throw new InvalidOperationException("Missing gate.");
        var deadline=DateTime.UtcNow.AddSeconds(40);
        while(DateTime.UtcNow<deadline)
        {
            try{return method.Invoke(gate,new object[]{product,loader,baseline,candidate,mode});}
            catch(TargetInvocationException ex)
            {
                if(ex.InnerException==null||ex.InnerException.GetType().Name!="MetadataWorkerPendingException")
                    throw ex.InnerException??ex;
            }
            Thread.Sleep(100);
        }
        throw new TimeoutException("Gate test deadline.");
    }
    static void Reject(Action action,string name)
    {
        try {action();}
        catch(InvalidDataException){Console.WriteLine("PASS: "+name);return;}
        catch(BadImageFormatException) when(name=="malformed candidate"){Console.WriteLine("PASS: "+name);return;}
        throw new Exception("FAIL: "+name);
    }

    // Mutate only a serialized string, keeping the image size and layout intact.
    // Independently read the resulting metadata before asking the gate to reject it.
    static byte[] ReplaceOne(byte[] source,byte[] pattern,int offset,byte replacement)
    {
        var copy=(byte[])source.Clone();
        int found=-1;
        for(int i=0;i<=copy.Length-pattern.Length;i++)
        {
            if(copy[i]!=pattern[0])continue;
            int j=1;
            while(j<pattern.Length&&copy[i+j]==pattern[j])j++;
            if(j!=pattern.Length)continue;
            if(found>=0)throw new Exception("Ambiguous mutation fixture");
            found=i;
        }
        if(found<0)throw new Exception("Missing mutation fixture");
        copy[found+offset]=replacement;
        return copy;
    }
    static object ReadEvidence(Assembly loader,byte[] bytes)
    {
        var reader=loader.GetType("WFAS.HotUpdate.LiteMetadata2024",true);
        return reader.GetMethod("Read",BindingFlags.Public|BindingFlags.Static)
            .Invoke(null,new object[]{bytes});
    }
    static T Field<T>(object evidence,string name)
    {
        return (T)evidence.GetType().GetField(name).GetValue(evidence);
    }
    static void CheckMutations(Assembly assembly,Type gateType,object gate,string product,string loader,byte[] core,string worker,byte[] loaderBytes)
    {
        var original=ReadEvidence(assembly,core);
        if(Field<string>(original,"Year")!="2024")throw new Exception("Unexpected fixture year");
        // ECMA-335 SerString: 12-byte key, 4-byte value, then the year.
        var yearPattern=new byte[]{12}.Concat(Encoding.ASCII.GetBytes("RevitVersion"))
            .Concat(new byte[]{4}).Concat(Encoding.ASCII.GetBytes("2024")).ToArray();
        var wrongYear=ReplaceOne(core,yearPattern,yearPattern.Length-1,(byte)'5');
        var yearEvidence=ReadEvidence(assembly,wrongYear);
        if(Field<string>(yearEvidence,"Year")!="2025" ||
            Field<string>(yearEvidence,"Digest")==Field<string>(original,"Digest"))
            throw new Exception("Year mutation not verified");
        Reject(()=>Require(gateType,gate,product,loader,core,wrongYear,2),"valid DLL with incompatible Revit year");
        CompareLegacy(worker,product,loaderBytes,core,wrongYear,2,null,"incompatible year");
        // The assembly reference name is a NUL-terminated #Strings entry.
        var referencePattern=Encoding.ASCII.GetBytes("RevitAPI\0");
        var changedRef=ReplaceOne(core,referencePattern,7,(byte)'X');
        var refEvidence=ReadEvidence(assembly,changedRef);
        var before=Field<string[]>(original,"References");
        var after=Field<string[]>(refEvidence,"References");
        if(!before.Any(x=>x.StartsWith("RevitAPI,",StringComparison.Ordinal)) ||
            !after.Any(x=>x.StartsWith("RevitAPX,",StringComparison.Ordinal)) ||
            before.Length!=after.Length ||
            !before.Select(x=>x.StartsWith("RevitAPI,",StringComparison.Ordinal)
                ?"RevitAPX"+x.Substring(8):x).OrderBy(x=>x,StringComparer.Ordinal)
                .SequenceEqual(after,StringComparer.Ordinal) ||
            Field<string>(refEvidence,"Year")!="2024" ||
            Field<string>(refEvidence,"Digest")==Field<string>(original,"Digest"))
            throw new Exception("Dependency mutation not verified");
        Reject(()=>Require(gateType,gate,product,loader,core,changedRef,2),"valid DLL with changed dependency");
        CompareLegacy(worker,product,loaderBytes,core,changedRef,2,null,"changed dependency");
        var result=Require(gateType,gate,product,loader,core,core,2);
        if(result==null)throw new Exception("Gate did not recover after metadata rejection");
        Console.WriteLine("PASS: recovery after incompatible metadata");
    }


    // Test-only oracle: execute the unmodified legacy worker built from its locked
    // dependencies. It is never added to the candidate loader or installation.
    static string Sha(byte[] bytes)
    {
        using(var sha=SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
    }
    static void CompareLegacy(string worker,string product,byte[] loader,byte[] baseline,
        byte[] candidate,byte mode,object liteResult,string name)
    {
        var start=new ProcessStartInfo(Path.GetFullPath(worker)){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,
            RedirectStandardOutput=true,RedirectStandardError=true};
        using(var p=Process.Start(start))
        {
            var stdout=p.StandardOutput.ReadToEndAsync();
            var stderr=p.StandardError.ReadToEndAsync();
            var write=Task.Run(()=>{
                using(var w=new BinaryWriter(p.StandardInput.BaseStream,Encoding.ASCII,false))
                {
                    w.Write(Encoding.ASCII.GetBytes("WFASPE1\n"));
                    w.Write((byte)(product=="WFAS_Tools"?1:2));w.Write(mode);
                    foreach(var bytes in new[]{loader,baseline,candidate})
                    {w.Write(bytes.Length);w.Write(bytes);}
                    w.Flush();
                }
            });
            if(!p.WaitForExit(30000))
            {
                p.Kill();
                throw new TimeoutException("Legacy oracle timeout: "+name);
            }
            if(!Task.WaitAll(new Task[]{write,stdout,stderr},5000))
                throw new TimeoutException("Legacy oracle stream timeout: "+name);
            string output=stdout.Result.TrimEnd('\r','\n'),error=stderr.Result.TrimEnd('\r','\n');
            if(liteResult==null)
            {
                if(p.ExitCode!=1||output!=""||error!="WFASPE1 REJECT")
                    throw new Exception("Legacy rejection mismatch: "+name);
            }
            else
            {
                var type=liteResult.GetType();
                object Get(string key)=>type.GetField(key,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(liteResult);
                var baselineHash=baseline.Length==0?"-":Sha(baseline);
                var expected="WFASPE1 OK "+Sha(loader)+" "+baselineHash+" "+Sha(candidate)+" "+((Version)Get("Version")).ToString(4);
                if(p.ExitCode!=0||error!=""||output!=expected||
                    (string)Get("LoaderHash")!=Sha(loader)||(string)Get("BaselineHash")!=baselineHash||
                    (string)Get("CandidateHash")!=Sha(candidate))
                    throw new Exception("Legacy positive evidence mismatch: "+name);
            }
            Console.WriteLine("PASS: PEReader/Lite decision and evidence: "+name);
        }
    }

    static int Main(string[] args)
    {
        try
        {
            if(args.Length!=4)throw new ArgumentException("loader core product legacy-worker");
            string loader=Path.GetFullPath(args[0]),product=args[2];
            var core=File.ReadAllBytes(args[1]);
            string worker=Path.GetFullPath(args[3]);
            var loaderBytes=File.ReadAllBytes(loader);
            var a=Assembly.LoadFrom(loader);
            var t=a.GetType("WFAS.HotUpdate.MetadataWorkerLoaderGate",true);
            var gate=Activator.CreateInstance(t,true);
            var result=Require(t,gate,product,loader,core,core,2);
            if(result==null)throw new Exception("Missing evidence");
            Console.WriteLine("PASS: actual loader-hosted compatibility gate");
            CompareLegacy(worker,product,loaderBytes,core,core,2,result,"compatible baseline");
            var initial=Require(t,gate,product,loader,new byte[0],core,0);
            CompareLegacy(worker,product,loaderBytes,new byte[0],core,0,initial,"initial core");
            Reject(()=>Require(t,gate,product,loader,core,core,1),"strictly newer gate");
            CompareLegacy(worker,product,loaderBytes,core,core,1,null,"same version");
            Reject(()=>Require(t,gate,product,loader,core,new byte[128],2),"malformed candidate");
            CompareLegacy(worker,product,loaderBytes,core,new byte[128],2,null,"malformed candidate");
            var recovered=Require(t,gate,product,loader,core,core,2);
            if(recovered==null)throw new Exception("Gate did not recover after rejection");
            Console.WriteLine("PASS: recovery after malformed candidate");
            CheckMutations(a,t,gate,product,loader,core,worker,loaderBytes);
            if(AppDomain.CurrentDomain.ReflectionOnlyGetAssemblies().Any(x=>x.GetName().Name=="VKiPT.Utilities.Core"||x.GetName().Name=="PBCord"))
                throw new Exception("Candidate reflection-context leak");
            Console.WriteLine("PASS: no candidate reflection-context leak");
            if(AppDomain.CurrentDomain.GetAssemblies().Any(x=>x.GetName().Name=="VKiPT.Utilities.Core"||x.GetName().Name=="PBCord"))
                throw new Exception("Candidate execution-context load");
            Console.WriteLine("PASS: no candidate execution-context load");
            return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
