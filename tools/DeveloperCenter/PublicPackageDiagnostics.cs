using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Xml;
using WFAS.HotUpdate;

// The native Developer Center compiler supports C# 5. Keep the two shared
// policy files verbatim; this enum is the matching Core product identity.
namespace WFAS.HotUpdate { public enum PublicProduct { Tools, Calculations, PBCord } }

partial class Center
{
    const int SignedZipLimit=100*1024*1024;

    static byte[] ReadSignedFile(string path,int max)
    {
        SafePath(path);
        using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
        {
            Need(f.Length>0&&f.Length<=max,"Недопустимый размер файла проверки");
            var bytes=new byte[(int)f.Length];int offset=0;
            while(offset<bytes.Length)
            {
                int n=f.Read(bytes,offset,bytes.Length-offset);
                Need(n>0,"Неполный файл проверки");offset+=n;
            }
            Need(f.ReadByte()==-1,"Файл изменился во время чтения");
            return bytes;
        }
    }

    static string SignedDigest(byte[] bytes)
    {
        using(var sha=SHA256.Create())
            return "sha256:"+BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
    }

    static RSAParameters ReadDiagnosticKey(string file)
    {
        var xml=new XmlDocument{XmlResolver=null};
        using(var input=new MemoryStream(ReadSignedFile(file,16384),false))
        using(var reader=XmlReader.Create(input,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=16384}))
            xml.Load(reader);
        var root=xml.DocumentElement;
        Need(root!=null&&root.Name=="RSAKeyValue"&&root.Attributes.Count==0&&
            root.ChildNodes.OfType<XmlElement>().Count()==2,"Требуется только открытый ключ RSA");
        var mod=root.SelectNodes("Modulus");var exp=root.SelectNodes("Exponent");
        Need(mod.Count==1&&exp.Count==1,"Неверный формат открытого ключа");
        return new RSAParameters{Modulus=Convert.FromBase64String(mod[0].InnerText),Exponent=Convert.FromBase64String(exp[0].InnerText)};
    }

    static Version VerifyDiagnosticSignature(byte[] payload,byte[] manifest,byte[] signature,
        PublicProduct product,string y,ReleaseChannel channel,string tag,string commit,string asset,RSAParameters key)
    {
        Version version;
        Need(ReleaseChannelPolicy.TryVersion(tag,false,channel==ReleaseChannel.Alpha,channel,out version),"Неверный тег или канал");
        Need(commit!=new string('0',40),"Не указан утверждённый коммит");
        Need(SignedReleaseManifest.Verify(manifest,signature,key,product,y,channel,tag,commit,asset,
            payload.LongLength,SignedDigest(payload)),"Подпись или идентичность пакета не подтверждена");
        return version;
    }

    // The signed snapshot is the only input to extraction. Never reopen original ZIP.
    static void InspectSignedLayout(byte[] payload,int p,string y,Version version,string root,Action<string> onVerifiedStage=null)
    {
        using(var input=new MemoryStream(payload,false))InspectSignedStream(input,p,y,version,root,onVerifiedStage);
    }

    static void InspectSignedStream(Stream input,int p,string y,Version version,string root,Action<string> onVerifiedStage)
    {
        Need(p>=0&&p<3&&Years.Contains(y),"Неверный продукт или год");
        var required=new HashSet<string>(p==0?Required.Where(x=>!LegacyToolsConfigs.Contains(x,StringComparer.OrdinalIgnoreCase)):
            ManagedFiles[p].Concat(p==1?new[]{"INSTALL.bat","revit_version.txt"}:new string[0]),StringComparer.Ordinal);
        required.Add("SHA256SUMS.txt");
        const string pdb=@"VKiPT_Utilities\VKiPT.Utilities.Core.pdb";
        var seen=new HashSet<string>(StringComparer.Ordinal);bool directorySeen=false;long expanded=0;
        SafePath(root);Directory.CreateDirectory(root);SafePath(root);
        string work=Path.Combine(root,"signed_"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        try
        {
            SafePath(work);
            using(var zip=new ZipArchive(input,ZipArchiveMode.Read,true))
            {
                var worker=WFAS.HotUpdate.MetadataWorkerPackage.VerifyArchive(zip,ProjectIds[p],y,WFAS.HotUpdate.MetadataWorkerPackage.Approved(ProjectIds[p],y));
                required.UnionWith(worker.Select(NormalizeEntry));
                Need(zip.Entries.Count<=required.Count+3,"Слишком много записей ZIP");
                foreach(var entry in zip.Entries)
                {
                    string name=NormalizeEntry(entry.FullName);
                    if(name==ProductFolders[p]+"\\"&&entry.Length==0&&!directorySeen){directorySeen=true;continue;}
                    if(WFAS.HotUpdate.MetadataWorkerPackage.IsDirectoryEntry(name,ProjectIds[p])&&entry.Length==0)continue;
                    Need((required.Contains(name)||(p==0&&name==pdb))&&seen.Add(name),"Неожиданный или повторный файл ZIP");
                    long cap=name.EndsWith(".dll",StringComparison.Ordinal)||name==pdb||worker.Contains(name.Replace('\\','/'),StringComparer.Ordinal)?64L*1024*1024:
                        name.EndsWith(".bat",StringComparison.Ordinal)?1024*1024:16384;
                    Need(entry.Length>0&&entry.Length<=cap&&entry.Length<=256L*1024*1024-expanded,"Недопустимый размер записи ZIP");
                    expanded+=entry.Length;
                    string target=Path.Combine(work,name);
                    Directory.CreateDirectory(Path.GetDirectoryName(target));SafePath(target);
                    using(var src=entry.Open())
                    using(var dst=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    {
                        byte[] buffer=new byte[81920];long written=0;int n;
                        while((n=src.Read(buffer,0,buffer.Length))>0)
                        {
                            Need(n<=entry.Length-written,"Превышен размер записи ZIP");
                            dst.Write(buffer,0,n);written+=n;
                        }
                        Need(written==entry.Length,"Неполная запись ZIP");
                    }
                }
            }
            Need(required.All(seen.Contains),"Неполный подписанный пакет");
            // Keep existing package validator for checksums, IDs and loader versions.
            CheckPackage(work,p,y,version.ToString(3));
            string productName=new[]{"VKiPT Utilities","WFAS Calculations","PBCord"}[p]+" Revit "+y;
            foreach(string rel in ManagedFiles[p].Where(a=>a.EndsWith(".dll")))
            {
                string file=Path.Combine(work,rel);
                Need(AssemblyName.GetAssemblyName(file).Name==Path.GetFileNameWithoutExtension(file)&&
                    FileVersionInfo.GetVersionInfo(file).ProductName==productName,"Неверная идентичность DLL или год Revit");
            }
            CheckDiagnosticAddin(Path.Combine(work,ProductFolders[p]+".addin"),ManagedFiles[p][1],p);
            if(p==0)CheckDiagnosticAddin(Path.Combine(work,"VKiPT_Utilities_B.addin"),@"VKiPT_Utilities\VKiPT.UtilitiesLoader_B.dll",p);
            if(onVerifiedStage!=null)onVerifiedStage(work);
        }
        finally {try{SafePath(work);Directory.Delete(work,true);}catch{}}
    }

    static void CheckDiagnosticAddin(string path,string assembly,int p)
    {
        var doc=new XmlDocument{XmlResolver=null};
        using(var reader=XmlReader.Create(path,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=16384}))doc.Load(reader);
        var root=doc.DocumentElement;
        var nodes=doc.SelectNodes("/RevitAddIns/AddIn");
        Need(root!=null&&root.Name=="RevitAddIns"&&root.ChildNodes.OfType<XmlElement>().Count()==1&&nodes.Count==1,"Неверный манифест Revit");
        var entry=nodes[0];var type=entry.Attributes["Type"];
        Need(type!=null&&type.Value=="Application","Неверный тип манифеста");
        string[] keys={"Assembly","AddInId","FullClassName"};
        string[] values={assembly,new[]{"25502DEA-9555-46FE-A0D2-D3C5572E01CB","c6af4b19-b21e-4f07-a98c-1e5b8c39e52a","9e82b65a-57a7-4dc3-8f2b-ff2e84e80b24"}[p],
            new[]{"VKiPT.Utilities.Loader.App","WFAS.Calculations.App","PBCord.Loader.App"}[p]};
        for(int i=0;i<keys.Length;i++)
        {
            var matches=entry.SelectNodes(keys[i]);
            Need(matches.Count==1,"Неоднозначный манифест Revit");
            string actual=matches[0].InnerText;
            Need(i==0?NormalizeEntry(actual)==values[i]:string.Equals(actual,values[i],i==1?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal),"Неверная идентичность манифеста");
        }
    }

    // Shared target mapping for review and the closed-Revit execution candidate.
    // No downloaded script, arbitrary ZIP path or retired config is installed.
    static Dictionary<string,string> SignedManagedChanges(string stage,int p,string y)
    {
        var changes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        var expected=new HashSet<string>(InstallFiles(p,y),StringComparer.OrdinalIgnoreCase);
        foreach(string rel in ManagedFiles[p])
        {
            if(p==0&&LegacyToolsConfigs.Contains(rel,StringComparer.OrdinalIgnoreCase))continue;
            string file=Path.Combine(stage,rel);SafePath(file);
            Need(expected.Contains(rel)&&File.Exists(file),"Unexpected or missing managed target");
            changes.Add(rel,file);
        }
        if(p==0)
        {
            string pdb=@"VKiPT_Utilities\VKiPT.Utilities.Core.pdb",marker=@"VKiPT_Utilities\revit_version.txt";
            Need(expected.Contains(pdb)&&expected.Contains(marker),"Unexpected Tools target");
            string yearFile=Path.Combine(stage,"revit_version.txt");
            Need(File.Exists(yearFile),"Missing year marker");
            changes.Add(pdb,File.Exists(Path.Combine(stage,pdb))?Path.Combine(stage,pdb):null);
            changes.Add(marker,yearFile);
        }
        var worker=WorkerFiles(stage,p,y);
        foreach(string rel in WorkerTargets(p,y))
        {
            Need(expected.Contains(rel),"Unexpected Worker target");
            changes.Add(rel,worker.Contains(rel,StringComparer.OrdinalIgnoreCase)?Path.Combine(stage,rel):null);
        }
        return changes;
    }

    static Dictionary<string,string> SignedTargetHashes(Dictionary<string,string> changes)
    {
        return changes.ToDictionary(x=>x.Key,x=>x.Value==null?null:Hash(x.Value),StringComparer.OrdinalIgnoreCase);
    }

    static void VerifySignedTargets(string root,Dictionary<string,string> hashes)
    {
        foreach(var pair in hashes)
        {
            string file=Path.Combine(root,pair.Key);SafePath(file);
            Need(pair.Value==null?(!File.Exists(file)&&!Directory.Exists(file)):
                File.Exists(file)&&Hash(file)==pair.Value,"Installed signed bytes do not match the verified plan");
        }
    }

    static Dictionary<string,string> SignedFullReview(byte[] payload,int p,string y,Version version,string root)
    {
        Dictionary<string,string> hashes=null;
        InspectSignedLayout(payload,p,y,version,root,stage=>hashes=SignedTargetHashes(SignedManagedChanges(stage,p,y)));
        Need(hashes!=null,"Missing verified stage");
        return hashes;
    }

    // Explicitly closed until publisher/provenance, queue migration, version
    // checks, installation and rollback are accepted on Windows.
    // No UI/CLI route calls this candidate. Never accept a diagnostic XML key.
    static readonly bool SignedFullExecutionAccepted=false;
    void ApplyAcceptedSignedFull(string zip,int p,string y,ReleaseChannel channel,string tag,string commit)
    {
        Need(SignedFullExecutionAccepted,"Public signed installation has not been accepted");
        Need(p>=0&&p<3&&Years.Contains(y),"Wrong product/year");
        RevitClosed();ConflictCheck(p,y);
        string root=AddinRoot(y);
        Action checkCurrent=()=>{
            RevitClosed();
            // A persisted PBCord core can be newer than the disk baseline.
            // Do not infer a safe version or archive that pointer here.
            if(p==2){
                string hot=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PBCord","HotUpdate",y);
                Need(!File.Exists(Path.Combine(hot,"active.txt"))&&!File.Exists(Path.Combine(hot,"active.txt.bak")),"PBCord persisted core requires separate verified migration");
            }
        };
        checkCurrent();
        string currentPath=Path.Combine(root,ManagedFiles[p][0]);SafePath(currentPath);
        var current=AssemblyName.GetAssemblyName(currentPath).Version;
        var package=PublicSignedReceiver.Receive(zip,(PublicProduct)p,y,channel,tag,commit,current);
        using(var input=package.OpenRead())
            InspectSignedStream(input,p,y,package.Version,Path.Combine(Path.GetTempPath(),"WFAS_PublicInspection"),stage=>{
                if(p!=1&&y=="2024")Need(WorkerFiles(stage,p,y).Length>0,"Approved MetadataWorker required");
                var changes=SignedManagedChanges(stage,p,y);
                var hashes=SignedTargetHashes(changes);
                ApplyManaged(p,y,changes,()=>{
                    RevitClosed();
                    SafePath(currentPath);
                    Need(AssemblyName.GetAssemblyName(currentPath).Version==current,"Installed version changed during review");
                    foreach(var item in changes.Where(x=>x.Value!=null))
                        Need(Hash(item.Value)==hashes[item.Key],"Verified staging file changed");
                },()=>VerifySignedTargets(root,hashes));
            });
    }

    // Explicit developer-only offline diagnostic. No network/provenance or
    // installation authorization is inferred from a caller-supplied key.
    static int InspectSignedPackageCommand(string[] args)
    {
        try
        {
            Need(args.Length==8,"Ожидаются продукт, год, канал, тег, SHA коммита, ZIP и XML открытого ключа");
            int p=Array.IndexOf(ProjectIds,args[1]);
            Need(p>=0&&p<3&&Years.Contains(args[2])&&(args[3]=="Alpha"||args[3]=="Stable"),"Неверный продукт, год или канал");
            var channel=args[3]=="Alpha"?ReleaseChannel.Alpha:ReleaseChannel.Stable;
            string zip=Path.GetFullPath(args[6]);
            var payload=ReadSignedFile(zip,SignedZipLimit);
            var version=VerifyDiagnosticSignature(payload,ReadSignedFile(zip+".manifest",4096),ReadSignedFile(zip+".sig",1024),
                (PublicProduct)p,args[2],channel,args[4],args[5],Path.GetFileName(zip),ReadDiagnosticKey(args[7]));
            var plan=SignedFullReview(payload,p,args[2],version,Path.Combine(Path.GetTempPath(),"WFAS_PublicInspection"));
            MessageBox.Show("Подпись и содержимое пакета проверены по предоставленным данным.\nПлан полной установки: "+plan.Count(x=>x.Value!=null)+" файлов, "+plan.Count(x=>x.Value==null)+" отсутствующих необязательных файлов.\nПроисхождение GitHub и доверие к ключу не подтверждены.\nУстановка не выполнялась.","WFAS — диагностика пакета");
            return 0;
        }
        catch(Exception ex)
        {
            MessageBox.Show("Проверка не пройдена: "+ex.GetType().Name+"\nУстановка не выполнялась.","WFAS — диагностика пакета");
            return 1;
        }
    }

    static void SignedDiagnosticSelfTest(string root)
    {
        byte[] body={1,2,3,4,5};
        string asset="PBCord_v0.7.2_Revit2024.zip",commit=new string('b',40),tag="v0.7.2";
        byte[] manifest=SignedReleaseManifest.Canonical(PublicProduct.PBCord,"2024",ReleaseChannel.Stable,tag,commit,asset,body.Length,SignedDigest(body));
        using(var signer=new RSACryptoServiceProvider(2048,new CspParameters(24)))
        {
            signer.PersistKeyInCsp=false;
            var signature=signer.SignData(manifest,CryptoConfig.MapNameToOID("SHA256"));
            string publicFile=Path.Combine(root,"diagnostic-test-public.xml");
            File.WriteAllText(publicFile,signer.ToXmlString(false));
            var key=ReadDiagnosticKey(publicFile);
            Need(VerifyDiagnosticSignature(body,manifest,signature,PublicProduct.PBCord,"2024",ReleaseChannel.Stable,tag,commit,asset,key)==new Version(0,7,2),"Signed diagnostic fixture");
            bool rejected=false;
            try{VerifyDiagnosticSignature(new byte[]{5,4,3,2,1},manifest,signature,PublicProduct.PBCord,"2024",ReleaseChannel.Stable,tag,commit,asset,key);}
            catch(InvalidOperationException){rejected=true;}
            Need(rejected,"Tampered signed payload rejected");
            rejected=false;
            try{VerifyDiagnosticSignature(body,manifest,signature,PublicProduct.PBCord,"2025",ReleaseChannel.Stable,tag,commit,asset,key);}
            catch(InvalidOperationException){rejected=true;}
            Need(rejected,"Wrong signed year rejected");
            rejected=false;
            try{VerifyDiagnosticSignature(body,manifest,signature,PublicProduct.PBCord,"2024",ReleaseChannel.Stable,tag,new string('c',40),asset,key);}
            catch(InvalidOperationException){rejected=true;}
            Need(rejected,"Wrong approved commit rejected");
            File.WriteAllText(publicFile,"<RSAKeyValue><Modulus>AA==</Modulus><Exponent>AQAB</Exponent><D>AA==</D></RSAKeyValue>");
            rejected=false;try{ReadDiagnosticKey(publicFile);}catch(InvalidOperationException){rejected=true;}
            Need(rejected,"Private key fields rejected");
        }
        // Exercise bounded extraction without constructing or executing real DLLs.
        using(var buffer=new MemoryStream())
        {
            using(var archive=new ZipArchive(buffer,ZipArchiveMode.Create,true))
            using(var entry=archive.CreateEntry("../unexpected.dll").Open())entry.WriteByte(1);
            string work=Path.Combine(root,"signed-inspection");
            bool rejected=false;
            try{SignedFullReview(buffer.ToArray(),2,"2024",new Version(0,7,2),work);}
            catch(InvalidOperationException){rejected=true;}
            catch(InvalidDataException){rejected=true;}
            Need(rejected&&Directory.GetFileSystemEntries(work).Length==0,"Unsafe ZIP rejected and inspection cleaned");
        }
    }
}
