using System;
using System.IO;
using System.Linq;
using WFAS.HotUpdate;
for(int i=0;i<128;i++)
{
    bool B(int n)=>(i&(1<<n))!=0;
    var actual=UpdatePolicy.Evaluate(B(0),B(1),B(2),B(3),B(4),B(5),B(6));
    var expected=(i&7)!=7?UpdateDecision.Reject:(i&56)!=56?UpdateDecision.RestartRequired:B(6)?UpdateDecision.Eligible:UpdateDecision.WaitForIdle;
    if(actual!=expected)throw new Exception("Policy mismatch "+i);
}
using var emptyStream=new MemoryStream(new byte[0]);
if(UpdatePolicy.Sha256(emptyStream)!="e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855")throw new Exception("SHA256 mismatch");
Console.WriteLine("Policy smoke tests passed");

static void Require(bool ok) { if (!ok) throw new Exception("Release channel policy failed"); }
Require(ReleaseChannelPolicy.TryVersion("v4.6.0",false,false,ReleaseChannel.Stable,out var stable) && stable == new Version(4,6,0));
Require(ReleaseChannelPolicy.TryVersion("v4.6.1-alpha",false,true,ReleaseChannel.Alpha,out var alpha) && alpha == new Version(4,6,1));
foreach (var tag in new[]{"v4.6.0-alpha","v4.6.0-beta","v4.6.0\n","v04.6.0","v4.6","v999999999999.0.0"})
    Require(!ReleaseChannelPolicy.TryVersion(tag,false,false,ReleaseChannel.Stable,out _));
Require(!ReleaseChannelPolicy.TryVersion("v4.6.0",true,false,ReleaseChannel.Stable,out _));
Require(!ReleaseChannelPolicy.TryVersion("v4.6.0-alpha",false,false,ReleaseChannel.Alpha,out _));
Require(!ReleaseChannelPolicy.TryVersion("v4.6.0",false,false,ReleaseChannel.Alpha,out _));
Require(!ReleaseChannelPolicy.IsNewer(stable,new Version(4,6,0,0)));
Require(ReleaseChannelPolicy.IsNewer(alpha,stable));
var digest="sha256:"+new string('a',64);
Require(ReleaseChannelPolicy.AssetMetadataMatches("test.zip","test.zip",10,10,digest));
Require(!ReleaseChannelPolicy.AssetMetadataMatches("test.zip","TEST.zip",10,10,digest));
Require(!ReleaseChannelPolicy.AssetMetadataMatches("test.zip","test.zip",11,10,digest));
Require(!ReleaseChannelPolicy.AssetMetadataMatches("test.zip","test.zip",10,10,""));
Require(!ReleaseChannelPolicy.AssetMetadataMatches("../test.zip","../test.zip",10,10,digest));
Console.WriteLine("Release channel smoke tests passed");

static byte[] Json(string s) => System.Text.Encoding.UTF8.GetBytes(s);
string row = "{\"tag_name\":\"v0.7.2\",\"draft\":false,\"prerelease\":false,\"immutable\":true,\"assets\":[{\"name\":\"PBCord_v0.7.2_Revit2024.zip\",\"url\":\"https://api.github.com/repos/avdeev-dev/Revit_PBCord-public/releases/assets/7\",\"size\":20,\"digest\":\"sha256:" + new string('a',64) + "\"}]}";
var found = PublicReleaseCatalog.Select(Json("["+row+"]"),PublicProduct.PBCord,"2024",ReleaseChannel.Stable);
Require(found != null && found.Version == new Version(0,7,2) && found.Immutable);
Require(PublicReleaseCatalog.Select(Json("["+row+"]"),PublicProduct.PBCord,"2024",ReleaseChannel.Alpha) == null);
static void Reject(Action a){try{a();}catch(InvalidDataException){return;}throw new Exception("Invalid release metadata accepted");}
Reject(()=>PublicReleaseCatalog.Select(Json("["+row+","+row+"]"),PublicProduct.PBCord,"2024",ReleaseChannel.Stable));
Reject(()=>PublicReleaseCatalog.Select(Json("["+row+"]"),PublicProduct.PBCord,"2025",ReleaseChannel.Stable));
Reject(()=>PublicReleaseCatalog.Select(Json("["+row.Replace("api.github.com","example.org")+"]"),PublicProduct.PBCord,"2024",ReleaseChannel.Stable));
Reject(()=>PublicReleaseCatalog.Select(Json("["+row.Replace("v0.7.2","v0.7.3").Replace("sha256:","wrong:")+","+row+"]"),PublicProduct.PBCord,"2024",ReleaseChannel.Stable));
Console.WriteLine("Public release catalog smoke tests passed");

using(var signingKey=System.Security.Cryptography.RSA.Create())
{
    signingKey.KeySize=2048;
    var key=signingKey.ExportParameters(false);
    string commit=new string('b',40), asset="PBCord_v0.7.2_Revit2024.zip", checksum="sha256:"+new string('a',64);
    byte[] signed=SignedReleaseManifest.Canonical(PublicProduct.PBCord,"2024",ReleaseChannel.Stable,"v0.7.2",commit,asset,20,checksum);
    byte[] signature=signingKey.SignData(signed,System.Security.Cryptography.HashAlgorithmName.SHA256,System.Security.Cryptography.RSASignaturePadding.Pkcs1);
    Require(SignedReleaseManifest.Verify(signed,signature,key,PublicProduct.PBCord,"2024",ReleaseChannel.Stable,"v0.7.2",commit,asset,20,checksum));
    Require(!SignedReleaseManifest.Verify(signed,signature,key,PublicProduct.PBCord,"2024",ReleaseChannel.Stable,"v0.7.2",new string('c',40),asset,20,checksum));
    Require(!SignedReleaseManifest.Verify(signed,signature,key,PublicProduct.PBCord,"2024",ReleaseChannel.Stable,"v0.7.2",commit,asset,21,checksum));
    Require(!SignedReleaseManifest.Verify(signed,signature,key,PublicProduct.PBCord,"2024",ReleaseChannel.Alpha,"v0.7.2-alpha",commit,asset,20,checksum));
    signature[0]^=1;
    Require(!SignedReleaseManifest.Verify(signed,signature,key,PublicProduct.PBCord,"2024",ReleaseChannel.Stable,"v0.7.2",commit,asset,20,checksum));
}
Console.WriteLine("Signed manifest policy smoke tests passed");

using(var payload = new MemoryStream(new byte[]{1,2,3}))
{
    string sum = "sha256:"+UpdatePolicy.Sha256(payload);
    payload.Position=0;
    Require(PublicPackageDownloader.VerifyPayload(payload,3,sum));
    payload.Position=0;
    Require(!PublicPackageDownloader.VerifyPayload(payload,2,sum));
    Require(!PublicPackageDownloader.VerifyPayload(payload,3,"sha256:"+new string('a',64)));
}
Console.WriteLine("Package payload smoke tests passed");

{
    string approved=new string('b',40), head=new string('c',40), annotated=new string('d',40);
    string tag="v0.7.2";
    string refPath="git/ref/tags/"+tag, tagPath="git/tags/"+annotated, branchPath="branches/Stable";
    string comparePath="compare/"+approved+"..."+head+"?per_page=1";
    string Obj(string sha,string type)=>"{\"sha\":\""+sha+"\",\"type\":\""+type+"\"}";
    string Ref(string name,string sha,string type)=>"{\"ref\":\"refs/tags/"+name+"\",\"object\":"+Obj(sha,type)+"}";
    string Branch(string name,bool protection,string sha)=>"{\"name\":\""+name+"\",\"protected\":"+(protection?"true":"false")+",\"commit\":{\"sha\":\""+sha+"\"}}";
    string Comparison(string status,int ahead,int behind,string baseSha,string mergeSha)=>"{\"status\":\""+status+"\",\"ahead_by\":"+ahead+",\"behind_by\":"+behind+",\"base_commit\":{\"sha\":\""+baseSha+"\"},\"merge_base_commit\":{\"sha\":\""+mergeSha+"\"}}";
    var evidence=new System.Collections.Generic.Dictionary<string,string>(StringComparer.Ordinal)
    {
        [refPath]=Ref(tag,approved,"commit"),[branchPath]=Branch("Stable",true,approved)
    };
    string Verify(ReleaseChannel channel=ReleaseChannel.Stable,string name=null,string expected=null)=>
        ReleaseProvenance.VerifyEvidenceAsync(PublicProduct.PBCord,channel,name??tag,expected??approved,
            path=>System.Threading.Tasks.Task.FromResult(evidence.TryGetValue(path,out var json)?Json(json):throw new InvalidDataException("Missing fixture: "+path))).GetAwaiter().GetResult();
    Require(Verify()==approved); // lightweight tag, exact branch tip
    evidence[branchPath]=Branch("Stable",true,head);
    evidence[comparePath]=Comparison("ahead",1,0,approved,approved);
    Require(Verify()==approved); // tag is an ancestor
    evidence[refPath]=Ref(tag,annotated,"tag");
    evidence[tagPath]="{\"sha\":\""+annotated+"\",\"object\":"+Obj(approved,"commit")+"}";
    Require(Verify()==approved); // annotated tag
    evidence[tagPath]="{\"sha\":\""+annotated+"\",\"object\":"+Obj(annotated,"tag")+"}";
    Reject(()=>Verify()); // cycle
    evidence[tagPath]="{\"sha\":\""+head+"\",\"object\":"+Obj(approved,"commit")+"}";
    Reject(()=>Verify()); // wrong tag object identity
    evidence[refPath]=Ref(tag,head,"commit");
    Reject(()=>Verify()); // retargeted tag
    evidence[refPath]=Ref(tag,approved,"tree");
    Reject(()=>Verify()); // non-commit object
    evidence[refPath]=Ref("v0.7.3",approved,"commit");
    Reject(()=>Verify()); // wrong ref
    evidence[refPath]=Ref(tag,approved,"commit");
    evidence[branchPath]=Branch("Stable",false,head);
    Reject(()=>Verify()); // unprotected branch
    evidence[branchPath]=Branch("Alpha",true,head);
    Reject(()=>Verify()); // branch name mismatch
    evidence[branchPath]=Branch("Stable",true,head);
    evidence[comparePath]=Comparison("diverged",1,1,approved,approved);
    Reject(()=>Verify());
    evidence[comparePath]=Comparison("ahead",1,0,approved,head);
    Reject(()=>Verify()); // false merge base
    evidence[comparePath]=Comparison("ahead",1,0,head,approved);
    Reject(()=>Verify()); // false base commit
    evidence[comparePath]="{}";
    Reject(()=>Verify()); // missing evidence
    evidence[comparePath]=Comparison("ahead",1,0,approved,approved);
    Reject(()=>Verify(ReleaseChannel.Alpha)); // wrong channel
    Reject(()=>Verify(expected:new string('0',40))); // invalid SHA
    evidence.Remove(branchPath);
    Reject(()=>Verify()); // no release branch: never fall back to main
    evidence["git/ref/tags/v0.7.2-alpha"]=Ref("v0.7.2-alpha",approved,"commit");
    evidence["branches/Alpha"]=Branch("Alpha",true,approved);
    Require(Verify(ReleaseChannel.Alpha,"v0.7.2-alpha")==approved);
}
Console.WriteLine("Release provenance fixture checks passed");

{
    byte[] body={1,2,3,4,5};
    string sum;
    using(var ms=new MemoryStream(body)) sum="sha256:"+UpdatePolicy.Sha256(ms);
    string commit=new string('b',40), tag="v0.7.2", asset="PBCord_v0.7.2_Revit2024.zip";
    string json="[{\"tag_name\":\""+tag+"\",\"draft\":false,\"prerelease\":false,\"immutable\":true,\"assets\":[{\"name\":\""+asset+"\",\"url\":\"https://api.github.com/repos/avdeev-dev/Revit_PBCord-public/releases/assets/7\",\"size\":5,\"digest\":\""+sum+"\"}]}]";
    var release=PublicReleaseCatalog.Select(Json(json),PublicProduct.PBCord,"2024",ReleaseChannel.Stable);
    string root=Path.Combine(Path.GetTempPath(),"wfas-handoff-"+Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(root);
    try
    {
        using(var signer=System.Security.Cryptography.RSA.Create())
        using(var wrongSigner=System.Security.Cryptography.RSA.Create())
        {
            signer.KeySize=2048; wrongSigner.KeySize=2048;
            var key=signer.ExportParameters(false);
            string zip=Path.Combine(root,asset);
            var manifest=SignedReleaseManifest.Canonical(PublicProduct.PBCord,"2024",ReleaseChannel.Stable,tag,commit,asset,body.Length,sum);
            var sig=signer.SignData(manifest,System.Security.Cryptography.HashAlgorithmName.SHA256,System.Security.Cryptography.RSASignaturePadding.Pkcs1);
            File.WriteAllBytes(zip,body);File.WriteAllBytes(zip+".manifest",manifest);File.WriteAllBytes(zip+".sig",sig);
            VerifiedPackageSnapshot Inspect()=>VerifiedUpdateHandoff.InspectStaged(zip,release,PublicProduct.PBCord,"2024",ReleaseChannel.Stable,commit,key);
            var snapshot=Inspect();
            // A valid signature from an arbitrary key cannot authorize the pinned receiver.
            Reject(()=>PublicSignedReceiver.Receive(zip,PublicProduct.PBCord,"2024",ReleaseChannel.Stable,tag,commit,new Version(0,7,1)));
            Reject(()=>PublicSignedReceiver.Receive(zip,PublicProduct.PBCord,"2024",ReleaseChannel.Stable,tag,commit,new Version(0,7,2)));
            Require(snapshot.Product==PublicProduct.PBCord && snapshot.RevitYear=="2024" && snapshot.Size==body.Length && snapshot.Digest==sum);
            using(var input=snapshot.OpenRead())
            {
                Require(!input.CanWrite && input.Position==0 && UpdatePolicy.Sha256(input)==sum.Substring(7));
            }
            // Mutating the original file cannot change the previously verified bytes.
            File.WriteAllBytes(zip,new byte[]{5,4,3,2,1});
            Reject(()=>Inspect());
            using(var input=snapshot.OpenRead()) Require(UpdatePolicy.Sha256(input)==sum.Substring(7));
            File.WriteAllBytes(zip,body);
            File.WriteAllBytes(zip+".sig",new byte[]{0});
            Reject(()=>Inspect());
            File.WriteAllBytes(zip+".sig",sig);
            Reject(()=>VerifiedUpdateHandoff.InspectStaged(zip,release,PublicProduct.PBCord,"2024",ReleaseChannel.Stable,commit,wrongSigner.ExportParameters(false)));
            Reject(()=>VerifiedUpdateHandoff.InspectStaged(zip,release,PublicProduct.PBCord,"2025",ReleaseChannel.Stable,commit,key));
            Reject(()=>VerifiedUpdateHandoff.InspectStaged(zip,release,PublicProduct.Tools,"2024",ReleaseChannel.Stable,commit,key));
            Reject(()=>VerifiedUpdateHandoff.InspectStaged(zip,release,PublicProduct.PBCord,"2024",ReleaseChannel.Alpha,commit,key));
            Reject(()=>VerifiedUpdateHandoff.InspectStaged(zip,release,PublicProduct.PBCord,"2024",ReleaseChannel.Stable,new string('c',40),key));
            var altered=(byte[])manifest.Clone();altered[0]^=1;
            File.WriteAllBytes(zip+".manifest",altered);
            Reject(()=>Inspect());
            File.WriteAllBytes(zip+".manifest",manifest);
            File.WriteAllBytes(zip+".manifest",new byte[4097]);
            Reject(()=>Inspect());
            File.WriteAllBytes(zip+".manifest",manifest);
            File.WriteAllBytes(zip,new byte[0]);
            Reject(()=>Inspect());
            File.WriteAllBytes(zip,body);
            Require(Inspect().Size==body.Length);
            var plan=VerifiedUpdateHandoff.PrepareDiagnostic(snapshot,PublicProduct.PBCord,"2024",
                ReleaseChannel.Stable,new Version(0,7,1),true,true);
            Require(plan.Route==PublicUpdateRoute.CloseRevit&&plan.Reason==PublicUpdatePreparationReason.SessionEvidencePending&&!plan.ActivationAuthorized);
            var closed=VerifiedUpdateHandoff.PrepareDiagnostic(snapshot,PublicProduct.PBCord,"2024",
                ReleaseChannel.Stable,new Version(0,7,1),true,false);
            Require(closed.Route==PublicUpdateRoute.FullCandidate&&closed.Reason==PublicUpdatePreparationReason.RevitClosed&&!closed.ActivationAuthorized);
            var wrong=VerifiedUpdateHandoff.PrepareDiagnostic(snapshot,PublicProduct.Tools,"2024",
                ReleaseChannel.Stable,new Version(0,7,1),true,false);
            Require(wrong.Route==PublicUpdateRoute.Reject);
            Reject(()=>VerifiedUpdateHandoff.ExportReviewBundle(wrong,root));
            // All three original inputs can change without altering the retained snapshot.
            File.WriteAllBytes(zip,new byte[]{9});
            File.WriteAllBytes(zip+".manifest",new byte[]{9});
            File.WriteAllBytes(zip+".sig",new byte[]{9});
            string exported=VerifiedUpdateHandoff.ExportReviewBundle(plan,root);
            Require(Path.GetDirectoryName(exported)!=root&&File.ReadAllBytes(exported).SequenceEqual(body));
            Require(File.ReadAllBytes(exported+".manifest").SequenceEqual(manifest));
            Require(File.ReadAllBytes(exported+".sig").SequenceEqual(sig));
            Require(Directory.GetFiles(Path.GetDirectoryName(exported)).Length==3);
            var reopened=VerifiedUpdateHandoff.InspectStaged(exported,release,PublicProduct.PBCord,"2024",ReleaseChannel.Stable,commit,key);
            Require(reopened.Digest==snapshot.Digest);
            Reject(()=>VerifiedUpdateHandoff.InspectStaged(exported,release,PublicProduct.PBCord,"2024",ReleaseChannel.Stable,commit,wrongSigner.ExportParameters(false)));
            File.WriteAllBytes(exported+".sig",new byte[]{0});
            Reject(()=>VerifiedUpdateHandoff.InspectStaged(exported,release,PublicProduct.PBCord,"2024",ReleaseChannel.Stable,commit,key));
            using(var proof=snapshot.OpenSignature())Require(!proof.CanWrite&&proof.Length==sig.Length);
            using(var proof=snapshot.OpenManifest())Require(!proof.CanWrite&&proof.Length==manifest.Length);
            Require(!Directory.EnumerateDirectories(root,"review-writing-*").Any());
            PublicUpdateRoute Route(bool layout=true,bool contract=true,bool loader=true,bool deps=true,bool reviewed=true,bool supports=true,bool open=true,bool idle=true,
                PublicProduct product=PublicProduct.PBCord,string year="2024",ReleaseChannel installedChannel=ReleaseChannel.Stable,Version installed=null)=>
                VerifiedUpdateHandoff.Recommend(snapshot,product,year,installedChannel,installed??new Version(0,7,1),layout,contract,loader,deps,reviewed,supports,open,idle);
            Require(Route()==PublicUpdateRoute.HotCandidate);
            Require(Route(idle:false)==PublicUpdateRoute.WaitForIdle);
            Require(Route(contract:false)==PublicUpdateRoute.CloseRevit);
            Require(Route(loader:false)==PublicUpdateRoute.CloseRevit);
            Require(Route(deps:false)==PublicUpdateRoute.CloseRevit);
            Require(Route(reviewed:false)==PublicUpdateRoute.CloseRevit);
            Require(Route(supports:false)==PublicUpdateRoute.CloseRevit);
            Require(Route(installedChannel:ReleaseChannel.Alpha)==PublicUpdateRoute.CloseRevit);
            Require(Route(open:false)==PublicUpdateRoute.FullCandidate);
            Require(Route(layout:false)==PublicUpdateRoute.Reject);
            Require(Route(product:PublicProduct.Tools)==PublicUpdateRoute.Reject);
            Require(Route(year:"2025")==PublicUpdateRoute.Reject);
            Require(Route(installed:new Version(0,7,2,0))==PublicUpdateRoute.Reject);
            Require(Route(installed:new Version(0,7,3))==PublicUpdateRoute.Reject);
        }
    }
    finally { Directory.Delete(root,true); }
}
Console.WriteLine("Verified update handoff fixture checks passed");

{
    // Synthetic archives: validate structural rejection before any DLL execution.
    // Positive real-assembly fixtures must be built for each supported Revit target.
    string root=Path.Combine(Path.GetTempPath(),"wfas-pair-"+Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(root);
    try
    {
        foreach(var product in new[]{PublicProduct.PBCord,PublicProduct.Calculations})
        {
            bool pb=product==PublicProduct.PBCord;
            string folder=pb?"PBCord":"WFAS_Calculations";
            string core=folder+"/"+(pb?"PBCord":"WFAS.Calculations.Core")+".dll";
            string loader=folder+"/"+(pb?"PBCord.Loader":"WFAS.Calculations.Loader")+".dll";
            string addin=folder+".addin";
            string addinText="<RevitAddIns><AddIn Type=\"Application\"><Assembly>"+loader+"</Assembly><AddInId>"+
                (pb?"9e82b65a-57a7-4dc3-8f2b-ff2e84e80b24":"c6af4b19-b21e-4f07-a98c-1e5b8c39e52a")+
                "</AddInId><FullClassName>"+(pb?"PBCord.Loader.App":"WFAS.Calculations.App")+"</FullClassName></AddIn></RevitAddIns>";
            var version=pb?new Version(0,7,2):new Version(0,6,7);
            System.Collections.Generic.Dictionary<string,byte[]> Contents()
            {
                var files=new System.Collections.Generic.Dictionary<string,byte[]>(StringComparer.Ordinal)
                {
                    [core]=new byte[]{77,90,0,1},[loader]=new byte[]{77,90,0,2},[addin]=Json(addinText)
                };
                if(!pb){files["INSTALL.bat"]=Json("@echo off\r\n");files["revit_version.txt"]=Json("2024\r\n");}
                return files;
            }
            void AddManifest(System.Collections.Generic.Dictionary<string,byte[]> files)
            {
                var manifest=new System.Text.StringBuilder();
                foreach(var pair in files)
                {
                    using(var input=new MemoryStream(pair.Value))
                        manifest.Append(UpdatePolicy.Sha256(input)).Append('|').Append(pair.Key).Append('\n');
                }
                files["SHA256SUMS.txt"]=Json(manifest.ToString());
            }
            void RejectArchive(System.Collections.Generic.Dictionary<string,byte[]> files,string message,string duplicate=null)
            {
                using(var archive=new MemoryStream())
                {
                    using(var zip=new System.IO.Compression.ZipArchive(archive,System.IO.Compression.ZipArchiveMode.Create,true))
                    {
                        void Write(string name,byte[] bytes)
                        {
                            using(var output=zip.CreateEntry(name).Open())output.Write(bytes,0,bytes.Length);
                        }
                        foreach(var pair in files)Write(pair.Key,pair.Value);
                        if(duplicate!=null)Write(duplicate,files[duplicate]);
                    }
                    archive.Position=0;
                    bool rejected=false;
                    try{PublicPairPackageInspector.ValidateArchive(archive,product,"2024",version,root);}
                    catch(InvalidDataException ex){rejected=ex.Message==message;}
                    Require(rejected);
                }
                Require(Directory.GetFileSystemEntries(root).Length==0);
            }
            var files=Contents();AddManifest(files);
            RejectArchive(files,"Unexpected or duplicate archive entry.",core);
            files=Contents();AddManifest(files);files["../outside.dll"]=new byte[]{1};
            RejectArchive(files,"Unexpected or duplicate archive entry.");
            files=Contents();AddManifest(files);files.Remove(loader);
            RejectArchive(files,"Incomplete package.");
            files=Contents();AddManifest(files);files[core]=new byte[]{77,90,1,1};
            RejectArchive(files,"Inner checksum mismatch.");
            files=Contents();AddManifest(files);files["SHA256SUMS.txt"]=Json("wrong|"+core+"\n");
            RejectArchive(files,"Invalid checksum row.");
            files=Contents();AddManifest(files);files["SHA256SUMS.txt"]=Json(new string('a',64)+"|"+core+"\n");
            RejectArchive(files,"Incomplete checksum manifest.");
            files=Contents();files[addin]=Json(addinText.Replace(loader,"other.dll"));AddManifest(files);
            RejectArchive(files,"Wrong Revit manifest identity.");
            files=Contents();files[addin]=Json("<!DOCTYPE RevitAddIns [<!ENTITY test 'x'>]>"+addinText);AddManifest(files);
            RejectArchive(files,"Invalid Revit manifest.");
            files=Contents();files[addin]=Json(new string('x',16385));AddManifest(files);
            RejectArchive(files,"Archive entry size exceeds limit.");
            if(!pb)
            {
                files=Contents();files["revit_version.txt"]=Json("2025");AddManifest(files);
                RejectArchive(files,"Wrong Revit year marker.");
            }
        }
    }
    finally { Directory.Delete(root,true); }
}
Console.WriteLine("Pair package rejection fixture checks passed");

{
    string root=Path.Combine(Path.GetTempPath(),"wfas-compat-"+Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(root);
    try
    {
        foreach(var product in new[]{PublicProduct.Tools,PublicProduct.PBCord,PublicProduct.Calculations})
        {
            string folder=product==PublicProduct.Tools?"VKiPT_Utilities":product==PublicProduct.PBCord?"PBCord":"WFAS_Calculations";
            string loader=product==PublicProduct.Tools?"VKiPT.Utilities.dll":product==PublicProduct.PBCord?"PBCord.Loader.dll":"WFAS.Calculations.Loader.dll";
            string core=product==PublicProduct.Tools?"VKiPT.Utilities.Core.dll":product==PublicProduct.PBCord?"PBCord.dll":"WFAS.Calculations.Core.dll";
            string dir=Path.Combine(root,folder);Directory.CreateDirectory(dir);
            string loaderFile=Path.Combine(dir,loader),coreFile=Path.Combine(dir,core),addinFile=Path.Combine(root,folder+".addin");
            File.WriteAllBytes(loaderFile,new byte[]{1,2,3});File.WriteAllBytes(coreFile,new byte[]{4,5,6});File.WriteAllBytes(addinFile,new byte[]{7});
            byte[] Archive(bool duplicate=false,bool worker=false)
            {
                using(var memory=new MemoryStream())
                {
                    using(var zip=new System.IO.Compression.ZipArchive(memory,System.IO.Compression.ZipArchiveMode.Create,true))
                    {
                        void Add(string name,byte[] data){using(var output=zip.CreateEntry(name).Open())output.Write(data,0,data.Length);}
                        Add(folder+"/"+loader,new byte[]{1,2,3});Add(folder+"/"+core,new byte[]{4,5,9});Add(folder+".addin",new byte[]{7});
                        if(duplicate)Add((folder+"/"+loader).ToUpperInvariant(),new byte[]{1});
                        if(worker){Add(folder+"/MetadataWorker/WFAS.MetadataWorker.exe",new byte[]{8});Add(folder+"/MetadataWorker/WFAS.MetadataWorker.exe.config",new byte[]{9});}
                    }
                    return memory.ToArray();
                }
            }
            PublicCompatibilityReport Probe(string year=null,bool worker=false)
            {
                using(var stream=new MemoryStream(Archive(false,worker),false))return PublicCompatibilityProbe.CompareArchive(stream,product,root,year);
            }
            var match=Probe();
            Require(match.Loader==CompatibilityFileState.Identical&&match.Addin==CompatibilityFileState.Identical&&match.Core==CompatibilityFileState.Changed);
            Require(!match.RestartRequiredByFileEvidence&&!match.CandidateContractVerified&&!match.DependencyGraphVerified&&!match.LoadedLoaderVerified&&!match.HotActivationAuthorized);
            Require(match.Worker==CompatibilityFileState.NotApplicable);
            if(product!=PublicProduct.Calculations)
            {
                Require(Probe("2024").Worker==CompatibilityFileState.Missing&&Probe("2024").RestartRequiredByFileEvidence);
                Require(Probe("2024",true).Worker==CompatibilityFileState.Missing);
                string workerDir=Path.Combine(dir,"MetadataWorker");Directory.CreateDirectory(workerDir);
                File.WriteAllBytes(Path.Combine(workerDir,"WFAS.MetadataWorker.exe"),new byte[]{8});
                File.WriteAllBytes(Path.Combine(workerDir,"WFAS.MetadataWorker.exe.config"),new byte[]{9});
                Require(Probe("2024",true).Worker==CompatibilityFileState.Identical&&!Probe("2024",true).HotActivationAuthorized);
                Require(Probe("2027").Worker==CompatibilityFileState.Changed);
                File.WriteAllBytes(Path.Combine(workerDir,"WFAS.MetadataWorker.exe"),new byte[]{0});
                Require(Probe("2024",true).Worker==CompatibilityFileState.Changed&&Probe("2024",true).RestartRequiredByFileEvidence);
                Directory.Delete(workerDir,true);
            }
            else Require(Probe("2024").Worker==CompatibilityFileState.NotApplicable);
            File.WriteAllBytes(loaderFile,new byte[]{1,2,4});
            Require(Probe().Loader==CompatibilityFileState.Changed&&Probe().RestartRequiredByFileEvidence);
            File.WriteAllBytes(loaderFile,new byte[]{1,2,3});
            File.Delete(addinFile);
            Require(Probe().Addin==CompatibilityFileState.Missing&&Probe().RestartRequiredByFileEvidence);
            File.WriteAllBytes(addinFile,new byte[]{7});
            string extra=Path.Combine(dir,"extra.dll");File.WriteAllBytes(extra,new byte[]{1});
            Require(Probe().ExtraDllsObserved&&Probe().RestartRequiredByFileEvidence);
            File.Delete(extra);
            File.Delete(loaderFile);Directory.CreateDirectory(loaderFile);
            Require(Probe().Loader==CompatibilityFileState.Unknown&&!Probe().HotActivationAuthorized);
            Directory.Delete(loaderFile);
            using(var input=new MemoryStream(Archive(true),false))
                Reject(()=>PublicCompatibilityProbe.CompareArchive(input,product,root));
        }
    }
    finally{Directory.Delete(root,true);}
}
Console.WriteLine("Public compatibility disk evidence checks passed");

{
    var release=new Version(4,5,13);
    var pinned=new Version(4,5,12,0);
    Require(ToolsLoaderVersionPolicy.Matches(pinned,release,true,true));
    Require(ToolsLoaderVersionPolicy.Matches(new Version(4,5,13,0),release,false,true));
    Require(ToolsLoaderVersionPolicy.Matches(new Version(4,5,13,0),release,true,false));
    Require(!ToolsLoaderVersionPolicy.Matches(pinned,release,true,false));
    Require(!ToolsLoaderVersionPolicy.Matches(pinned,release,false,true));
    Require(!ToolsLoaderVersionPolicy.Matches(new Version(4,5,11,0),release,true,true));
    Require(!ToolsLoaderVersionPolicy.Matches(new Version(4,5,14,0),release,true,true));
    Require(!ToolsLoaderVersionPolicy.Matches(new Version(4,5,12,1),release,true,true));
    Require(!ToolsLoaderVersionPolicy.Matches(new Version(4,5,12),release,true,true));
    Require(!ToolsLoaderVersionPolicy.Matches(pinned,new Version(4,5,13,1),true,true));
    Require(!ToolsLoaderVersionPolicy.Matches(null,release,true,true));
    Require(!ToolsLoaderVersionPolicy.Matches(new Version(0,0,0,0),new Version(0,0,0),true,true));
}
Console.WriteLine("Tools independent loader version policy checks passed");

{
    System.Reflection.Assembly Fixture(string product,string revision,string year,bool duplicate=false,bool omitSchema=false)
    {
        var a=System.Reflection.Emit.AssemblyBuilder.DefineDynamicAssembly(
            new System.Reflection.AssemblyName("HotContractFixture_"+Guid.NewGuid().ToString("N")),
            System.Reflection.Emit.AssemblyBuilderAccess.Run);
        var ctor=typeof(System.Reflection.AssemblyMetadataAttribute).GetConstructor(new[]{typeof(string),typeof(string)});
        void Add(string key,string value)=>a.SetCustomAttribute(new System.Reflection.Emit.CustomAttributeBuilder(ctor,new object[]{key,value}));
        if(!omitSchema)Add("WFASHotContractSchema","1");
        Add("WFASHotContractProduct",product);Add("WFASHotContractRevision",revision);Add("RevitVersion",year);
        if(duplicate)Add("WFASHotContractRevision",revision);
        return a;
    }
    var tools=Fixture("WFAS_Tools","1","2024");
    var pb=Fixture("PBCord","2","2024");
    Require(HotContractRuntimeGate.MatchesAssembly(tools,"WFAS_Tools","2024"));
    Require(HotContractRuntimeGate.MatchesAssembly(pb,"PBCord","2024"));
    Require(!HotContractRuntimeGate.MatchesAssembly(tools,"PBCord","2024"));
    Require(!HotContractRuntimeGate.MatchesAssembly(tools,"WFAS_Tools","2025"));
    Require(!HotContractRuntimeGate.MatchesAssembly(Fixture("WFAS_Tools","2","2024"),"WFAS_Tools","2024"));
    Require(!HotContractRuntimeGate.MatchesAssembly(Fixture("PBCord","2","2024",duplicate:true),"PBCord","2024"));
    Require(!HotContractRuntimeGate.MatchesAssembly(Fixture("PBCord","2","2024",omitSchema:true),"PBCord","2024"));
    Require(!HotContractRuntimeGate.MatchesAssembly(null,"PBCord","2024"));
    Require(HotContractRuntimeGate.SameDirectReferences(typeof(HotContractRuntimeGate).Assembly,typeof(HotContractRuntimeGate).Assembly));
    Require(!HotContractRuntimeGate.SameDirectReferences(null,typeof(HotContractRuntimeGate).Assembly));
}
Console.WriteLine("Runtime hot contract gate fixture checks passed");
