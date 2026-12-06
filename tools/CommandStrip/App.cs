using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using System.Windows.Interop;

namespace WFAS.CommandStrip
{
    internal enum StripDensity { Standard, Compact, Minimal }

    internal static class Local
    {
        internal static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WFAS_CommandStrip");
        internal static void Log(string text)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                var path = Path.Combine(Folder,"command-strip-0.3.1.log");
                if (File.Exists(path) && new FileInfo(path).Length > 1024 * 1024)
                    File.Delete(path);
                File.AppendAllText(path, DateTime.Now.ToString("O") + " | " + text + Environment.NewLine);
            }
            catch { }
        }
        internal static StripDensity LoadDensity()
        {
            try
            {
                var value=File.ReadAllText(Path.Combine(Folder,"density.txt")).Trim();
                if(value=="Standard") return StripDensity.Standard;
                if(value=="Minimal") return StripDensity.Minimal;
            }
            catch { }
            return StripDensity.Compact;
        }
        internal static void SaveDensity(StripDensity density)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(Path.Combine(Folder,"density.txt"),density.ToString());
            }
            catch(Exception ex) { Log("Density settings: "+ex.GetType().Name); }
        }
        internal static bool LoadTop()
        {
            try { return File.ReadAllText(Path.Combine(Folder,"position.txt")).Trim() == "top"; }
            catch { return false; }
        }
        internal static void SaveTop(bool top)
        {
            try { Directory.CreateDirectory(Folder); File.WriteAllText(Path.Combine(Folder,"position.txt"),top?"top":"bottom"); }
            catch (Exception ex) { Log("Settings: " + ex.GetType().Name); }
        }
    }

    public sealed class App : IExternalApplication
    {
        private static StripWindow window;
        private static EmbeddedStrip embedded;
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private long next;
        private bool failed;
        public Result OnStartup(UIControlledApplication app)
        {
            try
            {
                var panel = app.CreateRibbonPanel("WFAS Command Strip");
                panel.AddItem(new PushButtonData("WFASCommandStripShow","Командная\nстрока",typeof(App).Assembly.Location,typeof(ToggleStrip).FullName));
                panel.AddItem(new PushButtonData("WFASCommandStripInspect","Диагностика\nUI",typeof(App).Assembly.Location,typeof(InspectUi).FullName));
                panel.AddItem(new PushButtonData("WFASCommandStripEmbedded","Встроенная\nлента (тест)",typeof(App).Assembly.Location,typeof(ToggleEmbedded).FullName));
                app.Idling += Idle;
                Local.Log("START 0.3.1 Revit=" + app.ControlledApplication.VersionNumber + " " + app.ControlledApplication.VersionBuild);
                return Result.Succeeded;
            }
            catch (Exception ex) { Local.Log("Startup: "+ex); return Result.Failed; }
        }
        public Result OnShutdown(UIControlledApplication app)
        {
            app.Idling -= Idle;
            StopEmbedded();
            try { window?.Close(); } catch (Exception ex) { Local.Log("Shutdown: "+ex); }
            window = null;
            Local.Log("END");
            return Result.Succeeded;
        }
        internal static Result Toggle(UIApplication ui)
        {
            try
            {
                StopEmbedded();
                if (window != null)
                {
                    window.Close();
                    return Result.Succeeded;
                }
                if (ui.ActiveUIDocument == null)
                {
                    TaskDialog.Show("WFAS Command Strip","Откройте проект для проверки интерфейса.");
                    return Result.Cancelled;
                }
                var w = new StripWindow(ui.MainWindowHandle, UIThemeManager.CurrentTheme == UITheme.Dark);
                new WindowInteropHelper(w).Owner = ui.MainWindowHandle;
                w.Closed += (s,e) => { if (ReferenceEquals(window,w)) window=null; Local.Log("Window closed"); };
                window=w;
                Update(ui);
                Local.Log("Window requested");
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                Local.Log("Toggle: "+ex);
                try { window?.Close(); } catch { }
                window=null;
                TaskDialog.Show("WFAS Command Strip","Не удалось открыть прототип. См. журнал.");
                return Result.Cancelled;
            }
        }
        private static void StopEmbedded()
        {
            var old=embedded;embedded=null;old?.Dispose();
        }
        internal static Result ToggleNative(UIApplication ui)
        {
            if(embedded!=null){StopEmbedded();return Result.Succeeded;}
            try
            {
                window?.Close();
                embedded=EmbeddedStrip.Attach(ui);
                return Result.Succeeded;
            }
            catch(Exception ex)
            {
                StopEmbedded();
                Local.Log("EMBED rejected: "+ex);
                TaskDialog.Show("WFAS Command Strip","Встраивание не выполнено. "+ex.Message+" Можно открыть обычную командную строку.");
                return Result.Cancelled;
            }
        }
        private void Idle(object sender, IdlingEventArgs e)
        {
            if ((window == null && embedded == null) || !(sender is UIApplication ui) || clock.ElapsedMilliseconds < next) return;
            next=clock.ElapsedMilliseconds+250;
            if(embedded!=null)
            {
                try {if(!embedded.Check(ui))StopEmbedded();}
                catch(Exception ex){Local.Log("EMBED check failed: "+ex);StopEmbedded();}
                return;
            }
            try { Update(ui); failed=false; }
            catch (Exception ex)
            {
                if (!failed) Local.Log("Position: "+ex);
                failed=true;
                window?.Suspend();
            }
        }
        private static void Update(UIApplication ui)
        {
            if (window == null) return;
            if (ui.ActiveUIDocument == null || Native.IsIconic(ui.MainWindowHandle))
            { window.Suspend(); return; }
            var uidoc = ui.ActiveUIDocument;
            var viewId = uidoc.ActiveView?.Id;
            var views = uidoc.GetOpenUIViews();
            try
            {
                var matches = views.Where(v => v.ViewId == viewId).ToArray();
                if (matches.Length != 1) { window.Suspend(); return; }
                using (var drawing = ui.DrawingAreaExtents)
                using (var view = matches[0].GetWindowRectangle())
                {
                    if (!Native.GetWindowRect(ui.MainWindowHandle,out var main))
                    { window.Suspend(); return; }
                    int left = Math.Max(main.Left,Math.Max(drawing.Left,view.Left));
                    int right = Math.Min(main.Right,Math.Min(drawing.Right,view.Right));
                    int top = Math.Max(main.Top,Math.Max(drawing.Top,view.Top));
                    int bottom = Math.Min(main.Bottom,Math.Min(drawing.Bottom,view.Bottom));
                    window.Place(left,top,right,bottom);
                }
            }
            finally
            {
                foreach (var view in views) view.Dispose();
            }
        }
    }
    [Transaction(TransactionMode.Manual)]
    public sealed class ToggleEmbedded : IExternalCommand
    {
        public Result Execute(ExternalCommandData data,ref string message,ElementSet elements)=>App.ToggleNative(data.Application);
    }
    [Transaction(TransactionMode.Manual)]
    public sealed class ToggleStrip : IExternalCommand
    {
        public Result Execute(ExternalCommandData data,ref string message,ElementSet elements) => App.Toggle(data.Application);
    }
}