using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using WFAS.Update;

static class GitHubTests
{
    static int count;
    static void Check(bool value,string name){if(!value)throw new Exception(name);count++;Console.WriteLine("PASS "+name);}
    static async Task Reject(Func<Task> action,string name)
    {
        try{await action();}catch(InvalidDataException){Check(true,name);return;}
        catch(HttpRequestException){Check(true,name);return;}catch(ArgumentException){Check(true,name);return;}
        throw new Exception(name);
    }
    sealed class Handler:HttpMessageHandler
    {
        public Func<Uri,HttpResponseMessage> Reply;
        public List<Uri> Requests=new List<Uri>();
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken ct)
        {
            if(r.Headers.Authorization!=null||r.Method!=HttpMethod.Get)throw new Exception("Unexpected credentials or method");
            Requests.Add(r.RequestUri);return Task.FromResult(Reply(r.RequestUri));
        }
    }
    static HttpResponseMessage Bytes(byte[] bytes)=>new HttpResponseMessage(HttpStatusCode.OK){Content=new ByteArrayContent(bytes)};
    static HttpResponseMessage Text(string value)=>Bytes(Encoding.UTF8.GetBytes(value));
    static HttpResponseMessage Redirect(string url){var r=new HttpResponseMessage(HttpStatusCode.Redirect);r.Headers.Location=new Uri(url);return r;}
    static string Asset(string name,byte[] bytes,string digest=null)=>"{\"name\":\""+name+"\",\"state\":\"uploaded\",\"size\":"+bytes.Length+",\"digest\":\""+(digest??"sha256:"+PackageVerifier.Sha256(bytes))+"\"}";
    static string Row(string tag,bool pre,string assets,bool draft=false)=>"{\"tag_name\":\""+tag+"\",\"draft\":"+(draft?"true":"false")+",\"prerelease\":"+(pre?"true":"false")+",\"assets\":["+assets+"]}";
    public static async Task Run()
    {
        var l=PackageTests.L();var files=PackageTests.Files(l);var z=PackageTests.Zip(files);var hashes=PackageTests.Hashes(files);
        ReleaseIdentity Identity(int version,Channel ch=Channel.Stable)=>new ReleaseIdentity("WFAS_Tools",2024,new Version(2,0,version),ch,
            PackageVerifier.Sha256(z),hashes[l.LoaderPath],hashes[l.CorePath],PackageVerifier.NonHotDigest(l,hashes),hashes[l.BootstrapPath],1);
        var active=Identity(1);var target=Identity(10);var tag=ReleaseDescriptor.TagFor(target.Version,target.Channel);
        var descriptor=new ReleaseDescriptor(target,tag,new string('a',40));var d=descriptor.Encode();
        string stem=ReleaseDescriptor.AssetStem(target.Product,target.RevitYear,target.Version),dn=stem+"-release.txt",zn=stem+".zip";
        string assets=Asset(dn,d)+","+Asset(zn,z);
        string stable=Row(tag,false,assets);
        string listing="["+Row("v2.0.99-alpha",true,"")+","+Row("v2.0.2",false,"")+","+Row("v9.0.0",false,"",true)+","+stable+"]";
        string GitObject(string type,string sha)=>"{\"type\":\""+type+"\",\"sha\":\""+sha+"\"}";
        string Reference(string type,string sha)=>"{\"ref\":\"refs/tags/"+tag+"\",\"object\":"+GitObject(type,sha)+"}";
        string Annotation(string sha,string target)=>"{\"sha\":\""+sha+"\",\"object\":"+GitObject("commit",target)+"}";
        var fake=new Handler();
        Func<Uri,HttpResponseMessage> normal=u=>u.AbsolutePath.Contains("/git/ref/tags/")?Text(Reference("commit",new string('a',40))):u.Host=="api.github.com"?Text(listing):u.Host=="github.com"?
            Redirect("https://release-assets.githubusercontent.com/"+(u.AbsolutePath.EndsWith(dn)?"descriptor":"zip")):
            u.AbsolutePath=="/descriptor"?Bytes(d):Bytes(z);
        fake.Reply=normal;
        using(var client=new GitHubReleaseClient("WFAS_Tools",2024,Channel.Stable,fake)){
            var offer=await client.CheckAsync(active,CancellationToken.None);
            Check(offer.Descriptor.Identity.Equals(target),"latest numeric stable ignores draft/alpha");
            var package=await client.DownloadAsync(offer,l,CancellationToken.None);
            Check(package.Identity.Equals(target),"GitHub descriptor and verified ZIP");
            Check(fake.Requests[0].AbsolutePath=="/repos/avdeev-dev/Revit_WSAFTools-public/releases","fixed repository");
            Check(fake.Requests.All(x=>x.Scheme=="https"),"HTTPS requests");
            Check(ReleaseDescriptor.Decode(d).Commit==new string('a',40),"canonical release descriptor");
            fake.Reply=u=>Text("["+Row("v2.0.1",false,"")+"]");
            Check(await client.CheckAsync(active,CancellationToken.None)==null,"no newer version");
            fake.Reply=u=>Text("["+Row("v2.0.99-alpha",true,"")+"]");
            Check(await client.CheckAsync(active,CancellationToken.None)==null,"stable excludes alpha");
            fake.Reply=u=>Text("["+stable+","+stable+"]");
            await Reject(()=>client.CheckAsync(active,CancellationToken.None),"duplicate version denied");
            fake.Reply=u=>Text("["+stable+","+Row("v2.0.11",false,"")+"]");
            await Reject(()=>client.CheckAsync(active,CancellationToken.None),"incomplete newest does not downgrade");
            fake.Reply=u=>Text("["+Row(tag,false,Asset(dn,d)+","+Asset(zn,z,"sha256:"+new string('0',64)))+"]");
            // Descriptor bytes required to reach the cross-asset digest gate.
            fake.Reply=u=>u.Host=="api.github.com"?Text("["+Row(tag,false,Asset(dn,d)+","+Asset(zn,z,"sha256:"+new string('0',64)))+"]"):Bytes(d);
            await Reject(()=>client.CheckAsync(active,CancellationToken.None),"cross-asset digest mismatch");
            fake.Reply=u=>u.Host=="api.github.com"?Text("["+stable+"]"):Redirect("https://example.org/asset");
            await Reject(()=>client.CheckAsync(active,CancellationToken.None),"foreign redirect denied");
            fake.Reply=u=>Redirect("https://release-assets.githubusercontent.com/other");
            await Reject(()=>client.CheckAsync(active,CancellationToken.None),"API redirect denied");
            fake.Reply=u=>u.Host=="api.github.com"?Text("["+stable+"]"):Bytes(new byte[d.Length]);
            await Reject(()=>client.CheckAsync(active,CancellationToken.None),"descriptor digest mismatch");
            fake.Reply=u=>new HttpResponseMessage(HttpStatusCode.Forbidden);
            await Reject(()=>client.CheckAsync(active,CancellationToken.None),"rate limit fails closed");
            fake.Reply=u=>u.AbsolutePath.Contains("/git/ref/tags/")?Text(Reference("commit",new string('b',40))):normal(u);
            await Reject(()=>client.CheckAsync(active,CancellationToken.None),"tag commit mismatch denied");
            string annotatedSha=new string('c',40);
            fake.Reply=u=>u.AbsolutePath.Contains("/git/ref/tags/")?Text(Reference("tag",annotatedSha)):
                u.AbsolutePath.Contains("/git/tags/")?Text(Annotation(annotatedSha,new string('a',40))):normal(u);
            Check((await client.CheckAsync(active,CancellationToken.None)).Descriptor.Identity.Equals(target),"annotated tag resolves to exact commit");
            fake.Reply=normal;
            var good=await client.CheckAsync(active,CancellationToken.None);
            fake.Reply=u=>u.AbsolutePath.Contains("/git/ref/tags/")?Text(Reference("commit",new string('b',40))):normal(u);
            await Reject(()=>client.DownloadAsync(good,l,CancellationToken.None),"tag changed after offer denied");
            fake.Reply=u=>u.AbsolutePath.Contains("/git/ref/tags/")?normal(u):Bytes(new byte[z.Length]);
            await Reject(()=>client.DownloadAsync(good,l,CancellationToken.None),"changed archive denied");
            int tagReads=0;
            fake.Reply=u=>u.AbsolutePath.Contains("/git/ref/tags/")?
                Text(Reference("commit",new string(++tagReads==1?'a':'b',40))):normal(u);
            await Reject(()=>client.DownloadAsync(good,l,CancellationToken.None),"tag moved during transfer denied");
            await Reject(()=>client.CheckAsync(Identity(1,Channel.Alpha),CancellationToken.None),"wrong active channel denied");
        }
        var alpha=new Handler();alpha.Reply=u=>Text("["+Row("v2.0.11",false,"")+"]");
        using(var client=new GitHubReleaseClient("WFAS_Tools",2024,Channel.Alpha,alpha))
            Check(await client.CheckAsync(Identity(1,Channel.Alpha),CancellationToken.None)==null,"alpha excludes stable");
        var throttled=new Handler();
        throttled.Reply=u=>{
            var response=new HttpResponseMessage(HttpStatusCode.Forbidden);
            response.Headers.Add("X-RateLimit-Remaining","0");
            response.Headers.Add("X-RateLimit-Reset",DateTimeOffset.UtcNow.AddMinutes(2).ToUnixTimeSeconds().ToString());
            return response;
        };
        using(var client=new GitHubReleaseClient("WFAS_Tools",2024,Channel.Stable,throttled))
            await Reject(()=>client.CheckAsync(active,CancellationToken.None),"quota exhaustion detected");
        using(var client=new GitHubReleaseClient("PBCord",2024,Channel.Stable,throttled)){
            var other=new ReleaseIdentity("PBCord",2024,active.Version,Channel.Stable,active.ArchiveHash,active.LoaderHash,active.CoreHash,active.DependencyHash,active.BootstrapHash,2);
            await Reject(()=>client.CheckAsync(other,CancellationToken.None),"quota cooldown shared across clients");
        }
        Check(throttled.Requests.Count==1,"cooldown prevents repeated API call");
        Console.WriteLine("PASS "+count+" GitHub transport/descriptor assertions; mocked HTTPS, no published release or Revit.");
    }
}
