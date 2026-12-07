using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Autodesk.Revit.UI;
using Autodesk.Revit.DB;
using Autodesk.Revit.Attributes;

namespace WFAS.DockingProbe
{
    // Deliberately independent of WFAS product DLLs, updater and exception hooks.
    public sealed class ProbeApp : IExternalApplication
    {
        internal static readonly DockablePaneId Id = new DockablePaneId(
            new Guid("DCC3AA0B-A682-46D4-9A2D-03532A51FB53"));
        ProbePage page;
        public Result OnStartup(UIControlledApplication app)
        {
            try
            {
                ProbeLog.Write("startup; Revit " + app.ControlledApplication.VersionNumber +
                    "; build " + app.ControlledApplication.VersionBuild);
                page = new ProbePage();
                app.RegisterDockablePane(Id, "WFAS Docking Probe", page);
                var ribbon = app.CreateRibbonPanel("WFAS Docking Probe");
                var dll = typeof(ProbeApp).Assembly.Location;
                ribbon.AddItem(new PushButtonData("WFAS_DockingProbe_Show", "Панель\nProbe", dll, typeof(ShowProbe).FullName));
                ribbon.AddItem(new PushButtonData("WFAS_DockingProbe_Status", "Статус\nProbe", dll, typeof(StatusProbe).FullName));
                return Result.Succeeded;
            }
            catch(Exception ex)
            {
                ProbeLog.Write("startup failure: " + ex.GetType().FullName + ": " + ex.Message);
                return Result.Failed;
            }
        }
        public Result OnShutdown(UIControlledApplication app)
        {
            ProbeLog.Write("shutdown");
            return Result.Succeeded;
        }
    }

    internal static class ProbeLog
    {
        internal static void Write(string line)
        {
            // Fixed local diagnostic path; no model names, user names or settings.
            try
            {
                var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WFAS", "DockingProbe");
                Directory.CreateDirectory(root);
                var file = Path.Combine(root, "probe.log");
                if(File.Exists(file) && new FileInfo(file).Length >= 128 * 1024) return;
                File.AppendAllText(file, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + line + Environment.NewLine);
            }
            catch(IOException) {}
            catch(UnauthorizedAccessException) {}
        }
    }

    public sealed class ProbePage : Page, IDockablePaneProvider
    {
        int count;
        public ProbePage()
        {
            var grid = new StackPanel { Margin = new Thickness(12) };
            var title = new TextBlock { Text = "WFAS Docking Probe — 2024", TextWrapping = TextWrapping.Wrap, FontSize = 16 };
            var label = new TextBlock { Text = "Нажатий: 0", Margin = new Thickness(0, 12, 0, 12) };
            var button = new Button { Content = "Проверить кнопку", Padding = new Thickness(8) };
            button.Click += (s,e) => { label.Text = "Нажатий: " + (++count); ProbeLog.Write("click count=" + count); };
            grid.Children.Add(title);
            grid.Children.Add(label);
            grid.Children.Add(button);
            Content = grid;
            Loaded += (s,e) => ProbeLog.Write("page loaded");
            Unloaded += (s,e) => ProbeLog.Write("page unloaded");
            IsVisibleChanged += (s,e) => ProbeLog.Write("page visible=" + IsVisible);
        }
        public void SetupDockablePane(DockablePaneProviderData data)
        {
            data.FrameworkElement = this;
            data.InitialState = new DockablePaneState { DockPosition = DockPosition.Right };
            data.VisibleByDefault = false;
            ProbeLog.Write("SetupDockablePane");
        }
    }

    [Transaction(TransactionMode.ReadOnly)]
    public sealed class ShowProbe : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            try
            {
                var state = StatusProbe.GetState(data.Application);
                ProbeLog.Write("show before: " + state);
                if (!DockablePane.PaneExists(ProbeApp.Id))
                {
                    TaskDialog.Show("WFAS Docking Probe", state);
                    return Result.Cancelled;
                }
                data.Application.GetDockablePane(ProbeApp.Id).Show();
                ProbeLog.Write("show after: " + StatusProbe.GetState(data.Application));
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                ProbeLog.Write("show error: " + ex.GetType().FullName + ": " + ex.Message);
                message = ex.Message;
                return Result.Failed;
            }
        }
    }

    [Transaction(TransactionMode.ReadOnly)]
    public sealed class StatusProbe : IExternalCommand
    {
        internal static string GetState(UIApplication app)
        {
            bool registered = DockablePane.PaneIsRegistered(ProbeApp.Id);
            bool exists = registered && DockablePane.PaneExists(ProbeApp.Id);
            return "registered=" + registered + "; exists=" + exists +
                "; documentOpen=" + (app.ActiveUIDocument != null) +
                (exists ? "; shown=" + app.GetDockablePane(ProbeApp.Id).IsShown() : "");
        }
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            try
            {
                var state = GetState(data.Application);
                ProbeLog.Write("status: " + state);
                TaskDialog.Show("WFAS Docking Probe", state);
                return Result.Succeeded;
            }
            catch(Exception ex)
            {
                ProbeLog.Write("status error: " + ex.GetType().FullName + ": " + ex.Message);
                message=ex.Message;
                return Result.Failed;
            }
        }
    }
}
