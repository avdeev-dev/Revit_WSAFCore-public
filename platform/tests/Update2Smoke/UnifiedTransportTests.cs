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

static class UnifiedTransportTests
{
    static int count;
    static void Check(bool yes,string label)
    {
        if(!yes)throw new Exception("Unified transport: "+label);
        count++;Console.WriteLine("PASS unified transport: "+label);
    }
    static async Task Reject(Func<Task> work,string label)
    {
        try{await work();}
        catch(InvalidDataException){Check(true,label);return;}
        catch(IOException){Check(true,label);return;}
        catch(HttpRequestException){Check(true,label);return;}
        catch(ArgumentException){Check(true,label);return;}
        catch(OperationCanceledException){Check(true,label);return;}
        throw new Exception("Expected rejection: "+label);
    }
    sealed class Handler:HttpMessageHandler
    {
        public Func<Uri,HttpResponseMessage> Reply;
        public readonly List<Uri> Requests=new List<Uri>();
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if(request.Method!=HttpMethod.Get||request.Headers.Authorization!=null)throw new Exception("Unexpected method or credentials");
            Requests.Add(request.RequestUri);return Task.FromResult(Reply(request.RequestUri));
        }
    }
    static HttpResponseMessage Bytes(byte[] b)=>new HttpResponseMessage(HttpStatusCode.OK){Content=new ByteArrayContent(b)};
    static HttpResponseMessage Text(string s)=>Bytes(Encoding.UTF8.GetBytes(s));
    static HttpResponseMessage Redirect(string url){var r=new HttpResponseMessage(HttpStatusCode.Redirect);r.Headers.Location=new Uri(url);return r;}
    static string Asset(string name,byte[] b,string digest=null)=>"{\"name\":\""+name+"\",\"state\":\"uploaded\",\"size\":"+b.Length+",\"digest\":\""+(digest??"sha256:"+PackageVerifier.Sha256(b))+"\"}";
    static string Row(string tag,string assets,bool pre=false,bool draft=false)=>"{\"tag_name\":\""+tag+"\",\"draft\":"+(draft?"true":"false")+",\"prerelease\":"+(pre?"true":"false")+",\"assets\":["+assets+"]}";
    internal static async Task Run()
    {
        count=0;
        var layout=PackageTests.L();var files=PackageTests.Files(layout);
        var zip=PackageTests.Zip(files);var h=PackageTests.Hashes(files);
        UnifiedReleaseDescriptor D(int patch,char commit='a',string product="WFAS_Tools",int year=2024)
            =>new UnifiedReleaseDescriptor(product,year,new Version(5,0,patch),new string(commit,40),PackageVerifier.Sha256(zip),
                h[layout.LoaderPath],h[layout.CorePath],PackageVerifier.NonHotDigest(layout,h),h[layout.BootstrapPath],2);
        var active=D(0);var next=D(1);var bytes=next.Encode();
        string stem="WFAS_Tools-v5.0.1-Revit2024",dn=stem+"-release.txt",zn=stem+".zip";
        string assets=Asset(dn,bytes)+","+Asset(zn,zip),latest=Row(next.Tag,assets);
        string Ref(char commit)=>"{\"ref\":\"refs/tags/"+next.Tag+"\",\"object\":{\"type\":\"commit\",\"sha\":\""+new string(commit,40)+"\"}}";
        bool Tag(Uri u)=>u.AbsolutePath.Contains("/git/ref/tags/");
        var handler=new Handler();
        Func<Uri,HttpResponseMessage> normal=u=>Tag(u)?Text(Ref('a')):
            u.Host=="api.github.com"?Text(latest):u.Host=="github.com"?
            Redirect("https://release-assets.githubusercontent.com/"+(u.AbsolutePath.EndsWith(dn)?"descriptor":"zip")):
            u.AbsolutePath=="/descriptor"?Bytes(bytes):Bytes(zip);
        handler.Reply=normal;
        using(var client=new UnifiedGitHubReleaseClient("WFAS_Tools",2024,handler))
        {
            var offer=await client.CheckAsync(active,CancellationToken.None);
            Check(offer!=null&&offer.Descriptor.Encode().SequenceEqual(bytes),"latest exact release");
            Check(handler.Requests[0].AbsolutePath=="/repos/avdeev-dev/Revit_WSAFTools-public/releases/latest","single fixed latest endpoint");
            Check(handler.Requests.All(u=>u.Scheme=="https"),"HTTPS only");
            var verified=await client.DownloadAsync(offer,layout,CancellationToken.None);
            Check(verified.Descriptor.Encode().SequenceEqual(bytes),"GitHub verified archive");
            Check(await client.CheckAsync(next,CancellationToken.None)==null,"same version exact identity");
            handler.Reply=u=>new HttpResponseMessage(HttpStatusCode.NotFound);
            Check(await client.CheckAsync(active,CancellationToken.None)==null,"no published release");
            handler.Reply=u=>Text(Row("v4.9.9",""));
            Check(await client.CheckAsync(active,CancellationToken.None)==null,"no downgrade");
            handler.Reply=u=>Text(Row("v5.0.2-alpha","",true));
            await Reject(()=>client.CheckAsync(active,CancellationToken.None),"prerelease denied");
            handler.Reply=u=>Text(Row("v5.0.2","",false,true));
            await Reject(()=>client.CheckAsync(active,CancellationToken.None),"draft denied");
            handler.Reply=u=>Text(Row("v5.0.2",""));
            await Reject(()=>client.CheckAsync(active,CancellationToken.None),"missing latest assets no fallback");
            handler.Reply=u=>u.Host=="api.github.com"?Text(Row(next.Tag,Asset(dn,bytes)+","+Asset(zn,zip,"sha256:"+new string('0',64)))):normal(u);
            await Reject(()=>client.CheckAsync(active,CancellationToken.None),"cross-asset hash mismatch");
            handler.Reply=u=>u.Host=="api.github.com"?Text(latest):Redirect("https://example.org/asset");
            await Reject(()=>client.CheckAsync(active,CancellationToken.None),"untrusted redirect");
            handler.Reply=u=>Tag(u)?Text(Ref('b')):normal(u);
            await Reject(()=>client.CheckAsync(active,CancellationToken.None),"tag commit mismatch");
            handler.Reply=normal;
            await Reject(()=>client.CheckAsync(D(1,'b'),CancellationToken.None),"same version altered commit");
            await Reject(()=>client.CheckAsync(D(0,product:"PBCord"),CancellationToken.None),"wrong active product");
            handler.Reply=u=>Tag(u)?Text(Ref('b')):normal(u);
            await Reject(()=>client.DownloadAsync(offer,layout,CancellationToken.None),"tag moved after offer");
            int reads=0;
            handler.Reply=u=>Tag(u)?Text(Ref(++reads==1?'a':'b')):normal(u);
            await Reject(()=>client.DownloadAsync(offer,layout,CancellationToken.None),"tag moved during transfer");
        }
        string root=Path.Combine(Path.GetTempPath(),"wfas-unified-"+Guid.NewGuid().ToString("N"));
        string target=Path.Combine(root,"WFAS_Tools","Revit2024"),version=Path.Combine(target,"5.0.1");
        string pointer=Path.Combine(target,"latest.txt"),manifest=Path.Combine(version,dn),archive=Path.Combine(version,zn);
        Directory.CreateDirectory(version);
        try{
            using(var client=new UnifiedFolderReleaseClient(root,"WFAS_Tools",2024)){
                await Reject(()=>client.CheckAsync(active,CancellationToken.None),"missing pointer");
                File.WriteAllBytes(pointer,bytes);
                await Reject(()=>client.CheckAsync(active,CancellationToken.None),"incomplete folder descriptor");
                File.WriteAllBytes(manifest,bytes);
                await Reject(()=>client.CheckAsync(active,CancellationToken.None),"incomplete folder ZIP");
                File.WriteAllBytes(archive,zip);
                var offer=await client.CheckAsync(active,CancellationToken.None);
                Check(offer!=null&&offer.Descriptor.Encode().SequenceEqual(bytes),"channel-free folder layout");
                Check((await client.DownloadAsync(offer,layout,CancellationToken.None)).Descriptor.Encode().SequenceEqual(bytes),"folder verified ZIP");
                File.WriteAllBytes(pointer,D(2).Encode());
                await Reject(()=>client.DownloadAsync(offer,layout,CancellationToken.None),"pointer changed");
                File.WriteAllBytes(pointer,bytes);
                var bad=(byte[])zip.Clone();bad[0]^=1;File.WriteAllBytes(archive,bad);
                await Reject(()=>client.DownloadAsync(offer,layout,CancellationToken.None),"corrupt ZIP");
                File.WriteAllBytes(archive,zip);
                File.WriteAllBytes(manifest,D(1,'b').Encode());
                await Reject(()=>client.CheckAsync(active,CancellationToken.None),"immutable descriptor mismatch");
                File.WriteAllBytes(manifest,bytes);
                File.WriteAllBytes(pointer,D(1,year:2025).Encode());
                await Reject(()=>client.CheckAsync(active,CancellationToken.None),"wrong year");
                File.WriteAllBytes(pointer,D(1,product:"PBCord").Encode());
                await Reject(()=>client.CheckAsync(active,CancellationToken.None),"wrong product");
                File.WriteAllBytes(pointer,active.Encode());
                Check(await client.CheckAsync(next,CancellationToken.None)==null,"folder no downgrade");
                File.WriteAllBytes(pointer,bytes);
                Check(await client.CheckAsync(next,CancellationToken.None)==null,"folder same accepted descriptor");
                await Reject(()=>client.CheckAsync(D(1,'b'),CancellationToken.None),"folder same version altered commit");
                using(var c=new CancellationTokenSource()){c.Cancel();await Reject(()=>client.CheckAsync(active,c.Token),"cancelled folder read");}
            }
            var source=UnifiedUpdateSource.Decode(new UnifiedUpdateSource("Folder",root).Encode());
            using(var client=source.Open("WFAS_Tools",2024))
                Check(client is UnifiedFolderReleaseClient,"source configuration opens unified client");
            using(var client=new UnifiedUpdateSource("GitHub").Open("WFAS_Tools",2024))
                Check(client is UnifiedGitHubReleaseClient,"GitHub source has no catalog branch");
        }finally{Directory.Delete(root,true);}
        Console.WriteLine("PASS "+count+" unified transport assertions; simulated HTTPS and local filesystem only.");
    }
}
