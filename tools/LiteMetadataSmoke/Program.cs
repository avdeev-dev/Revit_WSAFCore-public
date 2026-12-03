using System;
using System.IO;
using System.Linq;
using WFAS.HotUpdate;

internal static class Program
{
    static int passes;
    static void Pass(bool condition, string name)
    {
        if (!condition) throw new Exception("FAIL: " + name);
        passes++;
        Console.WriteLine("PASS: " + name);
    }
    static void Reject(Action action, string name)
    {
        bool rejected = false;
        try { action(); } catch (Exception) { rejected = true; }
        Pass(rejected,name);
    }
    static int Main(string[] args)
    {
        try
        {
            if (args.Length != 2) throw new ArgumentException("Expected real Tools and PBCord 2024 core DLL paths.");
            var tools = File.ReadAllBytes(args[0]); var pb = File.ReadAllBytes(args[1]);
            var t = LiteMetadata2024.Read(tools); var p = LiteMetadata2024.Read(pb);
            Pass(t.Name == "VKiPT.Utilities.Core" && t.Year == "2024" && t.ToolsContract != null &&
                t.ToolsContract.Contains("Revit=2024"),"real Tools embedded contract");
            Pass(p.Name == "PBCord" && p.Year == "2024" && p.PbContract == "2","real PBCord metadata");
            Pass(t.References.Length > 0 && p.References.Length > 0,"reference identities");
            Pass(LiteMetadata2024.Require(tools,"WFAS_Tools",t.ToolsContract,t,null).Digest == t.Digest,"Tools baseline");
            Pass(LiteMetadata2024.Require(pb,"PBCord",null,p,null).Digest == p.Digest,"PBCord baseline");
            Reject(()=>LiteMetadata2024.Require(tools,"WFAS_Tools",t.ToolsContract,t,t.Version),"same version");
            Reject(()=>LiteMetadata2024.Require(tools,"PBCord",null,p,null),"wrong product");
            Reject(()=>LiteMetadata2024.Require(tools,"WFAS_Tools","wrong",t,null),"wrong fingerprint");
            Reject(()=>LiteMetadata2024.Require(pb,"PBCord",null,t,null),"wrong baseline");
            Reject(()=>LiteMetadata2024.Read(new byte[0]),"empty DLL");
            Reject(()=>LiteMetadata2024.Read(new byte[256]),"invalid PE");
            Reject(()=>LiteMetadata2024.Read(tools.Take(128).ToArray()),"truncated PE");
            for (int i=0;i<8;i++)
                Pass(LiteMetadata2024.Read(i%2==0?tools:pb).Digest==(i%2==0?t.Digest:p.Digest),"repeat isolated domain "+i);
            Pass(!AppDomain.CurrentDomain.GetAssemblies().Any(a=>a.GetName().Name=="VKiPT.Utilities.Core" || a.GetName().Name=="PBCord"),"no executable candidate in host");
            Pass(!AppDomain.CurrentDomain.ReflectionOnlyGetAssemblies().Any(a=>a.GetName().Name=="VKiPT.Utilities.Core" || a.GetName().Name=="PBCord"),"no reflection candidate in host");
            Console.WriteLine("PASS count: "+passes);
            return 0;
        }
        catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
