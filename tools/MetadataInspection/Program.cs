using System.Text.Json;
using WFAS.HotUpdate;
using static WFAS.HotUpdate.HotContractPeGate;

namespace WFAS.MetadataInspection;

// Separate developer-only .NET 8 process. Never resolve or execute candidate IL.
internal static class Program
{
    sealed record Report(bool IdentityAndVersion, bool Year, bool Contract, bool DirectReferences,
        bool LoadedLoaderVerified = false, bool DependencyGraphVerified = false, bool HotActivationAuthorized = false);

    static int Main(string[] args)
    {
        try
        {
            if (args.Length == 1 && args[0] == "--self-test") { SelfTest(); ClientFixtures.Run(); WorkerPackageFixtures.Run(); Console.WriteLine("Metadata inspection self-test passed"); return 0; }
            if (args.Length != 5 || args[0] is not ("Tools" or "PBCord") ||
                args[1] is not ("2024" or "2025" or "2026" or "2027"))
                throw new ArgumentException("Expected product, year, installed loader, current core, candidate core.");
            var loader = ReadFile(args[2]);
            var current = ReadFile(args[3]);
            var candidate = ReadFile(args[4]);
            var report = Compare(args[0], args[1], loader, current, candidate);
            Console.WriteLine(JsonSerializer.Serialize(new { evidence = report, loaderSha256 = loader.Digest,
                currentSha256 = current.Digest, candidateSha256 = candidate.Digest, diagnosticOnly = true }));
            return report.IdentityAndVersion && report.Year && report.Contract && report.DirectReferences ? 0 : 1;
        }
        catch (Exception ex)
        {
            // No paths, metadata strings, exception details or credentials in output.
            Console.Error.WriteLine(JsonSerializer.Serialize(new { error = ex.GetType().Name, diagnosticOnly = true }));
            return 2;
        }
    }

    static Evidence ReadFile(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (file.Length <= 0 || file.Length > MaxDll) throw new InvalidDataException("DLL size.");
        var bytes = new byte[(int)file.Length];
        file.ReadExactly(bytes);
        if (file.ReadByte() != -1) throw new InvalidDataException("File changed.");
        return Read(bytes);
    }

    static Report Compare(string product,string year,Evidence loader,Evidence current,Evidence candidate)
    {
        bool tools = product == "Tools";
        string loaderName = tools ? "VKiPT.Utilities" : "PBCord.Loader";
        string coreName = tools ? "VKiPT.Utilities.Core" : "PBCord";
        bool identity = loader.Name == loaderName && current.Name == coreName && candidate.Name == coreName &&
            current.Culture == candidate.Culture && current.Key == candidate.Key &&
            candidate.Version.Revision == 0 && candidate.Version > current.Version;
        bool correctYear = loader.Year == year && current.Year == year && candidate.Year == year;
        string productId = tools ? "WFAS_Tools" : "PBCord";
        bool unified = new[]{loader,current,candidate}.All(x=>HotContractPolicy.Matches(productId,x.ContractSchema,x.ContractProduct,x.ContractRevision));
        bool legacy = tools ? loader.ToolsContract != null &&
            loader.ToolsContract == current.ToolsContract && loader.ToolsContract == candidate.ToolsContract &&
            loader.ToolsContract.Split('\n').Count(x=>x.StartsWith("Revit=",StringComparison.Ordinal)) == 1 &&
            loader.ToolsContract.Split('\n').Contains("Revit="+year,StringComparer.Ordinal)
            : current.PbContract == "2" && candidate.PbContract == "2";
        return new Report(identity,correctYear,unified && legacy,current.References.SequenceEqual(candidate.References));
    }

    static void Require(bool value) { if (!value) throw new InvalidOperationException("Fixture mismatch."); }
    static void Reject(Action action)
    {
        try { action(); }
        catch (InvalidDataException) { return; }
        catch (BadImageFormatException) { return; }
        throw new InvalidOperationException("Invalid fixture accepted.");
    }
    static void SelfTest()
    {
        // Read real PE metadata from the compiled tool, not from a loaded candidate.
        var own = ReadFile(typeof(Program).Assembly.Location);
        Require(own.Name == "MetadataInspection" && own.Year == "2024" && own.PbContract == "2" &&
            own.ToolsContract != null && own.References.Length > 0 &&
            HotContractPolicy.Matches("WFAS_Tools",own.ContractSchema,own.ContractProduct,own.ContractRevision));
        Reject(()=>Read(new byte[]{1,2,3}));
        Reject(()=>NormalizeContract("Revit=2024"));
        Reject(()=>NormalizeContract(string.Join("\n",Enumerable.Repeat("same",10))));
        var loader = own with {Name="VKiPT.Utilities"};
        var current = own with {Name="VKiPT.Utilities.Core",Version=new Version(4,5,12,0)};
        var candidate = current with {Version=new Version(4,5,13,0)};
        var good = Compare("Tools","2024",loader,current,candidate);
        Require(good.IdentityAndVersion && good.Year && good.Contract && good.DirectReferences);
        Require(!good.LoadedLoaderVerified && !good.DependencyGraphVerified && !good.HotActivationAuthorized);
        Require(!Compare("Tools","2024",loader,current,candidate with {Year="2025"}).Year);
        Require(!Compare("Tools","2024",loader,current,candidate with {ToolsContract=null}).Contract);
        Require(!Compare("Tools","2024",loader,current,candidate with {ToolsContract=own.ToolsContract+"\nchanged"}).Contract);
        Require(!Compare("Tools","2024",loader,current,candidate with {References=Array.Empty<Reference>()}).DirectReferences);
        var altered = candidate.References.ToArray();
        altered[0] = altered[0] with {Version=new Version(99,0,0,0)};
        Require(!Compare("Tools","2024",loader,current,candidate with {References=altered}).DirectReferences);
        Require(!Compare("Tools","2024",loader,current,current).IdentityAndVersion);
        Require(!Compare("Tools","2024",loader,current,candidate with {Name="Other"}).IdentityAndVersion);
        Require(!Compare("Tools","2024",loader,current,candidate with {ContractSchema=null}).Contract);
        Require(!Compare("Tools","2024",loader,current,candidate with {ContractProduct="PBCord"}).Contract);
        Require(!Compare("Tools","2024",loader,current,candidate with {ContractRevision="2"}).Contract);
        Require(!Compare("Tools","2024",loader with {ContractRevision=null},current,candidate).Contract);
        loader = loader with {Name="PBCord.Loader",ContractProduct="PBCord",ContractRevision="2"};
        current = current with {Name="PBCord",Version=new Version(0,7,1,0),ContractProduct="PBCord",ContractRevision="2"};
        candidate = current with {Version=new Version(0,7,2,0)};
        Require(Compare("PBCord","2024",loader,current,candidate).Contract);
        Require(!Compare("PBCord","2024",loader,current,candidate with {PbContract="3"}).Contract);
        Require(!Compare("PBCord","2024",loader,current,candidate with {ContractRevision="3"}).Contract);
        Require(!Compare("PBCord","2024",loader,current with {ContractSchema=null},candidate).Contract);
        Require(CheckCoreEvidence(candidate,"PBCord","2024",null,current,current.Version)==candidate);
        Reject(()=>CheckCoreEvidence(candidate with {PbContract="3"},"PBCord","2024",null,current,current.Version));
        Reject(()=>CheckCoreEvidence(candidate with {References=Array.Empty<Reference>()},"PBCord","2024",null,current,current.Version));
        Reject(()=>CheckCoreEvidence(candidate with {Year="2025"},"PBCord","2024",null,current,current.Version));
        Reject(()=>CheckCoreEvidence(current,"PBCord","2024",null,current,current.Version));
        Reject(()=>InspectCore(new byte[]{1,2,3},"PBCord","2024",null,null,null));
        Reject(()=>InspectCore(File.ReadAllBytes(typeof(Program).Assembly.Location),"PBCord","2024",null,null,null));
        var toolsCore=own with {Name="VKiPT.Utilities.Core",Version=new Version(4,5,12,0)};
        Require(CheckCoreEvidence(toolsCore,"WFAS_Tools","2024",own.ToolsContract,null,null)==toolsCore);
        Reject(()=>CheckCoreEvidence(toolsCore,"WFAS_Tools","2024","wrong",null,null));
        Reject(()=>CheckCoreEvidence(toolsCore with {ContractSchema=null},"WFAS_Tools","2024",own.ToolsContract,null,null));
        Reject(()=>CheckCoreEvidence(toolsCore with {ContractProduct="PBCord"},"WFAS_Tools","2024",own.ToolsContract,null,null));
        Reject(()=>CheckCoreEvidence(toolsCore with {Key="wrong"},"WFAS_Tools","2024",own.ToolsContract,toolsCore,null));
    }
}
