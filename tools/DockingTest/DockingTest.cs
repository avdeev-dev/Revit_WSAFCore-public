using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;

namespace WFAS.DockingTest
{
    internal static class Journal
    {
        private static readonly string PathName = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "WFAS_DockingTest", "docking-0.2.0.log");
        private static readonly object Gate = new object();
        private static int sequence;
        internal static void Write(string text)
        {
            try
            {
                lock (Gate)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(PathName));
                    File.AppendAllText(PathName,
                        $"{DateTime.Now:O} | {++sequence} | T{Thread.CurrentThread.ManagedThreadId} | {text}{Environment.NewLine}");
                }
            }
            catch { }
        }
        internal static void Assemblies()
        {
            var names = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name)
                .Where(n => n.StartsWith("VKiPT", StringComparison.OrdinalIgnoreCase) ||
                            n.StartsWith("WFAS", StringComparison.OrdinalIgnoreCase) ||
                            n.StartsWith("WSAF", StringComparison.OrdinalIgnoreCase) ||
                            n.StartsWith("PBCord", StringComparison.OrdinalIgnoreCase))
                .OrderBy(n => n);
            Write("WFAS assemblies: " + string.Join(", ", names));
        }
    }

    internal sealed class TestPage : Page
    {
        internal TestPage(string name, Brush color, bool recovery)
        {
            var body = CreateBody(name, color);
            Content = body;
            Probe.Observe(this, name, recovery ? (Action<bool>)(attached =>
            {
                if (!attached && ReferenceEquals(Content, body))
                {
                    Content = null;
                    Journal.Write(name + " EXPERIMENT own content detached");
                }
                else if (attached && Content == null)
                {
                    Content = body;
                    Journal.Write(name + " EXPERIMENT own content restored");
                }
            }) : null);
        }

        internal static StackPanel CreateBody(string name, Brush color)
        {
            var button = new Button { Content = "Click 0", Padding = new Thickness(12), Margin = new Thickness(12) };
            int clicks = 0;
            button.Click += (sender, args) =>
            {
                button.Content = $"Click {++clicks}";
                Journal.Write($"{name} click={clicks}");
            };
            var stack = new StackPanel { Background = color };
            stack.Children.Add(new TextBlock
            {
                Text = "WFAS Docking Test 0.2.0\n" + name,
                Foreground = Brushes.Black, FontSize = 18, Margin = new Thickness(12),
                TextWrapping = TextWrapping.Wrap
            });
            stack.Children.Add(button);
            return stack;
        }
    }

    internal sealed class Provider : IDockablePaneProvider
    {
        private readonly string label;
        private readonly DockPosition position;
        private readonly bool visible;
        private readonly TestPage page;
        internal Provider(string label, Brush color, DockPosition position, bool visible, bool recovery = false)
        {
            this.label = label; this.position = position; this.visible = visible;
            page = new TestPage(label + " #1", color, recovery);
        }
        public void SetupDockablePane(DockablePaneProviderData data)
        {
            Journal.Write($"{label} Setup position={position} VisibleByDefault={visible}");
            data.FrameworkElement = page;
            var state = new DockablePaneState { DockPosition = position };
            if (position == DockPosition.Tabbed)
                state.TabBehind = DockablePanes.BuiltInDockablePanes.ProjectBrowser;
            if (position == DockPosition.Floating)
                using (var rect = new Autodesk.Revit.DB.Rectangle(80, 120, 420, 620))
                    state.SetFloatingRectangle(rect);
            data.InitialState = state;
            data.VisibleByDefault = visible;
        }
    }

    internal sealed class CreatorProvider : IDockablePaneProvider, IFrameworkElementCreator
    {
        private int count;
        public void SetupDockablePane(DockablePaneProviderData data)
        {
            Journal.Write("B Setup Right VisibleByDefault=False");
            data.FrameworkElement = null;
            data.FrameworkElementCreator = this;
            data.InitialState = new DockablePaneState { DockPosition = DockPosition.Right };
            data.VisibleByDefault = false;
        }
        public FrameworkElement CreateFrameworkElement()
        {
            return new TestPage("B - Creator #" + ++count, Brushes.LightBlue, false);
        }
    }

    public sealed class App : IExternalApplication
    {
        internal static readonly Dictionary<string, DockablePaneId> Ids = new Dictionary<string, DockablePaneId>
        {
            ["A"] = new DockablePaneId(new Guid("a6ab36b8-2b9f-45a1-95fa-50fc6b6f4f41")),
            ["B"] = new DockablePaneId(new Guid("b75c57eb-66d4-4595-9d79-a7b327372770")),
            ["C"] = new DockablePaneId(new Guid("e1808995-a97b-42ec-bc4b-ad6d84775231")),
            ["D"] = new DockablePaneId(new Guid("c02373d0-7496-4d01-a7bd-25d84fb608c8")),
            ["E"] = new DockablePaneId(new Guid("491d3213-1d3c-47ac-8594-c25e6091af10")),
            ["G"] = new DockablePaneId(new Guid("832ec862-d040-4bfc-a0f9-22a72374d3b5"))
        };
        internal static readonly HashSet<string> Active = new HashSet<string>();
        private readonly List<IDockablePaneProvider> providers = new List<IDockablePaneProvider>();
        private readonly Dictionary<string,string> last = new Dictionary<string,string>();
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private long next;
        private bool subscribed;
        private string mode;

        public Result OnStartup(UIControlledApplication app)
        {
            try
            {
                Journal.Write("=== SESSION START 0.2.0 Revit=" + app.ControlledApplication.VersionNumber +
                    " build=" + app.ControlledApplication.VersionBuild + " ===");
                Journal.Assemblies();
                var dll = typeof(App).Assembly.Location;
                var modePath = Path.Combine(Path.GetDirectoryName(dll), "test-mode.txt");
                mode = File.Exists(modePath) ? File.ReadAllText(modePath).Trim().ToUpperInvariant() : "ALL";
                if (mode != "ALL" && mode != "F" && !Ids.ContainsKey(mode))
                    throw new InvalidOperationException("test-mode.txt must contain ALL or A/B/C/D/E/F/G.");
                Journal.Write("Mode=" + mode);
                Probe.Start();
                app.Idling += Idle;
                app.DockableFrameVisibilityChanged += VisibilityChanged;
                app.ViewActivated += ViewChanged;
                subscribed = true;
                Register(app, "A", () => new Provider("A - cached Right", Brushes.LightGreen, DockPosition.Right, false));
                Register(app, "B", () => new CreatorProvider());
                Register(app, "C", () => new Provider("C - Tabbed hidden", Brushes.LemonChiffon, DockPosition.Tabbed, false));
                Register(app, "D", () => new Provider("D - Tabbed visible", Brushes.LightPink, DockPosition.Tabbed, true));
                Register(app, "E", () => new Provider("E - Floating", Brushes.PeachPuff, DockPosition.Floating, false));
                Register(app, "G", () => new Provider("G - detach own content", Brushes.Plum, DockPosition.Right, false, true));
                var panel = app.CreateRibbonPanel("WFAS Docking Test");
                var types = new Dictionary<string,Type> {
                    ["A"]=typeof(ShowA), ["B"]=typeof(ShowB), ["C"]=typeof(ShowC), ["D"]=typeof(ShowD),
                    ["E"]=typeof(ShowE), ["F"]=typeof(ShowF), ["G"]=typeof(ShowG) };
                foreach (var item in types)
                    if (Active.Contains(item.Key) || (item.Key == "F" && (mode == "ALL" || mode == "F")))
                        panel.AddItem(new PushButtonData("WFASDockTest" + item.Key, "Test " + item.Key, dll, item.Value.FullName));
                panel.AddItem(new PushButtonData("WFASDockTestState", "Status", dll, typeof(Status).FullName));
                Journal.Write("Startup completed");
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                Journal.Write("Startup failed: " + ex.GetType().FullName + " " + ex.Message);
                Cleanup(app);
                return Result.Failed;
            }
        }

        private void Register(UIControlledApplication app, string key, Func<IDockablePaneProvider> create)
        {
            if (mode != "ALL" && mode != key) return;
            var p = create();
            providers.Add(p);
            app.RegisterDockablePane(Ids[key], "WFAS 0.2 Test " + key, p);
            Active.Add(key);
        }

        private void VisibilityChanged(object sender, DockableFrameVisibilityChangedEventArgs e)
        {
            foreach (var key in Active)
                if (Ids[key].Guid == e.PaneId.Guid)
                    Journal.Write(key + " Revit visibility event");
        }
        private void ViewChanged(object sender, ViewActivatedEventArgs e)
        {
            Journal.Write("Revit ViewActivated");
            next = 0;
        }
        private void Idle(object sender, IdlingEventArgs e)
        {
            if (!(sender is UIApplication ui) || clock.ElapsedMilliseconds < next) return;
            next = clock.ElapsedMilliseconds + 500;
            foreach (var key in Active)
            {
                try
                {
                    var state = PaneActions.State(ui, key);
                    if (!last.TryGetValue(key, out var old) || old != state)
                    {
                        last[key] = state;
                        Journal.Write("Idling " + state);
                    }
                }
                catch (Exception ex)
                {
                    var state = key + " Idling query failed " + ex.GetType().Name;
                    if (!last.TryGetValue(key, out var old) || old != state)
                    { last[key] = state; Journal.Write(state); }
                }
            }
        }
        private void Cleanup(UIControlledApplication app)
        {
            if (subscribed)
            {
                app.Idling -= Idle;
                app.DockableFrameVisibilityChanged -= VisibilityChanged;
                app.ViewActivated -= ViewChanged;
                subscribed = false;
            }
            try { FloatingWindow.Close(); } catch (Exception ex) { Journal.Write("Close F: " + ex.GetType().Name); }
            Probe.Stop();
            providers.Clear(); Active.Clear();
        }
        public Result OnShutdown(UIControlledApplication app)
        {
            Cleanup(app);
            Journal.Write("=== SESSION END ===");
            return Result.Succeeded;
        }
    }

    internal static class PaneActions
    {
        internal static string State(UIApplication ui, string label)
        {
            var id = App.Ids[label];
            bool registered = DockablePane.PaneIsRegistered(id);
            bool exists = DockablePane.PaneExists(id);
            bool shown = exists && ui.GetDockablePane(id).IsShown();
            return $"{label}: registered={registered}; exists={exists}; shown={shown}; document={ui.ActiveUIDocument != null}";
        }
        internal static Result Show(UIApplication ui, string label)
        {
            try
            {
                Journal.Assemblies();
                Journal.Write("before Show " + State(ui, label));
                var id = App.Ids[label];
                if (!DockablePane.PaneExists(id))
                {
                    TaskDialog.Show("WFAS Docking Test", label + ": native pane does not exist. See log.");
                    return Result.Cancelled;
                }
                ui.GetDockablePane(id).Show();
                Journal.Write("after Show " + State(ui, label));
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                Journal.Write(label + " Show failed: " + ex);
                TaskDialog.Show("WFAS Docking Test", label + ": " + ex.Message);
                return Result.Cancelled;
            }
        }
    }

    internal static class FloatingWindow
    {
        private static Window window;
        private static int count;
        internal static Result Show(UIApplication ui)
        {
            try
            {
                if (window != null)
                { window.Activate(); return Result.Succeeded; }
                var name = "F - modeless Window #" + ++count;
                var w = new Window {
                    Title = name, Width = 340, Height = 500, ShowInTaskbar = false,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Content = TestPage.CreateBody(name, Brushes.LightCyan)
                };
                new WindowInteropHelper(w).Owner = ui.MainWindowHandle;
                Probe.Observe(w, name, null);
                w.Closed += (s,e) => { if (ReferenceEquals(window,w)) window = null; Journal.Write(name + " Closed"); };
                window = w;
                w.Show();
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                Journal.Write("F Show failed: " + ex);
                try { Close(); } catch { }
                return Result.Cancelled;
            }
        }
        internal static void Close() { var w = window; window = null; w?.Close(); }
        internal static string State => window == null ? "F: closed" : "F: visible=" + window.IsVisible;
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class ShowA : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
            => PaneActions.Show(data.Application, "A");
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class ShowB : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
            => PaneActions.Show(data.Application, "B");
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class ShowC : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
            => PaneActions.Show(data.Application, "C");
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class ShowD : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
            => PaneActions.Show(data.Application, "D");
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class ShowE : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
            => PaneActions.Show(data.Application, "E");
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class ShowF : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
            => FloatingWindow.Show(data.Application);
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class ShowG : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
            => PaneActions.Show(data.Application, "G");
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class Status : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            Journal.Assemblies();
            var states = new List<string>();
            foreach (var key in App.Active)
            {
                try { states.Add(PaneActions.State(data.Application,key)); }
                catch (Exception ex) { states.Add(key + ": query failed " + ex.GetType().Name); }
            }
            states.Add(FloatingWindow.State);
            foreach (var state in states) Journal.Write("Status " + state);
            Probe.SnapshotAll();
            TaskDialog.Show("WFAS Docking Test", string.Join("\n", states));
            return Result.Succeeded;
        }
    }
}
