using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using WFAS.Update;

static class FolderTests
{
    static int count;
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);count++;Console.WriteLine("PASS "+label);}
    static async Task Reject(Func<Task> action,string label)
    {
        try{await action();}catch(InvalidDataException){Check(true,label);return;}catch(IOException){Check(true,label);return;}
        catch(ArgumentException){Check(true,label);return;}catch(UnauthorizedAccessException){Check(true,label);return;}
        catch(OperationCanceledException){Check(true,label);return;}
        throw new Exception(label);
    }
    public static async Task Run()
    {
        string root=Path.Combine(Path.GetTempPath(),"wfas-folder-"+Guid.NewGuid().ToString("N"));
        var l=PackageTests.L();var f=PackageTests.Files(l);var z=PackageTests.Zip(f);var h=PackageTests.Hashes(f);
        ReleaseIdentity Id(int version,Channel ch=Channel.Stable,string product="WFAS_Tools",int year=2024)
          =>new ReleaseIdentity(product,year,new Version(2,1,version),ch,PackageVerifier.Sha256(z),h[l.LoaderPath],h[l.CorePath],PackageVerifier.NonHotDigest(l,h),h[l.BootstrapPath],1);
        ReleaseDescriptor D(ReleaseIdentity id)=>new ReleaseDescriptor(id,ReleaseDescriptor.TagFor(id.Version,id.Channel),new string('a',40));
        var active=Id(1);var candidate=Id(2);
        string target=Path.Combine(root,"WFAS_Tools","Stable","Revit2024");
        string pointer=Path.Combine(target,"latest.txt"),version=Path.Combine(target,candidate.Version.ToString(3));
        string stem=ReleaseDescriptor.AssetStem(candidate.Product,candidate.RevitYear,candidate.Version);
        string zip=Path.Combine(version,stem+".zip"),descriptor=Path.Combine(version,stem+"-release.txt");
        Directory.CreateDirectory(version);
        try{
            using(var client=new FolderReleaseClient(root,"WFAS_Tools",2024,Channel.Stable)){
                await Reject(()=>client.CheckAsync(active,CancellationToken.None),"missing folder pointer");
                File.WriteAllBytes(pointer,D(candidate).Encode());
                await Reject(()=>client.CheckAsync(active,CancellationToken.None),"partial publication missing descriptor");
                File.WriteAllBytes(descriptor,D(candidate).Encode());
                await Reject(()=>client.CheckAsync(active,CancellationToken.None),"partial publication missing ZIP");
                File.WriteAllBytes(zip,z);
                var offer=await client.CheckAsync(active,CancellationToken.None);
                Check(offer.Descriptor.Identity.Equals(candidate),"folder exact offer");
                Check((await client.DownloadAsync(offer,l,CancellationToken.None)).Identity.Equals(candidate),"folder verified package");
                File.WriteAllBytes(pointer,D(Id(3)).Encode());
                await Reject(()=>client.DownloadAsync(offer,l,CancellationToken.None),"pointer changed after offer");
                File.WriteAllBytes(pointer,D(candidate).Encode());
                var bad=(byte[])z.Clone();bad[0]^=1;File.WriteAllBytes(zip,bad);
                await Reject(()=>client.DownloadAsync(offer,l,CancellationToken.None),"folder corrupt ZIP");
                File.WriteAllBytes(zip,z);
                File.WriteAllBytes(descriptor,D(Id(3)).Encode());
                await Reject(()=>client.CheckAsync(active,CancellationToken.None),"immutable descriptor mismatch");
                File.WriteAllBytes(descriptor,D(candidate).Encode());
                File.WriteAllBytes(pointer,D(Id(2,Channel.Alpha)).Encode());
                await Reject(()=>client.CheckAsync(active,CancellationToken.None),"wrong channel");
                File.WriteAllBytes(pointer,D(Id(2,product:"PBCord")).Encode());
                await Reject(()=>client.CheckAsync(active,CancellationToken.None),"wrong product");
                File.WriteAllBytes(pointer,D(Id(2,year:2025)).Encode());
                await Reject(()=>client.CheckAsync(active,CancellationToken.None),"wrong year");
                File.WriteAllBytes(pointer,D(active).Encode());
                Check(await client.CheckAsync(candidate,CancellationToken.None)==null,"no automatic downgrade");
                File.WriteAllBytes(pointer,D(candidate).Encode());
                Check(await client.CheckAsync(candidate,CancellationToken.None)==null,"same accepted package");
                Check((await client.CheckChannelSwitchAsync(Id(3,Channel.Alpha),CancellationToken.None)).Descriptor.Identity.Equals(candidate),"explicit channel switch");
                await Reject(()=>client.CheckAsync(Id(1,Channel.Alpha),CancellationToken.None),"implicit channel switch refused");
                using(var cancelled=new CancellationTokenSource()){cancelled.Cancel();await Reject(()=>client.CheckAsync(active,cancelled.Token),"cancelled folder operation");}
            }
        }finally{Directory.Delete(root,true);}
        Console.WriteLine("PASS "+count+" folder transport assertions; local filesystem, no live SMB/Revit.");
    }
}
