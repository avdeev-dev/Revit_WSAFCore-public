using System;
using System.Threading;
using System.Threading.Tasks;
using WFAS.Runtime;
static void Check(bool value) { if(!value) throw new Exception("Runtime assertion failed"); }
int signals=0;
using var q=new RequestQueue<int>(()=>{signals++;return true;});
var a=q.Enqueue((c,t)=>c+1);
var b=q.Enqueue((c,t)=>c+2);
Check(signals==1 && q.IsBusy);
Check(q.DrainOne(10) && await a==11 && signals==2);
Check(q.DrainOne(20) && await b==22 && !q.IsBusy);
using var cts=new CancellationTokenSource();
var canceled=q.Enqueue<int>((c,t)=>throw new Exception("Must not run"),cts.Token);
cts.Cancel(); q.DrainOne(0); Check(canceled.IsCanceled);
var failed=q.Enqueue<int>((c,t)=>throw new ArgumentException());
q.DrainOne(0); Check(failed.IsFaulted); _=failed.Exception;
using var refused=new RequestQueue<int>(()=>false);
var rejected=refused.Enqueue((c,t)=>c); Check(rejected.IsFaulted); _=rejected.Exception;
var pending=q.Enqueue((c,t)=>c); q.Dispose(); Check(pending.IsFaulted); _=pending.Exception;


using var deferred=new RequestQueue<int>(()=>true);
var first=deferred.Enqueue((c,t)=>c);
var second=deferred.Enqueue((c,t)=>c);
deferred.RejectScheduled(new InvalidOperationException("Deferred signal refused"));
Check(first.IsFaulted && second.IsFaulted && !deferred.IsBusy); _=first.Exception; _=second.Exception;
var retry=deferred.Enqueue((c,t)=>c+1); Check(deferred.DrainOne(4)&&await retry==5);

var gate=new OperationGate();
var lease=gate.TryEnter(); Check(lease!=null&&gate.IsBusy&&gate.TryEnter()==null);
lease.Dispose(); Check(!gate.IsBusy);
using var nextLease=gate.TryEnter(); lease.Dispose(); Check(gate.IsBusy&&nextLease!=null);

static void Throws<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new Exception("Expected " + typeof(T).Name);
}

var order = new System.Collections.Generic.List<int>();
int cleanupErrors = 0;
var cleanup = new DialogCleanup(ex => { cleanupErrors++; throw new Exception("Reporter failed"); });
cleanup.Add(() => order.Add(1));
cleanup.Add(() => { order.Add(2); throw new InvalidOperationException(); });
cleanup.Add(() => { order.Add(3); cleanup.Dispose(); });
Throws<ArgumentNullException>(() => cleanup.Add(null));
cleanup.Dispose();
cleanup.Dispose();
Check(order.Count == 3 && order[0] == 3 && order[1] == 2 && order[2] == 1 && cleanupErrors == 1);
Throws<ObjectDisposedException>(() => cleanup.Add(() => {}));

int calls = 0;
using var memo = new DialogMemo<string, int>(StringComparer.OrdinalIgnoreCase);
Check(memo.Get("a", () => ++calls) == 1);
Check(memo.Get("A", () => ++calls) == 1);
Check(calls == 1 && memo.Hits == 1 && memo.Misses == 1);
memo.Clear();
Check(memo.Get("a", () => ++calls) == 2);
Throws<InvalidOperationException>(() => memo.Get("failed", () => throw new InvalidOperationException()));
Check(memo.Get("failed", () => 42) == 42);
Check(memo.Hits == 1 && memo.Misses == 4 && memo.ElapsedMs >= 0);
Throws<ArgumentNullException>(() => memo.Get("a", null));
memo.Dispose();
memo.Dispose();
Throws<ObjectDisposedException>(() => memo.Get("a", () => 0));
Throws<ObjectDisposedException>(() => memo.Clear());
using var closingMemo = new DialogMemo<int, int>();
Throws<ObjectDisposedException>(() => closingMemo.Get(1, () => { closingMemo.Dispose(); return 2; }));

var cadence = new ProgressCadence();
cadence.Reset(1000);
Check(!cadence.ShouldPublish(1099));
Check(cadence.ShouldPublish(1100));
Check(!cadence.ShouldPublish(1100));
Check(!cadence.ShouldPublish(1199));
Check(cadence.ShouldPublish(1200));
Throws<ArgumentOutOfRangeException>(() => cadence.ShouldPublish(1199));
Throws<ArgumentOutOfRangeException>(() => cadence.Reset(-1));
Throws<ArgumentOutOfRangeException>(() => new ProgressCadence(0));
cadence.Reset(0);
Check(cadence.ShouldPublish(long.MaxValue));
Check(!cadence.ShouldPublish(long.MaxValue));
var document = new Autodesk.Revit.DB.Document();
var original = new Autodesk.Revit.DB.View { Document = document, Id = 1 };
var ui = new Autodesk.Revit.UI.UIDocument { Document = document, ActiveView = original };
var app = new Autodesk.Revit.UI.UIApplication { ActiveUIDocument = ui };
Check(WFAS.Revit.CheckContext.IsCurrent(app, document, original));
Check(WFAS.Revit.CheckContext.CanWrite(document));
Check(!WFAS.Revit.CheckContext.IsCurrent(null, document, original));
ui.ActiveView = new Autodesk.Revit.DB.View { Document = document, Id = 2 };
Check(!WFAS.Revit.CheckContext.IsCurrent(app, document, original));
ui.ActiveView = original;
ui.Document = new Autodesk.Revit.DB.Document();
Check(!WFAS.Revit.CheckContext.IsCurrent(app, document, original));
ui.Document = document;
original.IsTemplate = true;
Check(!WFAS.Revit.CheckContext.IsCurrent(app, document, original));
original.IsTemplate = false;
original.IsValidObject = false;
Check(!WFAS.Revit.CheckContext.IsCurrent(app, document, original));
original.IsValidObject = true;
document.IsReadOnly = true;
Check(!WFAS.Revit.CheckContext.CanWrite(document));
document.IsReadOnly = false;
document.IsModifiable = true;
Check(!WFAS.Revit.CheckContext.CanWrite(document));
document.IsModifiable = false;
document.IsValidObject = false;
Check(!WFAS.Revit.CheckContext.CanWrite(document) && !WFAS.Revit.CheckContext.IsCurrent(app, document, original));
Console.WriteLine("Runtime smoke tests passed");
