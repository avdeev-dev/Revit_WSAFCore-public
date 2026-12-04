using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;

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
    static int Main(string[] args)
    {
        try
        {
            if(args.Length!=3)throw new ArgumentException("loader core product");
            string loader=Path.GetFullPath(args[0]),product=args[2];
            var core=File.ReadAllBytes(args[1]);
            var a=Assembly.LoadFrom(loader);
            var t=a.GetType("WFAS.HotUpdate.MetadataWorkerLoaderGate",true);
            var gate=Activator.CreateInstance(t,true);
            var result=Require(t,gate,product,loader,core,core,2);
            if(result==null)throw new Exception("Missing evidence");
            Console.WriteLine("PASS: actual loader-hosted compatibility gate");
            Reject(()=>Require(t,gate,product,loader,core,core,1),"strictly newer gate");
            Reject(()=>Require(t,gate,product,loader,core,new byte[128],2),"malformed candidate");
            var recovered=Require(t,gate,product,loader,core,core,2);
            if(recovered==null)throw new Exception("Gate did not recover after rejection");
            Console.WriteLine("PASS: recovery after malformed candidate");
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
