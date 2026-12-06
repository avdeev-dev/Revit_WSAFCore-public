using System;
using System.IO;
using System.Diagnostics;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using System.Windows.Interop;

namespace WFAS.CommandStrip
{
    internal static class Local
    {
        internal static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WFAS_CommandStrip");
        internal static void Log(string text)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                var path = Path.Combine(Folder,"command-strip.log");
                if (File.Exists(path) && new FileInfo(path).Length > 1024 * 1024)
                    File.Delete(path);
                File.AppendAllText(path, DateTime.Now.ToString("O") + " | " + text + Environment.NewLine);
            }
            catch { }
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
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private long next;
        private bool failed;
        public Result OnStartup(UIControlledApplication app)
        {
            try
            {
                var panel = app.CreateRibbonPanel("WFAS Command Strip");
                panel.AddItem(new PushButtonData("WFASCommandStripShow","Командная\nстрока",typeof(App).Assembly.Location,typeof(ToggleStrip).FullName));
                app.Idling += Idle;
                Local.Log("START 0.1.0 Revit=" + app.ControlledApplication.VersionNumber + " " + app.ControlledApplication.VersionBuild);
                return Result.Succeeded;
            }
            catch (Exception ex) { Local.Log("Startup: "+ex); return Result.Failed; }
        }
        public Result OnShutdown(UIControlledApplication app)
        {
            app.Idling -= Idle;
            try { window?.Close(); } catch (Exception ex) { Local.Log("Shutdown: "+ex); }
            window = null;
            Local.Log("END");
            return Result.Succeeded;
        }
        internal static Result Toggle(UIApplication ui)
        {
            try
            {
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
                var w = new StripWindow(ui.MainWindowHandle);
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
        private void Idle(object sender, IdlingEventArgs e)
        {
            if (window == null || !(sender is UIApplication ui) || clock.ElapsedMilliseconds < next) return;
            next=clock.ElapsedMilliseconds+250;
            try { Update(ui); failed=false; }
            catch (Exception ex)
            {
                if (!failed) Local.Log("Position: "+ex);
                failed=true;
                window.Suspend();
            }
        }
        private static void Update(UIApplication ui)
        {
            if (window == null) return;
            if (ui.ActiveUIDocument == null || Native.IsIconic(ui.MainWindowHandle))
            { window.Suspend(); return; }
            using (var rect = ui.DrawingAreaExtents)
                window.Place(rect.Left,rect.Top,rect.Right,rect.Bottom);
        }
    }
    [Transaction(TransactionMode.Manual)]
    public sealed class ToggleStrip : IExternalCommand
    {
        public Result Execute(ExternalCommandData data,ref string message,ElementSet elements) => App.Toggle(data.Application);
    }
}