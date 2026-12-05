using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using WFAS.Update;

static class CatalogTests
{
    static int checks;
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);checks++;Console.WriteLine("PASS "+label);}
    static async Task Reject(Func<Task> action,string label)
    {
        try{await action();}catch(InvalidDataException){Check(true,label);return;}catch(IOException){Check(true,label);return;}
        catch(HttpRequestException){Check(true,label);return;}catch(ArgumentException){Check(true,label);return;}
        throw new Exception(label);
    }
    sealed class Raw:HttpMessageHandler
    {
        internal byte[] Bytes;
        internal HttpStatusCode Status=HttpStatusCode.OK;
        internal int Reads;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            Check(request.Method==HttpMethod.Get&&request.Headers.Authorization==null&&request.RequestUri.AbsoluteUri=="https://raw.githubusercontent.com/avdeev-dev/Revit_WSAFTools-public/wfas-update-catalog/catalog/Stable/Revit2024/latest.txt","fixed raw catalog URL");
            Reads++;
            return Task.FromResult(new HttpResponseMessage(Status){Content=new ByteArrayContent(Bytes)});
        }
    }
    sealed class ReleaseClient:IReleaseClient
    {
        internal ReleaseOffer Offer;
        internal VerifiedPackage Package;
        internal int Checks,Downloads;
        public Task<ReleaseOffer> CheckAsync(ReleaseIdentity active,CancellationToken token){Checks++;return Task.FromResult(Offer);}
        public Task<ReleaseOffer> CheckChannelSwitchAsync(ReleaseIdentity active,CancellationToken token){Checks++;return Task.FromResult(Offer);}
        public Task<VerifiedPackage> DownloadAsync(ReleaseOffer offer,PackageLayout layout,CancellationToken token){Downloads++;return Task.FromResult(Package);}
        public void Dispose(){}
    }
    public static async Task Run()
    {
        var l=PackageTests.L();var f=PackageTests.Files(l);var z=PackageTests.Zip(f);var h=PackageTests.Hashes(f);
        ReleaseIdentity Id(int v,Channel ch=Channel.Stable,string product="WFAS_Tools",int year=2024)
          =>new ReleaseIdentity(product,year,new Version(2,1,v),ch,PackageVerifier.Sha256(z),h[l.LoaderPath],h[l.CorePath],PackageVerifier.NonHotDigest(l,h),h[l.BootstrapPath],1);
        ReleaseDescriptor D(ReleaseIdentity id)=>new ReleaseDescriptor(id,ReleaseDescriptor.TagFor(id.Version,id.Channel),new string('a',40));
        var active=Id(1);var candidate=Id(2);
        var raw=new Raw{Bytes=D(candidate).Encode()};
        var release=new ReleaseClient{Offer=new ReleaseOffer(D(candidate),ReleaseDescriptor.AssetStem(candidate.Product,candidate.RevitYear,candidate.Version)+".zip",z.Length),Package=PackageVerifier.Verify(z,candidate,l)};
        using(var client=new GitHubCatalogClient("WFAS_Tools",2024,Channel.Stable,raw,release)){
            var offered=await client.CheckAsync(active,CancellationToken.None);
            Check(offered.Descriptor.Identity.Equals(candidate)&&raw.Reads==1&&release.Checks==0,"catalog discovery uses no REST");
            var package=await client.DownloadAsync(offered,l,CancellationToken.None);
            Check(package.Identity.Equals(candidate)&&release.Checks==1&&release.Downloads==1,"installation verifies release separately");
            raw.Bytes=D(Id(3)).Encode();
            await Reject(()=>client.DownloadAsync(offered,l,CancellationToken.None),"changed catalog before install rejected");
            Check(release.Downloads==1,"changed catalog did not download");
            raw.Bytes=D(candidate).Encode();
            offered=await client.CheckAsync(active,CancellationToken.None);
            release.Offer=null;
            await Reject(()=>client.DownloadAsync(offered,l,CancellationToken.None),"unpublished catalog not installable");
            raw.Bytes=D(Id(2,Channel.Alpha)).Encode();
            await Reject(()=>client.CheckAsync(active,CancellationToken.None),"catalog wrong channel");
            raw.Bytes=D(Id(2,product:"PBCord")).Encode();
            await Reject(()=>client.CheckAsync(active,CancellationToken.None),"catalog wrong product");
            raw.Bytes=D(Id(2,year:2025)).Encode();
            await Reject(()=>client.CheckAsync(active,CancellationToken.None),"catalog wrong year");
            raw.Bytes=D(active).Encode();
            Check(await client.CheckAsync(candidate,CancellationToken.None)==null,"catalog no automatic downgrade");
            raw.Status=HttpStatusCode.NotFound;
            await Reject(()=>client.CheckAsync(active,CancellationToken.None),"missing catalog no REST fallback");
            Check(release.Downloads==1,"no unverified download");
        }
        var folder=new UpdateSource("Folder",Path.GetFullPath(Path.GetTempPath()));
        Check(UpdateSource.Decode(folder.Encode()).Folder==folder.Folder,"source folder preference roundtrip");
        Check(UpdateSource.Decode(new UpdateSource("GitHub").Encode()).Mode=="GitHub","GitHub preference roundtrip");
        using(var client=folder.Open("WFAS_Tools",2024,Channel.Stable))Check(client is FolderReleaseClient,"folder chooses local transport");
        Console.WriteLine("PASS "+checks+" catalog/source assertions; mocked network and no live Revit.");
    }
}
