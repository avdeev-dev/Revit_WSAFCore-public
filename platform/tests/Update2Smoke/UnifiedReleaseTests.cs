using System;
using System.IO;
using System.Linq;
using System.Text;
using WFAS.Update;

static class UnifiedReleaseTests
{
    static int count;
    static void Check(bool condition, string label)
    {
        if (!condition) throw new Exception("Unified release: " + label);
        count++;
        Console.WriteLine("PASS unified release: " + label);
    }
    static void Reject(Action action, string label)
    {
        try { action(); }
        catch (InvalidDataException) { Check(true, label); return; }
        catch (ArgumentException) { Check(true, label); return; }
        throw new Exception("Expected rejection: " + label);
    }
    static string H(char c) => new string(c, 64);
    static UnifiedReleaseDescriptor D(int patch, char archive='a', char core='b', char loader='c',
        char boot='d', char commit='a', int year=2024, string product="WFAS_Tools", int contract=2,
        char dependency='e')
        => new UnifiedReleaseDescriptor(product, year, new Version(5,0,patch), new string(commit,40),
            H(archive), H(loader), H(core), H(dependency), H(boot), contract);

    internal static void Run(string folder)
    {
        count=0;
        var active=D(0);
        var candidate=D(1,archive:'1',core:'2',commit:'b');
        var encoded=active.Encode();
        var text=Encoding.ASCII.GetString(encoded);
        Check(UnifiedReleaseDescriptor.Decode(encoded).Encode().SequenceEqual(encoded), "canonical round trip");
        Check(text.Split('\n')[3].Split('|').Length==9 && !text.Contains("Stable") && !text.Contains("Alpha"), "no channel field");
        var githubSource=new UnifiedUpdateSource("GitHub");
        byte[] sourceBytes=githubSource.Encode();
        Check(UnifiedUpdateSource.Decode(sourceBytes).Mode=="GitHub" &&
            !Encoding.UTF8.GetString(sourceBytes).Contains("Alpha") &&
            !Encoding.UTF8.GetString(sourceBytes).Contains("Stable"),"standalone channel-free GitHub source settings");
        var folderSource=new UnifiedUpdateSource("Folder",Path.GetFullPath(folder));
        Check(UnifiedUpdateSource.Decode(folderSource.Encode()).Folder==Path.GetFullPath(folder),"standalone canonical folder source settings");
        Reject(()=>new UnifiedUpdateSource("Alpha"),"legacy channel cannot be used as source mode");
        Reject(()=>UnifiedUpdateSource.Decode(Encoding.UTF8.GetBytes("GitHub\nlegacy-folder\nextra\n")),"legacy source payload rejected");
        Check(active.Tag=="v5.0.0" && active.Key=="5.0.0-"+H('a'), "channel-free tag and key");
        Reject(()=>UnifiedReleaseDescriptor.Decode(Encoding.ASCII.GetBytes(text.Replace("v5.0.0\n","v5.0.0-alpha\n"))),"prerelease tag rejected");
        Reject(()=>UnifiedReleaseDescriptor.Decode(Encoding.ASCII.GetBytes(text.Replace("|2024|","|02024|"))),"noncanonical year rejected");
        Reject(()=>UnifiedReleaseDescriptor.Decode(Encoding.ASCII.GetBytes(text.Replace("|2024|","|2023|"))),"unsupported year rejected");
        Reject(()=>UnifiedReleaseDescriptor.Decode(Encoding.ASCII.GetBytes(text.Replace("|5.0.0|","|5.0.0|Stable|"))),"legacy channel field rejected");
        Reject(()=>UnifiedReleaseDescriptor.Decode(File.ReadAllBytes(Path.Combine(folder,"WFAS_Tools-v2.0.2-Revit2024-release.txt"))),"legacy schema rejected");
        Reject(()=>ReleaseDescriptor.Decode(encoded),"legacy reader rejects new schema");
        Reject(()=>UnifiedReleaseDescriptor.Decode(encoded.Concat(new byte[]{255}).ToArray()),"invalid encoding rejected");
        Check(UnifiedUpdatePolicy.Evaluate(active,candidate,true,true)==UpdateKind.Hot,"core-only update");
        var oldLoader=new Version(4,7,9,0);
        var newCore=new Version(5,0,1,0);
        Check(UnifiedAssemblyIdentity.Matches(candidate,"VKiPT.Utilities",oldLoader,"VKiPT.Utilities.Core",newCore),
            "Tools core-only update keeps independent Loader version at restart");
        Check(!UnifiedAssemblyIdentity.Matches(candidate,"VKiPT.Utilities",oldLoader,"VKiPT.Utilities.Core",new Version(5,0,0,0)),
            "wrong Core version rejected despite valid Loader identity");
        Check(!UnifiedAssemblyIdentity.Matches(candidate,"PBCord.Loader",oldLoader,"VKiPT.Utilities.Core",newCore),
            "cross-product Loader rejected");
        Check(UnifiedAssemblyIdentity.Matches(D(1,product:"PBCord"),"PBCord.Loader",new Version(0,7,5,0),"PBCord",newCore),
            "independent PBCord Loader version");
        Check(UnifiedAssemblyIdentity.Matches(D(1,product:"WFAS_Calculations"),"WFAS.Calculations.Loader",new Version(0,6,6,0),"WFAS.Calculations.Core",newCore),
            "independent Calculations Loader version");
        Check(!UnifiedAssemblyIdentity.Matches(candidate,"VKiPT.Utilities",new Version(0,0,0,0),"VKiPT.Utilities.Core",newCore),
            "empty Loader identity rejected");
        Check(UnifiedUpdatePolicy.Evaluate(active,candidate,false,true)==UpdateKind.Reject,"unverified bytes denied");
        Check(UnifiedUpdatePolicy.Evaluate(active,candidate,true,false)==UpdateKind.NextStart,"metadata failure defers");
        Check(UnifiedUpdatePolicy.Evaluate(active,D(1,loader:'1'),true,true)==UpdateKind.NextStart,"loader change defers");
        Check(UnifiedUpdatePolicy.Evaluate(active,D(1,dependency:'1'),true,true)==UpdateKind.NextStart,"dependency change defers");
        Check(UnifiedUpdatePolicy.Evaluate(active,D(1,boot:'1'),true,true)==UpdateKind.MigrationRequired,"bootstrap change requires migration");
        Check(UnifiedUpdatePolicy.Evaluate(active,D(1,contract:3),true,true)==UpdateKind.NextStart,"hot ABI change defers");
        Check(UnifiedUpdatePolicy.Evaluate(active,D(1,year:2025),true,true)==UpdateKind.Reject,"wrong year");
        Check(UnifiedUpdatePolicy.Evaluate(active,D(1,product:"PBCord"),true,true)==UpdateKind.Reject,"wrong product");
        Check(UnifiedUpdatePolicy.Evaluate(candidate,active,true,true)==UpdateKind.Reject,"no automatic downgrade");
        Check(UnifiedUpdatePolicy.Evaluate(active,D(0,commit:'b'),true,true)==UpdateKind.Reject,"same version altered commit");
        Check(UnifiedUpdatePolicy.Evaluate(active,D(0,archive:'f'),true,true)==UpdateKind.Reject,"same version altered archive");
        Check(UnifiedUpdatePolicy.Evaluate(active,active,true,true)==UpdateKind.None,"same release");
        string stem=Path.Combine(folder,"unified","WFAS_Tools-v5.0.0-Revit2024");
        var real=UnifiedReleaseDescriptor.Decode(File.ReadAllBytes(stem+"-release.txt"));
        byte[] zip=File.ReadAllBytes(stem+".zip");
        var layout=PackageTests.L();
        var package=real.Verify(zip,layout);
        Check(package.Paths.Count==5 && package.CopyFile(layout.CorePath).SequenceEqual(new byte[]{0x4d,0x5a,2}),"actual Python ZIP verified by C#");
        zip[0]^=1;
        Reject(()=>real.Verify(zip,layout),"modified ZIP rejected");
        string sha=new string('a',40);int[] years={2024,2025,2026,2027};
        Check(PublicationSourcePolicy.AllowsUnified("refs/heads/main",sha,sha,sha,years,true,true),"single-stream main publication");
        Check(!PublicationSourcePolicy.AllowsUnified("refs/heads/main",sha,sha,sha,years,true,false),"no publication before acceptance");
        Check(!PublicationSourcePolicy.AllowsUnified("refs/heads/alpha",sha,sha,sha,years,true,true),"no alpha branch publication");
        Console.WriteLine("PASS "+count+" unified release assertions; not Revit host acceptance.");
    }
}
