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
        byte[] candidate,byte mode,object liteResult,string name,bool legacyOnly=false)
    {
        // File redirection avoids the framework Process.StandardInput text writer
        // (its encoding/preamble is not part of the binary protocol).
        string full=Path.GetFullPath(worker);
        if(Path.GetFileName(full)!="WFAS.MetadataWorker.exe"||!File.Exists(full))
            throw new InvalidDataException("Unexpected oracle executable.");
        string directory=Path.GetDirectoryName(full);
        string filename="request-"+Guid.NewGuid().ToString("N")+".bin";
        string request=Path.Combine(directory,filename);
        try
        {
            using(var w=new BinaryWriter(new FileStream(request,FileMode.CreateNew,FileAccess.Write,FileShare.None),Encoding.ASCII))
            {
                w.Write(Encoding.ASCII.GetBytes("WFASPE1\n"));
                w.Write((byte)(product=="WFAS_Tools"?1:2));w.Write(mode);
                foreach(var bytes in new[]{loader,baseline,candidate})
                {w.Write(bytes.Length);w.Write(bytes);}
            }
            // Only constant executable name and a generated ASCII filename enter cmd.
            var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"cmd.exe"),
                "/d /c WFAS.MetadataWorker.exe < "+filename){
                WorkingDirectory=directory,UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardOutput=true,RedirectStandardError=true};
            using(var p=Process.Start(start))
            {
                var stdout=p.StandardOutput.ReadToEndAsync();
                var stderr=p.StandardError.ReadToEndAsync();
                if(!p.WaitForExit(30000))
                {
                    p.Kill();
                    throw new TimeoutException("Legacy oracle timeout: "+name);
                }
                if(!Task.WaitAll(new Task[]{stdout,stderr},5000))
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
            Console.WriteLine((legacyOnly?"PASS: PEReader rejection: ":"PASS: PEReader/Lite decision and evidence: ")+name);
            }
        }
        finally {File.Delete(request);}
    }


    static void CheckVersions(Assembly a,Type t,object gate,string product,string loader,
        byte[] loaderBytes,byte[] core,byte[] newer,string worker)
    {
        var oldVersion=Field<Version>(ReadEvidence(a,core),"Version");
        var newVersion=Field<Version>(ReadEvidence(a,newer),"Version");
        if(newVersion<=oldVersion||Sha(core)==Sha(newer))throw new Exception("Invalid newer fixture");
        var upgrade=Require(t,gate,product,loader,core,newer,1);
        CompareLegacy(worker,product,loaderBytes,core,newer,1,upgrade,"strictly newer core");
        Reject(()=>Require(t,gate,product,loader,newer,core,1),"downgrade refused");
        CompareLegacy(worker,product,loaderBytes,newer,core,1,null,"downgrade refused");
        var rollback=Require(t,gate,product,loader,newer,core,2);
        CompareLegacy(worker,product,loaderBytes,newer,core,2,rollback,"rollback compatibility");
        // Same assembly identity, different exact bytes. No execution of either image.
        var overlay=core.Concat(new byte[]{0x57,0x46,0x41,0x53}).ToArray();
        var first=ReadEvidence(a,core);
        var second=ReadEvidence(a,overlay);
        if(Field<Version>(first,"Version")!=Field<Version>(second,"Version")||
            Field<string>(first,"Identity")!=Field<string>(second,"Identity")||
            Sha(core)==Sha(overlay))throw new Exception("Invalid byte identity fixture");
        var fresh=Require(t,gate,product,loader,core,overlay,2);
        CompareLegacy(worker,product,loaderBytes,core,overlay,2,fresh,"same identity different bytes");
        var original=Require(t,gate,product,loader,core,core,2);
        CompareLegacy(worker,product,loaderBytes,core,core,2,original,"fresh evidence after different bytes");
    }


    // Deterministic stalled-inspection fixture: inject only the unfinished Task
    // into a fresh real gate. No Revit code or background parser is executed.
    static void CheckPending(Type t,string product,string loader,byte[] core,byte[] newer)
    {
        var gate=Activator.CreateInstance(t,true);
        const BindingFlags fields=BindingFlags.Instance|BindingFlags.NonPublic;
        var pending=t.GetField("pending",fields);
        var key=t.GetField("key",fields);
        var elapsed=t.GetField("elapsed",fields);
        var resultType=pending.FieldType.GetGenericArguments()[0];
        var completion=Activator.CreateInstance(typeof(TaskCompletionSource<>).MakeGenericType(resultType));
        var completionType=completion.GetType();
        var stalled=completionType.GetProperty("Task").GetValue(completion);
        var clock=Stopwatch.StartNew();
        pending.SetValue(gate,stalled);key.SetValue(gate,"stalled-test");elapsed.SetValue(gate,clock);
        var require=t.GetMethod("Require",fields);
        void ExpectPending(byte[] candidate)
        {
            try {require.Invoke(gate,new object[]{product,loader,core,candidate,(byte)2});}
            catch(TargetInvocationException ex) when(ex.InnerException?.GetType().Name=="MetadataWorkerPendingException")
            {
                if(!ReferenceEquals(pending.GetValue(gate),stalled)||(string)key.GetValue(gate)!="stalled-test")
                    throw new Exception("Pending inspection was replaced");
                return;
            }
            throw new Exception("Pending inspection accepted or replaced");
        }
        ExpectPending(core);ExpectPending(newer);
        Console.WriteLine("PASS: single in-flight request retained across retries");
        // A real elapsed timeout, not a modified clock or shortened policy.
        while(clock.Elapsed.TotalSeconds<=30)Thread.Sleep(100);
        try
        {
            require.Invoke(gate,new object[]{product,loader,core,newer,(byte)2});
            throw new Exception("Stalled request accepted after deadline");
        }
        catch(TargetInvocationException ex) when(ex.InnerException is InvalidDataException)
        {
            if(!ex.InnerException.Message.Contains("timeout")||
                !ReferenceEquals(pending.GetValue(gate),stalled)||(string)key.GetValue(gate)!="stalled-test")
                throw new Exception("Timeout did not retain stalled inspection");
        }
        Console.WriteLine("PASS: timeout rejects activation without starting another inspection");
        completionType.GetMethod("SetException",new[]{typeof(Exception)})
            .Invoke(completion,new object[]{new InvalidDataException("Synthetic completed failure")});
        var recovered=Require(t,gate,product,loader,core,core,2);
        if(recovered==null||pending.GetValue(gate)!=null||key.GetValue(gate)!=null||elapsed.GetValue(gate)!=null)
            throw new Exception("Gate failed to consume fresh evidence");
        Console.WriteLine("PASS: completed failure permits fresh inspection and consumes evidence once");
    }


    static void CheckRawHash(Assembly a,Type t,object gate,string product,string loader,
        byte[] loaderBytes,byte[] core,byte[] modified,string worker)
    {
        if(Sha(core)==Sha(modified))throw new Exception("Raw hash fixture unchanged");
        // The generator independently proved that only AssemblyRef.HashValue changed.
        CompareLegacy(worker,product,loaderBytes,core,modified,2,null,"raw AssemblyRef hash (legacy only)",true);
        object result;
        try {result=Require(t,gate,product,loader,core,modified,2);}
        catch(InvalidDataException)
        {
            Console.WriteLine("PASS: Lite conservatively rejects raw hash fixture");
            return;
        }
        var first=ReadEvidence(a,core);var second=ReadEvidence(a,modified);
        if(!Field<string[]>(first,"References").SequenceEqual(Field<string[]>(second,"References"),StringComparer.Ordinal)||
            (string)result.GetType().GetField("CandidateHash",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(result)!=Sha(modified))
            throw new Exception("Unexpected raw hash evidence");
        // Diagnostic success is not compatibility acceptance. No candidate execution.
        Console.WriteLine("BLOCKER: Lite accepts changed AssemblyRef.HashValue; PEReader rejects. Worker removal forbidden.");
    }

    static object InvokeStatic(Type type,string name,params object[] args)
    {
        try {return type.GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,args);}
        catch(TargetInvocationException ex){throw ex.InnerException??ex;}
    }
    static void CheckToolsQueue(Assembly a,byte[] core)
    {
        var type=a.GetType("VKiPT.Utilities.Loader.HotUpdateRequest",true);
        var root=Path.Combine(Path.GetTempPath(),"WFAS-queue-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var id=Guid.NewGuid().ToString("N");
            var hash=Sha(core);
            var text=id+"\n"+hash+"\n4.5.13\n";
            var args=new object[]{text,null};
            if(!(bool)InvokeStatic(type,"TryParse",args)||args[1]==null)
                throw new Exception("Real Tools parser rejected valid request");
            foreach(var invalid in new[]{text+"extra",text.Replace(id,"../x"),text.Replace(hash,"bad")})
                if((bool)InvokeStatic(type,"TryParse",new object[]{invalid,null}))
                    throw new Exception("Invalid queue request accepted");
            Console.WriteLine("PASS: real Tools queue parser rejects malformed requests");
            string pending=Path.Combine(root,"pending.txt"),status=Path.Combine(root,"status_"+id+".txt");
            InvokeStatic(type,"AtomicWrite",pending,text,true);
            if((string)InvokeStatic(type,"ReadSmall",pending)!=text)throw new Exception("Pending request not persisted");
            string ack="activated\n4.5.13\n"+hash+"\nfixture\n";
            InvokeStatic(type,"AtomicWrite",status,ack,false);
            try
            {
                InvokeStatic(type,"AtomicWrite",status,"failed",false);
                throw new Exception("Acknowledgement overwritten");
            }
            catch(IOException){}
            if(File.ReadAllText(status)!=ack||File.ReadAllText(pending)!=text||
                Directory.GetFiles(root).Length!=2)
                throw new Exception("Queue persistence/cleanup mismatch");
            Console.WriteLine("PASS: Tools pending request and acknowledgement survive duplicate write");
        }
        finally {Directory.Delete(root,true);}
    }
    static void CheckPbcordPointers(Assembly a,byte[] core,byte[] newer)
    {
        // Run only on the isolated Actions machine, and never overwrite an existing queue.
        if(Environment.GetEnvironmentVariable("GITHUB_ACTIONS")!="true")
            throw new InvalidOperationException("Pointer fixture requires isolated CI");
        var type=a.GetType("PBCord.Loader.Core",true);
        var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PBCord","HotUpdate","2024");
        if(Directory.Exists(root)||File.Exists(root))
            throw new InvalidOperationException("Existing PBCord queue: refuse fixture");
        Directory.CreateDirectory(root);
        try
        {
            string Hash64(byte[] bytes){using(var s=SHA256.Create())return Convert.ToBase64String(s.ComputeHash(bytes));}
            string first=Guid.NewGuid().ToString("N"),second=Guid.NewGuid().ToString("N");
            string before=first+Environment.NewLine+Hash64(core);
            string after=second+Environment.NewLine+Hash64(newer);
            InvokeStatic(type,"Persist","2024",before);
            InvokeStatic(type,"Persist","2024",after);
            string active=Path.Combine(root,"active.txt");
            if(File.ReadAllText(active)!=after||File.ReadAllText(active+".bak")!=before)
                throw new Exception("PBCord active/backup pointer mismatch");
            Console.WriteLine("PASS: real PBCord active pointer retains previous pointer");
            string pending=Path.Combine(root,"pending.txt");
            File.WriteAllText(pending,after);
            InvokeStatic(type,"WriteStatus","2024",second,"activated");
            InvokeStatic(type,"WriteStatus","2024",second,"rolled_back");
            if(File.ReadAllText(Path.Combine(root,"status_"+second+".txt"))!="rolled_back"||
                File.ReadAllText(pending)!=after||File.ReadAllText(active+".bak")!=before)
                throw new Exception("PBCord rollback status persistence mismatch");
            if(Directory.GetFiles(root).Length!=4)throw new Exception("PBCord temporary file leak");
            Console.WriteLine("PASS: PBCord rollback status preserves pending request and backup pointer");
        }
        finally {Directory.Delete(root,true);}
    }

    static int Main(string[] args)
    {
        try
        {
            if(args.Length!=6)throw new ArgumentException("loader core product legacy-worker newer-core raw-hash-fixture");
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
            var newer=File.ReadAllBytes(args[4]);
            CheckVersions(a,t,gate,product,loader,loaderBytes,core,newer,worker);
            CheckPending(t,product,loader,core,newer);
            CheckRawHash(a,t,gate,product,loader,loaderBytes,core,File.ReadAllBytes(args[5]),worker);
            if(product=="WFAS_Tools")CheckToolsQueue(a,core);
            else CheckPbcordPointers(a,core,newer);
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
