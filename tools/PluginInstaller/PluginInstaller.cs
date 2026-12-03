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
using System.Windows.Data;
using System.Reflection;
[assembly:AssemblyVersion("0.2.0.0")]
[assembly:AssemblyFileVersion("0.2.0.0")]
class Installer : Window {
 static readonly string[] Years={"2024","2025","2026","2027"};
 static readonly string[] Names={"ВКиПТ Утилиты","ВКиПТ Расчёты","PBCord"};
 static readonly string AppHome=AppDomain.CurrentDomain.BaseDirectory;
 static readonly string State=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WFAS_Plugin_Installer");
 static void Need(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
 static string Hash(string f){using(var h=SHA256.Create())using(var input=File.OpenRead(f))return BitConverter.ToString(h.ComputeHash(input)).Replace("-","").ToLowerInvariant();}
 static bool SameOrChild(string a,string b){return Path.GetFullPath(a).TrimEnd('\\').StartsWith(Path.GetFullPath(b).TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);}
 static readonly string[] Required={"INSTALL.bat","UNINSTALL.bat","ROLLBACK.bat","VKiPT_Utilities.addin","VKiPT_Utilities_B.addin","revit_version.txt","VKiPT_Utilities\\VKiPT.Utilities.Core.dll","VKiPT_Utilities\\VKiPT.Utilities.dll","VKiPT_Utilities\\github.ini","VKiPT_Utilities\\permissions.json"};
 static readonly string[] ProjectIds={"WFAS_Tools","WFAS_Calculations","PBCord"};
 static readonly string[] ProductFolders={"VKiPT_Utilities","WFAS_Calculations","PBCord"};
 static readonly string[] ZipPrefixes={"VKiPT_Utilities","WFAS_Calculations","PBCord"};
 static readonly string[][] ManagedFiles={
   new[]{@"VKiPT_Utilities\VKiPT.Utilities.Core.dll",@"VKiPT_Utilities\VKiPT.Utilities.dll",@"VKiPT_Utilities\github.ini",@"VKiPT_Utilities\permissions.json",@"VKiPT_Utilities.addin"},
   new[]{@"WFAS_Calculations\WFAS.Calculations.Core.dll",@"WFAS_Calculations\WFAS.Calculations.Loader.dll",@"WFAS_Calculations.addin"},
   new[]{@"PBCord\PBCord.dll",@"PBCord\PBCord.Loader.dll",@"PBCord.addin"}
 };

 static void SafePath(string path){
   for(string p=Path.GetFullPath(path);!string.IsNullOrEmpty(p);p=Path.GetDirectoryName(p)){
     if(File.Exists(p)||Directory.Exists(p))Need((File.GetAttributes(p)&FileAttributes.ReparsePoint)==0,"Ссылка или точка повторного анализа: "+p);
   }
 }
 static void RevitClosed(){if(testRoot!=null)return;Need(Process.GetProcessesByName("Revit").Length==0,"Закройте все окна Revit. Модели автоматически не закрываются.");}
 static string testRoot; static string AddinRoot(string y){return testRoot==null?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Autodesk","Revit","Addins",y):Path.Combine(testRoot,"Addins",y);}
 static string NormalizeEntry(string name){return name.Replace('/','\\');}
 static void ExtractChecked(string zip,string dir,int maxFiles=200,long maxBytes=250L*1024*1024,int product=-1,string revitYear=null){
   using(var z=System.IO.Compression.ZipFile.OpenRead(zip)){
     if(product>=0)WFAS.HotUpdate.MetadataWorkerPackage.VerifyArchive(z,ProjectIds[product],revitYear,WFAS.HotUpdate.MetadataWorkerPackage.Approved(ProjectIds[product],revitYear));
     long total=0;var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
     foreach(var e in z.Entries){
       string n=NormalizeEntry(e.FullName);if(n.EndsWith("\\"))continue;
       Need(n.Length>0&&n.Split('\\').All(a=>a.Length>0&&a!="."&&a!=".."&&a.IndexOfAny(Path.GetInvalidFileNameChars())<0&&!a.EndsWith(".")&&!a.EndsWith(" "))&&!Path.IsPathRooted(n)&&seen.Add(n),"Недопустимый путь ZIP: "+n);
       Need(e.Length>=0&&e.Length<=100*1024*1024,"Слишком большой файл ZIP");total+=e.Length;Need(total<=maxBytes&&seen.Count<=maxFiles,"Превышен лимит пакета");
       string dest=Path.Combine(dir,n);Need(SameOrChild(dest,dir),"Выход за пределы папки");Directory.CreateDirectory(Path.GetDirectoryName(dest));using(var o=new FileStream(dest,FileMode.CreateNew))using(var input=e.Open()){byte[] buffer=new byte[81920];long count=0;int nread;while((nread=input.Read(buffer,0,buffer.Length))>0){Need(nread<=e.Length-count,"Размер ZIP изменён");o.Write(buffer,0,nread);count+=nread;}Need(count==e.Length,"Неполная запись ZIP");}
     }
   }
 }
 static readonly string[] LegacyToolsConfigs={@"VKiPT_Utilities\github.ini",@"VKiPT_Utilities\permissions.json"};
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
   var worker=WorkerFiles(dir,p,y);Need(worker.Length==0||p!=0||!LegacyToolsPackage(dir),"MetadataWorker не совместим с устаревшими конфигурациями пакета");
   expected.UnionWith(worker);
   string pdb=@"VKiPT_Utilities\VKiPT.Utilities.Core.pdb";if(p==0&&File.Exists(Path.Combine(dir,pdb)))expected.Add(pdb);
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
   if(p==0&&LegacyToolsPackage(dir))Need(!Regex.IsMatch(File.ReadAllText(Path.Combine(dir,@"VKiPT_Utilities\github.ini")),@"(?im)^\s*(Token|LogToken)\s*=\s*\S"),"В пакете обнаружен токен");
 }
 static string BackupRoot(int p,string y){return testRoot==null?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WFAS_Developer_Center","backups",y,ProductFolders[p]):Path.Combine(testRoot,"backups",y,ProductFolders[p]);}
 static string[] WorkerFiles(string root,int p,string y){
   return WFAS.HotUpdate.MetadataWorkerPackage.VerifyDirectory(root,ProjectIds[p],y,WFAS.HotUpdate.MetadataWorkerPackage.Approved(ProjectIds[p],y)).Select(NormalizeEntry).ToArray();
 }
 static string[] WorkerTargets(int p,string y){
   return WFAS.HotUpdate.MetadataWorkerPackage.Paths(ProjectIds[p],y,WFAS.HotUpdate.MetadataWorkerPackage.Approved(ProjectIds[p],y)).Select(NormalizeEntry).ToArray();
 }
 static string[] InstallFiles(int p,string y){
   var baseFiles=p==0?ManagedFiles[p].Concat(new[]{@"VKiPT_Utilities\VKiPT.Utilities.Core.pdb",@"VKiPT_Utilities\revit_version.txt"}).ToArray():ManagedFiles[p];
   return baseFiles.Concat(WorkerTargets(p,y)).ToArray();
 }
 static void VerifyInstalledWorker(string root,int p,string y){
   WFAS.HotUpdate.MetadataWorkerPackage.RemoveEmpty(root,ProjectIds[p]);
   WorkerFiles(root,p,y);
 }
 static void ConflictCheck(int p,string y){
   string d=AddinRoot(y);SafePath(d);
   Need(p!=0||!File.Exists(Path.Combine(d,"VKiPT_Utilities_B.addin")),"Обнаружен альтернативный манифест Утилит. Требуется ручная проверка.");
   string global=testRoot==null?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"Autodesk","Revit","Addins",y):Path.Combine(testRoot,"global",y);
   Need(!File.Exists(Path.Combine(global,ProductFolders[p]+".addin"))&&(p!=0||!File.Exists(Path.Combine(global,"VKiPT_Utilities_B.addin"))),"Обнаружена общесистемная установка. Обратитесь к администратору.");
 }
 static void WriteManaged(string root,string rel,string source){
   string dest=Path.Combine(root,rel);SafePath(dest);
   if(source==null){if(File.Exists(dest))File.Delete(dest);return;}
   Directory.CreateDirectory(Path.GetDirectoryName(dest));string temp=dest+".wfas_"+Guid.NewGuid().ToString("N");
   try{File.Copy(source,temp,false);if(File.Exists(dest))File.Replace(temp,dest,null);else File.Move(temp,dest);}finally{if(File.Exists(temp))File.Delete(temp);}
 }
 static string Snapshot(int p,string y){
   string root=AddinRoot(y),dir=Path.Combine(BackupRoot(p,y),DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N"));
   WorkerFiles(root,p,y); // Unknown closures must never be partially backed up.
   SafePath(dir);Directory.CreateDirectory(dir);var lines=new List<string>();
   foreach(string rel in InstallFiles(p,y)){string f=Path.Combine(root,rel);SafePath(f);if(File.Exists(f)){string d=Path.Combine(dir,rel);Directory.CreateDirectory(Path.GetDirectoryName(d));File.Copy(f,d);lines.Add(Hash(d)+"|"+rel);}else lines.Add("-|"+rel);}
   File.WriteAllLines(Path.Combine(dir,"snapshot.txt"),lines,Encoding.UTF8);return dir;
 }
 static Dictionary<string,string> ReadSnapshot(int p,string y,string dir){
   SafePath(dir);var worker=WorkerFiles(dir,p,y);var targets=WorkerTargets(p,y);
   var pending=new HashSet<string>(InstallFiles(p,y),StringComparer.OrdinalIgnoreCase);var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   foreach(string line in File.ReadAllLines(Path.Combine(dir,"snapshot.txt"))){var a=line.Split('|');Need(a.Length==2&&pending.Remove(a[1]),"Некорректная резервная копия");string file=Path.Combine(dir,a[1]);SafePath(file);if(a[0]=="-")result.Add(a[1],null);else{Need(File.Exists(file)&&Hash(file).Equals(a[0],StringComparison.OrdinalIgnoreCase),"Повреждена резервная копия");result.Add(a[1],file);}}
   // A legacy snapshot has no worker files or rows. Restore it as an absent closure.
   if(worker.Length==0&&targets.All(pending.Contains))foreach(string rel in targets){pending.Remove(rel);result.Add(rel,null);}
   Need(pending.Count==0,"Неполная резервная копия");
   foreach(string rel in targets)Need((result[rel]!=null)==worker.Contains(rel,StringComparer.OrdinalIgnoreCase),"Неполная копия MetadataWorker");
   return result;
 }

 // The employee installer does not retire or reinterpret persisted hot-update state.
 // Affected installations must first be reviewed in Developer Center.
 static string HotRoot(int p,string y){
   string basePath=testRoot??Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
   return Path.Combine(basePath,ProductFolders[p],"HotUpdate",y);
 }
 static void RequireNoHotState(string root){
   SafePath(root);
   Need(!Directory.EnumerateFileSystemEntries(root).Any(x=>Path.GetFileName(x)!="publish.lock"),"Обнаружено состояние горячего обновления. Обратитесь к администратору.");
 }
 static void ApplyManaged(int p,string y,Dictionary<string,string> changes,Action beforeWrite=null,Action afterWrite=null){
   if(p==1){ApplyManagedCore(p,y,changes,beforeWrite,afterWrite);return;}
   RevitClosed();string root=HotRoot(p,y);SafePath(root);Directory.CreateDirectory(root);
   string lockPath=Path.Combine(root,"publish.lock");SafePath(lockPath);
   using(var lease=new FileStream(lockPath,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
     RequireNoHotState(root);
     ApplyManagedCore(p,y,changes,()=>{RequireNoHotState(root);if(beforeWrite!=null)beforeWrite();},afterWrite);
   }
 }
 static void ApplyManagedCore(int p,string y,Dictionary<string,string> changes,Action beforeWrite=null,Action afterWrite=null){
   RevitClosed();ConflictCheck(p,y);string root=AddinRoot(y),back=BackupRoot(p,y);SafePath(back);Directory.CreateDirectory(back);
   string lockPath=Path.Combine(back,"operation.lock");SafePath(lockPath);bool retain=false;
   using(var lk=new FileStream(lockPath,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
     try{
       if(beforeWrite!=null)beforeWrite();
       string snapshot=Snapshot(p,y);var original=ReadSnapshot(p,y,snapshot);Log("Резервная копия: "+snapshot);
       RevitClosed();try{foreach(string rel in InstallFiles(p,y)){RevitClosed();if(changes.ContainsKey(rel))WriteManaged(root,rel,changes[rel]);}VerifyInstalledWorker(root,p,y);if(afterWrite!=null)afterWrite();}
       catch{try{RevitClosed();foreach(string rel in InstallFiles(p,y)){RevitClosed();WriteManaged(root,rel,original[rel]);}VerifyInstalledWorker(root,p,y);}catch{retain=true;Log("ВНИМАНИЕ: ручное восстановление из "+snapshot);}throw;}
       Log("Операция завершена. Проверьте загрузку в Revit.");
     }finally{lk.Close();if(!retain)File.Delete(lockPath);}
   }
 }

 public sealed class Item {
   public int Product;public string Year,Zip,Checksum;public Version Version;
   public bool Selected{get;set;}public string Name{get;set;}public string Available{get;set;}public string Installed{get;set;}public string Status{get;set;}
 }
 string selectedYear="2024";
 readonly StackPanel cards=new StackPanel();
 readonly List<Item> rows=new List<Item>();
 readonly List<Button> yearButtons=new List<Button>();
 Button installButton;
 readonly ProgressBar progress=new ProgressBar{Height=3,Visibility=Visibility.Collapsed,IsIndeterminate=true};
 readonly TextBlock message=new TextBlock{TextWrapping=TextWrapping.Wrap};
 readonly TextBlock sourceLabel=new TextBlock{TextWrapping=TextWrapping.Wrap};
 readonly TextBox journal=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Height=120};
 readonly StackPanel controls=new StackPanel();
 bool busy;string releaseRoot;static Action<string> logger;
 [STAThread] static int Main(string[] args){if(args.Length==1&&args[0]=="--self-test")return SelfTest();return new Application().Run(new Installer());}
 static string DefaultSource(string home){
   if(new DirectoryInfo(home).Name.Equals("All_Release",StringComparison.OrdinalIgnoreCase))return Path.GetFullPath(home);
   return Path.Combine(home,"All_Release");
 }
 static string NormalizeSource(string raw,string home,bool allowRelative){
   raw=raw.Trim();Need(raw.Length>0,"Путь не задан");
   Need(raw.IndexOfAny(new[]{'\r','\n','|','\0'})<0,"Недопустимые символы пути");
   bool absolute=Regex.IsMatch(raw,@"^[A-Za-z]:[\\/]")||Regex.IsMatch(raw,@"^\\\\[^\\]+\\[^\\]+(?:\\|$)");
   Need(absolute||allowRelative&&!Path.IsPathRooted(raw),"Укажите полный путь к папке или UNC-путь");
   return Path.GetFullPath(absolute?raw:Path.Combine(home,raw));
 }
 static string SourceSettingsPath(){return Path.Combine(testRoot??State,"release_sources.txt");}
 static Dictionary<string,string> ReadSources(string file){
   var result=new Dictionary<string,string>();
   if(!File.Exists(file))return result;
   foreach(string line in File.ReadAllLines(file,Encoding.UTF8)){
     if(string.IsNullOrWhiteSpace(line))continue;
     string[] a=line.Split(new[]{'|'},2);Need(a.Length==2&&Years.Contains(a[0])&&!result.ContainsKey(a[0]),"Некорректный файл настроек источников");
     result.Add(a[0],NormalizeSource(a[1],AppHome,false));
   }
   return result;
 }
 static void SaveSources(string file,Dictionary<string,string> values){
   Directory.CreateDirectory(Path.GetDirectoryName(file));string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{
     File.WriteAllLines(temp,Years.Where(y=>values.ContainsKey(y)).Select(y=>y+"|"+NormalizeSource(values[y],AppHome,false)),Encoding.UTF8);
     if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
   }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 static string ResolveSource(string home,string y,Dictionary<string,string> values){
   Need(Years.Contains(y),"Неизвестная версия Revit");string local;
   if(values.TryGetValue(y,out local))return NormalizeSource(local,home,false);
   foreach(string name in new[]{"release_path_"+y+".txt","release_path.txt"}){
     string setting=Path.Combine(home,name);
     if(File.Exists(setting)){string raw=File.ReadAllText(setting).Trim();Need(raw.Length>0,"Пустой "+name);return NormalizeSource(raw,home,true);}
   }
   return DefaultSource(home);
 }
 static string SourceRoot(string y){return ResolveSource(AppHome,y,ReadSources(SourceSettingsPath()));}
 void EditSources(){
   if(busy)return;
   var current=ReadSources(SourceSettingsPath());
   var edited=new Dictionary<string,TextBox>();
   var dialog=new Window{Owner=this,Title="Источники релизов",Width=730,Height=510,MinWidth=520,MinHeight=350,WindowStartupLocation=WindowStartupLocation.CenterOwner,FontFamily=FontFamily,FontSize=14,Background=Paint("#F3F5F8"),Icon=Icon};
   var panel=new StackPanel{Margin=new Thickness(20)};dialog.Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
   panel.Children.Add(Label("Источники для Revit",23,"#172334",true));
   var help=Label("Для каждой версии укажите свою папку. Пустое поле использует источник по умолчанию. Настройки сохраняются для текущего пользователя Windows.",13,"#526579");help.Margin=new Thickness(0,6,0,12);panel.Children.Add(help);
   foreach(string year in Years){
     string y=year;var body=new StackPanel();body.Children.Add(Label("Revit "+y,14,"#172334",true));
     var line=new DockPanel{LastChildFill=true,Margin=new Thickness(0,5,0,3)};string value;current.TryGetValue(y,out value);
     var input=new TextBox{Text=value??"",MinHeight=34,Padding=new Thickness(8,5,8,5),VerticalContentAlignment=VerticalAlignment.Center,BorderBrush=Paint("#D6DEE8")};edited[y]=input;
     var browse=ButtonFor("Обзор…",()=>{using(var d=new System.Windows.Forms.FolderBrowserDialog{Description="Источник релизов Revit "+y,ShowNewFolderButton=false}){if(!string.IsNullOrWhiteSpace(input.Text))d.SelectedPath=input.Text;if(d.ShowDialog()==System.Windows.Forms.DialogResult.OK)input.Text=d.SelectedPath;}});
     browse.Margin=new Thickness(6,0,0,0);DockPanel.SetDock(browse,Dock.Right);line.Children.Add(browse);line.Children.Add(input);body.Children.Add(line);
     string fallback;try{fallback=ResolveSource(AppHome,y,new Dictionary<string,string>());}catch(Exception ex){fallback=ex.Message;}
     body.Children.Add(Label("По умолчанию: "+fallback,11,"#64748B"));panel.Children.Add(PanelCard(body));
   }
   var error=Label("",13,"#B42318");panel.Children.Add(error);
   var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
   actions.Children.Add(ButtonFor("Отмена",()=>dialog.Close()));
   actions.Children.Add(ButtonFor("Сохранить",()=>{try{
     var next=new Dictionary<string,string>();foreach(var pair in edited){string value=pair.Value.Text.Trim();if(value.Length>0)next.Add(pair.Key,NormalizeSource(value,AppHome,false));}
     SaveSources(SourceSettingsPath(),next);dialog.DialogResult=true;
   }catch(Exception ex){error.Text=ex.Message;}},true));
   panel.Children.Add(actions);
   if(dialog.ShowDialog()==true)Refresh();
 }
 static string ExpectedHash(string zip){
   var found=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(string manifest in new[]{zip+".sha256",zip+".sha256.txt",Path.Combine(Path.GetDirectoryName(zip),"SHA256.txt")}){
     if(!File.Exists(manifest))continue;SafePath(manifest);
     foreach(string line in File.ReadAllLines(manifest)){
       var m=Regex.Match(line.Trim(),@"^([a-fA-F0-9]{64})\s+([A-Za-z0-9_.-]+)$");
       if(m.Success&&m.Groups[2].Value.Equals(Path.GetFileName(zip),StringComparison.OrdinalIgnoreCase))found.Add(m.Groups[1].Value.ToLowerInvariant());
     }
   }
   Need(found.Count==1,"Нет однозначной контрольной суммы для "+Path.GetFileName(zip));return found.Single();
 }
 static IEnumerable<string> ScanFiles(string root){
   SafePath(root);Need(Directory.Exists(root),"Папка релизов недоступна: "+root);
   var dirs=new Queue<Tuple<string,int>>();dirs.Enqueue(Tuple.Create(root,0));int count=0;
   while(dirs.Count>0){
     var item=dirs.Dequeue();Need(++count<=500,"Слишком много папок All_Release");
     foreach(string file in Directory.GetFiles(item.Item1,"*.zip")){SafePath(file);yield return file;}
     if(item.Item2>=2)continue;
     foreach(string d in Directory.GetDirectories(item.Item1)){if((File.GetAttributes(d)&FileAttributes.ReparsePoint)==0)dirs.Enqueue(Tuple.Create(d,item.Item2+1));}
   }
 }
 static string InstalledVersion(int p,string y){
   var root=AddinRoot(y);var loader=Path.Combine(root,ManagedFiles[p][1]);var core=Path.Combine(root,ManagedFiles[p][0]);var manifest=Path.Combine(root,ProductFolders[p]+".addin");
   if(!File.Exists(loader)&&!File.Exists(core)&&!File.Exists(manifest))return "—";
   if(!File.Exists(loader)||!File.Exists(core)||!File.Exists(manifest))return "Неполная установка";
   try{var a=AssemblyName.GetAssemblyName(loader).Version;var b=AssemblyName.GetAssemblyName(core).Version;bool ok=p==0?WFAS.HotUpdate.ToolsLoaderVersionPolicy.Matches(a,b,true,true):p==2&&b>=new Version(0,7,0,0)?a>=new Version(0,7,0,0)&&a<=b:a==b;return ok?b.ToString(3):"Разные версии DLL";}catch{return "Ошибка чтения";}
 }
 static List<Item> Scan(string root,string y){
   var latest=new Dictionary<int,Item>();var ambiguous=new HashSet<int>();
   foreach(string zip in ScanFiles(root)){
     for(int p=0;p<3;p++){
       var m=Regex.Match(Path.GetFileName(zip),"^"+Regex.Escape(ZipPrefixes[p])+@"_v(\d+\.\d+\.\d+)_Revit"+y+@"\.zip$",RegexOptions.IgnoreCase);
       if(!m.Success)continue;Version v;if(!Version.TryParse(m.Groups[1].Value,out v))continue;
       Item prev;if(latest.TryGetValue(p,out prev)&&prev.Version>v)continue;
       if(prev!=null&&prev.Version==v){ambiguous.Add(p);continue;}
       ambiguous.Remove(p);string h=null,status="Доступно";try{h=ExpectedHash(zip);}catch(Exception){status="Нет SHA256";}
       latest[p]=new Item{Product=p,Name=Names[p],Year=y,Zip=zip,Checksum=h,Version=v,Available=v.ToString(),Status=status};
     }
   }
   var items=new List<Item>();for(int p=0;p<3;p++){
     Item a;if(!latest.TryGetValue(p,out a))a=new Item{Product=p,Name=Names[p],Year=y,Available="—",Status="Нет релиза"};
     a.Installed=InstalledVersion(p,y);Version installed;
     if(ambiguous.Contains(p)){a.Status="Дубли релиза";a.Checksum=null;}
     else if(a.Checksum!=null&&Version.TryParse(a.Installed,out installed)){if(installed>a.Version){a.Status="Установлена более новая";a.Checksum=null;}else if(installed==a.Version)a.Status="Актуально / переустановка";}
     if(a.Checksum!=null&&a.Installed!="—"&&!Version.TryParse(a.Installed,out installed)){a.Status="Требуется проверка установки";a.Checksum=null;}
     if(a.Checksum!=null){try{ConflictCheck(p,y);}catch(Exception){a.Status="Конфликт установки";a.Checksum=null;}}
     a.Selected=a.Checksum!=null&&a.Status=="Доступно";items.Add(a);
   }return items;
 }
 static void Log(string s){if(logger!=null)logger(s);}
 void ShowLog(string s){if(!Dispatcher.CheckAccess()){Dispatcher.Invoke(new Action<string>(ShowLog),s);return;}journal.AppendText(s+Environment.NewLine);journal.ScrollToEnd();}

 static Brush Paint(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
 static TextBlock Label(string value,double size=14,string color="#172334",bool strong=false){
   return new TextBlock{Text=value,FontSize=size,Foreground=Paint(color),FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap};
 }
 static Border PanelCard(UIElement child){return new Border{Background=Brushes.White,BorderBrush=Paint("#DFE5EC"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Padding=new Thickness(16),Margin=new Thickness(0,0,0,10),Child=child};}
 static Border Glyph(string text,string bg,string fg,double size=40){
   return new Border{Width=size,Height=size,CornerRadius=new CornerRadius(9),Background=Paint(bg),Child=new TextBlock{Text=text,FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=19,Foreground=Paint(fg),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
 }
 static readonly string ButtonStyle=@"<Style xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"" TargetType=""Button"">
 <Setter Property=""Cursor"" Value=""Hand""/><Setter Property=""Template""><Setter.Value><ControlTemplate TargetType=""Button""><Border x:Name=""surface"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""{TemplateBinding BorderThickness}"" CornerRadius=""6"" Padding=""{TemplateBinding Padding}""><ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/></Border><ControlTemplate.Triggers><Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""surface"" Property=""Opacity"" Value=""0.82""/></Trigger><Trigger Property=""IsPressed"" Value=""True""><Setter TargetName=""surface"" Property=""Opacity"" Value=""0.68""/></Trigger><Trigger Property=""IsKeyboardFocused"" Value=""True""><Setter TargetName=""surface"" Property=""BorderBrush"" Value=""#0078D4""/><Setter TargetName=""surface"" Property=""BorderThickness"" Value=""2""/></Trigger><Trigger Property=""IsEnabled"" Value=""False""><Setter TargetName=""surface"" Property=""Opacity"" Value=""0.45""/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>";
 Style buttons;
 Button ButtonFor(string text,Action a,bool primary=false){
   var b=new Button{Content=text,Style=buttons,Padding=new Thickness(16,9,16,9),MinHeight=38,Margin=new Thickness(0,4,8,4),Foreground=Paint(primary?"#FFFFFF":"#223248"),Background=Paint(primary?"#0067B8":"#FFFFFF"),BorderBrush=Paint(primary?"#0067B8":"#D6DEE8"),BorderThickness=new Thickness(1),FontWeight=FontWeights.SemiBold};
   b.Click+=(o,e)=>{try{a();}catch(Exception ex){message.Text=ex.Message;Log(ex.Message);}};return b;
 }
 void UpdateSelection(){if(installButton==null)return;int n=rows.Count(x=>x.Selected&&x.Checksum!=null);installButton.Content=n==0?"Установить выбранные":"Установить выбранные ("+n+")";installButton.IsEnabled=!busy&&n>0;}
 void RenderRows(IEnumerable<Item> items){
   rows.Clear();rows.AddRange(items);cards.Children.Clear();
   foreach(var item in rows){
     var line=new Grid();line.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});line.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});line.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
     var glyph=Glyph(new[]{"\uE713","\uE8EF","\uE81E"}[item.Product],"#EAF3FC","#0067B8");glyph.VerticalAlignment=VerticalAlignment.Top;glyph.Margin=new Thickness(0,0,14,0);line.Children.Add(glyph);
     var detail=new StackPanel{Margin=new Thickness(0,0,12,0)};Grid.SetColumn(detail,1);line.Children.Add(detail);
     detail.Children.Add(Label(item.Name,16,"#172334",true));
     var versions=Label("Установлено: "+item.Installed+"     Доступно: "+item.Available,13,"#526579");versions.Margin=new Thickness(0,5,0,5);detail.Children.Add(versions);
     var status=Label(item.Status,12,item.Checksum==null?"#64748B":item.Status=="Доступно"?"#0067B8":"#107C41",true);detail.Children.Add(status);
     var check=new CheckBox{IsChecked=item.Selected,IsEnabled=item.Checksum!=null,VerticalAlignment=VerticalAlignment.Center,Content="Выбрать",Foreground=Paint("#223248"),Margin=new Thickness(6,0,0,0)};
     check.Checked+=(o,e)=>{item.Selected=true;UpdateSelection();};check.Unchecked+=(o,e)=>{item.Selected=false;UpdateSelection();};var actions=new StackPanel();actions.Children.Add(check);actions.Children.Add(ButtonFor("Восстановить",()=>RollbackPick(item.Product,item.Year)));Grid.SetColumn(actions,2);line.Children.Add(actions);
     cards.Children.Add(PanelCard(line));
   }
   UpdateSelection();
 }
 void SelectYear(string y){selectedYear=y;foreach(Button b in yearButtons){bool active=(string)b.Tag==y;b.Background=Paint(active?"#0067B8":"#FFFFFF");b.Foreground=Paint(active?"#FFFFFF":"#223248");b.BorderBrush=Paint(active?"#0067B8":"#D6DEE8");}Refresh();}
 Installer(){
   Title="WFAS · Установка плагинов 0.2.0";Width=780;Height=710;MinWidth=560;MinHeight=470;WindowStartupLocation=WindowStartupLocation.CenterScreen;FontFamily=new FontFamily("Segoe UI");FontSize=14;Background=Paint("#F3F5F8");
   buttons=(Style)System.Windows.Markup.XamlReader.Parse(ButtonStyle);
   try{using(var ico=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location)){if(ico!=null){var image=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(ico.Handle,Int32Rect.Empty,System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());image.Freeze();Icon=image;}}}catch{}
   logger=ShowLog;
   var page=new StackPanel{Margin=new Thickness(24,20,24,20)};Content=new ScrollViewer{Content=page,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
   var head=new DockPanel{LastChildFill=true,Margin=new Thickness(0,0,0,14)};var brand=Glyph("\uE896","#0067B8","#FFFFFF",48);brand.Margin=new Thickness(0,0,14,0);DockPanel.SetDock(brand,Dock.Left);head.Children.Add(brand);var title=new StackPanel();title.Children.Add(Label("Установка плагинов WFAS",24,"#172334",true));title.Children.Add(Label("Выберите версию Revit и нужные плагины",13,"#526579"));head.Children.Add(title);page.Children.Add(head);
   page.Children.Add(controls);
   var filter=new StackPanel();filter.Children.Add(Label("Версия Revit",13,"#526579",true));var years=new WrapPanel{Margin=new Thickness(0,4,0,0)};
   foreach(string y in Years){string value=y;var b=ButtonFor(y,()=>SelectYear(value),y==selectedYear);b.Tag=y;b.MinWidth=70;yearButtons.Add(b);years.Children.Add(b);}
   years.Children.Add(ButtonFor("Обновить",Refresh));years.Children.Add(ButtonFor("Открыть ZIP",OpenLocalZip));years.Children.Add(ButtonFor("Источники",EditSources));filter.Children.Add(years);sourceLabel.Foreground=Paint("#526579");sourceLabel.FontSize=12;sourceLabel.Margin=new Thickness(0,6,0,0);filter.Children.Add(sourceLabel);controls.Children.Add(PanelCard(filter));
   controls.Children.Add(cards);installButton=ButtonFor("Установить выбранные",InstallSelected,true);installButton.Margin=new Thickness(0,4,0,8);installButton.IsEnabled=false;controls.Children.Add(installButton);
   progress.Foreground=Paint("#0067B8");page.Children.Add(progress);
   message.Foreground=Paint("#526579");message.Margin=new Thickness(0,8,0,10);page.Children.Add(message);
   var details=new StackPanel();
   journal.BorderBrush=Paint("#DFE5EC");journal.Background=Paint("#FAFBFC");journal.FontSize=12;journal.Padding=new Thickness(8);details.Children.Add(journal);
   var exp=new Expander{Header="Журнал установки",Content=details,IsExpanded=false,Foreground=Paint("#526579")};page.Children.Add(PanelCard(exp));
   Closing+=(o,e)=>{if(busy){e.Cancel=true;message.Text="Операция выполняется.";}};Loaded+=(o,e)=>Refresh();
 }
 async void Work(Action action){if(busy)return;busy=true;controls.IsEnabled=false;progress.Visibility=Visibility.Visible;message.Text="Выполняется операция…";try{await Task.Run(action);message.Text="Готово. Подробности в журнале; при необходимости обновите список.";}catch(Exception ex){message.Text=ex.Message;Log(ex.Message);}finally{busy=false;controls.IsEnabled=true;progress.Visibility=Visibility.Collapsed;UpdateSelection();}}
 void Refresh(){
   if(busy)return;RenderRows(new Item[0]);releaseRoot=null;string y=selectedYear;sourceLabel.Text="Источник Revit "+y+": —";
   try{releaseRoot=SourceRoot(y);sourceLabel.Text="Источник Revit "+y+": "+releaseRoot;string r=releaseRoot;Work(()=>{var found=Scan(r,y);Dispatcher.Invoke(new Action(()=>RenderRows(found)));});}catch(Exception ex){message.Text=ex.Message;}
 }
 static void CheckInstallVersion(int p,string y,Version proposed){
   string current=InstalledVersion(p,y);Version v;
   Need(current=="—"||(Version.TryParse(current,out v)&&v<=proposed),"Нельзя установить поверх более новой или неполной версии. Обратитесь к администратору.");
 }
 static void RequireWorkerForCurrentPackage(string dir,int p,string y,Version v){
   if(y=="2024"&&((p==0&&v>=new Version(4,5,12))||(p==2&&v>=new Version(0,7,1))))
     Need(WorkerFiles(dir,p,y).Length==8,"Требуется утверждённый комплект MetadataWorker для Revit 2024.");
 }
 static void InstallOne(Item item){
   RevitClosed();Need(item.Checksum!=null&&item.Product>=0&&item.Product<3&&Years.Contains(item.Year),"Пакет не допущен к установке");
   SafePath(item.Zip);Need(ExpectedHash(item.Zip)==item.Checksum,"Контрольная сумма изменилась. Выберите пакет заново.");
   string tmp=Path.Combine(testRoot??State,"stage",Guid.NewGuid().ToString("N"));SafePath(tmp);Directory.CreateDirectory(tmp);
   try{
     string zip=Path.Combine(tmp,"package.zip"),dir=Path.Combine(tmp,"data");
     using(var input=new FileStream(item.Zip,FileMode.Open,FileAccess.Read,FileShare.Read))
     using(var output=new FileStream(zip,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
       Need(input.Length>0&&input.Length<=100L*1024*1024,"Недопустимый размер ZIP");input.CopyTo(output);output.Flush(true);
     }
     Need(Hash(zip)==item.Checksum,"SHA256 ZIP не совпадает");
     int p=item.Product;string y=item.Year;
     Directory.CreateDirectory(dir);ExtractChecked(zip,dir,product:p,revitYear:y);CheckPackage(dir,p,y,item.Version.ToString());RequireWorkerForCurrentPackage(dir,p,y,item.Version);
     var changes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
     foreach(string rel in ManagedFiles[p]){
       if(p==0&&LegacyToolsConfigs.Contains(rel,StringComparer.OrdinalIgnoreCase)&&(!LegacyToolsPackage(dir)||File.Exists(Path.Combine(AddinRoot(y),rel))))continue;
       changes.Add(rel,Path.Combine(dir,rel));
     }
     if(p==0){string pdb=@"VKiPT_Utilities\VKiPT.Utilities.Core.pdb";changes[pdb]=File.Exists(Path.Combine(dir,pdb))?Path.Combine(dir,pdb):null;changes[@"VKiPT_Utilities\revit_version.txt"]=Path.Combine(dir,"revit_version.txt");}
     var worker=WorkerFiles(dir,p,y);
     foreach(string rel in WorkerTargets(p,y))changes[rel]=worker.Contains(rel,StringComparer.OrdinalIgnoreCase)?Path.Combine(dir,rel):null;
     var hashes=changes.ToDictionary(x=>x.Key,x=>x.Value==null?null:Hash(x.Value),StringComparer.OrdinalIgnoreCase);
     ApplyManaged(p,y,changes,()=>{
       CheckInstallVersion(p,y,item.Version);
       Need(WorkerFiles(AddinRoot(y),p,y).Length==0||worker.Length>0,"Нельзя удалить MetadataWorker обычной установкой. Обратитесь к администратору.");
       foreach(var pair in changes)if(pair.Value!=null)Need(Hash(pair.Value)==hashes[pair.Key],"Проверенный файл изменился");
     },()=>{
       foreach(var pair in hashes){string f=Path.Combine(AddinRoot(y),pair.Key);SafePath(f);Need(pair.Value==null?!File.Exists(f):File.Exists(f)&&Hash(f)==pair.Value,"Установленные файлы отличаются от проверенного пакета");}
     });
   }finally{Directory.Delete(tmp,true);}
 }
 void OpenLocalZip(){
   if(busy)return;
   var d=new Microsoft.Win32.OpenFileDialog{Filter="Установочный ZIP|*.zip",CheckFileExists=true};
   if(d.ShowDialog()!=true)return;
   string zip=Path.GetFullPath(d.FileName),y=selectedYear;SafePath(zip);
   Item item=null;
   for(int p=0;p<3;p++){
     var m=Regex.Match(Path.GetFileName(zip),"^"+Regex.Escape(ZipPrefixes[p])+@"_v(\d+\.\d+\.\d+)_Revit"+y+@"\.zip$",RegexOptions.IgnoreCase);
     Version v;if(m.Success&&Version.TryParse(m.Groups[1].Value,out v)){
       CheckInstallVersion(p,y,v);ConflictCheck(p,y);
       item=new Item{Product=p,Name=Names[p],Year=y,Zip=zip,Checksum=ExpectedHash(zip),Version=v,Available=v.ToString(),Installed=InstalledVersion(p,y),Status="Локальный ZIP",Selected=true};break;
     }
   }
   Need(item!=null,"Имя ZIP не соответствует продукту или выбранному году Revit.");
   releaseRoot=null;sourceLabel.Text="Локальный пакет: "+zip;RenderRows(new[]{item});
 }
 void RollbackPick(int p,string y){
   RevitClosed();string back=BackupRoot(p,y);SafePath(back);Need(Directory.Exists(back),"Нет резервных копий");
   var d=new Microsoft.Win32.OpenFileDialog{InitialDirectory=back,Filter="Резервная копия|snapshot.txt",FileName="snapshot.txt",CheckFileExists=true};
   if(d.ShowDialog()!=true)return;
   string dir=Path.GetDirectoryName(Path.GetFullPath(d.FileName));
   Need(Path.GetFileName(d.FileName)=="snapshot.txt"&&SameOrChild(dir,back)&&String.Equals(Path.GetDirectoryName(dir),back,StringComparison.OrdinalIgnoreCase),"Выберите копию выбранного продукта и года");
   if(MessageBox.Show(this,"Восстановить "+Names[p]+" / Revit "+y+"?\nТекущая установка будет сохранена.","Подтверждение",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
   Work(()=>{ApplyManaged(p,y,ReadSnapshot(p,y,dir));Dispatcher.Invoke(new Action(()=>{RenderRows(new Item[0]);message.Text="Восстановление завершено. Обновите список.";}));});
 }
 void InstallSelected(){
   Need(rows.Count>0,"Обновите список");
   var items=rows.Where(x=>x.Selected).ToArray();Need(items.Length>0&&items.All(x=>x.Checksum!=null),"Выберите доступные пакеты");
   RevitClosed();if(MessageBox.Show(this,"Установить выбранные плагины в Revit "+items[0].Year+"?\n"+string.Join("\n",items.Select(x=>x.Name+" "+x.Available+" — "+x.Zip)),"Подтверждение",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
   string r=releaseRoot,y=items[0].Year;
   Work(()=>{foreach(var x in items){Log("Установка: "+x.Name);InstallOne(x);}if(r!=null){var result=Scan(r,y);Dispatcher.Invoke(new Action(()=>RenderRows(result)));}else Dispatcher.Invoke(new Action(()=>RenderRows(new Item[0])));});
 }
 static void MakeFixture(string dir,string name){
   var id=new AssemblyName(name){Version=new Version(0,2,0,0)};
   var asm=AppDomain.CurrentDomain.DefineDynamicAssembly(id,System.Reflection.Emit.AssemblyBuilderAccess.Save,dir);
   asm.DefineDynamicModule(name,name+".dll");asm.Save(name+".dll");
 }
 static int SelfTest(){
   string root=Path.Combine(Path.GetTempPath(),"WFAS_Installer_"+Guid.NewGuid().ToString("N"));testRoot=root;
   try{
     Directory.CreateDirectory(root);string release=Path.Combine(root,"All_Release");Directory.CreateDirectory(release);Directory.CreateDirectory(Path.Combine(release,"All_Release"));Need(DefaultSource(release)==Path.GetFullPath(release),"Nested release root");Need(DefaultSource(root)==release,"Adjacent release root");
     string r25=Path.Combine(root,"Revit2025"),r26=Path.Combine(root,"Revit2026");Directory.CreateDirectory(r25);Directory.CreateDirectory(r26);
     File.WriteAllText(Path.Combine(root,"release_path_2026.txt"),"Revit2026");
     var overrides=new Dictionary<string,string>{{"2025",r25}};
     string settings=SourceSettingsPath();SaveSources(settings,overrides);var restored=ReadSources(settings);
     Need(ResolveSource(root,"2025",restored)==r25,"Year override");Need(ResolveSource(root,"2026",restored)==r26,"Year administrator default");
     Need(ResolveSource(root,"2024",restored)==release,"Common default");SaveSources(settings,new Dictionary<string,string>());Need(ReadSources(settings).Count==0,"Reset persisted");
     string src=Path.Combine(root,"payload");Directory.CreateDirectory(Path.Combine(src,"PBCord"));
     MakeFixture(Path.Combine(src,"PBCord"),"PBCord");MakeFixture(Path.Combine(src,"PBCord"),"PBCord.Loader");
     File.WriteAllText(Path.Combine(src,"PBCord.addin"),@"<RevitAddIns><AddIn Type=""Application""><Assembly>PBCord\PBCord.Loader.dll</Assembly><AddInId>9e82b65a-57a7-4dc3-8f2b-ff2e84e80b24</AddInId><FullClassName>PBCord.Loader.App</FullClassName></AddIn></RevitAddIns>");
     File.WriteAllLines(Path.Combine(src,"SHA256SUMS.txt"),ManagedFiles[2].Select(x=>Hash(Path.Combine(src,x))+"|"+x),Encoding.ASCII);
     string zip=Path.Combine(release,"PBCord_v0.2.0_Revit2024.zip");System.IO.Compression.ZipFile.CreateFromDirectory(src,zip);
     File.WriteAllText(Path.Combine(release,"SHA256.txt"),Hash(zip)+"  "+Path.GetFileName(zip));
     var items=Scan(release,"2024");Need(items.Count==3&&items[2].Selected,"Discovery");Need(Scan(release,"2025")[2].Checksum==null,"Wrong year");
     InstallOne(items[2]);Need(InstalledVersion(2,"2024")=="0.2.0","Install");
     var backup=Directory.GetDirectories(BackupRoot(2,"2024")).Single();ApplyManaged(2,"2024",ReadSnapshot(2,"2024",backup));Need(InstalledVersion(2,"2024")=="—","Rollback");
     File.WriteAllText(Path.Combine(release,"SHA256.txt"),new string('0',64)+"  "+Path.GetFileName(zip));
     bool rejected=false;try{InstallOne(Scan(release,"2024")[2]);}catch(InvalidOperationException){rejected=true;}Need(rejected&&InstalledVersion(2,"2024")=="—","Corrupt package");
     // Current 2024 candidates require the exact Worker closure, not just a ZIP hash.
     bool workerRejected=false;try{RequireWorkerForCurrentPackage(src,2,"2024",new Version(0,7,1));}catch(InvalidOperationException){workerRejected=true;}Need(workerRejected,"Missing Worker");
     string hot=HotRoot(2,"2024");File.WriteAllText(Path.Combine(hot,"pending.txt"),"fixture");
     bool queueRejected=false;try{ApplyManaged(2,"2024",new Dictionary<string,string>());}catch(InvalidOperationException){queueRejected=true;}Need(queueRejected,"Pending queue blocked");File.Delete(Path.Combine(hot,"pending.txt"));
     var ui=new Installer();ui.RenderRows(items);Need(ui.cards.Children.Count==3&&ui.Icon!=null,"UI construction or app icon");ui.Close();
     return 0;
   }catch(Exception ex){try{File.AppendAllText(Path.Combine(AppHome,"BUILD_REPORT.txt"),ex.ToString()+Environment.NewLine);}catch{}return 1;}finally{testRoot=null;try{Directory.Delete(root,true);}catch{}}
 }
}
