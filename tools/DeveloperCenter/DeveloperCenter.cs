using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Documents;
using System.Windows.Input;
using WF=System.Windows.Forms;
partial class Center : Window {

 // GitHub branches are the channel authority. Local packages never qualify as Alpha or Stable.
 Button quickAlphaSelect,quickImport;
 LocalAccepted reviewedToolsImport;
 string readyChannel="",readyCommit="",readyRun="";
 static string DevelopmentBranch(int p){return p==0?"Alpha":p==1?"alpha":"main";}
 static string ReleaseBranch(int p){return p==0?"Stable":p==1?"stable":"main";}
 static bool ValidSha(string s){return Regex.IsMatch(s??"", @"^[a-f0-9]{40}$");}
 static bool Descends(string status){return status=="ahead"||status=="identical";}
 static bool AlphaInstallAllowed(int p,string channel){return p!=0||channel=="Alpha";}
 static bool CanPromote(string compare,Version candidate,Version stable){return (compare=="ahead"||compare=="diverged")&&candidate>stable;}
 string Gh(string args){string result;Run(BundledGh(),args,home,Encoding.UTF8,true,out result);return result.Trim();}
 string Api(string route,string jq){return Gh("api "+Q(route)+" --jq "+Q(jq));}
 string CommitAt(string r,string reference){string sha=Api("repos/"+r+"/commits/"+reference,".sha");Need(ValidSha(sha),"Не удалось определить коммит "+reference);return sha;}
 string VersionAt(string r,string sha){
   Need(ValidSha(sha),"Некорректный SHA");
   string encoded=Api("repos/"+r+"/contents/VERSION.txt?ref="+sha,".content");
   string v=Encoding.UTF8.GetString(Convert.FromBase64String(encoded)).Trim('\uFEFF',' ','\r','\n','\t');
   Version parsed;Need(Regex.IsMatch(v,@"^\d+\.\d+\.\d+$")&&Version.TryParse(v,out parsed),"Некорректный VERSION.txt");return v;
 }
 string Comparison(string r,string from,string to){return Api("repos/"+r+"/compare/"+from+"..."+to,".status");}
 void VerifyRun(string r,string id,string channel,string sha){
   Need(Regex.IsMatch(id??"", @"^\d+$")&&ValidSha(sha),"Некорректная сборка");
   var a=Api("repos/"+r+"/actions/runs/"+id,"[.head_branch,.head_sha,.status,.conclusion,.path]|@tsv").Split('\t');
   Need(a.Length==5&&a[0]==channel&&a[1]==sha&&a[2]=="completed"&&a[3]=="success"&&a[4]==".github/workflows/build-revit.yml","Сборка не соответствует выбранному каналу или коммиту");
   string tip=CommitAt(r,channel);Need(Descends(Comparison(r,sha,tip)),"Коммит сборки больше не принадлежит ветке "+channel);
 }
 sealed class AlphaRun{
   public string Id,Sha,Created,Version;
   public override string ToString(){return "v"+Version+" · "+Created+" · "+Sha.Substring(0,12)+" · запуск "+Id;}
 }
 List<AlphaRun> GetAlphaRuns(string r){
   string tip=CommitAt(r,"Alpha");
   string raw=Gh("run list --repo "+r+" --workflow build-revit.yml --branch Alpha --status success --limit 30 --json databaseId,headSha,createdAt --jq "+Q(".[]|[.databaseId,.headSha,.createdAt]|@tsv"));
   var rows=new List<AlphaRun>();
   foreach(string l in raw.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
     var a=l.Split('\t');if(a.Length!=3||!Regex.IsMatch(a[0],@"^\d+$")||!ValidSha(a[1]))continue;
     if(!Descends(Comparison(r,a[1],tip)))continue;
     rows.Add(new AlphaRun{Id=a[0],Sha=a[1],Created=a[2],Version=VersionAt(r,a[1])});
   }
   return rows;
 }
 void SelectAlphaRelease(){
   Need(projectIndex==0,"В этом репозитории пока не настроены ветки Alpha / Stable.");
   int p=projectIndex;string r="avdeev-dev/"+RepoNames[p],y=year.SelectedItem as string;
   RunWork(()=>{
     var rows=GetAlphaRuns(r);AlphaRun chosen=null;bool promote=false;
     Dispatcher.Invoke(new Action(()=>{
       if(rows.Count==0){MessageBox.Show(this,"У ветки Alpha пока нет успешных сборок. Нажмите «Запустить облачную сборку Alpha».","Alpha");return;}
       var w=new Window{Owner=this,Title="Выбрать Alpha релиз",Width=760,Height=420,MinWidth=550,MinHeight=300,WindowStartupLocation=WindowStartupLocation.CenterOwner,FontFamily=FontFamily,Icon=Icon};
       var panel=new DockPanel{Margin=new Thickness(18)};w.Content=panel;
       var heading=Text("Успешные сборки ветки Alpha в GitHub",18,true);DockPanel.SetDock(heading,Dock.Top);panel.Children.Add(heading);
       var buttons=new StackPanel();DockPanel.SetDock(buttons,Dock.Bottom);panel.Children.Add(buttons);
       var list=new ListBox{ItemsSource=rows,SelectedIndex=0};panel.Children.Add(list);
       buttons.Children.Add(Btn("Выбрать для установки Alpha",()=>{chosen=list.SelectedItem as AlphaRun;if(chosen!=null)w.DialogResult=true;},true));
       buttons.Children.Add(Btn("Подготовить перенос выбранной Alpha в Stable",()=>{chosen=list.SelectedItem as AlphaRun;if(chosen!=null){promote=true;w.DialogResult=true;}}));
       buttons.Children.Add(Btn("Отмена",()=>w.Close()));w.ShowDialog();
     }));
     if(chosen==null)return;
     VerifyRun(r,chosen.Id,"Alpha",chosen.Sha);
     if(promote){PreparePromotion(r,chosen);return;}
     string zip=DownloadVerified(p,r,chosen.Id,ArtifactPrefixes[p]+"-Revit"+y,false);RequireExpectedName(zip,p,y,chosen.Version);
     SetReady(p,y,chosen.Version,zip,"Alpha",chosen.Sha,chosen.Id);
   },false);
 }
 void SetReady(int p,string y,string v,string zip,string channel,string sha,string run){
   string hash=Hash(zip);
   if(p==2&&pbAutoEnabled&&PBCordHotAllowed(p,channel,sha,run))TryQueueHot(zip,hash,y,v,sha,run);
   if(toolsAutoEnabled&&ToolsHotAllowed(p,channel,sha,run))try{QueueToolsHot(zip,hash,y,v);}catch(Exception ex){Log("WFAS_Tools: автоматическая отправка не выполнена: "+ex.Message);}
   Dispatcher.Invoke(new Action(()=>{readyProduct=p;readyYear=y;readyVersion=v;readyZip=zip;readyHash=hash;readyChannel=channel;readyCommit=sha;readyRun=run;if(p==projectIndex)year.SelectedItem=y;ReadyStatus();Go("Обзор");}));
 }
 void PreparePromotion(string r,AlphaRun a){
   string stable=CommitAt(r,"Stable"),stableVersion=VersionAt(r,stable);
   string compare=Comparison(r,stable,a.Sha);
   Need(CanPromote(compare,new Version(a.Version),new Version(stableVersion)),"Перенос запрещён: Alpha уже входит в Stable или версия Alpha не выше Stable "+stableVersion+". Синхронизируйте ветки и выпустите новую версию.");
   // Confirm all four artifacts exist and pass verification before opening a PR.
   foreach(string y in Years){
     string zip=DownloadVerified(0,r,a.Id,ArtifactPrefixes[0]+"-Revit"+y,false);RequireExpectedName(zip,0,y,a.Version);
   }
   bool approved=Dispatcher.Invoke(new Func<bool>(()=>Confirm("Подготовить Pull Request в Stable?\nAlpha v"+a.Version+"\nКоммит "+a.Sha+"\nStable v"+stableVersion+"\nСостояние "+compare+"\nПодтвердите ручную проверку всех четырёх пакетов. Будет создана отдельная ветка на точном коммите Alpha и PR. Stable не изменяется автоматически; после слияния требуется новая сборка Stable.")));
   if(!approved){Log("Перенос отменён.");return;}
   VerifyRun(r,a.Id,"Alpha",a.Sha);Need(CommitAt(r,"Stable")==stable,"Stable изменилась. Повторите выбор.");
   string head="promote/alpha-"+a.Sha;
   string ignored;int exists=Run(BundledGh(),"api "+Q("repos/"+r+"/git/ref/heads/"+head)+" --jq "+Q(".object.sha"),home,Encoding.UTF8,false,out ignored);
   if(exists==0)Need(ignored.Trim()==a.Sha,"Ветка переноса уже существует на другом коммите");
   else Gh("api --method POST "+Q("repos/"+r+"/git/refs")+" -f "+Q("ref=refs/heads/"+head)+" -f "+Q("sha="+a.Sha));
   Need(CommitAt(r,head)==a.Sha,"Ветка переноса не соответствует выбранной Alpha");
   string prs=Gh("pr list --repo "+r+" --base Stable --head "+head+" --state open --json url --jq "+Q(".[].url"));
   if(prs.Length==0)prs=Gh("pr create --repo "+r+" --base Stable --head "+head+" --title "+Q("Promote Alpha v"+a.Version+" to Stable")+" --body "+Q("Selected Alpha run "+a.Id+"; exact source commit "+a.Sha+". Review changes and test Stable before release. No automatic merge."));
   Log("Pull Request для переноса Alpha в Stable: "+prs);
   Dispatcher.Invoke(new Action(()=>MessageBox.Show(this,"PR для переноса создан или уже открыт:\n"+prs+"\nСлияние и выпуск Stable выполняются отдельно.","Alpha → Stable")));
 }
 static Dictionary<string,string> ParseAssetDigests(string raw){
   var result=new Dictionary<string,string>(StringComparer.Ordinal);
   foreach(string l in raw.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
     var a=l.Split('\t');if(a.Length==2&&Regex.IsMatch(a[1],@"^sha256:[a-fA-F0-9]{64}$"))result.Add(a[0],a[1].Substring(7).ToLowerInvariant());
   }return result;
 }
 void PublishStableRelease(){
   Need(projectIndex==0,"В этом репозитории пока не настроены ветки Alpha / Stable.");
   int p=projectIndex;string y=year.SelectedItem as string,r="avdeev-dev/"+RepoNames[p],root=EmployeeRoot(y);
   RunWork(()=>{
     string tag=Api("repos/"+r+"/releases/latest",".tag_name");
     Need(Regex.IsMatch(tag,@"^v\d+\.\d+\.\d+$"),"Не найден официальный Stable-релиз vX.Y.Z");
     string release="repos/"+r+"/releases/tags/"+tag;
     var meta=Api(release,"[.tag_name,.draft,.prerelease]|@tsv").Split('\t');
     Need(meta.Length==3&&meta[0]==tag&&meta[1]=="false"&&meta[2]=="false","Требуется опубликованный стабильный GitHub Release");
     string sha=CommitAt(r,tag),tip=CommitAt(r,"Stable"),v=tag.Substring(1);
     Need(Descends(Comparison(r,sha,tip))&&VersionAt(r,sha)==v,"Тег релиза не принадлежит Stable или версия не совпадает");
     string name=ZipPrefixes[p]+"_v"+v+"_Revit"+y+".zip";
     var assets=ParseAssetDigests(Api(release,".assets[]|[.name,.digest]|@tsv"));string digest;
     Need(assets.TryGetValue(name,out digest),"В релизе нет пакета с SHA256 для Revit "+y);
     string dir=Path.Combine(cfg,"stable-downloads",tag,Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
     Gh("release download "+tag+" --repo "+r+" --pattern "+Q(name)+" --dir "+Q(dir));
     string zip=Path.Combine(dir,name);RequireExpectedName(zip,p,y,v);Need(File.Exists(zip)&&Hash(zip)==digest,"SHA256 GitHub Release не совпадает");
     string stage=Path.Combine(dir,"verified");Directory.CreateDirectory(stage);ExtractChecked(zip,stage,product:p,revitYear:y);CheckPackage(stage,p,y,v);
     bool ok=Dispatcher.Invoke(new Func<bool>(()=>Confirm("Выложить Stable "+v+" для Revit "+y+"?\nGitHub Release "+tag+"\nКоммит "+sha+"\nПапка "+root+"\nПодтвердите ручную приёмку этого релиза. Перезапись запрещена.")));
     if(!ok){Log("Публикация отменена.");return;}
     Need(CommitAt(r,tag)==sha&&Descends(Comparison(r,sha,CommitAt(r,"Stable"))),"Тег или ветка изменились");
     string published=PublishSinglePackage(root,p,y,v,zip,digest);Log("Stable опубликован: "+published+"; GitHub Release "+tag+"; commit "+sha);
   },false);
 }


 // Publish the exact selected package, not the administrator's installed files.
 Button quickPublish;
 static string ReleaseRootForYear(string common,string individual){
   string value=string.IsNullOrWhiteSpace(individual)?common:individual;
   Need(!string.IsNullOrWhiteSpace(value)&&Path.IsPathRooted(value),"Укажите папку релизов сотрудников в настройках");
   string root=Path.GetFullPath(value.Trim());Need(Directory.Exists(root),"Папка сотрудников недоступна: "+root);SafePath(root);return root;
 }
 string EmployeeRoot(string y){
   string root=ReleaseRootForYear(fields["ALL_RELEASE_ROOT"].Text,fields["ALL_RELEASE_"+y].Text);
   var protectedPaths=new List<string>{home,cfg};
   foreach(string key in new[]{"REPO","BUILDROOT","INSTALLROOT"})if(!string.IsNullOrWhiteSpace(fields[key].Text))protectedPaths.Add(fields[key].Text.Trim());
   for(int i=0;i<ProjectIds.Length;i++){
     string fallback=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"WFAS",RepoNames[i]);
     foreach(string key in new[]{"REPO","BUILDROOT"}){
       string value=Read(ProjectIds[i]+"_"+key,key=="REPO"?fallback:Path.Combine(cfg,"build",ProjectIds[i]));
       if(!string.IsNullOrWhiteSpace(value))protectedPaths.Add(value);
     }
   }
   foreach(string other in protectedPaths)Need(!SameOrChild(root,other)&&!SameOrChild(other,root),"Папка сотрудников должна быть отделена от рабочих каталогов: "+other);
   return root;
 }
 static void RequireExpectedName(string zip,int p,string y,string v){
   Need(p>=0&&p<3&&Years.Contains(y)&&Regex.IsMatch(v,@"^\d+\.\d+\.\d+$"),"Некорректный продукт, год или версия");
   Need(Path.GetFileName(zip).Equals(ZipPrefixes[p]+"_v"+v+"_Revit"+y+".zip",StringComparison.OrdinalIgnoreCase),"Имя ZIP не соответствует выбранному продукту, году или версии");
 }
 static string PublishSinglePackage(string root,int p,string y,string v,string source,string digest){
   RequireExpectedName(source,p,y,v);Need(Regex.IsMatch(digest,@"^[a-fA-F0-9]{64}$"),"Некорректный SHA256");
   SafePath(source);Need(Hash(source).Equals(digest,StringComparison.OrdinalIgnoreCase),"ZIP изменился после проверки");
   root=Path.GetFullPath(root);Need(Directory.Exists(root),"Папка сотрудников недоступна");SafePath(root);
   string target=Path.Combine(root,ProductFolders[p],v),name=Path.GetFileName(source),zip=Path.Combine(target,name),sidecar=zip+".sha256";
   SafePath(target);Directory.CreateDirectory(target);SafePath(zip);SafePath(sidecar);
   string lockPath=Path.Combine(target,".publish_"+y+".lock");SafePath(lockPath);
   string staging=Path.Combine(root,".wfas-staging",Guid.NewGuid().ToString("N"),"payload");SafePath(staging);
   // ZIP is exposed only after its checksum. A per-year lock serializes publication.
   using(var gate=new FileStream(lockPath,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
     bool createdSidecar=false;
     try{
       Need(!File.Exists(zip)&&!Directory.Exists(zip),"Этот пакет уже опубликован. Повышайте версию вместо перезаписи.");
       string common=Path.Combine(target,"SHA256.txt");SafePath(common);
       if(File.Exists(common)){
         foreach(string line in File.ReadAllLines(common)){
           var m=Regex.Match(line.Trim(),@"^([a-fA-F0-9]{64})\s+([A-Za-z0-9_.-]+)$");
           if(m.Success&&m.Groups[2].Value.Equals(name,StringComparison.OrdinalIgnoreCase))Need(m.Groups[1].Value.Equals(digest,StringComparison.OrdinalIgnoreCase),"Конфликт контрольной суммы существующего релиза");
         }
       }
       Directory.CreateDirectory(staging);
       string copy=Path.Combine(staging,name),sum=copy+".sha256",expected=digest+"  "+name;
       File.Copy(source,copy,false);Need(Hash(copy).Equals(digest,StringComparison.OrdinalIgnoreCase),"Ошибка копирования ZIP");
       // Revalidate the exact bytes being published, not just the cached original.
       string extracted=Path.Combine(staging,"verify");Directory.CreateDirectory(extracted);ExtractChecked(copy,extracted,product:p,revitYear:y);CheckPackage(extracted,p,y,v);
       File.WriteAllText(sum,expected+Environment.NewLine,Encoding.ASCII);
       if(File.Exists(sidecar))Need(File.ReadAllText(sidecar).Trim().Equals(expected,StringComparison.OrdinalIgnoreCase),"Конфликт файла SHA256 опубликованного пакета");
       else{File.Move(sum,sidecar);createdSidecar=true;}
       File.Move(copy,zip);
       return zip;
     }catch{
       if(createdSidecar&&!File.Exists(zip)&&File.Exists(sidecar))File.Delete(sidecar);
       throw;
     }finally{
       try{string job=Path.GetDirectoryName(staging);if(Directory.Exists(job))Directory.Delete(job,true);}catch{}
       gate.Close();File.Delete(lockPath);
     }
   }
 }
 // Explicit offline test installation only. A matching local checksum is
 // integrity evidence, not GitHub Alpha provenance or publication approval.
 static void ValidateReviewedToolsStage(string stage,string y,string v){
   CheckPackage(stage,0,y,v);
   Need(!LegacyToolsPackage(stage),"Для тестовой миграции выберите пакет без старых конфигураций");
   foreach(string rel in ManagedFiles[0].Where(x=>x.EndsWith(".dll",StringComparison.Ordinal)))
     Need(FileVersionInfo.GetVersionInfo(Path.Combine(stage,rel)).ProductName=="WFAS Tools Revit "+y,"Неверная версия Revit в метаданных DLL");
 }
 bool IsReviewedToolsImport(){
   var a=reviewedToolsImport;
   return a!=null&&readyChannel=="local-review"&&readyProduct==0&&a.Product==0&&readyYear==a.Year&&readyVersion==a.Version&&readyZip==a.Zip&&readyHash==a.Digest&&Regex.IsMatch(readyHash??"",@"\A[a-f0-9]{64}\z")&&String.IsNullOrEmpty(readyCommit)&&String.IsNullOrEmpty(readyRun);
 }
 void ImportPackage(){
   int p=projectIndex;string y=year.SelectedItem as string;Need(p<3&&Years.Contains(y),"Выберите плагин и Revit");
   var d=new Microsoft.Win32.OpenFileDialog{Filter="Установочный ZIP|*.zip",CheckFileExists=true,Multiselect=false};if(d.ShowDialog(this)!=true)return;
   string input=d.FileName;var m=Regex.Match(Path.GetFileName(input),"^"+Regex.Escape(ZipPrefixes[p])+@"_v(\d+\.\d+\.\d+)_Revit"+y+@"\.zip$",RegexOptions.IgnoreCase);
   Need(m.Success,"Выберите внутренний установочный ZIP выбранного плагина и Revit, а не внешний артефакт Actions");
   string v=m.Groups[1].Value;
   if(p==0&&!Confirm("Открыть локальный тестовый ZIP WFAS_Tools "+v+" / Revit "+y+"?\nВыбирайте только пакет из собственной проверенной сборки с SHA256.txt рядом. Это не Alpha/Stable, не публикация и не горячее обновление."))return;
   reviewedToolsImport=null;readyProduct=-1;QuickStatus();
   RunWork(()=>{
     SafePath(input);Need(new FileInfo(input).Length>0&&new FileInfo(input).Length<=100L*1024*1024,"Недопустимый размер ZIP");
     string sourceHash=Hash(input);
     string dest=Path.Combine(cfg,"imports",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dest);
     string zip=Path.Combine(dest,Path.GetFileName(input)),stage=Path.Combine(dest,"verified");File.Copy(input,zip,false);
     Need(Hash(zip)==sourceHash,"ZIP изменился при копировании");
     if(p==0){
       string manifest=Path.Combine(Path.GetDirectoryName(input),"SHA256.txt");SafePath(manifest);
       Need(File.Exists(manifest)&&new FileInfo(manifest).Length<=4096,"Нет корректного SHA256.txt рядом с ZIP");
       var digest=Regex.Match(File.ReadAllText(manifest).Trim(),@"\A([a-fA-F0-9]{64})\s+([A-Za-z0-9_.-]+)\z");
       Need(digest.Success&&digest.Groups[2].Value==Path.GetFileName(input)&&digest.Groups[1].Value.Equals(sourceHash,StringComparison.OrdinalIgnoreCase),"SHA256.txt не соответствует выбранному ZIP");
     }
     Directory.CreateDirectory(stage);ExtractChecked(zip,stage,product:p,revitYear:y);
     if(p==0)ValidateReviewedToolsStage(stage,y,v);else CheckPackage(stage,p,y,v);
     Dispatcher.Invoke(new Action(()=>{
       readyProduct=p;readyYear=y;readyVersion=v;readyZip=zip;readyHash=sourceHash;readyChannel=p==0?"local-review":"local";readyCommit=readyRun="";
       if(p==0)reviewedToolsImport=new LocalAccepted{Product=0,Year=y,Version=v,Zip=zip,Digest=sourceHash,Branch="review-only",Sha=""};
       ReadyStatus();
     }));Log("Локальный ZIP проверен: "+zip);
   },false);
 }


 static int UiTest(){
   string testCfg=Path.Combine(Path.GetTempPath(),"WFAS_DC_UI_"+Guid.NewGuid().ToString("N"));
   try{
     var app=new Application();var w=new Center(testCfg);
     Need(w.pages.ContainsKey("Обзор")&&w.pages.ContainsKey("Дополнительно")&&w.nav.Children.Count==5,"Navigation");
     Need(w.quickLocalAll!=null&&w.cloudOptions!=null&&!w.cloudOptions.IsExpanded&&w.projects.Style==(Style)w.Resources["FluentCombo"]&&w.year.Style==(Style)w.Resources["FluentCombo"]&&w.quickDownload!=null&&w.quickAlphaSelect!=null&&w.quickInstall!=null&&w.quickPublish!=null&&!w.quickInstall.IsEnabled&&w.quickPublish.IsEnabled,"Initial package state");
     w.readyProduct=0;w.readyYear=(string)w.year.SelectedItem;w.readyZip="fixture.zip";w.readyVersion="0.5.2";w.readyChannel="Alpha";w.QuickStatus();
     Need(w.quickInstall.IsEnabled&&w.quickPublish.IsEnabled,"Ready Alpha state");
     Need(!w.toolsHot.IsEnabled,"Hot update needs verified provenance");w.readyCommit=new string('a',40);w.readyRun="123";w.QuickStatus();Need(w.toolsHot.IsEnabled,"Verified Alpha hot state");w.readyChannel="local";w.QuickStatus();Need(!w.quickInstall.IsEnabled&&!w.toolsHot.IsEnabled,"Local ZIP is not Alpha");
     w.readyChannel="local-tested";w.readyRun="";w.readyHash=new string('b',64);w.QuickStatus();
     Need(!w.quickInstall.IsEnabled&&!w.toolsHot.IsEnabled,"Claimed local acceptance is not enough");
     var accepted=new LocalAccepted{Product=0,Year=w.readyYear,Version=w.readyVersion,Branch="Alpha",Sha=w.readyCommit,Zip=w.readyZip,Digest=w.readyHash};
     w.localAccepted[LocalKey(0,w.readyYear)]=accepted;w.QuickStatus();
     Need(w.quickInstall.IsEnabled&&!w.toolsHot.IsEnabled&&w.quickPublish.IsEnabled&&w.quickLocalAll.IsEnabled,"Local verified test permits only explicit full admin install");
     accepted.Branch="Stable";w.QuickStatus();Need(!w.quickInstall.IsEnabled,"Local non-Alpha rejected");accepted.Branch="Alpha";
     w.readyHash=new string('c',64);w.QuickStatus();Need(!w.quickInstall.IsEnabled,"Local wrong hash rejected");
     w.readyHash=accepted.Digest;w.QuickStatus();Need(w.quickInstall.IsEnabled,"Local matching provenance");
     w.localAccepted.Clear();
     w.readyChannel="local-review";w.readyCommit=w.readyRun="";w.QuickStatus();
     Need(w.quickImport.IsEnabled&&!w.quickInstall.IsEnabled&&!w.toolsHot.IsEnabled,"Unverified local review cannot install");
     w.reviewedToolsImport=new LocalAccepted{Product=0,Year=w.readyYear,Version=w.readyVersion,Zip=w.readyZip,Digest=w.readyHash,Branch="review-only",Sha=""};
     w.QuickStatus();Need(w.quickInstall.IsEnabled&&!w.toolsHot.IsEnabled,"Verified local review full installation only");
     w.readyHash=new string('d',64);w.QuickStatus();Need(!w.quickInstall.IsEnabled,"Changed local review hash rejected");
     w.readyHash=w.reviewedToolsImport.Digest;w.QuickStatus();Need(w.quickInstall.IsEnabled,"Restored local review selection");
     w.reviewedToolsImport=null;w.readyCommit=new string('a',40);w.readyChannel="Alpha";w.readyRun="123";w.QuickStatus();
     w.year.SelectedItem=w.readyYear=="2024"?"2025":"2024";Need(!w.quickInstall.IsEnabled&&!w.toolsHot.IsEnabled&&w.quickPublish.IsEnabled,"Wrong year must disable Alpha installation; Stable is independent");
     w.projects.SelectedIndex=1;Need(!w.quickInstall.IsEnabled&&!w.quickPublish.IsEnabled&&w.cloudRepo.SelectedIndex==1,"Other product cannot use WFAS_Tools channels");
     Need(w.quickSourceInfo.Text.StartsWith("WFAS_Calculations")&&!w.quickSourceInfo.Text.Contains("WFAS_Tools")&&w.quickStableCard.Visibility==Visibility.Collapsed,"Calculations UI isolation");
     w.projects.SelectedIndex=1;w.readyProduct=1;w.readyYear=(string)w.year.SelectedItem;w.readyZip="fixture.zip";w.readyVersion="0.6.9";w.readyChannel="local";w.readyCommit=w.readyRun="";w.QuickStatus();Need(w.calcHot.Visibility==Visibility.Visible&&!w.calcHot.IsEnabled,"Calculations hot update hidden from unverified local packages");w.readyChannel="Alpha";w.readyCommit=new string('a',40);w.readyRun="123";w.QuickStatus();Need(w.calcHot.IsEnabled,"Verified Calculations Alpha hot state");w.readyChannel="Stable";w.QuickStatus();Need(!w.calcHot.IsEnabled,"Calculations Stable is not an admin Alpha queue");
     w.projects.SelectedIndex=2;Need(w.quickSourceInfo.Text.StartsWith("PBCord")&&w.quickOverviewTitle.Text=="PBCord"&&w.quickInstallTitle.Text.Contains("администратора")&&w.quickStableCard.Visibility==Visibility.Collapsed&&w.quickAlphaSelect.Visibility==Visibility.Collapsed&&w.cloudRepo.SelectedIndex==2,"PBCord UI isolation");
     w.readyProduct=2;w.readyYear=(string)w.year.SelectedItem;w.readyZip="fixture.zip";w.readyVersion="0.7.2";w.readyChannel="local";w.readyCommit=w.readyRun="";w.QuickStatus();Need(!w.pbHot.IsEnabled,"Local PBCord package must not be queued with main provenance");
     w.readyChannel="main";w.readyCommit=new string('a',40);w.readyRun="123";w.QuickStatus();Need(w.pbHot.IsEnabled,"Verified PBCord main package may queue hot update");
     w.readyChannel="local";w.readyCommit=w.readyRun="";w.QuickStatus();
     w.projects.SelectedIndex=3;Need(w.quickSourceInfo.Text.StartsWith("WFAS_Core")&&w.quickRevitCard.Visibility==Visibility.Collapsed&&w.quickInstallCard.Visibility==Visibility.Collapsed&&!w.quickPublish.IsEnabled,"Core UI isolation");
     w.projects.SelectedIndex=0;Need(w.quickSourceInfo.Text.StartsWith("WFAS_Tools")&&w.quickStableCard.Visibility==Visibility.Visible&&w.quickAlphaSelect.Visibility==Visibility.Visible&&w.quickRevitCard.Visibility==Visibility.Visible,"Restore Tools UI");
     Need(w.toolsHot.Visibility==Visibility.Visible&&w.pbHot.Visibility==Visibility.Collapsed&&w.calcHot.Visibility==Visibility.Collapsed,"Tools hot UI isolation");
     w.projects.SelectedIndex=1;Need(w.toolsHot.Visibility==Visibility.Collapsed&&w.pbHot.Visibility==Visibility.Collapsed&&w.calcHot.Visibility==Visibility.Visible,"Calculations hot UI isolation");
     w.projects.SelectedIndex=2;Need(w.toolsHot.Visibility==Visibility.Collapsed&&w.pbHot.Visibility==Visibility.Visible&&w.calcHot.Visibility==Visibility.Collapsed,"PBCord hot UI isolation");
     w.Go("Дополнительно");w.Go("GitHub Actions");w.Go("Обзор");w.Close();return 0;
   }catch(Exception ex){try{File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"BUILD_REPORT.txt"),"UI-test failure: "+ex+Environment.NewLine);}catch{}return 1;}finally{try{if(Directory.Exists(testCfg))Directory.Delete(testCfg,true);}catch{}}
 }


 // Simple workflow: one selected project, one Revit year, one verified package.
 Button quickDownload,quickInstall,quickLocal,quickCloud;
 TextBlock quickSourceInfo,quickInstallTitle,quickOverviewTitle; Border quickStableCard,quickRevitCard,quickInstallCard;
 CheckBox pbAuto=new CheckBox{Content="Автоматически обновлять ядро PBCord после проверки пакета"};
 Button pbHot,pbStatus,toolsHot,toolsStatus,calcHot,calcStatus;
 CheckBox toolsAuto=new CheckBox{Content="Автоматически отправлять проверенную Alpha в Revit"};
 TextBlock toolsHotSummary=new TextBlock();
 TextBlock calcHotSummary=new TextBlock();
 volatile bool toolsAutoEnabled;
 volatile bool pbAutoEnabled;
 void SavePbAuto(bool enabled){try{Directory.CreateDirectory(cfg);string p=Path.Combine(cfg,"pbcord-auto-update.enabled");if(enabled)File.WriteAllText(p,"1");else if(File.Exists(p))File.Delete(p);pbAutoEnabled=enabled;}catch(Exception ex){Log("PBCord: "+ex.Message);}}
 void SaveToolsAuto(bool enabled){
   try{
     Directory.CreateDirectory(cfg);string p=Path.Combine(cfg,"wfas-tools-auto-update.enabled");
     if(enabled)File.WriteAllText(p,"1");else if(File.Exists(p))File.Delete(p);
     toolsAutoEnabled=enabled;
   }catch(Exception ex){Log("WFAS_Tools: "+ex.Message);}
 }
 static bool ToolsHotAllowed(int p,string channel,string sha,string run){return p==0&&channel=="Alpha"&&ValidSha(sha)&&Regex.IsMatch(run??"", @"\A[0-9]+\z");}
 static bool PBCordHotAllowed(int p,string channel,string sha,string run){return p==2&&channel=="main"&&ValidSha(sha)&&Regex.IsMatch(run??"", @"\A[0-9]+\z");}
 static bool CalculationsHotAllowed(int p,string channel,string sha,string run){return p==1&&channel=="Alpha"&&ValidSha(sha)&&Regex.IsMatch(run??"", @"\A[0-9]+\z");}
 TextBlock installedSummary=new TextBlock();
 bool ReadyForSelection(){return projectIndex<3&&readyProduct==projectIndex&&readyYear==(year.SelectedItem as string)&&!string.IsNullOrEmpty(readyZip);}
 Button developerChannelButton;
 TextBlock developerChannelText;
 static string DeveloperModeRoot(){return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WFAS","DeveloperMode");}
 static string DeveloperMarker(string root,int p,string y){
   Need(p>=0&&p<3&&Years.Contains(y),"Invalid developer channel selection");
   string path=Path.Combine(root,ProjectIds[p],y,"alpha.enabled");SafePath(path);return path;
 }
 static bool DeveloperAlpha(string root,int p,string y){
   try{string path=DeveloperMarker(root,p,y);return File.Exists(path)&&new FileInfo(path).Length==1&&File.ReadAllText(path)=="1";}catch{return false;}
 }
 static void SetDeveloperAlpha(string root,int p,string y,bool alpha){
   string path=DeveloperMarker(root,p,y);
   if(!alpha){if(File.Exists(path))File.Delete(path);return;}
   Directory.CreateDirectory(Path.GetDirectoryName(path));SafePath(path);
   string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{File.WriteAllText(temp,"1",Encoding.ASCII);if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);}
   finally{if(File.Exists(temp))File.Delete(temp);}
 }
 void RefreshDeveloperChannel(){
   if(developerChannelButton==null)return;
   int p=projectIndex;string y=year.SelectedItem as string;bool valid=p>=0&&p<3&&Years.Contains(y);
   developerChannelButton.Visibility=developerChannelText.Visibility=valid?Visibility.Visible:Visibility.Collapsed;
   developerChannelButton.IsEnabled=valid&&!busy;
   if(!valid)return;
   bool alpha=DeveloperAlpha(DeveloperModeRoot(),p,y);
   developerChannelText.Text="Канал кнопки «Обновить»: "+(alpha?"Alpha (тестирование)":"Stable");
   developerChannelButton.Content=alpha?"Вернуть Stable":"Включить Alpha для этого Revit";
 }
 void ToggleDeveloperChannel(){
   try{
     int p=projectIndex;string y=year.SelectedItem as string;
     Need(p>=0&&p<3&&Years.Contains(y),"Выберите продукт и год Revit");
     bool alpha=!DeveloperAlpha(DeveloperModeRoot(),p,y);
     if(!Confirm(alpha?"Включить тестовый канал Alpha только для выбранного продукта и года Revit? Это настройка интерфейса, не право доступа.":"Вернуть канал Stable? Более старая версия не устанавливается автоматически."))return;
     SetDeveloperAlpha(DeveloperModeRoot(),p,y,alpha);RefreshDeveloperChannel();
   }catch(Exception ex){MessageBox.Show("Не удалось изменить канал: "+ex.GetType().Name,"WFAS");}
 }
 void QuickStatus(){
   if(quickDownload==null)return;
   if(pbHot!=null){pbHot.IsEnabled=ReadyForSelection()&&PBCordHotAllowed(projectIndex,readyChannel,readyCommit,readyRun)&&!busy;pbHot.Visibility=projectIndex==2?Visibility.Visible:Visibility.Collapsed;pbAuto.Visibility=pbHot.Visibility;if(pbStatus!=null)pbStatus.Visibility=pbHot.Visibility;}
   if(toolsHot!=null){
     var visibility=projectIndex==0?Visibility.Visible:Visibility.Collapsed;
     toolsHot.Visibility=toolsAuto.Visibility=toolsStatus.Visibility=toolsHotSummary.Visibility=visibility;
     toolsHot.IsEnabled=ReadyForSelection()&&ToolsHotAllowed(projectIndex,readyChannel,readyCommit,readyRun)&&!busy;
     toolsStatus.IsEnabled=!busy;toolsAuto.IsEnabled=!busy;
     RefreshToolsHotStatus();
   }
   if(calcHot!=null){
     var visibility=projectIndex==1?Visibility.Visible:Visibility.Collapsed;
     calcHot.Visibility=calcStatus.Visibility=calcHotSummary.Visibility=visibility;
     calcHot.IsEnabled=ReadyForSelection()&&CalculationsHotAllowed(projectIndex,readyChannel,readyCommit,readyRun)&&!busy;
     calcStatus.IsEnabled=!busy;
     RefreshCalculationsHotStatus();
   }
   bool plugin=projectIndex<3;
   RefreshDeveloperChannel();
   if(quickOverviewTitle!=null)quickOverviewTitle.Text=ProjectIds[projectIndex];
   if(quickSourceInfo!=null)quickSourceInfo.Text=plugin?ProjectIds[projectIndex]+" · Локальная сборка из ветки "+fields["BRANCH"].Text+". "+(projectIndex==0?"Официальная Alpha — отдельно.":"Облачные пакеты — отдельно."):"WFAS_Core · GitHub / main — инфраструктура и инструменты.";
   if(quickInstallTitle!=null)quickInstallTitle.Text="3. Установка для администратора";
   if(quickStableCard!=null)quickStableCard.Visibility=projectIndex==0?Visibility.Visible:Visibility.Collapsed;
   if(quickRevitCard!=null)quickRevitCard.Visibility=plugin?Visibility.Visible:Visibility.Collapsed;
   if(quickInstallCard!=null)quickInstallCard.Visibility=plugin?Visibility.Visible:Visibility.Collapsed;
   quickDownload.Visibility=plugin?Visibility.Visible:Visibility.Collapsed;
   if(cloudOptions!=null&&!plugin)cloudOptions.IsExpanded=true;
   if(quickImport!=null)quickImport.Visibility=plugin?Visibility.Visible:Visibility.Collapsed;
   quickLocal.Visibility=plugin?Visibility.Visible:Visibility.Collapsed;
   if(quickLocalAll!=null){quickLocalAll.Visibility=quickLocalPick.Visibility=quickLocalReport.Visibility=quickLocal.Visibility;quickLocalAll.IsEnabled=plugin&&!busy;quickLocalPick.IsEnabled=plugin&&!busy&&CurrentLocal()!=null;quickLocalReport.IsEnabled=plugin&&!busy&&localReports.ContainsKey(projectIndex);}
   quickDownload.IsEnabled=plugin&&!busy;quickInstall.IsEnabled=CanInstallSelected()&&!busy;quickInstall.Content=projectIndex==0?((IsSelectedLocal()||IsReviewedToolsImport())?"Установить локальный тестовый пакет":"Полная установка Alpha для администратора"):"Установить / обновить версию плагина";quickLocal.IsEnabled=plugin&&!busy;quickCloud.Content=projectIndex==0?"Запустить облачную сборку Alpha":"Запустить облачную сборку";quickCloud.IsEnabled=!busy;if(quickPublish!=null)quickPublish.IsEnabled=projectIndex==0&&!busy;if(quickAlphaSelect!=null)quickAlphaSelect.IsEnabled=projectIndex==0&&!busy;if(quickImport!=null){quickImport.IsEnabled=plugin&&!busy;quickImport.Visibility=plugin?Visibility.Visible:Visibility.Collapsed;}quickLocal.Visibility=plugin?Visibility.Visible:Visibility.Collapsed;if(quickAlphaSelect!=null)quickAlphaSelect.Visibility=projectIndex==0?Visibility.Visible:Visibility.Collapsed;
   if(!plugin){installedSummary.Text="WFAS_Core — исходники и инструменты. Для сборки используйте GitHub Actions.";packageStatus.Text="Выберите плагин для установки.";return;}
   string y=year.SelectedItem as string;
   try{
     string root=AddinRoot(y),core=Path.Combine(root,ManagedFiles[projectIndex][0]),loader=Path.Combine(root,ManagedFiles[projectIndex][1]),manifest=Path.Combine(root,ProductFolders[projectIndex]+".addin");
     string installed="не установлен";
     if(File.Exists(core)||File.Exists(loader)||File.Exists(manifest)){
       if(!File.Exists(core)||!File.Exists(loader)||!File.Exists(manifest))installed="неполная установка";
       else{var a=System.Reflection.AssemblyName.GetAssemblyName(core).Version;var b=System.Reflection.AssemblyName.GetAssemblyName(loader).Version;installed=a==b?a.ToString(3):projectIndex==0?"ядро "+a.ToString(3)+" / загрузчик "+b.ToString(3)+"":"версии DLL различаются";}
     }
     installedSummary.Text=ProjectIds[projectIndex]+" · Revit "+y+" · Установлено: "+installed;
   }catch{installedSummary.Text="Не удалось определить установленную версию.";}
   packageStatus.Text=ReadyForSelection()?"Пакет "+readyChannel+": "+readyVersion+" / Revit "+readyYear+"\n"+(ValidSha(readyCommit)?"Коммит: "+readyCommit+(readyChannel=="local-tested"?"\nЛокальные автоматические тесты пройдены": "; запуск "+readyRun):readyZip):"Пакет не выбран. "+(projectIndex==0?"Скачайте сборку Alpha с GitHub.":"Скачайте сборку "+ProjectIds[projectIndex]+" из main или соберите локально.");
 }
 void DownloadLatest(){
   int p=projectIndex;string y=year.SelectedItem as string;Need(p<3&&Years.Contains(y),"Выберите плагин и Revit");
   string r="avdeev-dev/"+RepoNames[p],channel=DevelopmentBranch(p);readyProduct=-1;readyChannel="";QuickStatus();
   RunWork(()=>{
     string raw=Gh("run list --repo "+r+" --workflow build-revit.yml --branch "+channel+" --status success --limit 1 --json databaseId,headSha --jq "+Q(".[]|[.databaseId,.headSha]|@tsv"));
     var a=raw.Split('\t');Need(a.Length==2&&Regex.IsMatch(a[0],@"^\d+$")&&ValidSha(a[1]),"Нет успешных сборок ветки "+channel+". Запустите облачную сборку.");
     VerifyRun(r,a[0],channel,a[1]);string v=VersionAt(r,a[1]);
     string zip=DownloadVerified(p,r,a[0],ArtifactPrefixes[p]+"-Revit"+y,false);RequireExpectedName(zip,p,y,v);
     SetReady(p,y,v,zip,channel,a[1],a[0]);
   },false);
 }
 void SyncSources(){
   Capture();string target=repo,b=branch,url=ExpectedRemote;
   if(!Confirm("Получить исходники из GitHub?\n"+url+"\n"+target+"\nЕсли копия уже существует, обновление только fast-forward; локальные изменения не удаляются."))return;
   RunWork(()=>{
     if(Directory.Exists(Path.Combine(target,".git"))){
       CheckRemote();Need(Git("status --porcelain",true)=="","Есть локальные изменения. Сохраните их перед обновлением.");
       Git("pull --ff-only origin "+Q(b),true);
     }else{
       Need(!Directory.Exists(target)||!Directory.EnumerateFileSystemEntries(target).Any(),"Папка не пуста и не является Git-репозиторием. Выберите пустую папку в настройках.");
       string parent=Path.GetDirectoryName(target);Need(!string.IsNullOrEmpty(parent),"Укажите отдельную папку проекта");Directory.CreateDirectory(parent);
       string result;Run(RequirePortableGit(home),"clone --branch "+Q(b)+" -- "+Q(url)+" "+Q(target),parent,Encoding.UTF8,true,out result);CheckRemote();
     }
   },false);
 }
 void QuickCloudBuild(){
   int p=projectIndex;string r="avdeev-dev/"+RepoNames[p],w=p==3?"build-developer-center.yml":"build-revit.yml",channel=DevelopmentBranch(p);
   if(!Confirm("Запустить облачную сборку "+ProjectIds[p]+" из "+channel+"? Локальные изменения не входят в неё. Используется квота GitHub."))return;
   RunWork(()=>{Gh("workflow run "+w+" --repo "+r+" --ref "+channel);Log("Запуск запрошен. После завершения выберите сборку.");},false);
 }
 static readonly string[][] LocalProjects={
   new[]{@"src\Core\VKiPT.Utilities.Core.csproj",@"src\Loader\VKiPT.Utilities.csproj"},
   new[]{@"src\Core\WFAS.Calculations.Core.csproj",@"src\Loader\WFAS.Calculations.Loader.csproj"},
   new[]{"PBCord.csproj",@"src\Loader\PBCord.Loader.csproj"}
 };
 static void CopyFileTo(string source,string target){SafePath(source);Need(File.Exists(source),"Отсутствует "+source);Directory.CreateDirectory(Path.GetDirectoryName(target));File.Copy(source,target,false);}
 static int RequiredSdk(string y){return y=="2027"?10:8;}

 // Local acceptance is intentionally separate from GitHub Actions provenance.
 sealed class LocalAccepted {
   public int Product;
   public string Year,Version,Branch,Sha,Zip,Digest;
 }
 readonly Dictionary<string,LocalAccepted> localAccepted=new Dictionary<string,LocalAccepted>();
 Button quickLocalAll,quickLocalPick,quickLocalReport;
 Expander cloudOptions;
 Grid ButtonPair(Button left,Button right){var row=new Grid();row.ColumnDefinitions.Add(new ColumnDefinition());row.ColumnDefinitions.Add(new ColumnDefinition());left.Margin=new Thickness(0,3,4,3);right.Margin=new Thickness(4,3,0,3);Grid.SetColumn(right,1);row.Children.Add(left);row.Children.Add(right);return row;}
 readonly Dictionary<int,string> localReports=new Dictionary<int,string>();
 static string LocalKey(int p,string y){return p+":"+y;}
 LocalAccepted CurrentLocal(){
   LocalAccepted a;
   return localAccepted.TryGetValue(LocalKey(projectIndex,year.SelectedItem as string),out a)?a:null;
 }
 bool IsSelectedLocal(){
   var a=CurrentLocal();
   return a!=null&&readyChannel=="local-tested"&&readyProduct==a.Product&&readyYear==a.Year&&readyVersion==a.Version&&readyCommit==a.Sha&&readyZip==a.Zip&&readyHash==a.Digest&&readyRun=="";
 }
 bool CanInstallSelected(){
   return ReadyForSelection()&&(AlphaInstallAllowed(projectIndex,readyChannel)||(projectIndex==0&&((IsSelectedLocal()&&CurrentLocal().Branch=="Alpha")||IsReviewedToolsImport())));
 }
 void SelectLocalAccepted(){
   var a=CurrentLocal();Need(a!=null,"Для выбранного продукта и года ещё нет проверенного локального пакета в этом сеансе.");
   SafePath(a.Zip);Need(File.Exists(a.Zip)&&Hash(a.Zip)==a.Digest,"Локальный ZIP изменился или отсутствует");
   readyProduct=a.Product;readyYear=a.Year;readyVersion=a.Version;readyZip=a.Zip;readyHash=a.Digest;readyChannel="local-tested";readyCommit=a.Sha;readyRun="";ReadyStatus();
 }
 void OpenLocalReport(){
   string report;Need(localReports.TryGetValue(projectIndex,out report)&&File.Exists(report),"Нет диагностического архива в этом сеансе");
   var dialog=new Microsoft.Win32.SaveFileDialog{FileName=Path.GetFileName(report),Filter="ZIP-архив|*.zip",OverwritePrompt=true};
   if(dialog.ShowDialog()!=true)return;
   if(!Confirm("Архив содержит журналы компиляции, включая пути на этом ПК. Проверьте содержимое перед передачей. Сохранить копию?"))return;
   SafePath(dialog.FileName);File.Copy(report,dialog.FileName,true);Log("Диагностический архив: "+dialog.FileName);
 }
 void LocalBuildSimple(){StartLocalAcceptance(false);}
 void StartLocalAcceptance(bool all){
   int p=projectIndex;string y=year.SelectedItem as string;
   Need(p<3&&Years.Contains(y),"Выберите плагин и Revit");
   Capture();
   string b=branch;
   Need(p!=0||b=="Alpha","Локальный тест WFAS_Tools разрешён только из ветки Alpha.");
   if(!Confirm("Скачать точный коммит GitHub и собрать "+ProjectIds[p]+" / "+(all?"Revit 2024–2027":"Revit "+y)+"?\nВетка: "+b+"\nНужны разрешённые .NET SDK и доступ к NuGet. PowerShell не используется. Для PBCord также Python. Локальные изменения не входят. GitHub Actions, установка и публикация не запускаются."))return;
   var ys=all?Years.ToArray():new[]{y};
   foreach(string item in ys)localAccepted.Remove(LocalKey(p,item));
   localReports.Remove(p);readyProduct=-1;readyChannel="";QuickStatus();
   RunWork(()=>RunLocalAcceptance(p,b,ys,y));
 }
 static string VerifyLocalZip(string source,string report,int p,string y,string v){
   string zip=Path.Combine(source,ZipPrefixes[p]+"_v"+v+"_Revit"+y+".zip");
   RequireExpectedName(zip,p,y,v);
   SafePath(zip);Need(File.Exists(zip),"Нет ZIP: "+zip);
   string manifest=Path.Combine(source,"SHA256.txt");
   SafePath(manifest);Need(File.Exists(manifest),"Нет SHA256.txt");
   string line=File.ReadAllText(manifest).Trim();
   var m=Regex.Match(line,@"\A([a-fA-F0-9]{64})\s+([A-Za-z0-9_.-]+)\z");
   Need(m.Success&&m.Groups[2].Value==Path.GetFileName(zip),"Внешний SHA256.txt не соответствует ZIP");
   string digest=Hash(zip);Need(digest.Equals(m.Groups[1].Value,StringComparison.OrdinalIgnoreCase),"SHA256 mismatch: "+zip);
   string extracted=Path.Combine(report,"verify_"+Guid.NewGuid().ToString("N"));
   Directory.CreateDirectory(extracted);
   try{ExtractChecked(zip,extracted,product:p,revitYear:y);CheckPackage(extracted,p,y,v);}
   finally{Directory.Delete(extracted,true);}
   return digest;
 }
 void RunLocalAcceptance(int p,string b,string[] ys,string preferred){
   CheckIdentity();Need(branch==b,"Ветка изменилась");
   Need(Path.IsPathRooted(build)&&!build.StartsWith(@"\\")&&new DriveInfo(Path.GetPathRoot(build)).DriveType==DriveType.Fixed,"Выберите локальную папку сборки");
   Need(!SameOrChild(build,repo)&&!SameOrChild(repo,build),"Папка сборки должна быть отдельной от репозитория");
   SafePath(build);
   string job=Path.Combine(build,"accept_"+Guid.NewGuid().ToString("N"));
   string report=Path.Combine(job,"report"),packages=Path.Combine(job,"packages");
   Directory.CreateDirectory(report);Directory.CreateDirectory(packages);
   string meta=Path.Combine(report,"SUMMARY.txt");
   File.WriteAllLines(meta,new[]{"Product="+ProjectIds[p],"Branch="+b,"Requested="+string.Join(",",ys),"Mode=local acceptance; no deployment or publication"},Encoding.UTF8);
   var completed=new List<LocalAccepted>();
   try{
     string r="avdeev-dev/"+RepoNames[p];
     Git("fetch --no-tags origin "+Q(b),true);
     string sha=Git("rev-parse --verify FETCH_HEAD",true);
     Need(ValidSha(sha)&&sha==CommitAt(r,b),"Ветка GitHub изменилась; повторите сборку");
     string v=VersionAt(r,sha);
     File.AppendAllLines(meta,new[]{"Commit="+sha,"Version="+v},Encoding.UTF8);
     string sdk;Run("dotnet.exe","--list-sdks",home,Encoding.UTF8,true,out sdk);
     foreach(int required in ys.Select(RequiredSdk).Concat(new[]{8}).Distinct())
       Need(sdk.Split('\n').Any(l=>Regex.IsMatch(l,@"^"+required+@"\.")),"Не найден .NET SDK "+required+".x");
     if(p==2)Run("python.exe","--version",home,Encoding.UTF8,true,out sdk);
     string archive=Path.Combine(job,"source.zip");
     Git("archive --format=zip --output="+Q(archive)+" "+sha,true);
     Need(File.Exists(archive),"Не получен снимок исходников");
     // One clean snapshot per year avoids stale outputs and cross-target obj collisions.
     foreach(string y in ys){
       Progress(completed.Count,ys.Length,"Локальная приёмка Revit "+y);
       string src=Path.Combine(job,"source_"+y);
       Directory.CreateDirectory(src);
       ExtractChecked(archive,src,100000,2L*1024*1024*1024);
       Need(File.ReadAllText(Path.Combine(src,"VERSION.txt")).Trim()==v,"Версия снимка не совпадает с GitHub");
       string outputDir=Path.Combine(src,"ci-output");
       Need(!Directory.Exists(outputDir),"В снимке обнаружены готовые пакеты; сборка остановлена");
       NativeProductBuild(src,p,y,v,sha);
       if(p==0)outputDir=Path.Combine(outputDir,"Revit"+y);
       string target=Path.Combine(packages,"Revit"+y),diagnostics=Path.Combine(report,"Revit"+y);
       Directory.CreateDirectory(target);Directory.CreateDirectory(diagnostics);
       string digest=VerifyLocalZip(outputDir,report,p,y,v);
       string name=ZipPrefixes[p]+"_v"+v+"_Revit"+y+".zip";
       foreach(string n in new[]{name,"SHA256.txt","BUILD_REPORT.txt"})CopyFileTo(Path.Combine(outputDir,n),Path.Combine(target,n));
       string zip=Path.Combine(target,name);Need(Hash(zip)==digest,"ZIP изменился при копировании");
       CopyFileTo(Path.Combine(target,"SHA256.txt"),Path.Combine(diagnostics,"SHA256.txt"));
       CopyFileTo(Path.Combine(target,"BUILD_REPORT.txt"),Path.Combine(diagnostics,"BUILD_REPORT.txt"));
       completed.Add(new LocalAccepted{Product=p,Year=y,Version=v,Branch=b,Sha=sha,Zip=zip,Digest=digest});
       File.AppendAllLines(meta,new[]{"PASS Revit "+y+" SHA256="+digest},Encoding.UTF8);
       Progress(completed.Count,ys.Length,"Проверен Revit "+y);
     }
     File.AppendAllLines(meta,new[]{"AUTOMATED ACCEPTANCE PASS","Real Revit tests not performed."},Encoding.UTF8);
     Dispatcher.Invoke(new Action(()=>{
       foreach(var a in completed)localAccepted[LocalKey(p,a.Year)]=a;
       year.SelectedItem=preferred;SelectLocalAccepted();
     }));
     Log("Проверенные локальные пакеты: "+packages);
   }catch(Exception ex){
     File.AppendAllLines(meta,new[]{"FAIL: "+ex.Message},Encoding.UTF8);Log("Локальная приёмка: "+ex.Message);throw;
   }finally{
     try{
       if(!string.IsNullOrEmpty(logPath)&&File.Exists(logPath))File.Copy(logPath,Path.Combine(report,"validation.log"),true);
       string diagnosticZip=Path.Combine(job,"WFAS_"+ProjectIds[p]+"_diagnostics.zip");
       System.IO.Compression.ZipFile.CreateFromDirectory(report,diagnosticZip);
       Dispatcher.Invoke(new Action(()=>localReports[p]=diagnosticZip));
       Log("Диагностика: "+diagnosticZip);
     }catch(Exception ex){Log("Не удалось сформировать диагностический архив: "+ex.Message);}
   }
 }
 void AddMain(StackPanel overview){
   quickOverviewTitle=Text("",20,true);overview.Children.Add(quickOverviewTitle);
   var box=new StackPanel();box.Children.Add(Text("1. Версия Revit",17,true));
   year.ItemsSource=Years;year.SelectedItem=Read("ADMIN_YEAR","2024");if(year.SelectedIndex<0)year.SelectedIndex=0;
   year.Style=(Style)Resources["FluentCombo"];year.MinHeight=34;year.Width=160;year.HorizontalAlignment=HorizontalAlignment.Left;box.Children.Add(year);
   Bind(installedSummary,TextBlock.ForegroundProperty,"Ink");installedSummary.TextWrapping=TextWrapping.Wrap;installedSummary.Margin=new Thickness(0,5,0,0);box.Children.Add(installedSummary);developerChannelText=Text("",12);Bind(developerChannelText,TextBlock.ForegroundProperty,"Muted");box.Children.Add(developerChannelText);developerChannelButton=Btn("Включить Alpha для этого Revit",ToggleDeveloperChannel);box.Children.Add(developerChannelButton);quickRevitCard=Card(box);overview.Children.Add(quickRevitCard);
   var actions=new StackPanel();actions.Children.Add(Text("2. Локальная сборка",17,true));quickSourceInfo=Text("",12);Bind(quickSourceInfo,TextBlock.ForegroundProperty,"Muted");actions.Children.Add(quickSourceInfo);
   quickLocal=Btn("Собрать и проверить",LocalBuildSimple,true);
   quickLocalAll=Btn("Все Revit 2024–2027",()=>StartLocalAcceptance(true));
   actions.Children.Add(ButtonPair(quickLocal,quickLocalAll));
   quickLocalPick=Btn("Выбрать готовый пакет",SelectLocalAccepted);
   quickLocalReport=Btn("Экспорт отчёта ZIP",OpenLocalReport);
   actions.Children.Add(ButtonPair(quickLocalPick,quickLocalReport));
   var more=new StackPanel{Margin=new Thickness(0,4,0,0)};
   quickDownload=Btn("Скачать готовую сборку с GitHub",DownloadLatest);more.Children.Add(quickDownload);
   quickImport=Btn("Открыть готовый ZIP (локальный тест)",ImportPackage);more.Children.Add(quickImport);
   quickCloud=Btn("Запустить облачную сборку",QuickCloudBuild);more.Children.Add(quickCloud);
   cloudOptions=new Expander{Header="Другие способы получения пакета",Content=more,Margin=new Thickness(0,7,0,0)};
   Bind(cloudOptions,Control.ForegroundProperty,"Ink");actions.Children.Add(cloudOptions);overview.Children.Add(Card(actions));
   var install=new StackPanel();quickInstallTitle=Text("",17,true);install.Children.Add(quickInstallTitle);packageStatus.TextWrapping=TextWrapping.Wrap;Bind(packageStatus,TextBlock.ForegroundProperty,"Muted");install.Children.Add(packageStatus);
   quickInstall=Btn("Установить / обновить",InstallReady,true);install.Children.Add(quickInstall);
   pbAutoEnabled=File.Exists(Path.Combine(cfg,"pbcord-auto-update.enabled"));pbAuto.IsChecked=pbAutoEnabled;pbAuto.Checked+=(o,e)=>SavePbAuto(true);pbAuto.Unchecked+=(o,e)=>SavePbAuto(false);install.Children.Add(pbAuto);pbHot=Btn("Горячее обновление PBCord",QueueSelectedHot);install.Children.Add(pbHot);pbStatus=Btn("Статус горячего обновления PBCord",ShowPbHotStatus);install.Children.Add(pbStatus);
   toolsAutoEnabled=File.Exists(Path.Combine(cfg,"wfas-tools-auto-update.enabled"));toolsAuto.IsChecked=toolsAutoEnabled;
   toolsAuto.Checked+=(o,e)=>SaveToolsAuto(true);toolsAuto.Unchecked+=(o,e)=>SaveToolsAuto(false);install.Children.Add(toolsAuto);
   toolsHot=Btn("Горячее обновление Alpha для администратора",QueueSelectedToolsHot,true);install.Children.Add(toolsHot);
   toolsHotSummary.TextWrapping=TextWrapping.Wrap;Bind(toolsHotSummary,TextBlock.ForegroundProperty,"Muted");install.Children.Add(toolsHotSummary);
   toolsStatus=Btn("Статус горячего обновления WFAS_Tools",ShowToolsHotStatus);install.Children.Add(toolsStatus);
   calcHot=Btn("Горячее обновление Alpha WFAS_Calculations",QueueSelectedCalculationsHot,true);install.Children.Add(calcHot);
   calcHotSummary.TextWrapping=TextWrapping.Wrap;Bind(calcHotSummary,TextBlock.ForegroundProperty,"Muted");install.Children.Add(calcHotSummary);
   calcStatus=Btn("Статус горячего обновления WFAS_Calculations",ShowCalculationsHotStatus);install.Children.Add(calcStatus);
   var hotTimer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
   hotTimer.Tick+=(o,e)=>{if(!busy&&projectIndex==0)RefreshToolsHotStatus();if(!busy&&projectIndex==1)RefreshCalculationsHotStatus();};
   Loaded+=(o,e)=>hotTimer.Start();Closed+=(o,e)=>hotTimer.Stop();
   quickAlphaSelect=Btn("Выбрать Alpha для переноса в Stable",SelectAlphaRelease);install.Children.Add(quickAlphaSelect);quickInstallCard=Card(install);overview.Children.Add(quickInstallCard);
   var publish=new StackPanel();publish.Children.Add(Text("4. Для сотрудников",18,true));publish.Children.Add(Text("Только опубликованный GitHub Release, чей тег принадлежит ветке Stable. Alpha не копируется напрямую.",13));quickPublish=Btn("Выложить Stable для сотрудников",PublishStableRelease,true);publish.Children.Add(quickPublish);quickStableCard=Card(publish);overview.Children.Add(quickStableCard);
   overview.Children.Add(Btn("Выбрать другую сборку или версию",()=>Go("GitHub Actions")));
   year.SelectionChanged+=(o,e)=>QuickStatus();
 }


 // Publish a complete, approved version to the employee share; never overwrite a version.
 static string PublishApprovedFolder(string root,int p,string v,Dictionary<string,string> sources){
   Need(p>=0&&p<3&&Regex.IsMatch(v,@"^[0-9]+\.[0-9]+\.[0-9]+$"),"Некорректная версия");
   Need(sources.Count==Years.Length&&Years.All(y=>sources.ContainsKey(y)),"Требуются четыре пакета");
   root=Path.GetFullPath(root);Need(Directory.Exists(root),"Общая папка не существует");SafePath(root);
   string product=Path.Combine(root,ProductFolders[p]),target=Path.Combine(product,v);
   SafePath(product);SafePath(target);Need(!Directory.Exists(target)&&!File.Exists(target),"Версия уже опубликована. Перезапись запрещена.");
   Directory.CreateDirectory(product);
   string stageBase=Path.Combine(root,".wfas-staging"),job=Path.Combine(stageBase,Guid.NewGuid().ToString("N")),stage=Path.Combine(job,"payload");
   SafePath(stageBase);Directory.CreateDirectory(stage);
   try{
     var sums=new List<string>();
     foreach(string y in Years){
       string name=ZipPrefixes[p]+"_v"+v+"_Revit"+y+".zip",source=sources[y];
       Need(Path.GetFileName(source)==name,"Имя пакета не соответствует версии Revit");
       SafePath(source);string expected=Hash(source),dest=Path.Combine(stage,name);
       File.Copy(source,dest,false);Need(Hash(dest)==expected,"Ошибка копирования "+name);
       sums.Add(expected+"  "+name);
     }
     File.WriteAllLines(Path.Combine(stage,"SHA256.txt"),sums,Encoding.ASCII);
     // Staging is at depth 3: the employee installer scans only depths 0–2.
     // Move the whole completed folder on the same share; no partially copied version is exposed.
     Need(!Directory.Exists(target)&&!File.Exists(target),"Версия уже опубликована");
     Directory.Move(stage,target);
     return target;
   }finally{if(Directory.Exists(job))Directory.Delete(job,true);}
 }


 // Release management: only draft releases, never automatic publication.
 ComboBox releaseProject=new ComboBox();
 TextBox releaseRunId=new TextBox(),releaseVersion=new TextBox();
 ListBox releaseList=new ListBox{Height=145};
 string ReleaseRepo(){return "avdeev-dev/"+RepoNames[releaseProject.SelectedIndex];}
 void RefreshReleases(){
   string r=ReleaseRepo();
   RunWork(()=>{
     string result;Run(BundledGh(),"release list --repo "+r+" --limit 30",home,Encoding.UTF8,true,out result);
     var rows=result.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
     Dispatcher.Invoke(new Action(()=>{releaseList.ItemsSource=rows;Go("Релизы");}));
   });
 }
 void SelectReleaseBuild(){
   var row=buildRows.SelectedItem as BuildRow;int p=cloudRepo.SelectedIndex;
   Need(p>=0&&p<3&&row!=null&&row.Branch==ReleaseBranch(p)&&row.State=="completed"&&row.Result=="success","Выберите успешную сборку ветки релиза в GitHub Actions");
   releaseProject.SelectedIndex=p;releaseRunId.Text=row.Id;Go("Релизы");
 }
 void PrepareDraft(){
   int p=releaseProject.SelectedIndex;string r=ReleaseRepo(),id=releaseRunId.Text.Trim(),v=releaseVersion.Text.Trim();
   Need(p>=0&&p<3&&Regex.IsMatch(id,@"^[0-9]{1,20}$")&&Regex.IsMatch(v,@"^[0-9]+\.[0-9]+\.[0-9]+$"),"Укажите сборку и версию x.y.z");
   if(!Confirm("Создать ЧЕРНОВИК релиза "+ProjectIds[p]+" v"+v+" из запуска "+id+"? Нужен существующий тег v"+v+" на коммите этой сборки. Подтвердите, что четыре версии проверены в Revit. Публикация не выполняется."))return;
   RunWork(()=>{
     string result;Run(BundledGh(),"run view "+id+" --repo "+r+" --json headSha,headBranch,status,conclusion,workflowName --jq "+Q("[.headSha,.headBranch,.status,.conclusion,.workflowName]|@tsv"),home,Encoding.UTF8,true,out result);
     var a=result.Trim().Split('\t');Need(a.Length==5&&Regex.IsMatch(a[0],@"^[a-f0-9]{40}$")&&a[1]=="main"&&a[2]=="completed"&&a[3]=="success","Запуск не является успешной сборкой main");
     string commit=a[0];VerifyRun(r,id,ReleaseBranch(p),commit);
     Run(BundledGh(),"api repos/"+r+"/actions/runs/"+id+" --jq "+Q(".path"),home,Encoding.UTF8,true,out result);
     Need(result.Trim()==".github/workflows/build-revit.yml","Неверный сценарий сборки");
     Run(BundledGh(),"api repos/"+r+"/commits/v"+v+" --jq "+Q(".sha"),home,Encoding.UTF8,true,out result);
     Need(result.Trim()==commit,"Тег версии не совпадает с коммитом сборки");
     string dest=Path.Combine(cfg,"release-stage",ProjectIds[p],"v"+v+"_"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dest);
     var assets=new List<string>();var sums=new List<string>();
     foreach(string y in Years){
       string zip=DownloadVerified(p,r,id,ArtifactPrefixes[p]+"-Revit"+y,false);
       Need(Path.GetFileName(zip)==ZipPrefixes[p]+"_v"+v+"_Revit"+y+".zip","Версии четырёх пакетов не совпадают");
       string target=Path.Combine(dest,Path.GetFileName(zip));File.Copy(zip,target);Need(Hash(zip)==Hash(target),"Ошибка копирования пакета");assets.Add(target);sums.Add(Hash(target)+"  "+Path.GetFileName(target));
     }
     string checksum=Path.Combine(dest,"SHA256.txt");File.WriteAllLines(checksum,sums,Encoding.ASCII);assets.Add(checksum);
     string notes=Path.Combine(dest,"RELEASE_NOTES.md");File.WriteAllText(notes,ProjectIds[p]+" v"+v+"\n\nGitHub Actions: https://github.com/"+r+"/actions/runs/"+id+"\nCommit: "+commit+"\nRevit 2024-2027. Packages verified by SHA256; runtime acceptance confirmed by operator, not by CI.\n",Encoding.UTF8);
     Run(BundledGh(),"release create v"+v+" "+string.Join(" ",assets.Select(x=>Q(x)))+" --repo "+r+" --verify-tag --draft --title "+Q(ProjectIds[p]+" v"+v)+" --notes-file "+Q(notes),home,Encoding.UTF8,true,out result);
     Log("Черновик создан. Проверьте комплектность на GitHub перед ручной публикацией. Локальная копия: "+dest);
   });
 }
 void AddReleaseControls(StackPanel page){
   var c=new StackPanel();c.Children.Add(Text("Комплект из GitHub Actions / черновики релизов",18,true));
   c.Children.Add(Text("Черновик из успешной сборки Stable (WFAS_Tools), для остальных — main. Публикация сотрудникам выполняется с главного экрана из официального Stable-релиза."));
   releaseProject.ItemsSource=ProjectIds.Take(3).ToArray();releaseProject.SelectedIndex=0;c.Children.Add(releaseProject);
   releaseProject.SelectionChanged+=(o,e)=>{releaseRunId.Text="";releaseList.ItemsSource=null;};
   c.Children.Add(Btn("Обновить список релизов",RefreshReleases));c.Children.Add(releaseList);
   c.Children.Add(Text("ID успешного запуска main",13));c.Children.Add(releaseRunId);
   c.Children.Add(Text("Версия X.Y.Z (для черновика GitHub нужен тег vX.Y.Z)",13));c.Children.Add(releaseVersion);
   
   c.Children.Add(Btn("Создать черновик с четырьмя пакетами",PrepareDraft));
   c.Children.Add(Btn("Открыть GitHub Releases",()=>Process.Start(new ProcessStartInfo("https://github.com/"+ReleaseRepo()+"/releases"){UseShellExecute=true})));
   page.Children.Add(Card(c));
 }
 // A headless smoke test runs in a temporary folder and never touches installed Revit add-ins.
 static void WritePbFixtureAssembly(string path,Version version){
   string dir=Path.GetDirectoryName(path),file=Path.GetFileName(path);
   var identity=new System.Reflection.AssemblyName(Path.GetFileNameWithoutExtension(file));identity.Version=version;
   var asm=AppDomain.CurrentDomain.DefineDynamicAssembly(identity,System.Reflection.Emit.AssemblyBuilderAccess.Save,dir);
   asm.DefineDynamicModule(identity.Name,file);asm.Save(file);
 }
 static int SelfTest(){
   string root=Path.Combine(Path.GetTempPath(),"WFAS_DC_Test_"+Guid.NewGuid().ToString("N"));
   try{
     Directory.CreateDirectory(root);string zip=Path.Combine(root,"good.zip"),outdir=Path.Combine(root,"out");Directory.CreateDirectory(outdir);
     using(var z=System.IO.Compression.ZipFile.Open(zip,System.IO.Compression.ZipArchiveMode.Create)){using(var w=new StreamWriter(z.CreateEntry("folder/test.txt").Open()))w.Write("WFAS");}
     ExtractChecked(zip,outdir);Need(File.ReadAllText(Path.Combine(outdir,"folder","test.txt"))=="WFAS","ZIP read");
     NativePackagingSelfTest(root);
     SignedDiagnosticSelfTest(root);
     Need(WFAS.HotUpdate.ToolsLoaderVersionPolicy.Matches(new Version(4,5,12,0),new Version(4,5,13),true,true),"Pinned Tools loader");
     Need(!WFAS.HotUpdate.ToolsLoaderVersionPolicy.Matches(new Version(4,5,12,0),new Version(4,5,13),true,false),"Legacy exact version");
     Need(!WFAS.HotUpdate.ToolsLoaderVersionPolicy.Matches(new Version(4,5,12,0),new Version(4,5,13),false,true),"Core exact version");
     Need(!WFAS.HotUpdate.ToolsLoaderVersionPolicy.Matches(new Version(4,5,14,0),new Version(4,5,13),true,true),"Newer loader rejected");
     string pb=Path.Combine(root,"pb-hot");Directory.CreateDirectory(pb);
     EnsurePbQueueAvailable(pb);
     string pbId=Guid.NewGuid().ToString("N"),pbPending=Path.Combine(pb,"pending.txt"),pbAck=Path.Combine(pb,"status_"+pbId+".txt");
     File.WriteAllLines(pbPending,new[]{pbId,Convert.ToBase64String(new byte[32])});
     bool pbBusy=false;try{EnsurePbQueueAvailable(pb);}catch(InvalidOperationException){pbBusy=true;}Need(pbBusy,"PBCord pending protection");
     foreach(string state in new[]{"activated","failed","rolled_back","restart_required"}){File.WriteAllText(pbAck,state);EnsurePbQueueAvailable(pb);}
     File.WriteAllText(pbAck,"unknown");bool pbInvalid=false;try{EnsurePbQueueAvailable(pb);}catch(InvalidOperationException){pbInvalid=true;}Need(pbInvalid,"PBCord invalid acknowledgement");
     string pbLoader=Path.Combine(pb,"loader.dll"),pbCandidate=Path.Combine(pb,"candidate.dll");
     File.WriteAllText(pbLoader,"loader");File.Copy(pbLoader,pbCandidate);EnsurePbLoaderUnchanged(pbLoader,pbCandidate);
     File.WriteAllText(pbCandidate,"changed loader");bool pbRestart=false;try{EnsurePbLoaderUnchanged(pbLoader,pbCandidate);}catch(InvalidOperationException){pbRestart=true;}Need(pbRestart,"PBCord changed loader requires restart");
     File.WriteAllText(Path.Combine(pb,"active.txt"),"saved core");
     string pbArchive=ArchivePbQueue(pb);
     Need(!File.Exists(pbPending)&&!File.Exists(Path.Combine(pb,"active.txt"))&&File.Exists(Path.Combine(pbArchive,"pending.txt")),"PBCord full install retires hot pointers");
     RestorePbQueue(pb,pbArchive);
     Need(File.Exists(pbPending)&&File.ReadAllText(Path.Combine(pb,"active.txt"))=="saved core","PBCord failed install restores pointers");
     File.WriteAllText(pbAck,"rolled_back");EnsurePbQueueAvailable(pb);
     string pbNext=Guid.NewGuid().ToString("N"),pbStage=Path.Combine(pb,pbNext);Directory.CreateDirectory(pbStage);
     string pbCore=Path.Combine(pbStage,"PBCord.dll");File.WriteAllBytes(pbCore,new byte[]{1,2,3});
     PublishPbPointer(pb,pbNext,pbCore);
     var pbRows=File.ReadAllLines(pbPending);
     Need(pbRows.Length==2&&pbRows[0]==pbNext&&pbRows[1]=="A5BYxvLAy0ksUzsKTRTvd8wPeKvMztUofYShogEc+4E=","PBCord legacy wire protocol");
     string pbSimpleId=Guid.NewGuid().ToString("N");
     PublishPbPointer(pb,pbSimpleId,pbCore,new string('A',64),"0.7.2","main");
     var pbSimpleRows=File.ReadAllLines(pbPending);
     Need(pbSimpleRows.Length==5&&pbSimpleRows[0]==pbSimpleId&&pbSimpleRows[2]==new string('A',64)&&pbSimpleRows[3]=="0.7.2"&&pbSimpleRows[4]=="main","PBCord Simple wire protocol");
     File.WriteAllText(Path.Combine(pb,"status_"+pbSimpleId+".txt"),"activated");
     EnsurePbQueueAvailable(pb);
     string pbPackage=Path.Combine(root,"pb-package");Directory.CreateDirectory(Path.Combine(pbPackage,"PBCord"));
     WritePbFixtureAssembly(Path.Combine(pbPackage,@"PBCord\PBCord.dll"),new Version(0,7,1,0));
     WritePbFixtureAssembly(Path.Combine(pbPackage,@"PBCord\PBCord.Loader.dll"),new Version(0,7,0,0));
     File.WriteAllText(Path.Combine(pbPackage,"PBCord.addin"),@"<RevitAddIns><AddIn Type=""Application""><Assembly>PBCord\PBCord.Loader.dll</Assembly><AddInId>9e82b65a-57a7-4dc3-8f2b-ff2e84e80b24</AddInId><FullClassName>PBCord.Loader.App</FullClassName></AddIn></RevitAddIns>");
     File.WriteAllLines(Path.Combine(pbPackage,"SHA256SUMS.txt"),ManagedFiles[2].Select(x=>Hash(Path.Combine(pbPackage,x))+"|"+x).ToArray(),Encoding.ASCII);
     string pbZip=Path.Combine(root,"PBCord_v0.7.1_Revit2024.zip"),pbUnzip=Path.Combine(root,"pb-unzip");Directory.CreateDirectory(pbUnzip);
     System.IO.Compression.ZipFile.CreateFromDirectory(pbPackage,pbZip);ExtractChecked(pbZip,pbUnzip);CheckPackage(pbUnzip,2,"2024","0.7.1");
     string pbOuter=Path.Combine(root,"SHA256.txt"),pbDigest=Hash(pbZip);
     File.WriteAllText(pbOuter,pbDigest+"  "+Path.GetFileName(pbZip),Encoding.ASCII);
     Need(VerifyLocalZip(root,root,2,"2024","0.7.1")==pbDigest,"Local external/internal SHA256 validation");
     File.WriteAllText(pbOuter,new string('0',64)+"  "+Path.GetFileName(pbZip),Encoding.ASCII);
     bool outerRejected=false;try{VerifyLocalZip(root,root,2,"2024","0.7.1");}catch(InvalidOperationException){outerRejected=true;}Need(outerRejected,"Local invalid external SHA256 rejected");
     File.Delete(pbOuter);
     bool pbBadVersion=false;try{CheckPackage(pbUnzip,2,"2024","0.7.2");}catch(InvalidOperationException){pbBadVersion=true;}Need(pbBadVersion,"PBCord wrong core version");
     File.AppendAllText(Path.Combine(pbUnzip,"PBCord.addin"),"corrupt");
     bool pbBadHash=false;try{CheckPackage(pbUnzip,2,"2024","0.7.1");}catch(InvalidOperationException){pbBadHash=true;}Need(pbBadHash,"PBCord tampered package");
     string hot=Path.Combine(root,"hot"),hash=Hash(zip);
     string job=PublishToolsRequest(hot,zip,hash,"4.5.9",s=>Need(File.Exists(Path.Combine(s,"folder","test.txt")),"Hot verification"));
     var req=ParseToolsRequest(ReadHotSmall(Path.Combine(hot,"pending.txt")));
     Need(req.Id==job&&req.Hash==hash.ToUpperInvariant()&&req.Version=="4.5.9"&&Hash(Path.Combine(hot,job,"package.zip"))==hash,"WFAS hot request");
     Need(PublishToolsRequest(hot,zip,hash,"4.5.9",s=>{})==job&&ToolsStatusText(hot).Contains("в очереди"),"Hot duplicate pending");
     bool pendingBlocked=false;try{PublishToolsRequest(hot,zip,hash,"4.5.10",s=>{});}catch(InvalidOperationException){pendingBlocked=true;}Need(pendingBlocked,"Pending overwrite forbidden");
     File.WriteAllText(req.StatusPath(hot),"activated\n4.5.9\n"+req.Hash+"\nOK\n");
     Need(ToolsStatusText(hot).Contains("подтвердил активацию"),"Hot activation acknowledgement");
     string next=PublishToolsRequest(hot,zip,hash,"4.5.10",s=>{});Need(next!=job,"Hot next request after ack");
     var nextReq=ParseToolsRequest(ReadHotSmall(Path.Combine(hot,"pending.txt")));
     File.WriteAllText(nextReq.StatusPath(hot),"restart_required\n4.5.10\n"+nextReq.Hash+"\nRestart\n");
     Need(ToolsStatusText(hot).Contains("Требуется полная установка"),"Hot restart acknowledgement");
     bool wrongHash=false;try{PublishToolsRequest(hot,zip,new string('0',64),"4.5.11",s=>{});}catch(InvalidOperationException){wrongHash=true;}
     Need(wrongHash&&ParseToolsRequest(ReadHotSmall(Path.Combine(hot,"pending.txt"))).Id==next,"Bad hash must not replace pending");
     File.WriteAllText(nextReq.StatusPath(hot),"activated\n4.5.9\n"+nextReq.Hash+"\nOK\n");
     bool wrongAck=false;try{ToolsStatusText(hot);}catch(InvalidOperationException){wrongAck=true;}Need(wrongAck,"Mismatched acknowledgement");
     Need(!ToolsHotAllowed(0,"local",new string('a',40),"1")&&!ToolsHotAllowed(0,"Stable",new string('a',40),"1")&&!ToolsHotAllowed(2,"Alpha",new string('a',40),"1")&&ToolsHotAllowed(0,"Alpha",new string('a',40),"1"),"Hot Alpha gate");
     Need(!PBCordHotAllowed(2,"local",new string('a',40),"1")&&!PBCordHotAllowed(2,"main",new string('a',40),"")&&!PBCordHotAllowed(2,"Alpha",new string('a',40),"1")&&PBCordHotAllowed(2,"main",new string('a',40),"1"),"PBCord hot update requires verified main workflow provenance");
     Need(!CalculationsHotAllowed(1,"local",new string('a',40),"1")&&!CalculationsHotAllowed(1,"Stable",new string('a',40),"1")&&!CalculationsHotAllowed(2,"Alpha",new string('a',40),"1")&&CalculationsHotAllowed(1,"Alpha",new string('a',40),"1"),"Calculations hot update requires verified Alpha workflow provenance");
     string reportSha=new string('a',40);
     Need(BuildReportMatches(new[]{"Version=4.5.14; Revit=2024; Commit="+reportSha,"Version=4.5.14","Revit=2024","Commit="+reportSha},"4.5.14","2024",reportSha),"Combined build report");
     Need(BuildReportMatches(new[]{"Version=0.6.6","Revit=2024","Commit="+reportSha},"0.6.6","2024",reportSha),"Split legacy build report");
     Need(!BuildReportMatches(new[]{"Version=4.5.14; Revit=2024; Commit="+reportSha,"Commit="+new string('b',40)},"4.5.14","2024",reportSha),"Conflicting report commit");
     Need(!BuildReportMatches(new[]{"Version=4.5.14","Revit=2025","Commit="+reportSha},"4.5.14","2024",reportSha),"Wrong report year");
     Need(!BuildReportMatches(new[]{"Version=4.5.14","Revit=2024","Commit="+reportSha,"AcceptanceBaseline=true"},"4.5.14","2024",reportSha),"Acceptance baseline must not become an official artifact");
     Need(!BuildReportMatches(new[]{"Version=4.5.14","Revit=2024"},"4.5.14","2024",reportSha),"Missing report commit");
     string modeRoot=Path.Combine(root,"developer-mode");
     Need(!DeveloperAlpha(modeRoot,0,"2024"),"Stable is default");
     SetDeveloperAlpha(modeRoot,0,"2024",true);
     Need(DeveloperAlpha(modeRoot,0,"2024")&&!DeveloperAlpha(modeRoot,0,"2025")&&!DeveloperAlpha(modeRoot,1,"2024"),"Developer preference isolation");
     SetDeveloperAlpha(modeRoot,0,"2024",false);Need(!DeveloperAlpha(modeRoot,0,"2024"),"Return to Stable");
     bool invalidMode=false;try{SetDeveloperAlpha(modeRoot,3,"2024",true);}catch(InvalidOperationException){invalidMode=true;}Need(invalidMode,"Core is not a plugin");
     string bad=Path.Combine(root,"bad.zip");using(var z=System.IO.Compression.ZipFile.Open(bad,System.IO.Compression.ZipArchiveMode.Create)){using(var w=new StreamWriter(z.CreateEntry("../escape.txt").Open()))w.Write("bad");}
     bool blocked=false;try{ExtractChecked(bad,outdir);}catch(InvalidOperationException){blocked=true;}Need(blocked&&!File.Exists(Path.Combine(root,"escape.txt")),"ZIP traversal not blocked");
     string live=Path.Combine(root,"live"),src=Path.Combine(root,"source.txt");Directory.CreateDirectory(live);File.WriteAllText(src,"new");File.WriteAllText(Path.Combine(live,"test.txt"),"old");
     WriteManaged(live,"test.txt",src);Need(Hash(src)==Hash(Path.Combine(live,"test.txt")),"File replace");
     WriteManaged(live,"test.txt",null);Need(!File.Exists(Path.Combine(live,"test.txt")),"File remove");

     string oldSnapshot=Path.Combine(root,"old-snapshot");Directory.CreateDirectory(oldSnapshot);
     var oldRows=new List<string>();foreach(string rel in InstallFiles(0,"2024"))oldRows.Add("-|"+rel);
     string oldWorker=@"WFAS_Tools\MetadataWorker\WFAS.MetadataWorker.exe";
     string oldWorkerFile=Path.Combine(oldSnapshot,oldWorker);Directory.CreateDirectory(Path.GetDirectoryName(oldWorkerFile));File.WriteAllText(oldWorkerFile,"legacy worker");
     oldRows.Add(Hash(oldWorkerFile)+"|"+oldWorker);File.WriteAllLines(Path.Combine(oldSnapshot,"snapshot.txt"),oldRows,Encoding.UTF8);
     var oldRestore=ReadSnapshot(0,"2024",oldSnapshot);
     Need(oldRestore.Count==InstallFiles(0,"2024").Length&&!oldRestore.ContainsKey(oldWorker),"Legacy Worker snapshot compatibility");

     string workerZip=Path.Combine(root,"legacy-worker.zip");
     using(var z=System.IO.Compression.ZipFile.Open(workerZip,System.IO.Compression.ZipArchiveMode.Create))
       using(var w=new StreamWriter(z.CreateEntry("WFAS_Tools/MetadataWorker/WFAS.MetadataWorker.exe").Open()))w.Write("legacy");
     bool workerBlocked=false;try{ExtractChecked(workerZip,Path.Combine(root,"worker-extract"),product:0,revitYear:"2024");}catch(InvalidOperationException){workerBlocked=true;}
     Need(workerBlocked,"New package must reject MetadataWorker");

     string share=Path.Combine(root,"All_Release"),fixtures=Path.Combine(root,"fixtures");Directory.CreateDirectory(share);Directory.CreateDirectory(fixtures);
     var sources=new Dictionary<string,string>();foreach(string y in Years){string file=Path.Combine(fixtures,"PBCord_v0.5.0_Revit"+y+".zip");File.WriteAllText(file,"fixture "+y);sources.Add(y,file);}
     string published=PublishApprovedFolder(share,2,"0.5.0",sources);
     Need(Directory.GetFiles(published).Length==5,"Incomplete publication");
     foreach(string y in Years)Need(Hash(sources[y])==Hash(Path.Combine(published,Path.GetFileName(sources[y]))),"Publication checksum");
     bool duplicate=false;try{PublishApprovedFolder(share,2,"0.5.0",sources);}catch(InvalidOperationException){duplicate=true;}Need(duplicate,"Overwrite allowed");
     var incomplete=new Dictionary<string,string>(sources);incomplete.Remove("2027");bool missing=false;try{PublishApprovedFolder(share,2,"0.5.1",incomplete);}catch(InvalidOperationException){missing=true;}Need(missing&&!Directory.Exists(Path.Combine(share,"PBCord","0.5.1")),"Incomplete publication allowed");

     string employee=Path.Combine(root,"employees"),employee25=Path.Combine(root,"employees2025"),payload=Path.Combine(root,"admin-package");
     Directory.CreateDirectory(employee);Directory.CreateDirectory(employee25);Directory.CreateDirectory(payload);
     Need(ReleaseRootForYear(employee,"")==employee&&ReleaseRootForYear(employee,employee25)==employee25,"Per-year destination selection");
     // Test the real product identity and version checks, not the Center EXE identity.
     string version="4.5.12";
     foreach(string file in Required){
       string target=Path.Combine(payload,file);Directory.CreateDirectory(Path.GetDirectoryName(target));
       if(file.EndsWith(".dll"))WritePbFixtureAssembly(target,new Version(version+".0"));
       else File.WriteAllText(target,"fixture");
     }
     File.WriteAllText(Path.Combine(payload,@"WFAS_Tools\github.ini"),"Owner=fixture\nRepo=fixture\n");
     File.WriteAllText(Path.Combine(payload,"WFAS_Tools.addin"),@"<RevitAddIns><AddIn Type=""Application""><Assembly>WFAS_Tools\VKiPT.Utilities.dll</Assembly><AddInId>25502DEA-9555-46FE-A0D2-D3C5572E01CB</AddInId><FullClassName>VKiPT.Utilities.Loader.App</FullClassName></AddIn></RevitAddIns>");
     string hashFile=Path.Combine(payload,"SHA256SUMS.txt");
     foreach(string y in new[]{"2024","2025","2026"}){
       File.WriteAllText(Path.Combine(payload,"revit_version.txt"),y);
       File.WriteAllLines(hashFile,Required.Select(x=>Hash(Path.Combine(payload,x))+"|"+x).ToArray(),Encoding.ASCII);
       string adminZip=Path.Combine(fixtures,"WFAS_Tools_v"+version+"_Revit"+y+".zip");System.IO.Compression.ZipFile.CreateFromDirectory(payload,adminZip);
       string checksum=Hash(adminZip),destination=y=="2025"?employee25:employee;
       string dest=PublishSinglePackage(destination,0,y,version,adminZip,checksum);
       Need(File.Exists(dest)&&Hash(dest)==checksum&&File.ReadAllText(dest+".sha256").Trim()==checksum+"  "+Path.GetFileName(dest),"Single-year publication");
       bool exists=false;try{PublishSinglePackage(destination,0,y,version,adminZip,checksum);}catch(InvalidOperationException){exists=true;}Need(exists&&Hash(dest)==checksum,"Single-year overwrite forbidden");
       bool changed=false;try{PublishSinglePackage(destination,0,y,version,adminZip,new string('0',64));}catch(InvalidOperationException){changed=true;}Need(changed,"Wrong cached digest accepted");
     }
     // Verify the legacy and config-free formats using the same real package validator.
     CheckPackage(payload,0,"2026",version);
     File.Delete(Path.Combine(payload,LegacyToolsConfigs[0]));
     bool partial=false;try{CheckPackage(payload,0,"2026",version);}catch(InvalidOperationException){partial=true;}
     Need(partial,"Mixed config format must fail");
     File.Delete(Path.Combine(payload,LegacyToolsConfigs[1]));
     bool staleManifest=false;try{CheckPackage(payload,0,"2026",version);}catch(InvalidOperationException){staleManifest=true;}
     Need(staleManifest,"Manifest must not mention retired configs");
     File.WriteAllLines(hashFile,ToolsPackageFiles(payload).Select(x=>Hash(Path.Combine(payload,x))+"|"+x).ToArray(),Encoding.ASCII);
     CheckPackage(payload,0,"2026",version);
     Need(!LegacyToolsPackage(payload)&&ToolsPackageFiles(payload).Length==Required.Length-2,"Config-free package");
     Need(Directory.GetFiles(Path.Combine(employee,"WFAS_Tools",version),"*.zip").Length==2,"Second year in same version");
     Need(Directory.GetFiles(Path.Combine(employee25,"WFAS_Tools",version),"*.zip").Length==1,"Year-specific destination");
     string invalid=Path.Combine(fixtures,"WFAS_Tools_v"+version+"_Revit2027.zip");File.Copy(bad,invalid);
     bool rejected=false;try{PublishSinglePackage(employee,0,"2027",version,invalid,Hash(invalid));}catch(InvalidOperationException){rejected=true;}
     Need(rejected&&!File.Exists(Path.Combine(employee,"WFAS_Tools",version,Path.GetFileName(invalid))),"Invalid package must not appear in employee folder");
     Need(DevelopmentBranch(0)=="Alpha"&&ReleaseBranch(0)=="Stable"&&DevelopmentBranch(1)=="alpha"&&ReleaseBranch(1)=="stable","Branch mapping");
     Need(!AlphaInstallAllowed(0,"local")&&!AlphaInstallAllowed(0,"local-tested")&&AlphaInstallAllowed(0,"Alpha"),"Alpha source gate; local builds require separate in-session provenance");
     Need(Descends("identical")&&Descends("ahead")&&!Descends("behind")&&!Descends("diverged"),"Stable ancestry");
     Need(!CanPromote("behind",new Version("4.1.3"),new Version("4.1.2"))&&!CanPromote("ahead",new Version("4.1.2"),new Version("4.1.2"))&&CanPromote("ahead",new Version("4.1.3"),new Version("4.1.2")),"Promotion gate");
     var digests=ParseAssetDigests("example.zip\tsha256:"+new string('a',64));Need(digests["example.zip"]==new string('a',64),"GitHub asset digest");
     bool noGit=false;try{RequirePortableGit(root);}catch(InvalidOperationException){noGit=true;}Need(noGit,"Missing bundled Git must fail");
     return 0;
   }catch(Exception ex){try{File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"BUILD_REPORT.txt"),"Self-test failure: "+ex+Environment.NewLine);}catch{}return 1;}finally{try{Directory.Delete(root,true);}catch{}}
 }


 // Cloud selection and package management (current user's Revit add-ins only).
 public sealed class BuildRow {
   public string Id {get;set;} public string Branch {get;set;} public string State {get;set;} public string Result {get;set;} public string Created {get;set;}
 }
 DataGrid buildRows=new DataGrid{AutoGenerateColumns=false,IsReadOnly=true,SelectionMode=DataGridSelectionMode.Single,Height=225,CanUserAddRows=false};
 ListBox artifactRows=new ListBox{Height=115};
 TextBlock packageStatus=new TextBlock();
 string readyZip,readyHash,readyYear,readyVersion; int readyProduct=-1;
 static readonly string[] ProductFolders={"WFAS_Tools","WFAS_Calculations","PBCord"};
 static readonly string[] ArtifactPrefixes={"WFAS_Tools","WFAS_Calculations","PBCord"};
 static readonly string[] ZipPrefixes={"WFAS_Tools","WFAS_Calculations","PBCord"};
 static readonly string[][] ManagedFiles={
   new[]{@"WFAS_Tools\VKiPT.Utilities.Core.dll",@"WFAS_Tools\VKiPT.Utilities.dll",@"WFAS_Tools\github.ini",@"WFAS_Tools\permissions.json",@"WFAS_Tools.addin"},
   new[]{@"WFAS_Calculations\WFAS.Calculations.Core.dll",@"WFAS_Calculations\WFAS.Calculations.Loader.dll",@"WFAS_Calculations.addin"},
   new[]{@"PBCord\PBCord.dll",@"PBCord\PBCord.Loader.dll",@"PBCord.addin"}
 };
 void ResetCloudSelection(){buildRows.ItemsSource=null;artifactRows.ItemsSource=null;cloudRun.Text="";cloudArtifact.Text="";}
 void LoadBuildRows(){
   string r=CloudRepo(),w=CloudWorkflow();
   RunWork(()=>{
     string result;Run(BundledGh(),"run list --repo "+r+" --workflow "+w+" --limit 30 --json databaseId,headBranch,status,conclusion,createdAt --jq "+Q(".[]|[.databaseId,.headBranch,.status,.conclusion,.createdAt]|@tsv"),home,Encoding.UTF8,true,out result);
     var rows=new List<BuildRow>();foreach(var line in result.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
       var a=line.Split('\t');if(a.Length==5&&Regex.IsMatch(a[0],@"^\d+$"))rows.Add(new BuildRow{Id=a[0],Branch=a[1],State=a[2],Result=a[3],Created=a[4]});
     }
     Dispatcher.Invoke(new Action(()=>{buildRows.ItemsSource=rows;Go("GitHub Actions");}));
   });
 }
 void LoadArtifacts(){
   var row=buildRows.SelectedItem as BuildRow;Need(row!=null,"Выберите запуск в таблице");
   Need(row.State=="completed"&&row.Result=="success"&&row.Branch==DevelopmentBranch(cloudRepo.SelectedIndex),"Выберите успешную сборку ветки разработки");
   string r=CloudRepo(), id=row.Id;int p=cloudRepo.SelectedIndex;
   RunWork(()=>{
     string result;Run(BundledGh(),"api repos/"+r+"/actions/runs/"+id+"/artifacts --paginate --jq "+Q(".artifacts[]|select(.expired|not)|.name"),home,Encoding.UTF8,true,out result);
     var names=result.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Where(n=>p==3?n=="WFAS-Developer-Center":Years.Any(y=>n==ArtifactPrefixes[p]+"-Revit"+y)).ToArray();
     Dispatcher.Invoke(new Action(()=>{artifactRows.ItemsSource=names;Go("GitHub Actions");}));
   });
 }
 void ReadyStatus(){QuickStatus();}
 static void SafePath(string path){
   for(string p=Path.GetFullPath(path);!string.IsNullOrEmpty(p);p=Path.GetDirectoryName(p)){
     if(File.Exists(p)||Directory.Exists(p))Need((File.GetAttributes(p)&FileAttributes.ReparsePoint)==0,"Ссылка или точка повторного анализа: "+p);
   }
 }
 static void RevitClosed(){Need(Process.GetProcessesByName("Revit").Length==0,"Закройте все окна Revit. Модели автоматически не закрываются.");}
 static string AddinRoot(string y){return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Autodesk","Revit","Addins",y);}
 static string NormalizeEntry(string name){return name.Replace('/','\\');}
 static void ExtractChecked(string zip,string dir,int maxFiles=200,long maxBytes=250L*1024*1024,int product=-1,string revitYear=null){
   using(var z=System.IO.Compression.ZipFile.OpenRead(zip)){
     long total=0;var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
     foreach(var e in z.Entries){
       string n=NormalizeEntry(e.FullName);
       Need(!Regex.IsMatch(n,@"(?:^|\\)MetadataWorker(?:\\|$)",RegexOptions.IgnoreCase),
         "Пакеты с MetadataWorker не поддерживаются новым механизмом Hot Update Simple.");
       if(n.EndsWith("\\"))continue;
       Need(n.Length>0&&n.Split('\\').All(a=>a.Length>0&&a!="."&&a!=".."&&a.IndexOfAny(Path.GetInvalidFileNameChars())<0&&!a.EndsWith(".")&&!a.EndsWith(" "))&&!Path.IsPathRooted(n)&&seen.Add(n),"Недопустимый путь ZIP: "+n);
       Need(e.Length>=0&&e.Length<=100*1024*1024,"Слишком большой файл ZIP");total+=e.Length;Need(total<=maxBytes&&seen.Count<=maxFiles,"Превышен лимит пакета");
       string dest=Path.Combine(dir,n);Need(SameOrChild(dest,dir),"Выход за пределы папки");Directory.CreateDirectory(Path.GetDirectoryName(dest));using(var o=new FileStream(dest,FileMode.CreateNew))using(var input=e.Open()){byte[] buffer=new byte[81920];long count=0;int nread;while((nread=input.Read(buffer,0,buffer.Length))>0){Need(nread<=e.Length-count,"Размер ZIP изменён");o.Write(buffer,0,nread);count+=nread;}Need(count==e.Length,"Неполная запись ZIP");}
     }
   }
 }
 static readonly string[] LegacyToolsConfigs={@"WFAS_Tools\github.ini",@"WFAS_Tools\permissions.json"};
 static bool LegacyToolsPair(string first,string second){
   SafePath(first);SafePath(second);
   Need(!Directory.Exists(first)&&!Directory.Exists(second),"Конфигурация не является файлом");
   bool a=File.Exists(first),b=File.Exists(second);
   Need(a==b,"Неполная пара устаревших конфигураций");
   return a;
 }
 static bool LegacyToolsPackage(string dir){return LegacyToolsPair(Path.Combine(dir,LegacyToolsConfigs[0]),Path.Combine(dir,LegacyToolsConfigs[1]));}
 static string[] ToolsPackageFiles(string dir){
   return LegacyToolsPackage(dir)?Required:Required.Where(x=>!LegacyToolsConfigs.Contains(x,StringComparer.OrdinalIgnoreCase)).ToArray();
 }
 static void CheckPackage(string dir,int p,string y,string v){
   var expected=new HashSet<string>(p==0?ToolsPackageFiles(dir):ManagedFiles[p].Concat(p==1?new[]{"INSTALL.bat","revit_version.txt"}:new string[0]),StringComparer.OrdinalIgnoreCase);
   string pdb=@"WFAS_Tools\VKiPT.Utilities.Core.pdb";if(p==0&&File.Exists(Path.Combine(dir,pdb)))expected.Add(pdb);
   var files=new HashSet<string>(expected,StringComparer.OrdinalIgnoreCase);files.Add("SHA256SUMS.txt");
   foreach(string path in Directory.GetFiles(dir,"*",SearchOption.AllDirectories))Need(files.Remove(path.Substring(dir.Length+1)),"Неожиданный файл пакета: "+path);
   Need(files.Count==0,"Пакет неполный");
   foreach(string line in File.ReadAllLines(Path.Combine(dir,"SHA256SUMS.txt"))){
     var a=line.Split('|');Need(a.Length==2&&Regex.IsMatch(a[0],@"^[a-fA-F0-9]{64}$")&&expected.Remove(NormalizeEntry(a[1])),"Некорректный манифест пакета");
     Need(Hash(Path.Combine(dir,NormalizeEntry(a[1]))).Equals(a[0],StringComparison.OrdinalIgnoreCase),"SHA256 mismatch: "+a[1]);
   }
   Need(expected.Count==0,"Неполный SHA256SUMS.txt");
   if(p!=2)Need(File.ReadAllText(Path.Combine(dir,"revit_version.txt")).Trim()==y,"Неверная версия Revit");
   foreach(string rel in ManagedFiles[p].Where(a=>a.EndsWith(".dll"))){
     var identity=System.Reflection.AssemblyName.GetAssemblyName(Path.Combine(dir,rel));
     var av=identity.Version;
     if(p==0||p==2)Need(identity.Name==Path.GetFileNameWithoutExtension(rel),"Неверное имя сборки: "+rel);
     if(p==0)Need(WFAS.HotUpdate.ToolsLoaderVersionPolicy.Matches(av,new Version(v),rel==ManagedFiles[0][1],!LegacyToolsPackage(dir)),"Неверная версия DLL: "+rel);
     else if(p==2&&rel==@"PBCord\PBCord.Loader.dll"&&new Version(v)>=new Version(0,7,0))
       Need(av>=new Version(0,7,0,0)&&av<=new Version(v+".0"),"Неверная версия загрузчика PBCord");
     else Need(av.ToString()==v+".0","Неверная версия DLL: "+rel);
   }
   string manifest=Path.Combine(dir,ProductFolders[p]+".addin");var xml=new System.Xml.XmlDocument{XmlResolver=null};
   using(var reader=System.Xml.XmlReader.Create(manifest,new System.Xml.XmlReaderSettings{DtdProcessing=System.Xml.DtdProcessing.Prohibit,XmlResolver=null}))xml.Load(reader);
   var entries=xml.SelectNodes("/RevitAddIns/AddIn");Need(entries.Count==1,"Неожиданный манифест");
   var aid=entries[0].SelectSingleNode("AddInId");var cls=entries[0].SelectSingleNode("FullClassName");Need(aid!=null&&aid.InnerText.Equals(new[]{"25502DEA-9555-46FE-A0D2-D3C5572E01CB","c6af4b19-b21e-4f07-a98c-1e5b8c39e52a","9e82b65a-57a7-4dc3-8f2b-ff2e84e80b24"}[p],StringComparison.OrdinalIgnoreCase)&&cls!=null&&cls.InnerText==new[]{"VKiPT.Utilities.Loader.App","WFAS.Calculations.App","PBCord.Loader.App"}[p],"Неверный идентификатор или класс манифеста");
   var asm=entries[0].SelectSingleNode("Assembly");Need(asm!=null&&NormalizeEntry(asm.InnerText)==ManagedFiles[p][1],"Неверный путь загрузчика");
   if(p==0&&LegacyToolsPackage(dir))Need(!Regex.IsMatch(File.ReadAllText(Path.Combine(dir,@"WFAS_Tools\github.ini")),@"(?im)^\s*(Token|LogToken)\s*=\s*\S"),"В пакете обнаружен токен");
 }
 // Accept the two existing producer formats, but bind exact fields to the selected run.
 static bool BuildReportMatches(string[] rows,string v,string y,string sha){
   if(rows==null||rows.Length==0||!ValidSha(sha))return false;
   bool version=false,year=false,commit=false;
   foreach(string row in rows){
     if(row.StartsWith("AcceptanceBaseline=",StringComparison.OrdinalIgnoreCase))return false;
     if(row.StartsWith("Version=",StringComparison.Ordinal)){
       if(row.IndexOf(';')>=0){
         if(row!="Version="+v+"; Revit="+y+"; Commit="+sha)return false;
         version=year=commit=true;
       }else{if(row!="Version="+v)return false;version=true;}
     }else if(row.StartsWith("Revit=",StringComparison.Ordinal)){if(row!="Revit="+y)return false;year=true;}
     else if(row.StartsWith("Commit=",StringComparison.Ordinal)){if(row!="Commit="+sha)return false;commit=true;}
   }
   return version&&year&&commit;
 }
 string DownloadVerified(int p,string r,string id,string artifact,bool select=true){
   string dest=Path.Combine(cfg,"downloads",RepoNames[p],id,artifact+"_"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dest);
   string result;Run(BundledGh(),"run download "+id+" --repo "+r+" --name "+Q(artifact)+" --dir "+Q(dest),home,Encoding.UTF8,true,out result);
   var sums=Directory.GetFiles(dest,"SHA256.txt",SearchOption.AllDirectories);Need(sums.Length==1,"Ожидается один SHA256.txt");
   string baseDir=Path.GetDirectoryName(sums[0]);var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(string line in File.ReadAllLines(sums[0])){
     var m=Regex.Match(line,@"^([a-fA-F0-9]{64})\s+([A-Za-z0-9_.-]+)$");Need(m.Success,"Некорректный SHA256.txt");string n=m.Groups[2].Value;
     Need(n!="."&&n!=".."&&seen.Add(n)&&File.Exists(Path.Combine(baseDir,n))&&Hash(Path.Combine(baseDir,n)).Equals(m.Groups[1].Value,StringComparison.OrdinalIgnoreCase),"SHA256 mismatch: "+n);
   }
   if(p==3){Log("Артефакт Developer Center проверен: "+baseDir);return null;}
   string y=artifact.Substring(artifact.Length-4);Need(Years.Contains(y),"Неверная версия Revit");
   var candidates=seen.Where(n=>Regex.IsMatch(n,"^"+Regex.Escape(ZipPrefixes[p])+@"_v\d+\.\d+\.\d+_Revit"+y+@"\.zip$")).ToArray();Need(candidates.Length==1,"Не найден однозначный ZIP");
   string zip=Path.Combine(baseDir,candidates[0]),v=Regex.Match(candidates[0],@"_v(\d+\.\d+\.\d+)_").Groups[1].Value;
   string report=Path.Combine(baseDir,"BUILD_REPORT.txt"),runSha=Api("repos/"+r+"/actions/runs/"+id,".head_sha");Need(File.Exists(report)&&new FileInfo(report).Length<=65536&&BuildReportMatches(File.ReadAllLines(report),v,y,runSha),"Отчёт сборки не соответствует выбранному Revit, версии или коммиту");
   string stage=Path.Combine(dest,"verified");Directory.CreateDirectory(stage);ExtractChecked(zip,stage,product:p,revitYear:y);CheckPackage(stage,p,y,v);
   string hash=Hash(zip);if(select)Dispatcher.Invoke(new Action(()=>{readyProduct=p;readyZip=zip;readyYear=y;readyVersion=v;readyHash=hash;if(p==projectIndex)year.SelectedItem=y;ReadyStatus();Go("Обзор");}));Log("Пакет проверен: "+zip);return zip;
 }
 void DownloadSelection(){
   var row=buildRows.SelectedItem as BuildRow;var name=artifactRows.SelectedItem as string;Need(row!=null&&name!=null&&row.State=="completed"&&row.Result=="success"&&row.Branch==DevelopmentBranch(cloudRepo.SelectedIndex),"Выберите успешную сборку ветки разработки и артефакт");
   int p=cloudRepo.SelectedIndex;string r=CloudRepo(),id=row.Id;Need(Regex.IsMatch(id,@"^\d+$"),"Некорректный ID");
   RunWork(()=>{if(p==3){DownloadVerified(p,r,id,name,false);return;}string branch=DevelopmentBranch(p),channel=p==1?"Alpha":branch,sha=Api("repos/"+r+"/actions/runs/"+id,".head_sha");VerifyRun(r,id,branch,sha);string zip=DownloadVerified(p,r,id,name,false),v=VersionAt(r,sha),y=name.Substring(name.Length-4);RequireExpectedName(zip,p,y,v);SetReady(p,y,v,zip,channel,sha,id);},false);
 }
 // Durable backup of exactly the managed files; other add-ins and settings are untouched.
 static string BackupRoot(int p,string y){return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WFAS_Developer_Center","backups",y,ProductFolders[p]);}
 static string[] InstallFiles(int p,string y){
   var baseFiles=p==0?ManagedFiles[p].Concat(new[]{@"WFAS_Tools\VKiPT.Utilities.Core.pdb",@"WFAS_Tools\revit_version.txt"}).ToArray():ManagedFiles[p];
   return baseFiles;
 }
 // Read old snapshots without restoring or managing legacy Worker files. They remain untouched on disk.
 static bool IsLegacyWorkerSnapshotPath(string path,int p){
   if(p!=0&&p!=2)return false;
   string prefix=ProductFolders[p]+@"\MetadataWorker\";
   if(!path.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))return false;
   string name=path.Substring(prefix.Length);
   return new[]{"System.Buffers.dll","System.Collections.Immutable.dll","System.Memory.dll","System.Numerics.Vectors.dll","System.Reflection.Metadata.dll","System.Runtime.CompilerServices.Unsafe.dll","WFAS.MetadataWorker.exe","WFAS.MetadataWorker.exe.config"}.Contains(name,StringComparer.OrdinalIgnoreCase);
 }
 static void ConflictCheck(int p,string y){
   string d=AddinRoot(y);SafePath(d);
   Need(p!=0||(!File.Exists(Path.Combine(d,"WFAS_Tools_B.addin"))&&!Directory.Exists(Path.Combine(d,"VKiPT_Utilities"))&&!File.Exists(Path.Combine(d,"VKiPT_Utilities.addin"))&&!File.Exists(Path.Combine(d,"VKiPT_Utilities_B.addin"))),"Обнаружена старая установка VKiPT_Utilities или альтернативный манифест. Сначала выполните контролируемую миграцию в WFAS_Tools; автоматическая перезапись запрещена.");
   string global=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"Autodesk","Revit","Addins",y);
   Need(!File.Exists(Path.Combine(global,ProductFolders[p]+".addin"))&&(p!=0||(!File.Exists(Path.Combine(global,"WFAS_Tools_B.addin"))&&!File.Exists(Path.Combine(global,"VKiPT_Utilities.addin"))&&!File.Exists(Path.Combine(global,"VKiPT_Utilities_B.addin"))&&!Directory.Exists(Path.Combine(global,"VKiPT_Utilities")))),"Обнаружена общесистемная установка или старая папка. Обратитесь к администратору для контролируемой миграции.");
 }
 static void WriteManaged(string root,string rel,string source){
   string dest=Path.Combine(root,rel);SafePath(dest);
   if(source==null){if(File.Exists(dest))File.Delete(dest);return;}
   Directory.CreateDirectory(Path.GetDirectoryName(dest));string temp=dest+".wfas_"+Guid.NewGuid().ToString("N");
   try{File.Copy(source,temp,false);if(File.Exists(dest))File.Replace(temp,dest,null);else File.Move(temp,dest);}finally{if(File.Exists(temp))File.Delete(temp);}
 }
 string Snapshot(int p,string y){
   string root=AddinRoot(y),dir=Path.Combine(BackupRoot(p,y),DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N"));
   // Legacy MetadataWorker directories are intentionally unmanaged and remain untouched.
   SafePath(dir);Directory.CreateDirectory(dir);var lines=new List<string>();
   foreach(string rel in InstallFiles(p,y)){string f=Path.Combine(root,rel);SafePath(f);if(File.Exists(f)){string d=Path.Combine(dir,rel);Directory.CreateDirectory(Path.GetDirectoryName(d));File.Copy(f,d);lines.Add(Hash(d)+"|"+rel);}else lines.Add("-|"+rel);}
   File.WriteAllLines(Path.Combine(dir,"snapshot.txt"),lines,Encoding.UTF8);return dir;
 }
 static Dictionary<string,string> ReadSnapshot(int p,string y,string dir){
   SafePath(dir);
   var pending=new HashSet<string>(InstallFiles(p,y),StringComparer.OrdinalIgnoreCase);
   var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   foreach(string line in File.ReadAllLines(Path.Combine(dir,"snapshot.txt"))){
     var a=line.Split('|');Need(a.Length==2,"Некорректная резервная копия");
     string rel=NormalizeEntry(a[1]),file=Path.Combine(dir,rel);SafePath(file);
     if(!pending.Remove(rel)){
       Need(IsLegacyWorkerSnapshotPath(rel,p),"Некорректная резервная копия");
       if(a[0]=="-")Need(!File.Exists(file),"Неожиданный файл в старой копии MetadataWorker");
       else Need(Regex.IsMatch(a[0],@"\A[a-fA-F0-9]{64}\z")&&File.Exists(file)&&Hash(file).Equals(a[0],StringComparison.OrdinalIgnoreCase),"Повреждена резервная копия MetadataWorker");
       continue;
     }
     if(a[0]=="-")result.Add(rel,null);
     else{
       Need(Regex.IsMatch(a[0],@"\A[a-fA-F0-9]{64}\z")&&File.Exists(file)&&Hash(file).Equals(a[0],StringComparison.OrdinalIgnoreCase),"Повреждена резервная копия");
       result.Add(rel,file);
     }
   }
   Need(pending.Count==0,"Неполная резервная копия");
   return result;
 }
 static string ArchivePbQueue(string root){
   string archive=Path.Combine(root,"retired_"+Guid.NewGuid().ToString("N"));
   Directory.CreateDirectory(archive);
   try{
     foreach(string name in new[]{"active.txt","active.txt.bak","pending.txt"}){
       string source=Path.Combine(root,name);SafePath(source);
       if(File.Exists(source))File.Move(source,Path.Combine(archive,name));
     }
     return archive;
   }catch{RestorePbQueue(root,archive);throw;}
 }
 static void RestorePbQueue(string root,string archive){
   foreach(string name in new[]{"active.txt","active.txt.bak","pending.txt"}){
     string saved=Path.Combine(archive,name);
     if(File.Exists(saved))File.Move(saved,Path.Combine(root,name));
   }
   Directory.Delete(archive,false);
 }
 void ApplyManaged(int p,string y,Dictionary<string,string> changes,Action beforeWrite=null,Action afterWrite=null){
   if(p!=2){ApplyManagedCore(p,y,changes,beforeWrite,afterWrite);return;}
   RevitClosed();
   string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PBCord","HotUpdate",y);
   SafePath(root);Directory.CreateDirectory(root);
   string lockPath=Path.Combine(root,"publish.lock");SafePath(lockPath);
   using(var lease=new FileStream(lockPath,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
     RevitClosed();string archive=ArchivePbQueue(root);
     try{ApplyManagedCore(p,y,changes,beforeWrite,afterWrite);}
     catch{
       if(!File.Exists(Path.Combine(BackupRoot(p,y),"operation.lock")))RestorePbQueue(root,archive);
       else Log("PBCord: очередь сохранена в "+archive+"; требуется ручная проверка установки.");
       throw;
     }
     Log("PBCord: предыдущая очередь архивирована в "+archive);
   }
 }
 void ApplyManagedCore(int p,string y,Dictionary<string,string> changes,Action beforeWrite=null,Action afterWrite=null){
   RevitClosed();ConflictCheck(p,y);string root=AddinRoot(y),back=BackupRoot(p,y);SafePath(back);Directory.CreateDirectory(back);
   string lockPath=Path.Combine(back,"operation.lock");SafePath(lockPath);bool retain=false;
   using(var lk=new FileStream(lockPath,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
     try{
       if(beforeWrite!=null)beforeWrite();
       string snapshot=Snapshot(p,y);var original=ReadSnapshot(p,y,snapshot);Log("Резервная копия: "+snapshot);
       RevitClosed();try{foreach(string rel in InstallFiles(p,y)){RevitClosed();if(changes.ContainsKey(rel))WriteManaged(root,rel,changes[rel]);}if(afterWrite!=null)afterWrite();}
       catch{try{RevitClosed();foreach(string rel in InstallFiles(p,y)){RevitClosed();WriteManaged(root,rel,original[rel]);}}catch{retain=true;Log("ВНИМАНИЕ: ручное восстановление из "+snapshot);}throw;}
       Log("Операция завершена. Проверьте загрузку в Revit.");
     }finally{lk.Close();if(!retain)File.Delete(lockPath);}
   }
 }
 void ShowPbHotStatus(){
   if(projectIndex!=2)return;
   string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PBCord","HotUpdate",(year.SelectedItem as string)??"");
   try{
    string request=Path.Combine(root,"pending.txt");
    if(!File.Exists(request)){MessageBox.Show("Нет запроса обновления.","PBCord");return;}
    var lines=File.ReadAllLines(request);Guid id;
    if((lines.Length!=2&&lines.Length!=5)||!Guid.TryParseExact(lines[0],"N",out id))throw new InvalidDataException("Некорректный запрос");
    string file=Path.Combine(root,"status_"+id.ToString("N")+".txt");
    string state=File.Exists(file)?File.ReadAllText(file).Trim():"pending";
    MessageBox.Show(state=="activated"?"Revit подтвердил активацию ядра.":state=="failed"?"Активация не выполнена. Проверьте локальный журнал PBCord.":state=="rolled_back"?"Выполнен откат ядра. Проверьте журнал PBCord.":state=="restart_required"?"Достигнут лимит сеанса. Перезапустите Revit: совместимое ядро будет обработано автоматически. Если изменился загрузчик, нужна полная установка.":"Подтверждение ещё не получено.","PBCord");
   }catch(Exception ex){MessageBox.Show(ex.Message,"PBCord");}
 }
 void QueueSelectedHot(){
   Need(projectIndex==2&&ReadyForSelection()&&PBCordHotAllowed(projectIndex,readyChannel,readyCommit,readyRun),"Для горячего обновления выберите успешную проверенную сборку PBCord из main. Локальный ZIP доступен только для полной установки.");
   string zip=readyZip,h=readyHash,y=readyYear,v=readyVersion,sha=readyCommit,run=readyRun;
   RunWork(()=>{string r="avdeev-dev/"+RepoNames[2];VerifyRun(r,run,"main",sha);Need(VersionAt(r,sha)==v,"Версия PBCord изменилась после выбора сборки");QueueHot(zip,h,y,v);},false);
 }
 void TryQueueHot(string zip,string h,string y,string v,string sha,string run){try{string r="avdeev-dev/"+RepoNames[2];VerifyRun(r,run,"main",sha);Need(VersionAt(r,sha)==v,"Версия PBCord изменилась после выбора сборки");QueueHot(zip,h,y,v);}catch(Exception ex){Log("PBCord: автоматическое обновление не поставлено в очередь: "+ex.Message);}}
 static void EnsurePbQueueAvailable(string root){
   string pending=Path.Combine(root,"pending.txt");SafePath(pending);
   if(!File.Exists(pending))return;
   var rows=HotLines(ReadHotSmall(pending));Guid old=Guid.Empty;
   Need((rows.Length==2||rows.Length==5)&&Guid.TryParseExact(rows[0],"N",out old)&&old!=Guid.Empty,"Некорректная очередь PBCord");
   Need(Convert.FromBase64String(rows[1]).Length==32,"Некорректный SHA256 PBCord");
   if(rows.Length==5)Need(Regex.IsMatch(rows[2],@"\A[0-9A-F]{64}\z")&&Regex.IsMatch(rows[3],@"\A[0-9]{1,6}\.[0-9]{1,6}\.[0-9]{1,6}\z")&&rows[4]=="main","Некорректный WFAS-SIMPLE запрос PBCord");
   string ack=Path.Combine(root,"status_"+old.ToString("N")+".txt");
   Need(File.Exists(ack),"Дождитесь обработки предыдущего обновления PBCord");
   string state=ReadHotSmall(ack).Trim();
   Need(state=="activated"||state=="failed"||state=="rolled_back"||state=="restart_required","Некорректное подтверждение PBCord");
 }
 static void EnsurePbLoaderUnchanged(string installed,string candidate){
   Need(Hash(installed)==Hash(candidate),"Загрузчик изменился. Требуется полная установка при закрытом Revit.");
 }
 // Caller owns publish.lock and has verified the package.
 static void PublishPbPointer(string root,string id,string core){
   string hash;using(var sha=SHA256.Create())using(var input=File.OpenRead(core))hash=Convert.ToBase64String(sha.ComputeHash(input));
   string pending=Path.Combine(root,"pending.txt"),temp=Path.Combine(Path.GetDirectoryName(core),"request.tmp");
   File.WriteAllLines(temp,new[]{id,hash},Encoding.ASCII);
   if(File.Exists(pending))File.Replace(temp,pending,null);else File.Move(temp,pending);
 }
 static void PublishPbPointer(string root,string id,string core,string packageHash,string version,string channel){
   string hash;using(var sha=SHA256.Create())using(var input=File.OpenRead(core))hash=Convert.ToBase64String(sha.ComputeHash(input));
   string pending=Path.Combine(root,"pending.txt"),temp=Path.Combine(Path.GetDirectoryName(core),"request.tmp");
   File.WriteAllLines(temp,new[]{id,hash,packageHash,version,channel},Encoding.ASCII);
   if(File.Exists(pending))File.Replace(temp,pending,null);else File.Move(temp,pending);
 }
 static string PbActiveCorePath(string root,string installed){
   foreach(string name in new[]{"active.txt","active.txt.bak"}){
    string pointer=Path.Combine(root,name);SafePath(pointer);if(!File.Exists(pointer))continue;
    var rows=File.ReadAllLines(pointer);Guid id=Guid.Empty;
    Need((rows.Length==2||(rows.Length==3&&rows[2]=="selected")||rows.Length==5)&&Guid.TryParseExact(rows[0],"N",out id),"Некорректный активный указатель PBCord");
    string candidate=Path.Combine(root,id.ToString("N"),"PBCord.dll");SafePath(candidate);Need(File.Exists(candidate),"Не найден активный PBCord.dll");
    string hash;using(var sha=SHA256.Create())using(var input=File.OpenRead(candidate))hash=Convert.ToBase64String(sha.ComputeHash(input));
    Need(hash==rows[1],"Активное ядро PBCord не совпадает с указателем");
    return candidate;
   }
   return installed;
 }
 void QueueHot(string zip,string h,string y,string v){
   Need(Hash(zip)==h,"ZIP изменился после проверки");ConflictCheck(2,y);
   string installed=Path.Combine(AddinRoot(y),@"PBCord\PBCord.Loader.dll");
   Need(File.Exists(installed)&&System.Reflection.AssemblyName.GetAssemblyName(installed).Version>=(new Version(v)>=new Version(0,7,0)?new Version(0,7,0,0):new Version(0,6,15,0)),"Сначала полностью установите совместимый загрузчик PBCord при закрытом Revit");
   string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PBCord","HotUpdate",y);
   SafePath(root);Directory.CreateDirectory(root);
   string lockPath=Path.Combine(root,"publish.lock");SafePath(lockPath);
   using(var lease=new FileStream(lockPath,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
   string pending=Path.Combine(root,"pending.txt");SafePath(pending);
   EnsurePbQueueAvailable(root);
   string id=Guid.NewGuid().ToString("N"),job=Path.Combine(root,id),stage=Path.Combine(job,"verify");
   bool published=false;
   try {
   Directory.CreateDirectory(stage);
   ExtractChecked(zip,stage,product:2,revitYear:y);CheckPackage(stage,2,y,v);
   EnsurePbLoaderUnchanged(installed,Path.Combine(stage,@"PBCord\PBCord.Loader.dll"));
   string activeCore=PbActiveCorePath(root,Path.Combine(AddinRoot(y),@"PBCord\PBCord.dll"));
   string packageCopy=Path.Combine(job,"package.zip");File.Copy(zip,packageCopy,false);
   string candidate=Path.Combine(stage,@"PBCord\PBCord.dll");
   CreateSimpleApproval("PBCord",y,"main",id,packageCopy,installed,activeCore,candidate,root);
   string core=Path.Combine(job,"PBCord.dll");File.Copy(candidate,core,false);
   Directory.Delete(stage,true);
   PublishPbPointer(root,id,core,Hash(packageCopy).ToUpperInvariant(),v,"main");
   published=true;
   Log("PBCord: WFAS-SIMPLE-1 запрос горячего обновления "+v+" / "+y+"; ID "+id+". Ожидается подтверждение Revit.");
   }finally{if(!published&&Directory.Exists(job))Directory.Delete(job,true);}
   }
 }
 // WFAS_Tools uses full ZIP, hex SHA-256 and version; PBCord uses a different protocol.
 sealed class ToolsHotRequest{
   public string Id,Hash,Version,Channel;
    public string Text{get{return Channel==null?Id+"\n"+Hash+"\n"+Version+"\n":Id+"\n"+Hash+"\n"+Version+"\n"+Channel+"\n";}}
   public string StatusPath(string root){return Path.Combine(root,"status_"+Id+".txt");}
 }
 static string ToolsHotRoot(string y){
   Need(Years.Contains(y),"Неверный год Revit");
   return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WFAS_Tools","HotUpdate",y);
 }
 static string ReadHotSmall(string file){
   SafePath(file);
   using(var f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
     Need(f.Length<=8192,"Слишком большой файл очереди");
     using(var r=new StreamReader(f,Encoding.UTF8,true))return r.ReadToEnd();
   }
 }
 static string[] HotLines(string text){return text.Replace("\r\n","\n").TrimEnd('\n').Split('\n');}
 static ToolsHotRequest ParseToolsRequest(string text){
   var rows=HotLines(text);Guid id;Version version;
   Need(text.Length<=512&&(rows.Length==3||rows.Length==4)&&Guid.TryParseExact(rows[0],"N",out id)&&id!=Guid.Empty&&
     Regex.IsMatch(rows[1],@"\A[0-9a-fA-F]{64}\z")&&Regex.IsMatch(rows[2],@"\A[0-9]{1,6}\.[0-9]{1,6}\.[0-9]{1,6}\z")&&
     Version.TryParse(rows[2],out version)&&version.ToString(3)==rows[2]&&(rows.Length==3||rows[3]=="Alpha"||rows[3]=="Stable"),"Некорректный запрос WFAS_Tools");
   return new ToolsHotRequest{Id=Guid.ParseExact(rows[0],"N").ToString("N"),Hash=rows[1].ToUpperInvariant(),Version=rows[2],Channel=rows.Length==4?rows[3]:null};
 }
 static string[] ReadToolsAck(string root,ToolsHotRequest request){
   string path=request.StatusPath(root);
   if(!File.Exists(path))return null;
   var rows=HotLines(ReadHotSmall(path));
   Need(rows.Length==4&&rows[1]==request.Version&&rows[2].Equals(request.Hash,StringComparison.OrdinalIgnoreCase)&&
     (rows[0]=="activated"||rows[0]=="restart_required"||rows[0]=="failed"),"Подтверждение не соответствует запросу");
   return rows;
 }
 static string ToolsStatusText(string root){
   string pending=Path.Combine(root,"pending.txt");
   if(!File.Exists(pending))return "Запросов горячего обновления нет.";
   var request=ParseToolsRequest(ReadHotSmall(pending));var ack=ReadToolsAck(root,request);
   if(ack==null)return "Пакет "+request.Version+": в очереди. Ожидается подтверждение Revit (оставьте один процесс Revit, завершите команды и транзакции).";
   string title=ack[0]=="activated"?"Revit подтвердил активацию":ack[0]=="restart_required"?"Требуется полная установка при закрытом Revit":"Активация не выполнена";
   return "Пакет "+request.Version+": "+title+". "+ack[3];
 }
 void RefreshToolsHotStatus(){
   if(projectIndex!=0)return;
   try{toolsHotSummary.Text=ToolsStatusText(ToolsHotRoot(year.SelectedItem as string));}
   catch(Exception ex){toolsHotSummary.Text="Очередь: "+ex.Message;}
 }
 void ShowToolsHotStatus(){
   if(projectIndex!=0)return;
   RefreshToolsHotStatus();MessageBox.Show(this,toolsHotSummary.Text,"WFAS_Tools — горячее обновление");
 }
 void QueueSelectedToolsHot(){
   Need(ReadyForSelection()&&ToolsHotAllowed(projectIndex,readyChannel,readyCommit,readyRun),"Выберите проверенную сборку Alpha из GitHub Actions");
   string zip=readyZip,h=readyHash,y=readyYear,v=readyVersion,sha=readyCommit,run=readyRun;
   if(!Confirm("Отправить Alpha "+v+" для Revit "+y+" в очередь текущего пользователя? Revit сам проверит совместимость. Stable не изменяется."))return;
   RunWork(()=>{VerifyRun("avdeev-dev/"+RepoNames[0],run,"Alpha",sha);Need(VersionAt("avdeev-dev/"+RepoNames[0],sha)==v,"Версия Alpha изменилась");QueueToolsHot(zip,h,y,v);},false);
 }
 void QueueToolsHot(string zip,string h,string y,string v){
   Need(Years.Contains(y),"Неверная версия Revit");RequireExpectedName(zip,0,y,v);ConflictCheck(0,y);
   string installed=Path.Combine(AddinRoot(y),ManagedFiles[0][1]),core=Path.Combine(AddinRoot(y),ManagedFiles[0][0]);
   SafePath(installed);SafePath(core);
   Need(File.Exists(installed)&&System.Reflection.AssemblyName.GetAssemblyName(installed).Version>=new Version(4,5,8,0),"Сначала установите WFAS_Tools 4.5.8 или новее при закрытом Revit");
   Need(File.Exists(core)&&FileVersionInfo.GetVersionInfo(installed).ProductName=="WFAS Tools Revit "+y&&FileVersionInfo.GetVersionInfo(core).ProductName=="WFAS Tools Revit "+y,"Неверная или неполная установка WFAS_Tools");
   Need(new Version(v+".0")>System.Reflection.AssemblyName.GetAssemblyName(core).Version,"Выбранная Alpha не новее установленного ядра. Для отката используйте историю версий.");
   string root=ToolsHotRoot(y);
   string request=PublishToolsRequest(root,zip,h,v,stage=>{CheckPackage(stage,0,y,v);Need(Hash(installed)==Hash(Path.Combine(stage,ManagedFiles[0][1])),"Загрузчик изменился. Требуется полная установка при закрытом Revit.");},"Alpha",(stage,job,id,copy)=>CreateSimpleApproval("WFAS_Tools",y,"Alpha",id,copy,installed,core,Path.Combine(stage,@"WFAS_Tools\VKiPT.Utilities.Core.dll"),root));
   Log("WFAS_Tools: запрос "+request+" / Alpha "+v+" / Revit "+y+". Это очередь, не подтверждение установки.");
 }

 static string CalculationsHotRoot(string year){
   Need(Years.Contains(year),"Неверный год Revit");
   return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WFAS_Calculations","HotUpdate",year);
 }
 static string CalculationsActiveCorePath(string year,string installed){
   string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WFAS_Calculations","releases",year);
   string state=Path.Combine(root,"state.txt");SafePath(root);
   if(!File.Exists(state))return installed;
   SafePath(state);var rows=File.ReadAllLines(state,Encoding.ASCII);
   Need(rows.Length==3&&rows[0]=="WFAS-CALC-STATE-1"&&rows[1].Length>0,"Некорректное состояние активной версии WFAS_Calculations");
   if(rows[1]=="@installed")return installed;
   Need(!Path.IsPathRooted(rows[1])&&!rows[1].Contains(".."),"Небезопасный указатель активной версии");
   string active=Path.GetFullPath(Path.Combine(root,rows[1].Replace('/',Path.DirectorySeparatorChar)));
   Need(SameOrChild(active,root)&&File.Exists(active),"Активное ядро WFAS_Calculations не найдено");
   string ready=Path.Combine(Path.GetDirectoryName(active),"ready.txt");SafePath(ready);
   Need(File.Exists(ready),"Нет маркера активного ядра");
   var marker=File.ReadAllLines(ready,Encoding.ASCII);
   Need(marker.Length==3&&marker[0]=="WFAS-CALC-HOT-1"&&string.Equals(marker[2],Hash(active),StringComparison.OrdinalIgnoreCase)&&
     System.Reflection.AssemblyName.GetAssemblyName(active).Version==new Version(marker[1]+".0"),"Активное ядро не совпадает с маркером версии");
   return active;
 }
 static void EnsureCalculationsQueueAvailable(string root){
   string pending=Path.Combine(root,"pending.txt");SafePath(pending);
   if(!File.Exists(pending))return;
   var rows=HotLines(ReadHotSmall(pending));Guid id=Guid.Empty;Version version;
   Need(rows.Length==5&&Guid.TryParseExact(rows[0],"N",out id)&&id!=Guid.Empty&&
     Regex.IsMatch(rows[1],@"\A[0-9A-F]{64}\z")&&Regex.IsMatch(rows[2],@"\A[0-9A-F]{64}\z")&&
     Version.TryParse(rows[3],out version)&&version.Revision==-1&&version.ToString(3)==rows[3]&&
     (rows[4]=="Alpha"||rows[4]=="Stable"),"Некорректный запрос WFAS_Calculations");
   string ack=Path.Combine(root,"status_"+id.ToString("N")+".txt");SafePath(ack);
   Need(File.Exists(ack),"Дождитесь обработки предыдущего горячего обновления WFAS_Calculations");
   var result=HotLines(ReadHotSmall(ack));
   Need(result.Length==4&&result[1]==rows[3]&&result[2]==rows[1]&&
     (result[0]=="activated"||result[0]=="failed"),"Подтверждение WFAS_Calculations не соответствует запросу");
 }
 static void PublishCalculationsPointer(string root,string id,string coreHash,string packageHash,string version,string channel){
   string pending=Path.Combine(root,"pending.txt"),temp=Path.Combine(root,"pending_"+id+".tmp");
   File.WriteAllLines(temp,new[]{id,coreHash,packageHash,version,channel},Encoding.ASCII);
   if(File.Exists(pending))File.Replace(temp,pending,null);else File.Move(temp,pending);
 }
 void QueueCalculationsHot(string zip,string h,string y,string v,string channel){
   Need(channel=="Alpha"||channel=="Stable","Неверный канал WFAS_Calculations");
   Need(Hash(zip)==h,"ZIP изменился после проверки");RequireExpectedName(zip,1,y,v);ConflictCheck(1,y);
   string addinRoot=AddinRoot(y),loader=Path.Combine(addinRoot,ManagedFiles[1][1]),installedCore=Path.Combine(addinRoot,ManagedFiles[1][0]);
   string manifest=Path.Combine(addinRoot,ProductFolders[1]+".addin");
   SafePath(loader);SafePath(installedCore);SafePath(manifest);
   Need(File.Exists(loader)&&File.Exists(installedCore)&&File.Exists(manifest),"Сначала полностью установите WFAS_Calculations для выбранного года.");
   string active=CalculationsActiveCorePath(y,installedCore);
   Need(new Version(v+".0")>System.Reflection.AssemblyName.GetAssemblyName(active).Version,"Выбранная версия WFAS_Calculations не новее активного ядра.");
   string root=CalculationsHotRoot(y);SafePath(root);Directory.CreateDirectory(root);
   string lockPath=Path.Combine(root,"publish.lock");SafePath(lockPath);
   using(var lease=new FileStream(lockPath,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
     EnsureCalculationsQueueAvailable(root);
     string id=Guid.NewGuid().ToString("N"),job=Path.Combine(root,id),stage=Path.Combine(job,"verify");
     bool published=false;
     try{
       Directory.CreateDirectory(stage);
       ExtractChecked(zip,stage,product:1,revitYear:y);CheckPackage(stage,1,y,v);
       string candidateLoader=Path.Combine(stage,ManagedFiles[1][1]),candidateCore=Path.Combine(stage,ManagedFiles[1][0]);
       string candidateManifest=Path.Combine(stage,ProductFolders[1]+".addin");
       Need(Hash(loader)==Hash(candidateLoader),"Загрузчик изменился. Требуется полная установка при закрытом Revit.");
       Need(Hash(manifest)==Hash(candidateManifest),"Манифест Revit изменился. Требуется полная установка.");
       string packageCopy=Path.Combine(job,"package.zip");File.Copy(zip,packageCopy,false);
       CreateSimpleApproval("WFAS_Calculations",y,channel,id,packageCopy,loader,active,candidateCore,root);
       string coreCopy=Path.Combine(job,"WFAS.Calculations.Core.dll");File.Copy(candidateCore,coreCopy,false);
       string coreHash=Hash(coreCopy).ToUpperInvariant(),packageHash=Hash(packageCopy).ToUpperInvariant();
       Directory.Delete(stage,true);
       PublishCalculationsPointer(root,id,coreHash,packageHash,v,channel);
       published=true;
       Log("WFAS_Calculations: WFAS-SIMPLE-1 запрос "+v+" / "+y+" / "+channel+"; ID "+id+". Ожидается подтверждение Revit.");
     }finally{if(!published&&Directory.Exists(job))Directory.Delete(job,true);}
   }
 }
 void QueueSelectedCalculationsHot(){
   Need(ReadyForSelection()&&CalculationsHotAllowed(projectIndex,readyChannel,readyCommit,readyRun),"Выберите проверенную Alpha-сборку WFAS_Calculations из GitHub Actions.");
   string zip=readyZip,h=readyHash,y=readyYear,v=readyVersion,sha=readyCommit,run=readyRun,channel=readyChannel;
   if(!Confirm("Отправить "+channel+" "+v+" для Revit "+y+" в очередь текущего пользователя? Revit проверит точные байты, активирует ядро в безопасный Idling и сохранит предыдущую версию для отката."))return;
   RunWork(()=>{
     string r="avdeev-dev/"+RepoNames[1];VerifyRun(r,run,"alpha",sha);
     Need(VersionAt(r,sha)==v,"Версия WFAS_Calculations изменилась после выбора сборки");
     QueueCalculationsHot(zip,h,y,v,channel);
   },false);
 }
 static string CalculationsHotStatusText(string root){
   string pending=Path.Combine(root,"pending.txt");
   if(!File.Exists(pending))return "Запросов горячего обновления WFAS_Calculations нет.";
   var rows=HotLines(ReadHotSmall(pending));Guid id=Guid.Empty;
   Need(rows.Length==5&&Guid.TryParseExact(rows[0],"N",out id),"Некорректный запрос WFAS_Calculations");
   string ack=Path.Combine(root,"status_"+id.ToString("N")+".txt");
   if(!File.Exists(ack))return "Пакет "+rows[3]+": в очереди. Ожидается безопасный Idling в Revit.";
   var result=HotLines(ReadHotSmall(ack));
   Need(result.Length==4&&result[1]==rows[3]&&result[2]==rows[1]&&(result[0]=="activated"||result[0]=="failed"),"Подтверждение WFAS_Calculations не соответствует запросу");
   return result[0]=="activated"?"Revit подтвердил горячую активацию "+result[1]+". Предыдущая версия доступна для отката. "+result[3]:"Горячая активация "+result[1]+" не выполнена. "+result[3];
 }
 void RefreshCalculationsHotStatus(){
   if(projectIndex!=1)return;
   try{calcHotSummary.Text=CalculationsHotStatusText(CalculationsHotRoot(year.SelectedItem as string));}
   catch(Exception ex){calcHotSummary.Text="Очередь: "+ex.Message;}
 }
 void ShowCalculationsHotStatus(){
   if(projectIndex!=1)return;
   RefreshCalculationsHotStatus();MessageBox.Show(this,calcHotSummary.Text,"WFAS_Calculations — Hot Update Simple");
 }

 void CreateSimpleApproval(string product,string y,string channel,string id,string package,string loader,string active,string candidate,string root){
   string exe=Path.Combine(home,@"runtime\MetadataApproval\MetadataApproval.exe");
   Need(File.Exists(exe),"Не найден встроенный WFAS MetadataApproval. Пересоберите полный Portable Developer Center.");
   string args="--approve "+Q(product)+" "+Q(y)+" "+Q(channel)+" "+Q(id)+" upgrade "+Q(package)+" "+Q(loader)+" "+Q(active)+" "+Q(candidate);
   var info=new ProcessStartInfo(exe,args){WorkingDirectory=home,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
   info.EnvironmentVariables["WFAS_SIMPLE_APPROVAL_ROOT"]=root;
   using(var process=Process.Start(info)){
     Need(process.WaitForExit(30000),"Проверка Hot Update Simple превысила 30 секунд.");
     string output=process.StandardOutput.ReadToEnd(),error=process.StandardError.ReadToEnd();
     Need(process.ExitCode==0,"PEReader не подтвердил пакет: "+(string.IsNullOrWhiteSpace(error)?output:error));
     Need(File.Exists(Path.Combine(root,id,"simple.approval")),"Не создано подтверждение Hot Update Simple.");
     Log("WFAS-SIMPLE-1: "+output.Trim());
   }
 }
 // Shared with the self-test, no Revit installation is touched here.
 static string PublishToolsRequest(string root,string zip,string hash,string version,Action<string> verify,string channel="Alpha",Action<string,string,string,string> approve=null){
   string id=Guid.NewGuid().ToString("N");
   var request=ParseToolsRequest(id+"\n"+hash+"\n"+version+"\n"+channel+"\n");
   SafePath(root);Directory.CreateDirectory(root);
   string lockPath=Path.Combine(root,"publish.lock");SafePath(lockPath);
   using(var lease=new FileStream(lockPath,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
     string pending=Path.Combine(root,"pending.txt");SafePath(pending);
     if(File.Exists(pending)){
       var old=ParseToolsRequest(ReadHotSmall(pending));
       if(ReadToolsAck(root,old)==null){
         Need(old.Hash==request.Hash&&old.Version==request.Version&&old.Channel==request.Channel,"В очереди уже есть другой необработанный запрос. Дождитесь подтверждения Revit.");
         string previous=Path.Combine(root,old.Id,"package.zip");SafePath(previous);
         Need(File.Exists(previous)&&Hash(previous).Equals(old.Hash,StringComparison.OrdinalIgnoreCase),"Опубликованный ZIP повреждён; требуется проверка очереди.");
         return old.Id;
       }
     }
     string job=Path.Combine(root,id),copy=Path.Combine(job,"package.zip"),stage=Path.Combine(job,"verify");
     SafePath(job);Directory.CreateDirectory(job);bool published=false;
     try{
       using(var input=new FileStream(zip,FileMode.Open,FileAccess.Read,FileShare.Read))
       using(var output=new FileStream(copy,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
         Need(input.Length>0&&input.Length<=100L*1024*1024,"Недопустимый размер ZIP");
         input.CopyTo(output);output.Flush(true);
       }
       Need(Hash(copy).Equals(request.Hash,StringComparison.OrdinalIgnoreCase),"SHA256 ZIP изменился после проверки");
       Directory.CreateDirectory(stage);ExtractChecked(copy,stage);verify(stage);if(approve!=null)approve(stage,job,id,copy);Directory.Delete(stage,true);
       string temp=Path.Combine(job,"request.tmp");
       using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
         byte[] data=new UTF8Encoding(false).GetBytes(request.Text);
         stream.Write(data,0,data.Length);stream.Flush(true);
       }
       if(File.Exists(pending))File.Replace(temp,pending,null);else File.Move(temp,pending);
       published=true;return id;
     }finally{if(!published)try{Directory.Delete(job,true);}catch{}}
   }
 }
 void InstallReady(){
   int p=readyProduct;Need(CanInstallSelected(),"Сначала выберите проверенную сборку для этого продукта и года");string zip=readyZip,h=readyHash,y=readyYear,v=readyVersion;
   LocalAccepted local=IsSelectedLocal()?CurrentLocal():null;
   bool review=IsReviewedToolsImport();
   if(!Confirm("Полная установка "+(local!=null||review?"локального тестового пакета ":p==0?"Alpha ":"")+ProjectIds[p]+" "+v+" в Revit "+y+" текущего пользователя? Закройте Revit. Будет создана резервная копия."))return;
   RunWork(()=>{
     RevitClosed();
     if(local!=null){string r="avdeev-dev/"+RepoNames[p];Need(local.Sha==readyCommit&&VersionAt(r,local.Sha)==v&&Descends(Comparison(r,local.Sha,CommitAt(r,local.Branch))),"Локальный коммит больше не принадлежит исходной ветке");}
     Need(Hash(zip)==h,"ZIP изменился после проверки");string stage=Path.Combine(cfg,"stage",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(stage);
     try{
       ExtractChecked(zip,stage,product:p,revitYear:y);if(review)ValidateReviewedToolsStage(stage,y,v);else CheckPackage(stage,p,y,v);var changes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
       foreach(string rel in ManagedFiles[p]){
         if(p==0&&LegacyToolsConfigs.Contains(rel,StringComparer.OrdinalIgnoreCase)&&(!LegacyToolsPackage(stage)||File.Exists(Path.Combine(AddinRoot(y),rel))))continue;
         changes.Add(rel,Path.Combine(stage,rel));
       }
       if(p==0){string pdb=@"WFAS_Tools\VKiPT.Utilities.Core.pdb";changes[pdb]=File.Exists(Path.Combine(stage,pdb))?Path.Combine(stage,pdb):null;changes[@"WFAS_Tools\revit_version.txt"]=Path.Combine(stage,"revit_version.txt");}
       if(review){
         string root=ToolsHotRoot(y);SafePath(root);Directory.CreateDirectory(root);
         string queueLock=Path.Combine(root,"publish.lock");SafePath(queueLock);
         using(var lease=new FileStream(queueLock,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
           string pending=Path.Combine(root,"pending.txt");SafePath(pending);
           if(File.Exists(pending))Need(ReadToolsAck(root,ParseToolsRequest(ReadHotSmall(pending)))!=null,"Есть незавершённое горячее обновление WFAS_Tools. Сначала завершите его.");
           ApplyManaged(p,y,changes);
         }
       }else ApplyManaged(p,y,changes);
     }finally{Directory.Delete(stage,true);}
   },false);
 }
 ComboBox rollbackProduct=new ComboBox(),rollbackYear=new ComboBox();
 void RollbackPick(){
   int p=rollbackProduct.SelectedIndex;string y=rollbackYear.SelectedItem as string;Need(p>=0&&Years.Contains(y),"Выберите продукт и Revit");
   string back=BackupRoot(p,y);Need(Directory.Exists(back),"Нет резервных копий");
   var d=new Microsoft.Win32.OpenFileDialog{InitialDirectory=back,Filter="Резервная копия|snapshot.txt",FileName="snapshot.txt",CheckFileExists=true};
   if(d.ShowDialog()!=true)return;string dir=Path.GetDirectoryName(d.FileName);Need(SameOrChild(dir,back)&&!dir.Equals(back,StringComparison.OrdinalIgnoreCase),"Выберите резервную копию выбранного продукта");
   if(!Confirm("Восстановить выбранную копию "+ProjectIds[p]+" / Revit "+y+"? Текущая установка тоже будет сохранена."))return;
   RunWork(()=>ApplyManaged(p,y,ReadSnapshot(p,y,dir)));
 }
 void BuildPackagePage(){
   var p=Page("Пакеты","Установленные версии и резервные копии текущего пользователя.");p.Children.Add(Btn("← К плагинам",()=>Go("Обзор")));
   var c=new StackPanel();c.Children.Add(Btn("Обновить инвентаризацию",CloudInventory));c.Children.Add(cloudInstalled);p.Children.Add(Card(c));
   var b=new StackPanel();b.Children.Add(Text("Восстановление резервной копии",17,true));rollbackProduct.ItemsSource=ProjectIds.Take(3).ToArray();rollbackProduct.SelectedIndex=0;rollbackYear.ItemsSource=Years;rollbackYear.SelectedIndex=0;b.Children.Add(rollbackProduct);b.Children.Add(rollbackYear);b.Children.Add(Btn("Выбрать резервную копию и восстановить",RollbackPick));p.Children.Add(Card(b));
 }


 static string PortableGit(string root){return Path.GetFullPath(Path.Combine(root,@"runtime\MinGit\cmd\git.exe"));}
 string BundledGit(){return PortableGit(home);}
 static string RequirePortableGit(string root){string path=PortableGit(root);Need(File.Exists(path),"Не найден встроенный MinGit: "+path+"\nРаспакуйте полный Portable ZIP рядом с EXE. Поиск стороннего Git отключён.");return path;}
 static void PortableEnvironment(ProcessStartInfo p,string root){
   string g=RequirePortableGit(root);string gh=Path.Combine(root,@"runtime\GitHubCLI");
   p.EnvironmentVariables["PATH"]=Path.GetDirectoryName(g)+";"+gh+";"+p.EnvironmentVariables["PATH"];
   p.EnvironmentVariables["GIT_EXE"]=g;p.EnvironmentVariables["MINGIT_DIR"]=Path.GetDirectoryName(Path.GetDirectoryName(g));p.EnvironmentVariables["WFAS_GIT_EXE"]=g;
   p.EnvironmentVariables["GIT_PAGER"]="cat";
 }
 void CheckPortableTools(){RunWork(()=>{string result;Run(RequirePortableGit(home),"--version",home,Encoding.UTF8,true,out result);Run(BundledGh(),"--version",home,Encoding.UTF8,true,out result);});}
 static int RuntimeTest(){
   try{
     string root=AppDomain.CurrentDomain.BaseDirectory;string git=RequirePortableGit(root);
     var psi=new ProcessStartInfo(git,"--version"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,WorkingDirectory=root};
     PortableEnvironment(psi,root);
     Need(psi.EnvironmentVariables["GIT_EXE"]==git&&psi.EnvironmentVariables["PATH"].StartsWith(Path.GetDirectoryName(git)+";",StringComparison.OrdinalIgnoreCase),"Portable environment");
     using(var proc=Process.Start(psi)){string value=proc.StandardOutput.ReadToEnd();proc.WaitForExit();Need(proc.ExitCode==0&&value.StartsWith("git version "),"Bundled git launch");}
     string gh=RequirePortableGh(root);
     var ghInfo=new ProcessStartInfo(gh,"--version"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,WorkingDirectory=root};PortableEnvironment(ghInfo,root);
     using(var proc=Process.Start(ghInfo)){string value=proc.StandardOutput.ReadToEnd();proc.WaitForExit();Need(proc.ExitCode==0&&value.StartsWith("gh version "),"Bundled GitHub CLI launch");}
     return 0;
   }catch{return 1;}
 }
 static string RequirePortableGh(string root){string p=Path.Combine(root,@"runtime\GitHubCLI\gh.exe");Need(File.Exists(p),"Не найден встроенный GitHub CLI. Распакуйте полный Portable ZIP.");return p;}
 string BundledGh(){return RequirePortableGh(home);}
 void PortableLogin(){if(!Confirm("Открыть терминал для авторизации GitHub? Учётные данные сохраняются средствами GitHub CLI."))return;var p=new ProcessStartInfo(BundledGh(),"auth login --hostname github.com --git-protocol https --web --skip-ssh-key"){WorkingDirectory=home,UseShellExecute=false};PortableEnvironment(p,home);Process.Start(p);}


 // GitHub CLI owns authentication; no token is stored or passed on the command line.
 ComboBox cloudRepo=new ComboBox();
 TextBox cloudRun=new TextBox(), cloudArtifact=new TextBox();
 TextBlock cloudInstalled=new TextBlock();
 string CloudRepo(){return "avdeev-dev/"+RepoNames[cloudRepo.SelectedIndex];}
 string CloudWorkflow(){return cloudRepo.SelectedIndex==3?"build-developer-center.yml":"build-revit.yml";}
 string CloudId(){string n=cloudRun.Text.Trim();Need(Regex.IsMatch(n,@"^[0-9]{1,20}$"),"Укажите числовой ID запуска GitHub Actions");return n;}
 void CloudCommand(string args){RunWork(()=>{string result;Run(BundledGh(),args,home,Encoding.UTF8,true,out result);});}
 void CloudOpen(string suffix){Process.Start(new ProcessStartInfo("https://github.com/"+CloudRepo()+suffix){UseShellExecute=true});}
 void CloudDownload(){
   string r=CloudRepo(), id=CloudId(), artifact=cloudArtifact.Text.Trim();
   Need(Regex.IsMatch(artifact,@"^[A-Za-z0-9_-]{1,100}$"),"Укажите точное имя артефакта из отчёта");
   string dest=Path.Combine(cfg,"downloads",RepoNames[cloudRepo.SelectedIndex],id,artifact+"_"+Guid.NewGuid().ToString("N"));
   RunWork(()=>{
      Directory.CreateDirectory(dest);string result;
      Run(BundledGh(),"run download "+id+" --repo "+r+" --name "+Q(artifact)+" --dir "+Q(dest),home,Encoding.UTF8,true,out result);
      string sums=Path.Combine(dest,"SHA256.txt");Need(File.Exists(sums),"Отсутствует SHA256.txt; пакет не проверен");
      var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      foreach(string line in File.ReadAllLines(sums)){
         var m=Regex.Match(line,@"^([a-fA-F0-9]{64})\s+([A-Za-z0-9_.-]+)$");
         Need(m.Success,"Некорректная строка SHA256");
         string name=m.Groups[2].Value;Need(name!="."&&name!=".."&&seen.Add(name),"Недопустимое имя или дубликат");
         string file=Path.Combine(dest,name);Need(File.Exists(file)&&Hash(file).Equals(m.Groups[1].Value,StringComparison.OrdinalIgnoreCase),"SHA256 mismatch: "+name);
      }
      var zips=Directory.GetFiles(dest,"*.zip",SearchOption.TopDirectoryOnly);
      Need(zips.Length>0&&zips.All(z=>seen.Contains(Path.GetFileName(z))),"Не все ZIP включены в SHA256");
      Log("Внешние SHA256 архивов совпадают. Внутренний состав и установка не проверены. "+dest);
   });
 }
 void CloudInventory(){
   var lines=new List<string>();
   foreach(string y in Years){
      string d=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Autodesk","Revit","Addins",y);
      foreach(string rel in new[]{@"WFAS_Tools\VKiPT.Utilities.dll",@"WFAS_Calculations\WFAS.Calculations.Loader.dll",@"PBCord\PBCord.Loader.dll"}){
         string f=Path.Combine(d,rel);string v="не найден";
         try{if(File.Exists(f))v=FileVersionInfo.GetVersionInfo(f).FileVersion;}catch{v="ошибка чтения";}
         lines.Add(y+"   "+rel.Split('\\')[0]+"   "+v);
      }
   }
   cloudInstalled.Text=string.Join(Environment.NewLine,lines);
 }
 void BuildCloudPage(){
   var p=Page("GitHub Actions","История сборок выбранного проекта. Выберите успешную сборку и нужный пакет.");p.Children.Add(Btn("← К плагинам",()=>Go("Обзор")));
   var c=new StackPanel();c.Children.Add(Text("Репозиторий",16,true));cloudRepo.ItemsSource=ProjectIds;cloudRepo.SelectedIndex=0;c.Children.Add(Text("Репозиторий определяется выбранным проектом вверху окна.",13));
   c.Children.Add(Text("Встроенный GitHub CLI. Авторизация хранится средствами GitHub CLI, не в Developer Center."));
   c.Children.Add(Btn("Войти в GitHub",PortableLogin));
   c.Children.Add(Btn("Проверить авторизацию",()=>CloudCommand("auth status --hostname github.com")));
   c.Children.Add(Btn("Обновить таблицу сборок",LoadBuildRows,true));
   c.Children.Add(Btn("Открыть Actions в браузере",()=>CloudOpen("/actions")));
   c.Children.Add(Btn("Запустить сборку ветки разработки",QuickCloudBuild));
   foreach(var col in new[]{"Id","Branch","State","Result","Created"})buildRows.Columns.Add(new DataGridTextColumn{Header=col,Binding=new System.Windows.Data.Binding(col),Width=col=="Created"?new DataGridLength(1,DataGridLengthUnitType.Star):DataGridLength.Auto});
   buildRows.SelectionChanged+=(o,e)=>{artifactRows.ItemsSource=null;var row=buildRows.SelectedItem as BuildRow;cloudRun.Text=row==null?"":row.Id;};
   cloudRepo.SelectionChanged+=(o,e)=>ResetCloudSelection();Bind(buildRows,Control.BackgroundProperty,"Surface");Bind(buildRows,Control.ForegroundProperty,"Ink");Bind(buildRows,Control.BorderBrushProperty,"Edge");Bind(artifactRows,Control.BackgroundProperty,"Surface");Bind(artifactRows,Control.ForegroundProperty,"Ink");c.Children.Add(buildRows);
   c.Children.Add(Btn("Состояние заданий",()=>CloudCommand("run view "+CloudId()+" --repo "+CloudRepo())));
   c.Children.Add(Btn("Журнал ошибок",()=>CloudCommand("run view "+CloudId()+" --repo "+CloudRepo()+" --log-failed")));
   c.Children.Add(Btn("Передать сборку в черновик релиза",SelectReleaseBuild));c.Children.Add(Btn("Загрузить список артефактов",LoadArtifacts));c.Children.Add(artifactRows);
   c.Children.Add(Btn("Скачать и проверить выбранный пакет",DownloadSelection,true));
   c.Children.Add(Btn("Открыть загрузки",()=>{string d=Path.Combine(cfg,"downloads");Directory.CreateDirectory(d);OpenFolder(d);}));
   p.Children.Add(Card(c));cloudInstalled.TextWrapping=TextWrapping.Wrap;Bind(cloudInstalled,TextBlock.ForegroundProperty,"Ink");BuildPackagePage();
 }

 static readonly string[] ProjectIds={"WFAS_Tools","WFAS_Calculations","PBCord","WFAS_Core"};
 static readonly string[] RepoNames={"Revit_WSAFTools-public","Revit_WSAFCalculations-public","Revit_PBCord-public","Revit_WSAFCore-public"};
 ComboBox projects=new ComboBox(); int projectIndex=0; bool switching; StackPanel dashboard=new StackPanel(); List<Button> adapterButtons=new List<Button>();
 bool ToolsProject { get { return projectIndex==0; } }
 string ExpectedRemote { get { return "https://github.com/avdeev-dev/"+RepoNames[projectIndex]+".git"; } }
 string ProfileKey(string k){return ProjectIds[projectIndex]+"_"+k;}
 string ProfileRead(string k,string fallback){return Read(ProfileKey(k),fallback);}
 string LegacyRead(string k,string fallback){try{string f=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VKiPT_Git_Manager",k+".txt");return File.Exists(f)?File.ReadAllText(f,Encoding.GetEncoding(1251)).Trim():fallback;}catch{return fallback;}}
 string DefaultRepo(){return ToolsProject?LegacyRead("REPO",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"WFAS",RepoNames[0])):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"WFAS",RepoNames[projectIndex]);}
 string DefaultBuild(){return Path.Combine(cfg,"build",ProjectIds[projectIndex]);}
 string DefaultPublish(){return Path.Combine(cfg,"publish",ProjectIds[projectIndex]);}
 void LoadProfile(){cloudRepo.SelectedIndex=projectIndex;if(projectIndex<3)releaseProject.SelectedIndex=projectIndex;fields["REPO"].Text=ProfileRead("REPO",DefaultRepo());fields["BUILDROOT"].Text=ProfileRead("BUILDROOT",DefaultBuild());fields["INSTALLROOT"].Text=ProfileRead("INSTALLROOT",DefaultPublish());fields["URL"].Text=ExpectedRemote;fields["BRANCH"].Text=ToolsProject?"Alpha":ProfileRead("BRANCH",projectIndex==2?"dev/0.7.1-stability":"main");fields["BRANCH"].IsReadOnly=ToolsProject;foreach(var button in adapterButtons)button.IsEnabled=ToolsProject;year.SelectedItem=ProfileRead("ADMIN_YEAR","2024");if(year.SelectedIndex<0)year.SelectedIndex=0;RefreshVersion();}
 void SelectProject(){if(switching||projects.SelectedIndex<0||projects.SelectedIndex==projectIndex)return;int next=projects.SelectedIndex;try{Capture();projectIndex=next;LoadProfile();Go("Обзор");}catch(Exception ex){switching=true;projects.SelectedIndex=projectIndex;switching=false;MessageBox.Show(ex.Message,"Настройки");}}
 void RefreshDashboard(){dashboard.Children.Clear();for(int i=0;i<ProjectIds.Length;i++){int n=i;string path= i==projectIndex?fields["REPO"].Text.Trim():Read(ProjectIds[i]+"_REPO",i==0?LegacyRead("REPO",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"WFAS",RepoNames[i])):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"WFAS",RepoNames[i]));string ver="—";try{if(File.Exists(Path.Combine(path,"VERSION.txt")))ver=File.ReadAllText(Path.Combine(path,"VERSION.txt")).Trim();}catch{}var p=new StackPanel();p.Children.Add(Text(ProjectIds[i]+"  •  "+ver,17,true));p.Children.Add(Text(Directory.Exists(Path.Combine(path,".git"))?"Локальный Git-репозиторий":"Локальная копия не настроена",12));p.Children.Add(Btn("Выбрать проект",()=>{projects.SelectedIndex=n;},i==projectIndex));dashboard.Children.Add(Card(p));}}
 void RequireTools(){Need(ToolsProject,"Операция пока реализована только для WFAS_Tools. Для остальных продуктов нужен проверенный адаптер сборки/публикации.");}
 void CheckIdentity(){Need(Directory.Exists(Path.Combine(repo,".git")),"Нет .git в выбранной папке");string root=Git("-c core.quotepath=false rev-parse --show-toplevel",true);Need(Path.GetFullPath(root).TrimEnd('\\','/') .Equals(Path.GetFullPath(repo).TrimEnd('\\','/'),StringComparison.OrdinalIgnoreCase),"Выбранная папка не является корнем Git");string actual=Git("remote get-url origin",true);Need(actual.Equals(ExpectedRemote,StringComparison.OrdinalIgnoreCase)||actual.Equals(ExpectedRemote.Substring(0,ExpectedRemote.Length-4),StringComparison.OrdinalIgnoreCase),"origin не соответствует выбранному продукту");}
 void GenericCheck(){CheckIdentity();Git("status -sb",true);if(File.Exists(Path.Combine(repo,"VERSION.txt")))Log("Версия: "+VersionNow());else Log("VERSION.txt отсутствует");}
 void CloneClick(){if(!Confirm("Клонировать "+ExpectedRemote+" в выбранную локальную папку? Папка должна быть пустой."))return;RunWork(()=>{Need(!Directory.Exists(repo)||!Directory.EnumerateFileSystemEntries(repo).Any(),"Папка не пуста");string parent=Path.GetDirectoryName(repo);Need(!string.IsNullOrEmpty(parent),"Укажите отдельную папку проекта");Directory.CreateDirectory(parent);string x;Run(git,"clone -- "+Q(ExpectedRemote)+" "+Q(repo),parent,Encoding.UTF8,true,out x);CheckIdentity();});}
 void PullClick(){if(!Confirm("Обновить выбранную ветку только fast-forward?"))return;RunWork(()=>{CheckRemote();Need(Git("status --porcelain",true)=="","Есть локальные изменения");Git("pull --ff-only origin "+branch,true);});}

 static readonly string[] Years={"2024","2025","2026","2027"};
 static readonly string[] RootFiles={"Directory.Build.props","VERSION.txt","README.md","WFAS_Tools.addin","WFAS_Tools_B.addin","BUILD_Revit2024.bat","BUILD_Revit2025.bat","BUILD_Revit2026.bat","BUILD_Revit2027.bat","config\\github.template.ini","config\\permissions.json"};
 static readonly string[] Extra={"Directory.Build.targets","Directory.Packages.props","NuGet.Config","global.json"};
 static readonly string[] Required={"INSTALL.bat","UNINSTALL.bat","ROLLBACK.bat","WFAS_Tools.addin","WFAS_Tools_B.addin","revit_version.txt","WFAS_Tools\\VKiPT.Utilities.Core.dll","WFAS_Tools\\VKiPT.Utilities.dll","WFAS_Tools\\github.ini","WFAS_Tools\\permissions.json"};
 readonly string home=AppDomain.CurrentDomain.BaseDirectory, cfg=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WFAS_Developer_Center");
 Dictionary<string,TextBox> fields=new Dictionary<string,TextBox>(); ComboBox year=new ComboBox(); RichTextBox output=new RichTextBox(); TextBlock status=new TextBlock(), versionLabel=new TextBlock(), summary=new TextBlock(); ProgressBar activity=new ProgressBar(); StackPanel nav=new StackPanel(), actions=new StackPanel(); ContentControl content=new ContentControl(); Dictionary<string,FrameworkElement> pages=new Dictionary<string,FrameworkElement>(); string logPath; bool busy,dark; string repo,git,build,pub,branch,remote,selected; string current="Обзор";
 [STAThread] static int Main(string[] args){if(args.Length>0&&args[0]=="--inspect-signed-package")return InspectSignedPackageCommand(args);if(args.Length==6&&args[0]=="--package-check"){int result=PackageCheckCommand(args);Environment.Exit(result);return result;}if(args.Length>0&&args[0]=="--package-portable"){File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"PACKAGE_PORTABLE_ARGS.log"),string.Join("|",args));int result=PackagePortable(args.Skip(1).ToArray());Environment.Exit(result);return result;}if(args.Length==1&&args[0]=="--self-test")return SelfTest();if(args.Length==1&&args[0]=="--runtime-test")return RuntimeTest();if(args.Length==1&&args[0]=="--ui-test")return UiTest();var app=new Application();return app.Run(new Center());}
 static int PackageCheckCommand(string[] args){
   int product=args[1]=="WFAS_Tools"?0:args[1]=="WFAS_Calculations"?1:args[1]=="PBCord"?2:-1;
   string year=args[2],version=args[3],zip=Path.GetFullPath(args[4]),expected=args[5];
   string marker=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"package-check.pass");
   if(product<0||!new[]{"2024","2025","2026","2027"}.Contains(year)||!Regex.IsMatch(version,@"\A[0-9]{1,6}\.[0-9]{1,6}\.[0-9]{1,6}\z")||!Regex.IsMatch(expected,@"\A[A-Fa-f0-9]{64}\z")||!File.Exists(zip))return 2;
   string stage=Path.Combine(Path.GetTempPath(),"WFAS_DC_PackageCheck_"+Guid.NewGuid().ToString("N"));
   try{
     Need(Hash(zip).Equals(expected,StringComparison.OrdinalIgnoreCase),"Outer package SHA256 mismatch");
     RequireExpectedName(zip,product,year,version);
     Directory.CreateDirectory(stage);
     ExtractChecked(zip,stage,product:product,revitYear:year);
     CheckPackage(stage,product,year,version);
     File.WriteAllText(marker,"PASS");
     Console.WriteLine("PASS: Developer Center full package validation; "+ProjectIds[product]+" / Revit "+year+" / "+version);
     return 0;
   }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
   finally{try{if(Directory.Exists(stage))Directory.Delete(stage,true);}catch{}}
 }
 string Read(string k,string fallback){try{string f=Path.Combine(cfg,k+".txt");return File.Exists(f)?File.ReadAllText(f,Encoding.UTF8).Trim():fallback;}catch{return fallback;}}
 static SolidColorBrush Brush(string hex){return (SolidColorBrush)new BrushConverter().ConvertFromString(hex);}
 void Palette(){Resources["Canvas"]=Brush(dark?"#202124":"#F3F5F7");Resources["Surface"]=Brush(dark?"#292B30":"#FFFFFF");Resources["Ink"]=Brush(dark?"#F1F3F5":"#172334");Resources["Muted"]=Brush(dark?"#B8C1CC":"#526579");Resources["Edge"]=Brush(dark?"#41454C":"#DCE3EB");Resources["Hover"]=Brush(dark?"#353B44":"#E8EFF7");Resources["Accent"]=Brush("#0067B8");}
 void Bind(FrameworkElement el,DependencyProperty prop,string key){el.SetResourceReference(prop,key);}
 TextBlock Text(string s,double size=14,bool bold=false){var t=new TextBlock{Text=s,FontSize=size,TextWrapping=TextWrapping.Wrap,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Margin=new Thickness(0,3,0,6)};Bind(t,TextBlock.ForegroundProperty,"Ink");return t;}
 Button Btn(string s,Action a,bool primary=false){var b=new Button{Content=s,Margin=new Thickness(0,4,0,4),Padding=new Thickness(12,7,12,7),HorizontalContentAlignment=HorizontalAlignment.Left,Cursor=Cursors.Hand};b.Style=(Style)Resources[primary?"PrimaryButton":"FluentButton"];b.Click+=(o,e)=>{try{a();}catch(Exception ex){Log(ex.Message);MessageBox.Show(ex.Message,"Ошибка");}};return b;}
 Border Card(UIElement child){var b=new Border{CornerRadius=new CornerRadius(12),BorderThickness=new Thickness(1),Padding=new Thickness(13),Margin=new Thickness(0,0,0,8),Child=child};Bind(b,Border.BackgroundProperty,"Surface");Bind(b,Border.BorderBrushProperty,"Edge");return b;}
 StackPanel Page(string name,string desc){var p=new StackPanel();p.Children.Add(Text(name,24,true));p.Children.Add(Text(desc,13));pages[name]=new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};return p;}
 void Go(string name){current=name;content.Content=pages[name];if(name=="Обзор")QuickStatus();foreach(Button b in nav.Children.OfType<Button>())b.Style=(Style)Resources[(string)b.Tag==name?"PrimaryButton":"FluentButton"];}
 Center(string testCfg=null){if(testCfg!=null)cfg=testCfg;Title="WFAS Developer Center 0.6.4 Portable";Width=1160;Height=850;double saved; if(double.TryParse(Read("DC_WIDTH","1160"),out saved)&&saved>=880&&saved<=SystemParameters.WorkArea.Width)Width=saved;if(double.TryParse(Read("DC_HEIGHT","850"),out saved)&&saved>=620&&saved<=SystemParameters.WorkArea.Height)Height=saved;MinWidth=880;MinHeight=620;WindowStartupLocation=WindowStartupLocation.CenterScreen;FontFamily=new FontFamily("Segoe UI");FontSize=14;try{Icon=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location).Handle,Int32Rect.Empty,System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());}catch{}dark=Read("DC_THEME","light")=="dark";Palette();Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(Styles));Bind(this,BackgroundProperty,"Canvas");Bind(this,ForegroundProperty,"Ink");
 UseLayoutRounding=true;SnapsToDevicePixels=true;
 var root=new DockPanel{LastChildFill=true,Margin=new Thickness(14)};Content=root;var header=new DockPanel{Margin=new Thickness(4,0,0,12),LastChildFill=true};
 var projectBox=new StackPanel{Width=235,Margin=new Thickness(16,0,0,0)};projectBox.Children.Add(Text("Продукт",12));projects.ItemsSource=ProjectIds;projects.SelectedIndex=0;projects.Style=(Style)Resources["FluentCombo"];projects.MinHeight=34;projectBox.Children.Add(projects);DockPanel.SetDock(projectBox,Dock.Right);header.Children.Add(projectBox);
 var brand=new StackPanel();brand.Children.Add(Text("WFAS / Developer Center",23,true));Bind(versionLabel,TextBlock.ForegroundProperty,"Muted");versionLabel.TextWrapping=TextWrapping.Wrap;brand.Children.Add(versionLabel);header.Children.Add(brand);DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);var bottom=new StackPanel();activity.Height=5;bottom.Children.Add(activity);bottom.Children.Add(status);status.Margin=new Thickness(0,7,0,0);DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(bottom);nav.Width=184;nav.Margin=new Thickness(0,0,14,0);DockPanel.SetDock(nav,Dock.Left);root.Children.Add(nav);root.Children.Add(content);
 var overview=Page("Обзор","Скачивание, сборка и установка выбранного плагина.");AddMain(overview);
 var gp=Page("GitHub","Работа с исходным кодом, а не с готовыми плагинами.");
 var basicGit=new StackPanel();basicGit.Children.Add(Btn("Войти в GitHub",PortableLogin));basicGit.Children.Add(Btn("Скачать / обновить исходники",SyncSources,true));basicGit.Children.Add(Text("Клонирование или обновление без удаления локальных изменений.",13));basicGit.Children.Add(Btn("Отправить изменения в GitHub",CommitClick));basicGit.Children.Add(Text("Сохранить изменения отслеживаемых файлов в коммите и отправить. Новые файлы добавляются отдельно.",13));basicGit.Children.Add(Btn("Проверить состояние",()=>RunWork(()=>{CheckIdentity();Git("status -sb",true);Git("log -1 --oneline",true);})));gp.Children.Add(Card(basicGit));
 var extraGit=new StackPanel();extraGit.Children.Add(Btn("Восстановить отсутствующие файлы",RestoreClick));extraGit.Children.Add(Btn("Применить патч",ChoosePatch));extraGit.Children.Add(Btn("Создать тег версии",TagClick));extraGit.Children.Add(Btn("CMD с MinGit",OpenCmd));gp.Children.Add(Card(new Expander{Header="Расширенные операции Git",Content=extraGit}));
 var releases=Page("Релизы","Публикация проверенных пакетов для сотрудников");AddReleaseControls(releases);
 var advanced=Page("Дополнительно","Выбор конкретной сборки, резервное копирование и диагностика.");
 var advancedActions=new StackPanel();advancedActions.Children.Add(Btn("История сборок GitHub Actions",()=>Go("GitHub Actions"),true));advancedActions.Children.Add(Btn("Установленные версии и резервные копии",()=>Go("Пакеты")));advancedActions.Children.Add(Btn("Журнал операций",()=>Go("Журналы")));advanced.Children.Add(Card(advancedActions));
 BuildCloudPage();
 var logs=Page("Журналы","Диагностика операций");logs.Children.Add(Btn("← К плагинам",()=>Go("Обзор")));output.IsReadOnly=true;output.Height=430;output.Background=Brush("#182331");output.Foreground=Brush("#E0EAF6");output.FontFamily=new FontFamily("Consolas");output.FontSize=13;output.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;logs.Children.Add(output);logs.Children.Add(Btn("Очистить экран",()=>output.Document.Blocks.Clear()));logs.Children.Add(Btn("Открыть папку журналов",()=>OpenFolder(Path.Combine(cfg,"logs"))));
 var sp=Page("Настройки","Пути и внешний вид");var sf=new StackPanel();string r=DefaultRepo();string parent=Path.GetDirectoryName(r.TrimEnd('\\','/'))??r;Field(sf,"REPO","Репозиторий",r,true);Field(sf,"GIT_EXE","Встроенный MinGit (автоматически)",BundledGit(),false);fields["GIT_EXE"].IsReadOnly=true;sf.Children.Add(Btn("Проверить встроенные инструменты",CheckPortableTools));Field(sf,"BUILDROOT","Локальная сборка",Read("BUILDROOT",Path.Combine(cfg,"build")),true);Field(sf,"INSTALLROOT","Публикация",Read("INSTALLROOT",Path.Combine(parent,"WFAS_Tools_Install")),true);Field(sf,"ALL_RELEASE_ROOT","Общая папка релизов сотрудников",Read("ALL_RELEASE_ROOT",""),true);var releasePaths=new StackPanel();foreach(string y in Years)Field(releasePaths,"ALL_RELEASE_"+y,"Папка сотрудников Revit "+y+" (необязательно)",Read("ALL_RELEASE_"+y,""),true);sf.Children.Add(new Expander{Header="Отдельные папки сотрудников по версиям Revit",Content=releasePaths});Field(sf,"URL","GitHub origin",ExpectedRemote,false);fields["URL"].IsReadOnly=true;Field(sf,"BRANCH","Ветка",Read("BRANCH","main"),false);sf.Children.Add(Btn("Сохранить пути",()=>{Capture();RefreshVersion();Log("Настройки сохранены");},true));sf.Children.Add(Btn("Переключить светлую / тёмную тему",()=>{dark=!dark;Palette();Directory.CreateDirectory(cfg);File.WriteAllText(Path.Combine(cfg,"DC_THEME.txt"),dark?"dark":"light");}));sf.Children.Add(Btn("CMD",OpenCmd));sp.Children.Add(Card(sf));
 string[] glyphs={"\uE80F","\uE8AB","\uE896","\uE713","\uE712"};int gi=0;foreach(var n in new[]{"Обзор","GitHub","Релизы","Настройки","Дополнительно"}){string name=n;var b=Btn(name,()=>Go(name));var item=new StackPanel{Orientation=Orientation.Horizontal};item.Children.Add(new TextBlock{Text=glyphs[gi++],FontFamily=new FontFamily("Segoe MDL2 Assets"),Margin=new Thickness(0,0,12,0),VerticalAlignment=VerticalAlignment.Center});item.Children.Add(new TextBlock{Text=name=="Обзор"?"Плагины":name=="GitHub"?"Исходники / Git":name,VerticalAlignment=VerticalAlignment.Center});b.Content=item;b.Tag=name;nav.Children.Add(b);}LoadProfile();projects.SelectionChanged+=(o,e)=>SelectProject();Go("Обзор");status.Text="Готов к работе";Closing+=(o,e)=>{if(busy){e.Cancel=true;MessageBox.Show("Дождитесь завершения операции.");}else{try{Capture();Directory.CreateDirectory(cfg);File.WriteAllText(Path.Combine(cfg,"DC_WIDTH.txt"),RestoreBounds.Width.ToString());File.WriteAllText(Path.Combine(cfg,"DC_HEIGHT.txt"),RestoreBounds.Height.ToString());}catch{}}};
 }
 void Field(StackPanel p,string k,string label,string value,bool folder){p.Children.Add(Text(label,13));var row=new DockPanel();var t=new TextBox{Text=value,Padding=new Thickness(9,7,9,7),Margin=new Thickness(0,0,0,8)};Bind(t,Control.BackgroundProperty,"Surface");Bind(t,Control.ForegroundProperty,"Ink");Bind(t,Control.BorderBrushProperty,"Edge");fields[k]=t;if(folder){var b=Btn("…",()=>{if(folder){using(var d=new WF.FolderBrowserDialog{SelectedPath=t.Text})if(d.ShowDialog()==WF.DialogResult.OK)t.Text=d.SelectedPath;}else{var d=new Microsoft.Win32.OpenFileDialog{Filter="git.exe|git.exe"};if(d.ShowDialog()==true)t.Text=d.FileName;}});DockPanel.SetDock(b,Dock.Right);row.Children.Add(b);}row.Children.Add(t);p.Children.Add(row);}
 void RefreshVersion(){try{versionLabel.Text="Исходники  •  "+File.ReadAllText(Path.Combine(fields["REPO"].Text.Trim(),"VERSION.txt")).Trim();}catch{versionLabel.Text="Исходники  •  не определены";}summary.Text=ProjectIds[projectIndex]+"  •  "+versionLabel.Text+"\nВетка (настройка): "+fields["BRANCH"].Text+"\n"+(ToolsProject?"Сборка и публикация: адаптер WFAS_Tools":"Сборка и публикация: адаптер ещё не проверен");QuickStatus();}
 void OpenCmd(){Capture();var p=new ProcessStartInfo("cmd.exe","/d /k"){WorkingDirectory=repo,UseShellExecute=false};PortableEnvironment(p,home);Process.Start(p);}
 bool Confirm(string s){return MessageBox.Show(this,s,"Подтверждение",MessageBoxButton.YesNo,MessageBoxImage.Warning)==MessageBoxResult.Yes;}
 string Prompt(string title,string initial){var w=new Window{Owner=this,Title=title,Width=480,Height=170,WindowStartupLocation=WindowStartupLocation.CenterOwner};var p=new StackPanel{Margin=new Thickness(16)};var t=new TextBox{Text=initial,Margin=new Thickness(0,0,0,8)};p.Children.Add(t);var b=Btn("Подтвердить",()=>w.DialogResult=true,true);b.IsDefault=true;p.Children.Add(b);w.Content=p;return w.ShowDialog()==true?t.Text.Trim():null;}
 void RestoreClick(){if(!Confirm("Восстановить только отсутствующие отслеживаемые файлы из индекса Git? Изменённые существующие файлы не затрагиваются."))return;RunWork(()=>{CheckIdentity();Git("rev-parse --is-inside-work-tree",true);string list=Git("-c core.quotepath=false ls-files --deleted",true);foreach(string line in list.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){string f=line;Need(!f.StartsWith("\"")&&!Path.IsPathRooted(f)&&SameOrChild(Path.Combine(repo,f),repo),"Неподдерживаемый путь: "+f);if(File.Exists(Path.Combine(repo,f))||Directory.Exists(Path.Combine(repo,f)))continue;Git("--literal-pathspecs restore --worktree -- "+Q(f),true);Log("Восстановлен: "+f);}Preflight(false);});}
 void TagClick(){Need(!ToolsProject,"Для WFAS_Tools тег Stable создаётся после отдельной приёмки ветки Stable.");Capture();string v=VersionNow();if(!Confirm("Создать и отправить тег v"+v+"? Убедитесь, что это проверенный релиз."))return;RunWork(()=>{CheckRemote();Need(Git("status --porcelain",true)=="","Рабочее дерево должно быть чистым");Git("fetch origin",true);Need(Git("rev-parse HEAD",true)==Git("rev-parse origin/"+branch,true),"HEAD не совпадает с origin");Git("tag -a v"+v+" -m "+Q(ProjectIds[projectIndex]+" "+v),true);Git("push origin refs/tags/v"+v,true);});}
 void Progress(int n,int total,string s){Dispatcher.Invoke(new Action(()=>{activity.IsIndeterminate=false;activity.Maximum=total;activity.Value=n;status.Text=s;}));}
 void Log(string s){if(!Dispatcher.CheckAccess()){Dispatcher.Invoke(new Action<string>(Log),s);return;}var p=new Paragraph(new System.Windows.Documents.Run(s)){Margin=new Thickness(0),Foreground=Brush(s.StartsWith("ОСТАНОВЛЕНО")||s.IndexOf("error",StringComparison.OrdinalIgnoreCase)>=0?"#FFB4AB":s.StartsWith("Готово")||s.StartsWith("Восстановлен")?"#7ED9B4":"#E0EAF6")};output.Document.Blocks.Add(p);output.ScrollToEnd();if(logPath!=null)try{File.AppendAllText(logPath,s+Environment.NewLine,Encoding.UTF8);}catch{}}
 async void RunWork(Action action,bool showLogs=true){if(busy)return;try{Capture();busy=true;nav.IsEnabled=content.IsEnabled=projects.IsEnabled=false;if(showLogs)Go("Журналы");status.Text="Выполняется операция…";activity.IsIndeterminate=true;Directory.CreateDirectory(Path.Combine(cfg,"logs"));logPath=Path.Combine(cfg,"logs",ProjectIds[projectIndex]+"_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+".log");await Task.Run(action);Log("Готово.");status.Text="Операция завершена";}catch(Exception ex){Log("ОСТАНОВЛЕНО: "+ex.Message);status.Text="Операция остановлена";MessageBox.Show(ex.Message,"Ошибка");}finally{busy=false;nav.IsEnabled=content.IsEnabled=projects.IsEnabled=true;activity.IsIndeterminate=false;logPath=null;RefreshVersion();}}
 void Capture(){Need(!string.IsNullOrWhiteSpace(fields["REPO"].Text),"Укажите папку проекта");repo=Path.GetFullPath(fields["REPO"].Text.Trim());git=BundledGit();build=Path.GetFullPath(fields["BUILDROOT"].Text.Trim());pub=Path.GetFullPath(fields["INSTALLROOT"].Text.Trim());branch=fields["BRANCH"].Text.Trim();Need(Regex.IsMatch(branch,@"^[A-Za-z0-9][A-Za-z0-9._/-]*$")&&!branch.Contains(".."),"Некорректная ветка");remote=ExpectedRemote;selected=(string)year.SelectedItem;Directory.CreateDirectory(cfg);foreach(var f in fields.Where(x=>x.Key!="GIT_EXE"))File.WriteAllText(Path.Combine(cfg,((f.Key=="GIT_EXE"||f.Key.StartsWith("ALL_RELEASE_",StringComparison.Ordinal))?f.Key:ProfileKey(f.Key))+".txt"),f.Value.Text.Trim()+Environment.NewLine,Encoding.UTF8);File.WriteAllText(Path.Combine(cfg,ProfileKey("ADMIN_YEAR")+".txt"),selected+Environment.NewLine,Encoding.ASCII);}
 const string Styles=@"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'><Style x:Key='FluentButton' TargetType='Button'><Setter Property='Background' Value='{DynamicResource Surface}'/><Setter Property='Foreground' Value='{DynamicResource Ink}'/><Setter Property='BorderBrush' Value='{DynamicResource Edge}'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Border x:Name='bd' CornerRadius='8' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' Padding='{TemplateBinding Padding}'><ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bd' Property='Opacity' Value='.78'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='bd' Property='Opacity' Value='.45'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style><Style x:Key='PrimaryButton' TargetType='Button' BasedOn='{StaticResource FluentButton}'><Setter Property='Background' Value='{DynamicResource Accent}'/><Setter Property='Foreground' Value='White'/></Style><Style x:Key='FluentCombo' TargetType='ComboBox'>
<Setter Property='Background' Value='{DynamicResource Surface}'/><Setter Property='Foreground' Value='{DynamicResource Ink}'/><Setter Property='BorderBrush' Value='{DynamicResource Edge}'/><Setter Property='Padding' Value='10,5'/><Setter Property='MinHeight' Value='34'/>
<Setter Property='ItemContainerStyle'><Setter.Value><Style TargetType='ComboBoxItem'><Setter Property='Foreground' Value='{DynamicResource Ink}'/><Setter Property='Background' Value='{DynamicResource Surface}'/><Setter Property='Padding' Value='10,6'/><Setter Property='HorizontalContentAlignment' Value='Stretch'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBoxItem'><Border x:Name='item' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}'><ContentPresenter/></Border><ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='item' Property='Background' Value='{DynamicResource Hover}'/></Trigger><Trigger Property='IsSelected' Value='True'><Setter TargetName='item' Property='BorderBrush' Value='{DynamicResource Accent}'/><Setter TargetName='item' Property='BorderThickness' Value='2,0,0,0'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style></Setter.Value></Setter>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBox'><Grid>
<Border x:Name='outline' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='6'/>
<ToggleButton Focusable='False' ClickMode='Press' IsChecked='{Binding IsDropDownOpen,Mode=TwoWay,RelativeSource={RelativeSource TemplatedParent}}'><ToggleButton.Template><ControlTemplate TargetType='ToggleButton'><Border Background='Transparent'/></ControlTemplate></ToggleButton.Template></ToggleButton>
<ContentPresenter IsHitTestVisible='False' Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}' Margin='10,4,28,4' VerticalAlignment='Center'/>
<Path IsHitTestVisible='False' Data='M 0 0 L 4 4 L 8 0' Stroke='{DynamicResource Muted}' StrokeThickness='1.5' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,11,0'/>
<Popup x:Name='PART_Popup' Placement='Bottom' IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True' Focusable='False'><Border Background='{DynamicResource Surface}' BorderBrush='{DynamicResource Edge}' BorderThickness='1' CornerRadius='6' Padding='3' MinWidth='{TemplateBinding ActualWidth}' MaxHeight='{TemplateBinding MaxDropDownHeight}'><ScrollViewer VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled'><ItemsPresenter KeyboardNavigation.DirectionalNavigation='Contained'/></ScrollViewer></Border></Popup>
</Grid><ControlTemplate.Triggers><Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='outline' Property='BorderBrush' Value='{DynamicResource Accent}'/></Trigger><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='outline' Property='BorderBrush' Value='{DynamicResource Accent}'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='outline' Property='Opacity' Value='.5'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
</Style></ResourceDictionary>";
 static void Need(bool ok,string msg){if(!ok)throw new InvalidOperationException(msg);}
 static string Q(string s){Need(!s.Contains("\""),"Недопустимые кавычки в аргументе");return "\""+s+"\"";}
 int Run(string exe,string args,string dir,Encoding enc,bool check,out string result){var data=new StringBuilder();var psi=new ProcessStartInfo(exe,args){WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=enc,StandardErrorEncoding=enc};PortableEnvironment(psi,home);Log("Исполняемый файл: "+exe+"; рабочая папка: "+dir);using(var p=new Process{StartInfo=psi}){DataReceivedEventHandler h=(s,e)=>{if(e.Data!=null){lock(data)data.AppendLine(e.Data);Log(e.Data);}};p.OutputDataReceived+=h;p.ErrorDataReceived+=(sender,e)=>{if(e.Data!=null)Log(e.Data);};p.Start();p.BeginOutputReadLine();p.BeginErrorReadLine();p.WaitForExit();result=data.ToString();if(check)Need(p.ExitCode==0,Path.GetFileName(exe)+" exit "+p.ExitCode);return p.ExitCode;}}
 string Git(string args,bool check){string x;Run(git,"--no-pager "+args,repo,Encoding.UTF8,check,out x);return x.Trim();}
 int GitCode(string args){string x;return Run(git,"--no-pager "+args,repo,Encoding.UTF8,false,out x);}
 string VersionNow(){string v=File.ReadAllText(Path.Combine(repo,"VERSION.txt")).Trim();Need(Regex.IsMatch(v,@"^\d+\.\d+\.\d+$"),"Некорректный VERSION.txt");return v;}
 void Preflight(bool dialog){if(dialog){RunWork(()=>Preflight(false));return;}CheckIdentity();if(!ToolsProject){GenericCheck();return;}var missing=new List<string>();foreach(string f in RootFiles.Concat(new[]{"src\\Core\\VKiPT.Utilities.Core.csproj","src\\Loader\\VKiPT.Utilities.csproj","src\\Shared\\VersionSnapshots.cs","tools\\HotUpdateContract.targets","tools\\install.bat","tools\\uninstall.bat","tools\\rollback.bat","tools\\make_hashes.bat"}))if(!File.Exists(Path.Combine(repo,f)))missing.Add(Path.Combine(repo,f));foreach(string f in new[]{"BUILD_INSTALLER.bat","Installer.cs","app.manifest"})if(!File.Exists(Path.Combine(repo,f)))missing.Add(Path.Combine(repo,f));Need(missing.Count==0,"Отсутствуют файлы:\r\n"+string.Join("\r\n",missing));Need(Directory.Exists(Path.Combine(repo,".git")),"Нет .git");Git("rev-parse --is-inside-work-tree",true);string deleted=Git("ls-files --deleted",true);Need(deleted=="","Удалённые отслеживаемые файлы:\r\n"+deleted);Log("Версия исходников: "+VersionNow());Need(Path.IsPathRooted(build)&&!build.StartsWith("\\\\")&&new DriveInfo(Path.GetPathRoot(build)).DriveType==DriveType.Fixed,"Папка сборки должна быть на локальном фиксированном диске");}
 void ChoosePatch(){Capture();{var d=new Microsoft.Win32.OpenFileDialog{InitialDirectory=repo,Filter="Git patch|*.patch",Multiselect=false};if(d.ShowDialog()!=true)return;string path=d.FileName;if(MessageBox.Show("Проверить и применить выбранный патч?\n"+path,"Патч",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;RunWork(()=>{CheckIdentity();Git("rev-parse --is-inside-work-tree",true);if(GitCode("apply --reverse --check -- "+Q(path))==0){Log("Патч уже применён.");return;}Git("apply --check -- "+Q(path),true);Git("apply -- "+Q(path),true);Log("Версия: "+VersionNow());});}}
 static void CopyTree(string source,string target){Need((File.GetAttributes(source)&FileAttributes.ReparsePoint)==0,"Reparse point: "+source);Directory.CreateDirectory(target);foreach(string f in Directory.GetFiles(source)){Need((File.GetAttributes(f)&FileAttributes.ReparsePoint)==0,"Reparse point: "+f);File.Copy(f,Path.Combine(target,Path.GetFileName(f)),false);}foreach(string d in Directory.GetDirectories(source)){string n=Path.GetFileName(d);if(new[]{"bin","obj",".git"}.Contains(n,StringComparer.OrdinalIgnoreCase))continue;CopyTree(d,Path.Combine(target,n));}}
 void StartBuild(bool all){RequireTools();RunWork(()=>Build(all?Years:new[]{selected}));}
 void Build(string[] ys){RequireTools();Preflight(false);CheckRemote();Need(!SameOrChild(build,repo)&&!SameOrChild(repo,build),"Папка сборки должна быть отдельной от репозитория");string v=VersionNow(),job=Path.Combine(build,"job_"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(job);Log("Рабочая папка: "+job);foreach(string d in new[]{"src","tools"})CopyTree(Path.Combine(repo,d),Path.Combine(job,d));foreach(string f in RootFiles.Concat(Extra)){string from=Path.Combine(repo,f),to=Path.Combine(job,f);if(!File.Exists(from))continue;Directory.CreateDirectory(Path.GetDirectoryName(to));File.Copy(from,to,false);}int completed=0;foreach(string y in ys){Progress(completed,ys.Length,"Сборка Revit "+y);string x;Run("cmd.exe","/d /v:off /c \"chcp 866 >nul & BUILD_Revit"+y+".bat package\"",job,Encoding.GetEncoding(866),true,out x);Verify(Path.Combine(job,"dist",Pkg(y,v)),y,v);Need(File.Exists(Path.Combine(job,"dist",ZipName(y,v))),"Нет архива "+y);Progress(++completed,ys.Length,"Проверен Revit "+y);}
 Need(VersionNow()==v,"Версия исходников изменилась во время сборки");string dist=Path.Combine(repo,"dist");Directory.CreateDirectory(dist);string stage=Path.Combine(dist,".developer_stage_"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(stage);var moves=new List<Swap>();foreach(string y in ys){string n=Pkg(y,v),z=ZipName(y,v);CopyTree(Path.Combine(job,"dist",n),Path.Combine(stage,n));Verify(Path.Combine(stage,n),y,v);File.Copy(Path.Combine(job,"dist",z),Path.Combine(stage,z));Need(Hash(Path.Combine(job,"dist",z))==Hash(Path.Combine(stage,z)),"Архив повреждён");moves.Add(new Swap(Path.Combine(stage,n),Path.Combine(dist,n),true));moves.Add(new Swap(Path.Combine(stage,z),Path.Combine(dist,z),false));}Transaction(dist,stage,moves);Log("Пакеты: "+dist+"; локальная копия сохранена: "+job);}
 static string Pkg(string y,string v){return "Revit"+y+"_v"+v;}static string ZipName(string y,string v){return "WFAS_Tools_v"+v+"_Revit"+y+".zip";}
 static string Hash(string f){using(var h=SHA256.Create())using(var s=File.OpenRead(f))return BitConverter.ToString(h.ComputeHash(s)).Replace("-","").ToLowerInvariant();}
 static void Verify(string p,string y,string v){var expected=new HashSet<string>(ToolsPackageFiles(p),StringComparer.OrdinalIgnoreCase);string pdb="WFAS_Tools\\VKiPT.Utilities.Core.pdb";if(File.Exists(Path.Combine(p,pdb)))expected.Add(pdb);foreach(string l in File.ReadAllLines(Path.Combine(p,"SHA256SUMS.txt"))){string[] a=l.Split('|');Need(a.Length==2&&Regex.IsMatch(a[0],"^[a-fA-F0-9]{64}$")&&expected.Remove(a[1]),"Некорректный манифест SHA256: "+p);Need(Hash(Path.Combine(p,a[1])).Equals(a[0],StringComparison.OrdinalIgnoreCase),"SHA256 mismatch: "+a[1]);}Need(expected.Count==0,"Неполный манифест: "+p);foreach(string dll in new[]{"VKiPT.Utilities.Core.dll","VKiPT.Utilities.dll"}){var fv=FileVersionInfo.GetVersionInfo(Path.Combine(p,"WFAS_Tools",dll));Version actual;Need(Version.TryParse(fv.FileVersion,out actual)&&WFAS.HotUpdate.ToolsLoaderVersionPolicy.Matches(actual,new Version(v),dll=="VKiPT.Utilities.dll",!LegacyToolsPackage(p)),"Неверная версия DLL: "+dll+" / "+fv.FileVersion);}Need(File.ReadAllText(Path.Combine(p,"revit_version.txt")).Trim()==y,"Неверный Revit: "+p);if(LegacyToolsPackage(p))Need(!Regex.IsMatch(File.ReadAllText(Path.Combine(p,"WFAS_Tools\\github.ini")),@"(?im)^\s*(Token|LogToken)\s*=\s*\S"),"В пакете обнаружен токен");}
 string CompileInstaller(){string shared=Path.Combine(repo,"src\\Shared\\VersionSnapshots.cs");string csc=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Microsoft.NET\\Framework64\\v4.0.30319\\csc.exe");if(!File.Exists(csc))csc=csc.Replace("Framework64","Framework");Need(File.Exists(csc),"Нет csc.exe");string outdir=Path.Combine(build,"installer_"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(outdir);string exe=Path.Combine(outdir,"VKiPT_Installer.exe"),x;Run(csc,"/nologo /target:winexe /platform:anycpu /codepage:65001 /win32manifest:"+Q(Path.Combine(repo,"app.manifest"))+" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Core.dll /out:"+Q(exe)+" "+Q(Path.Combine(repo,"Installer.cs"))+" "+Q(shared),repo,Encoding.Default,true,out x);Need(File.Exists(exe),"Нет EXE установщика");return exe;}
 void InstallClick(){RequireTools();if(MessageBox.Show("Закройте Revit. Установить пакет выбранной версии в свой профиль?","Установка",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;RunWork(()=>{Preflight(false);CheckRemote();Need(Process.GetProcessesByName("Revit").Length==0,"Закройте Revit");string p=Path.Combine(repo,"dist",Pkg(selected,VersionNow()));Verify(p,selected,VersionNow());string exe=CompileInstaller();using(var proc=Process.Start(new ProcessStartInfo(exe,"--package "+Q(p)+" "+selected){UseShellExecute=true})){proc.WaitForExit();Need(proc.ExitCode==0,"Установщик: код "+proc.ExitCode);}Log("Проверьте установленную версию в Revit.");});}
 void PublishClick(){RequireTools();if(MessageBox.Show("Подтверждаете, что все 4 пакета проверены администратором? Будут заменены сетевые пакеты сотрудников.","Публикация",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;RunWork(Publish);}
 void Publish(){RequireTools();Preflight(false);CheckRemote();string v=VersionNow();Need(new Version(v)>=new Version(4,0,0),"Публикация экспериментальных версий запрещена");Need(!SameOrChild(pub,repo)&&!SameOrChild(repo,pub)&&!SameOrChild(pub,build)&&!SameOrChild(build,pub),"Папка публикации должна быть отдельной");foreach(string y in Years)Verify(Path.Combine(repo,"dist",Pkg(y,v)),y,v);string exe=CompileInstaller();Directory.CreateDirectory(pub);string stage=Path.Combine(pub,".vkipt_publish","job_"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(stage);string probe=Path.Combine(stage,"probe");File.WriteAllText(probe,"test");File.Move(probe,probe+"2");File.Delete(probe+"2");var moves=new List<Swap>();foreach(string y in Years){string source=Path.Combine(repo,"dist",Pkg(y,v)),target=Path.Combine(stage,"new_Revit"+y);Directory.CreateDirectory(target);foreach(string f in Required.Concat(new[]{"SHA256SUMS.txt","WFAS_Tools\\VKiPT.Utilities.Core.pdb"})){if(!File.Exists(Path.Combine(source,f))&&f.EndsWith(".pdb"))continue;Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(target,f)));File.Copy(Path.Combine(source,f),Path.Combine(target,f));}Verify(target,y,v);moves.Add(new Swap(target,Path.Combine(pub,"Revit"+y),true));}string dst=Path.Combine(stage,"new_installer.exe");File.Copy(exe,dst);Need(Hash(exe)==Hash(dst),"Установщик повреждён");moves.Add(new Swap(dst,Path.Combine(pub,"VKiPT_Installer.exe"),false));Need(VersionNow()==v,"Версия изменилась");Transaction(pub,stage,moves);Log("Опубликовано "+v+"; резервные пакеты: "+stage);}
 static bool SameOrChild(string a,string b){a=Path.GetFullPath(a).TrimEnd('\\')+"\\";b=Path.GetFullPath(b).TrimEnd('\\')+"\\";return a.StartsWith(b,StringComparison.OrdinalIgnoreCase);}
 class Swap{public string New,Live,Old;public bool Dir, Saved,Installed;public Swap(string n,string l,bool d){New=n;Live=l;Dir=d;}public bool Exists(string p){return Dir?Directory.Exists(p):File.Exists(p);}public void Move(string a,string b){if(Dir)Directory.Move(a,b);else File.Move(a,b);}}
 void Transaction(string root,string stage,List<Swap> moves){string lockPath=Path.Combine(root,".vkipt_developer.lock");bool preserve=false;var lk=new FileStream(lockPath,FileMode.CreateNew,FileAccess.Write,FileShare.None);try{try{for(int i=0;i<moves.Count;i++){var m=moves[i];m.Old=Path.Combine(stage,"old_"+i);if(m.Exists(m.Live)){m.Move(m.Live,m.Old);m.Saved=true;}m.Move(m.New,m.Live);m.Installed=true;Log("Готово: "+m.Live);}}catch{bool failed=false;foreach(var m in moves.AsEnumerable().Reverse()){try{if(m.Installed)m.Move(m.Live,m.New);if(m.Saved)m.Move(m.Old,m.Live);}catch(Exception e){failed=true;Log("Ошибка восстановления: "+e.Message);}}if(failed){preserve=true;Log("ВНИМАНИЕ: ручное восстановление из "+stage);}throw;}}finally{lk.Dispose();if(!preserve)File.Delete(lockPath);}}
 void CheckRemote(){CheckIdentity();string actual=Git("rev-parse --abbrev-ref HEAD",true);Need(actual==branch,"Локальная ветка "+actual+"; требуется "+branch+". Выберите отдельную рабочую папку или переключите ветку вручную после сохранения изменений.");}
 void CommitClick(){
   Capture();string text=Prompt("Сообщение коммита",ProjectIds[projectIndex]+" update");if(string.IsNullOrWhiteSpace(text))return;Need(!text.Contains("\""),"Кавычки не допускаются");
   RunWork(()=>{
     CheckRemote();string changes=Git("status --short",true);string staged=Git("diff --cached --name-only",true);
     bool accepted=Dispatcher.Invoke(new Func<bool>(()=>Confirm("Отправить изменения отслеживаемых файлов и уже подготовленный индекс?\nНовые файлы (??) автоматически не добавляются.\n\n"+(changes.Length==0?"Нет незакоммиченных изменений. Будет выполнен push существующих коммитов.":changes)+(staged.Length==0?"":"\n\nУже подготовленные файлы:\n"+staged))));
     if(!accepted){Log("Отменено пользователем до изменения индекса.");return;}
     Git("add -u",true);Git("diff --cached --stat",true);
     if(Git("diff --cached --name-only",true)!="")Git("commit -m "+Q(text),true);
     Git("push origin HEAD",true);
   },false);
 }
 void OpenFolder(string path){Need(Directory.Exists(path),"Нет папки: "+path);Process.Start("explorer.exe",Q(path));}
}
