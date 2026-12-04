using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

partial class Center {
 // Direct Windows/.NET build adapter. No shell scripts or policy overrides.
 void NativeRun(string exe,string args,string src){
   string result;Run(exe,args,src,Encoding.UTF8,true,out result);
 }
 void NativeDotnet(string args,string src){NativeRun("dotnet.exe",args,src);}
 void NativePython(string args,string src){NativeRun("python.exe","-X utf8 "+args,src);}
 void NativePbTests(string src,string y){
   NativePython("tests/static_check.py",src);
   NativePython("tests/HotUpdateSmoke/extract_storage.py",src);
   string tf=y=="2024"?"net48":y=="2027"?"net10.0":"net8.0";
   const string test="tests/HotUpdateSmoke";
   NativeDotnet("build "+test+"/HotUpdateSmoke.csproj -c Release -o "+test+"/host -p:TestTargetFramework="+tf,src);
   string host=Path.Combine(src,test,"host","HotUpdateSmoke."+(tf=="net48"?"exe":"dll"));
   Need(File.Exists(host),"Missing HotUpdateSmoke host");
   string wrong=y=="2024"?"2025":"2024";
   string[][] fixtures={
     new[]{"base","1.0.0",y,"2","BASE"},
     new[]{"next","2.0.0",y,"2","NEXT"},
     new[]{"wrongyear","3.0.0",wrong,"2","YEAR"},
     new[]{"wrongcontract","3.0.0",y,"1","CONTRACT"},
     new[]{"broken","4.0.0",y,"2","BROKEN"},
     new[]{"execfailure","5.0.0",y,"2","EXECFAIL"}
   };
   foreach(var f in fixtures)NativeDotnet("build "+test+"/Fixture/Fixture.csproj -c Release -t:Rebuild -o "+test+"/fixtures/"+f[0]+" -p:TestTargetFramework="+tf+" "+Q("-p:HostDll="+host)+" -p:Version="+f[1]+" -p:FixtureYear="+f[2]+" -p:FixtureContract="+f[3]+" -p:DefineConstants="+f[4],src);
   string arguments=Q(Path.Combine(src,test,"fixtures"))+" "+y;
   if(tf=="net48")NativeRun(host,arguments,src);else NativeDotnet(Q(host)+" "+arguments,src);
   foreach(string suite in new[]{"GeometrySmoke","RuntimeSmoke","SourceImportSmoke","ProductSmoke"})
     NativeDotnet("run --project tests/PlatformSmoke/"+suite+"/"+suite+".csproj -c Release -p:TestTargetFramework="+tf,src);
 }
 void NativeProductBuild(string src,int p,string y,string v,string sha){
   string outdir=Path.Combine(src,"ci-output");
   if(p==0)outdir=Path.Combine(outdir,"Revit"+y);
   Directory.CreateDirectory(outdir);
   var report=Path.Combine(outdir,"BUILD_REPORT.txt");
   File.WriteAllLines(report,new[]{"Product="+ProjectIds[p],"Version="+v+"; Revit="+y+"; Commit="+sha,"Native local adapter; no deployment."},Encoding.UTF8);
   try{
     if(p==2){
       Need(File.Exists(Path.Combine(src,"tools","validate-revit.ps1")),"PBCord acceptance requires the 0.7.1 validation contract.");
       NativePbTests(src,y);
     }else{
       var suites=p==0?new[]{@"tools\network-tests\NetworkTests.csproj",@"tools\icon-tests\IconTests.csproj"}:new[]{@"tests\Calculations\Checks.csproj"};
       foreach(string suite in suites){Need(File.Exists(Path.Combine(src,suite)),"Missing test: "+suite);NativeDotnet("run --project "+Q(suite)+" -c Release",src);}
     }
     File.AppendAllText(report,"PASS: regression suites"+Environment.NewLine);
     string args=" -c Release -p:RevitVersion="+y+" -p:DeployToRevit=false --no-incremental";
     foreach(string project in LocalProjects[p])NativeDotnet("build "+Q(project)+args,src);
     string stage=Path.Combine(src,"native-package");
     Directory.CreateDirectory(stage);
     string loaderVersion=v;
     bool toolsPinned=p==0&&File.Exists(Path.Combine(src,"src","Loader","VERSION.txt"));
     if(p==2||toolsPinned){
       loaderVersion=File.ReadAllText(Path.Combine(src,"src","Loader","VERSION.txt")).Trim();
       Need(Regex.IsMatch(loaderVersion,@"\A\d+\.\d+\.\d+\z")&&new Version(loaderVersion)<=new Version(v),"Invalid pinned loader version");
       if(toolsPinned)Need(WFAS.HotUpdate.ToolsLoaderVersionPolicy.Matches(new Version(loaderVersion+".0"),new Version(v),true,true),"Unsupported Tools loader version");
     }
     for(int k=0;k<2;k++){
       string rel=ManagedFiles[p][k],dll=Path.GetFileName(rel),projectDir=Path.GetDirectoryName(LocalProjects[p][k])??"";
       string bin=Path.Combine(src,projectDir,"bin","Release",y);
       string input=Path.Combine(bin,dll);
       Need(File.Exists(input),"Missing built assembly: "+input);
       Need(System.Reflection.AssemblyName.GetAssemblyName(input).Version.ToString()==(k==1?loaderVersion:v)+".0","Assembly version mismatch: "+input);
       CopyFileTo(input,Path.Combine(stage,rel));
       if(p==0&&k==0&&File.Exists(Path.Combine(bin,Path.ChangeExtension(dll,".pdb"))))CopyFileTo(Path.Combine(bin,Path.ChangeExtension(dll,".pdb")),Path.Combine(stage,ProductFolders[p],Path.ChangeExtension(dll,".pdb")));
     }
     CopyFileTo(Path.Combine(src,ProductFolders[p]+".addin"),Path.Combine(stage,ProductFolders[p]+".addin"));
     if(p!=2){
       File.WriteAllText(Path.Combine(stage,"revit_version.txt"),y,Encoding.ASCII);
       CopyFileTo(Path.Combine(src,"tools","install.bat"),Path.Combine(stage,"INSTALL.bat"));
     }
     if(p==0){
       CopyFileTo(Path.Combine(src,"VKiPT_Utilities_B.addin"),Path.Combine(stage,"VKiPT_Utilities_B.addin"));
       CopyFileTo(Path.Combine(src,"tools","uninstall.bat"),Path.Combine(stage,"UNINSTALL.bat"));
       CopyFileTo(Path.Combine(src,"tools","rollback.bat"),Path.Combine(stage,"ROLLBACK.bat"));
       string legacyIni=Path.Combine(src,"config","github.template.ini"),legacyPermissions=Path.Combine(src,"config","permissions.json");
       if(LegacyToolsPair(legacyIni,legacyPermissions)){
         CopyFileTo(legacyIni,Path.Combine(stage,ProductFolders[p],"github.ini"));
         CopyFileTo(legacyPermissions,Path.Combine(stage,ProductFolders[p],"permissions.json"));
       }
     }
     // Use the shared compiled policy, and require the exact matching product
     // policy source before attaching. No Python required for Worker staging.
     if(p!=1&&y=="2024"){
       string policyPath=Path.Combine(src,p==0?@"src\Shared\MetadataWorkerPackage.cs":@"src\Loader\PublicUpdate\MetadataWorkerPackage.cs");
       Need(File.Exists(policyPath),"Missing product Worker policy");
       string policy=File.ReadAllText(policyPath);
       string pinName=p==0?"Tools2024Pins":"PBCord2024Pins";
       var matches=Regex.Matches(policy,@"\bconst\s+string\s+"+pinName+@"\s*=\s*""([^""]*)""\s*;");
       var pins=WFAS.HotUpdate.MetadataWorkerPackage.Approved(ProjectIds[p],y);
       string expected=String.Concat(pins.OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>x.Value+"|"+x.Key+@"\n"));
       Need(matches.Count==1&&matches[0].Groups[1].Value==expected,"Product and Developer Center Worker policy differ");
       string runtime=Read("WORKER_RUNTIME_2024","");
       Need(!string.IsNullOrWhiteSpace(runtime),"Specify reviewed WORKER_RUNTIME_2024 before packaging");
       WFAS.HotUpdate.MetadataWorkerPackage.AttachReviewedRuntime(stage,runtime,ProjectIds[p],y);
     }
     if(WorkerTargets(p,y).Length>0)
       Need(WorkerFiles(stage,p,y).Length>0,"Approved MetadataWorker missing from native build");
     File.AppendAllText(report,"WorkerState="+(p==1||y!="2024"?"not-applicable":WorkerFiles(stage,p,y).Length==0?"legacy-review-only":"approved-closure")+Environment.NewLine+"PublicReleaseApproved=false"+Environment.NewLine);
     WriteNativeManifest(stage);
     CheckPackage(stage,p,y,v);
     if(toolsPinned){
       string loader=Path.Combine(src,"src","Loader","bin","Release",y,"VKiPT.Utilities.dll");
       string before=Hash(loader);
       NativeDotnet("build "+Q(LocalProjects[p][1])+args+" -p:PluginVersion=99.99.99",src);
       Need(Hash(loader)==before,"Pinned Tools loader SHA256 changed during core-version-only rebuild");
       File.AppendAllText(report,"PASS: Tools loader pin"+Environment.NewLine);
     }
     string zip=Path.Combine(outdir,ZipPrefixes[p]+"_v"+v+"_Revit"+y+".zip");
     ZipFile.CreateFromDirectory(stage,zip);
     File.WriteAllText(Path.Combine(outdir,"SHA256.txt"),Hash(zip)+"  "+Path.GetFileName(zip)+Environment.NewLine,Encoding.ASCII);
     if(p==2){
       string loader=Path.Combine(src,"src","Loader","bin","Release",y,"PBCord.Loader.dll");
       string before=Hash(loader);
       NativeDotnet("build "+Q(LocalProjects[p][1])+args+" -p:PluginVersion=99.99.99",src);
       Need(Hash(loader)==before,"Pinned loader SHA256 changed during core-version-only rebuild");
       NativePython("tests/verify_package.py "+y,src);
       File.AppendAllText(report,"PASS: loader pin and Python ZIP verification"+Environment.NewLine);
     }
     File.AppendAllText(report,"PASS: build and package; real Revit tests not performed."+Environment.NewLine);
   }catch(Exception ex){File.AppendAllText(report,"FAIL: "+ex.Message+Environment.NewLine);throw;}
 }
 static void WriteNativeManifest(string root){
   string manifest=Path.Combine(root,"SHA256SUMS.txt");
   Need(!File.Exists(manifest),"Existing manifest");
   File.WriteAllLines(manifest,Directory.GetFiles(root,"*",SearchOption.AllDirectories).OrderBy(x=>x,StringComparer.Ordinal).Select(x=>Hash(x)+"|"+x.Substring(root.Length+1)).ToArray(),new UTF8Encoding(false));
 }
 static void VerifyNativeManifest(string root){
   string manifest=Path.Combine(root,"SHA256SUMS.txt");
   var expected=new HashSet<string>(Directory.GetFiles(root,"*",SearchOption.AllDirectories).Where(x=>!x.Equals(manifest,StringComparison.OrdinalIgnoreCase)).Select(x=>x.Substring(root.Length+1)),StringComparer.OrdinalIgnoreCase);
   foreach(string line in File.ReadAllLines(manifest)){
     string[] parts=line.Split('|');
     Need(parts.Length==2&&Regex.IsMatch(parts[0],@"\A[a-fA-F0-9]{64}\z")&&expected.Remove(NormalizeEntry(parts[1])),"Invalid portable manifest");
     Need(Hash(Path.Combine(root,NormalizeEntry(parts[1]))).Equals(parts[0],StringComparison.OrdinalIgnoreCase),"Portable SHA256 mismatch: "+parts[1]);
   }
   Need(expected.Count==0,"Incomplete portable manifest");
 }
 // .NET Framework legacy path limits: validate before opening/extracting a file.
 static void CheckPortableFilePath(string path){
   int parent=path.LastIndexOf(Path.DirectorySeparatorChar);
   Need(path.Length<260&&parent<248,"Portable path too long ("+path.Length+" chars): "+path);
 }
 static void CheckPortableArchivePaths(string zip,string root){
   using(var archive=ZipFile.OpenRead(zip)){
     foreach(var entry in archive.Entries){
       string relative=NormalizeEntry(entry.FullName);
       if(relative.EndsWith(@"\"))continue;
       CheckPortableFilePath(root.TrimEnd('\\')+"\\"+relative);
     }
   }
 }
 static void NativePackagingSelfTest(string root){
   CheckPortableFilePath(@"C:\"+new string('a',240)+@"\x");
   bool longRejected=false;try{CheckPortableFilePath(@"C:\"+new string('a',246)+@"\x");}catch(InvalidOperationException){longRejected=true;}
   Need(longRejected,"Portable directory length must be checked before extraction");
   string stage=Path.Combine(root,"native-test");
   Directory.CreateDirectory(stage);
   File.WriteAllText(Path.Combine(stage,"file.txt"),"test");
   WriteNativeManifest(stage);VerifyNativeManifest(stage);
   File.AppendAllText(Path.Combine(stage,"file.txt"),"changed");
   bool rejected=false;try{VerifyNativeManifest(stage);}catch(InvalidOperationException){rejected=true;}
   Need(rejected,"Native manifest must reject changed files");
 }
 // Only approved, pinned upstream archives. No execution of downloaded scripts.
 static string PinnedArchive(string cache,string name,string url,string digest,bool offline,string work){
   string path=Path.Combine(cache,name);
   SafePath(path);
   if(!File.Exists(path)){
     Need(!offline,"Approved archive missing: "+path);
     string tmp=Path.Combine(work,name);
     using(var client=new WebClient()){client.Headers[HttpRequestHeader.UserAgent]="WFAS-Developer-Center";client.DownloadFile(url,tmp);}
     Need(Hash(tmp).Equals(digest,StringComparison.OrdinalIgnoreCase),"Upstream SHA256 mismatch: "+name);
     try{File.Move(tmp,path);}catch(IOException){if(!File.Exists(path))throw;}
   }
   Need(Hash(path).Equals(digest,StringComparison.OrdinalIgnoreCase),"Cached SHA256 mismatch: "+name);
   return path;
 }
 static void CopyNativeLicenses(string source,string target){
   foreach(string file in Directory.GetFiles(source,"*",SearchOption.AllDirectories))
     if(Regex.IsMatch(Path.GetFileName(file),@"\A(COPYING|LICENSE|NOTICE)(\..*)?\z",RegexOptions.IgnoreCase))
       {string destination=Path.Combine(target,file.Substring(source.Length+1));CheckPortableFilePath(destination);CopyFileTo(file,destination);}
 }
 static int PackagePortable(string[] args){
   string source=AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
   File.WriteAllText(Path.Combine(source,"PACKAGE_PORTABLE_ARGS.log"),string.Join("|",args??new string[0]));
   string log=Path.Combine(source,"PACKAGE_PORTABLE.log"),work=null,phase="initialization";
   try{
     bool offline=args.Contains("--no-download"),zipOnly=args.Contains("--zip-only");
     string output=null;
     for(int i=0;i<args.Length;i++){
       if(args[i]=="--output"){Need(i+1<args.Length,"Missing output");output=args[++i];}
       else Need(args[i]=="--no-download"||args[i]=="--zip-only","Unknown packaging argument");
     }
     File.WriteAllText(log,"Native Portable packaging"+Environment.NewLine,Encoding.UTF8);
     string v=File.ReadAllText(Path.Combine(source,"VERSION.txt")).Trim();
     Need(Regex.IsMatch(v,@"\A\d+\.\d+\.\d+\z"),"Invalid version");
     string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
     Need(!string.IsNullOrEmpty(local),"Local application data path unavailable");
     string shortRoot=Path.Combine(local,"WFAS_DC");
     SafePath(shortRoot);
     string id=Guid.NewGuid().ToString("N").Substring(0,12);
     if(output==null)output=Path.Combine(shortRoot,"p"+id);
     output=Path.GetFullPath(output);SafePath(output);
     Directory.CreateDirectory(output);
     string name="WFAS_Developer_Center_"+v+"_Portable",zip=Path.Combine(output,name+".zip"),expanded=Path.Combine(output,"Portable");
     CheckPortableFilePath(zip+".sha256");
     Need(!File.Exists(zip)&&!Directory.Exists(expanded)&&!File.Exists(zip+".sha256"),"Output already exists");
     string cache=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WFAS_Developer_Center","upstream-cache");
     SafePath(cache);Directory.CreateDirectory(cache);
     work=Path.Combine(shortRoot,"w"+id);
     SafePath(work);Need(!Directory.Exists(work),"Temporary directory already exists");
     string stage=Path.Combine(work,"s");Directory.CreateDirectory(stage);
     File.AppendAllText(log,"Work="+work+Environment.NewLine+"Output="+output+Environment.NewLine);
     phase="verify upstream archives";
     ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
     string git=PinnedArchive(cache,"MinGit-2.56.1-64-bit.zip","https://github.com/git-for-windows/git/releases/download/v2.56.1.windows.1/MinGit-2.56.1-64-bit.zip","4a92850b6e917da4fd010669b614b55dccf5b0ec333a534cc4be4700dfefdafd",offline,work);
     string gh=PinnedArchive(cache,"gh_2.106.0_windows_amd64.zip","https://github.com/cli/cli/releases/download/v2.106.0/gh_2.106.0_windows_amd64.zip","d406f442ca0baa3d3e9c695e9cded1aa48e67dad3294b8947e5ab84f980b4844",offline,work);
     File.AppendAllText(log,"PASS: upstream archive SHA256"+Environment.NewLine);
     phase="extract upstream archives";
     string mg=Path.Combine(stage,"runtime","MinGit"),cli=Path.Combine(stage,"runtime","GitHubCLI"),ghTemp=Path.Combine(work,"g");
     CheckPortableArchivePaths(git,mg);CheckPortableArchivePaths(gh,ghTemp);
     Directory.CreateDirectory(mg);Directory.CreateDirectory(cli);Directory.CreateDirectory(ghTemp);
     ExtractChecked(git,mg,100000,2L*1024*1024*1024);
     ExtractChecked(gh,ghTemp,100000,2L*1024*1024*1024);
     string[] ghExes=Directory.GetFiles(ghTemp,"gh.exe",SearchOption.AllDirectories);
     Need(ghExes.Length==1,"Expected exactly one gh.exe");
     CopyFileTo(ghExes[0],Path.Combine(cli,"gh.exe"));
     phase="copy licenses and application";
     string licenses=Path.Combine(stage,"licenses");Directory.CreateDirectory(licenses);
     CopyNativeLicenses(mg,Path.Combine(licenses,"MinGit"));CopyNativeLicenses(ghTemp,Path.Combine(licenses,"GitHubCLI"));
     File.WriteAllLines(Path.Combine(licenses,"UPSTREAM.txt"),new[]{"MinGit 2.56.1.windows.1: https://github.com/git-for-windows/git/releases/tag/v2.56.1.windows.1","GitHub CLI 2.106.0: https://github.com/cli/cli/releases/tag/v2.106.0","Sources: https://github.com/git-for-windows/git and https://github.com/cli/cli"},Encoding.UTF8);
     foreach(string file in new[]{"WFAS_Developer_Center.exe","VERSION.txt","README_0.1.0.txt"})CopyFileTo(Path.Combine(source,file),Path.Combine(stage,file));
     string approvalSource=Path.Combine(source,"runtime","MetadataApproval","MetadataApproval.exe");
     Need(File.Exists(approvalSource),"MetadataApproval helper missing from build");
     string approvalTarget=Path.Combine(stage,"runtime","MetadataApproval","MetadataApproval.exe");
     Directory.CreateDirectory(Path.GetDirectoryName(approvalTarget));
     CopyFileTo(approvalSource,approvalTarget);
     phase="runtime test";
     using(var proc=Process.Start(new ProcessStartInfo(Path.Combine(stage,"WFAS_Developer_Center.exe"),"--runtime-test"){WorkingDirectory=stage,UseShellExecute=false,CreateNoWindow=true})){
       Need(proc.WaitForExit(60000),"Runtime test timed out");Need(proc.ExitCode==0,"Bundled MinGit/GH CLI runtime test failed");
     }
     File.AppendAllText(log,"PASS: embedded Git and GitHub CLI launch"+Environment.NewLine);
     phase="create and verify ZIP";
     WriteNativeManifest(stage);
     string candidate=Path.Combine(work,"p.zip"),verify=Path.Combine(work,"v");
     ZipFile.CreateFromDirectory(stage,candidate);CheckPortableArchivePaths(candidate,verify);Directory.CreateDirectory(verify);
     ExtractChecked(candidate,verify,100000,2L*1024*1024*1024);
     Need(Hash(Path.Combine(stage,"SHA256SUMS.txt"))==Hash(Path.Combine(verify,"SHA256SUMS.txt")),"Manifest mismatch");
     VerifyNativeManifest(verify);
     string digestZip=Hash(candidate);
     phase="publish verified local output";
     if(!zipOnly){
       CheckPortableArchivePaths(candidate,expanded);
       Directory.CreateDirectory(expanded);
       ExtractChecked(candidate,expanded,100000,2L*1024*1024*1024);
       VerifyNativeManifest(expanded);
     }
     // Copy rather than move: explicitly requested output can be on another volume.
     File.Copy(candidate,zip,false);
     Need(Hash(zip)==digestZip,"Final ZIP checksum mismatch");
     File.WriteAllText(zip+".sha256",digestZip+"  "+Path.GetFileName(zip)+Environment.NewLine,Encoding.ASCII);
     File.AppendAllText(log,"PASS: verified Portable ZIP "+zip+Environment.NewLine);
     File.Copy(log,Path.Combine(output,"PORTABLE_REPORT.txt"),false);
     return 0;
   }catch(Exception ex){try{File.AppendAllText(log,"FAIL ["+phase+"]: "+ex.ToString()+Environment.NewLine);}catch{}return 1;}
   finally{if(work!=null&&Directory.Exists(work))try{Directory.Delete(work,true);}catch{}}
 }
}
