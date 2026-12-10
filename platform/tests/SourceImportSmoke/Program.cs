using System;
using WFAS.Runtime;
using WFAS.Mvvm;
using WFAS.HotUpdate;
using WFAS.Diagnostics;
using WFAS.Geometry;
using WFAS.Settings;
using WFAS.ToolsRegistry;
using var queue=new RequestQueue<int>(()=>true);
var task=queue.Enqueue((value,token)=>value+1);
queue.DrainOne(41);
if(await task!=42)throw new Exception("Source import queue failed");
var count=0;
new RelayCommand(()=>count++).Execute(null);
if(count!=1||new ProgressSnapshot("test",1,2).Fraction!=0.5)throw new Exception("Source import failed");
Console.WriteLine("Source import smoke passed");

var product="WFAS-Diagnostics-Test-"+Guid.NewGuid().ToString("N");
var dir=RunDiagnostics.DirectoryFor(product);
try {
    string report;
    using(var run=new RunDiagnostics(product,"test")) {
        report=run.ReportPath;
        run.Metric("count",42);
        run.Metric("private/path",1);
        run.Finish("committed");
        run.Metric("ignored",1);
    }
    var lines=System.IO.File.ReadAllLines(report);
    if(lines.Length!=4||!lines[1].EndsWith("\tmetric\tcount\t42")||!lines[2].Contains("\tinvalid_code\t")||!lines[3].Contains("\tfinish\tcommitted\t"))throw new Exception("Diagnostics lifecycle failed");
    using(var run=new RunDiagnostics(product,"test")) { report=run.ReportPath; }
    if(!System.IO.File.ReadAllText(report).Contains("\tfinish\tincomplete\t"))throw new Exception("Incomplete diagnostic missing");
} finally { if(System.IO.Directory.Exists(dir))System.IO.Directory.Delete(System.IO.Path.GetDirectoryName(dir),true); }

var ru=System.Globalization.CultureInfo.GetCultureInfo("ru-RU");
if(!NumericValidation.TryParse("1,5",0,2,ru,out var parsed)||parsed!=1.5m||NumericValidation.TryParse("3",0,2,ru,out _)||NumericValidation.TryParse("abc",0,2,ru,out _))throw new Exception("Numeric validation failed");
var vm=new SmokeViewModel();int changes=0;vm.PropertyChanged+=(s,e)=>{if(e.PropertyName=="Value")changes++;};vm.Value=1;vm.Value=1;if(changes!=1)throw new Exception("Observable change failed");
bool enabled=false;int executions=0;var cmd=new RelayCommand(()=>executions++,()=>enabled);cmd.Execute(null);enabled=true;cmd.Execute(null);if(executions!=1)throw new Exception("Command guard failed");
decimal applied=1;
var numeric=new NumericInput(1,0,2,ru,v=>applied=v);
numeric.Text="bad";if(numeric.IsValid||applied!=1)throw new Exception("Invalid input overwritten");
numeric.Text="1,5";if(!numeric.IsValid||applied!=1.5m)throw new Exception("Numeric binding state failed");
var settingsDir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"wfas-settings-"+Guid.NewGuid().ToString("N"));
try {
    var settingsPath=System.IO.Path.Combine(settingsDir,"test.ini");
    var store=AtomicSettings.ForExistingPath(settingsPath);
    bool Valid(string s)=>s!=null&&s.StartsWith("valid:");
    if(store.ReadValidated(Valid)!=null)throw new Exception("Missing settings");
    store.Write("valid:1",Valid);
    store.Write("valid:2",Valid);
    if(store.ReadBackup()!="valid:1")throw new Exception("Backup rotation");
    System.IO.File.WriteAllText(settingsPath,"corrupt");
    if(store.ReadValidated(Valid)!="valid:1")throw new Exception("Backup recovery");
    store.Write("valid:3",Valid);
    if(store.ReadBackup()!="valid:1"||store.Read()!="valid:3")throw new Exception("Recovery overwrote backup");
    bool rejected=false;
    try{store.Write("bad",Valid);}catch(System.IO.InvalidDataException){rejected=true;}
    if(!rejected||store.Read()!="valid:3")throw new Exception("Invalid write");
    using(var held=new System.IO.FileStream(settingsPath+".lock",System.IO.FileMode.OpenOrCreate,System.IO.FileAccess.ReadWrite,System.IO.FileShare.None)){
        bool busy=false;
        try{store.Write("valid:4",Valid);}catch(System.IO.IOException){busy=true;}
        if(!busy||store.Read()!="valid:3")throw new Exception("Writer exclusion failed");
    }
    for(int i=0;i<5;i++){
        System.IO.File.WriteAllText(settingsPath,"corrupt");
        store.Write("valid:5",Valid);
    }
    if(System.IO.Directory.GetFiles(settingsDir,"test.ini.corrupt.*").Length>3)throw new Exception("Corrupt retention failed");
    var other=AtomicSettings.ForExistingPath(settingsPath);
    var snapshot=other.ReadValidated(Valid);
    store.WriteIfUnchanged("valid:6",Valid,snapshot);
    bool conflict=false;
    try{other.WriteIfUnchanged("valid:7",Valid,snapshot);}catch(System.IO.IOException){conflict=true;}
    if(!conflict||store.Read()!="valid:6"||store.ReadBackup()!="valid:5")throw new Exception("Stale settings overwritten");
    other.WriteIfUnchanged("valid:8",Valid,other.ReadValidated(Valid));
    if(store.Read()!="valid:8")throw new Exception("Refreshed snapshot rejected");
} finally {if(System.IO.Directory.Exists(settingsDir))System.IO.Directory.Delete(settingsDir,true);}
var choice=new SelectableChoice<int>(17,"Модель А");
int selectedChanges=0;
choice.PropertyChanged+=(s,e)=>{if(e.PropertyName=="Selected")selectedChanges++;};
choice.Selected=true;choice.Selected=true;
if(choice.Key!=17||!choice.Selected||selectedChanges!=1||!choice.Matches("  модель ")||choice.Matches("zzz"))throw new Exception("Selectable choice failed");
if(!new SelectableChoice<int>(0,null).Matches(null))throw new Exception("Empty choice query failed");
using(var memo=new DialogMemo<int,int>()){
    if(memo.Get(1,()=>42)!=42||memo.Get(1,()=>0)!=42||memo.Hits!=1)throw new Exception("Runtime source import memo failed");
}
var cadence=new ProgressCadence(10);
if(cadence.ShouldPublish(9)||!cadence.ShouldPublish(10))throw new Exception("Runtime source import cadence failed");
int cleaned=0;
using(var cleanup=new DialogCleanup()){cleanup.Add(()=>cleaned++);}
if(cleaned!=1)throw new Exception("Runtime source import cleanup failed");
Console.WriteLine("Extended source import smoke passed");

var registry = new ToolRegistry(new[]
{
    new ToolDefinition("stable", ToolKind.Stable),
    new ToolDefinition("experimental", ToolKind.Experimental),
    new ToolDefinition("service", ToolKind.Service),
    new ToolDefinition("retired", ToolKind.Retired)
});
if (!registry.IsVisible("stable", ToolMode.Work) || registry.IsVisible("stable", ToolMode.Test)) throw new Exception("Stable visibility failed");
if (!registry.CanExecute("stable", ToolMode.Work) || !registry.CanExecute("stable", ToolMode.Test)) throw new Exception("Stable execution failed");
if (registry.IsVisible("experimental", ToolMode.Work) || !registry.IsVisible("experimental", ToolMode.Test)) throw new Exception("Experimental visibility failed");
if (registry.CanExecute("experimental", ToolMode.Test) || !registry.CanExecute("experimental", ToolMode.Test, true)) throw new Exception("Experimental execution gate failed");
if (!registry.IsVisible("service", ToolMode.Work) || !registry.IsVisible("service", ToolMode.Test) || !registry.IsVisible("service", ToolMode.Work, true)) throw new Exception("Service visibility failed");
if (registry.IsVisible("stable", ToolMode.Work, true)) throw new Exception("User-hidden stable tool remained visible");
if (registry.IsVisible("retired", ToolMode.Work) || registry.CanExecute("retired", ToolMode.Work, true)) throw new Exception("Retired tool remained available");
if (registry.IsVisible("unknown", ToolMode.Work) || registry.CanExecute("unknown", ToolMode.Work, true)) throw new Exception("Unknown tool did not fail closed");
bool duplicateRejected = false;
try { new ToolRegistry(new[] { new ToolDefinition("same", ToolKind.Stable), new ToolDefinition("SAME", ToolKind.Service) }); }
catch (ArgumentException) { duplicateRejected = true; }
if (!duplicateRejected) throw new Exception("Duplicate ToolRegistry IDs were accepted");
Console.WriteLine("ToolsRegistry smoke passed");

sealed class SmokeViewModel:ObservableObject { int value; public int Value {get=>value;set=>Set(ref this.value,value);} }
