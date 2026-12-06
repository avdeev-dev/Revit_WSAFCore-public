using System;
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

namespace WFAS.DockingTest
{
    internal static class Journal
    {
        private static readonly string PathName = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "WFAS_DockingTest", "docking.log");
        private static int sequence;

        internal static void Write(string text)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(PathName));
                File.AppendAllText(PathName,
                    $"{DateTime.Now:O} | {Interlocked.Increment(ref sequence)} | T{Thread.CurrentThread.ManagedThreadId} | {text}{Environment.NewLine}");
            }
            catch { /* Logging must not alter docking behavior. */ }
        }

        internal static string DescribeSource(PresentationSource source)
        {
            if (source == null) return "null";
            if (source is HwndSource window) return $"HwndSource 0x{window.Handle.ToInt64():X}";
            return source.GetType().FullName;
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
        internal TestPage(string label, Brush background, int instance)
        {
            var name = $"{label} #{instance}";
            var button = new Button { Content = "Click 0", Padding = new Thickness(12), Margin = new Thickness(12) };
            int clicks = 0;
            button.Click += (sender, args) =>
            {
                button.Content = $"Click {++clicks}";
                Journal.Write($"{name} click={clicks}");
            };
            var stack = new StackPanel { Background = background };
            stack.Children.Add(new TextBlock
            {
                Text = "WFAS Docking Test 0.1.0\n" + name,
                Foreground = Brushes.Black, FontSize = 18, Margin = new Thickness(12),
                TextWrapping = TextWrapping.Wrap
            });
            stack.Children.Add(button);
            Content = stack;
            Loaded += (sender, args) => Journal.Write($"{name} Loaded");
            Unloaded += (sender, args) => Journal.Write($"{name} Unloaded");
            IsVisibleChanged += (sender, args) => Journal.Write($"{name} Visible={IsVisible}");
            PresentationSource.AddSourceChangedHandler(this, (sender, args) =>
            {
                try { Journal.Write($"{name} Source {Journal.DescribeSource(args.OldSource)} -> {Journal.DescribeSource(args.NewSource)}"); }
                catch (Exception ex) { Journal.Write($"{name} source observation: {ex.GetType().Name}"); }
            });
            Journal.Write($"{name} created");
        }
    }

    internal sealed class CachedProvider : IDockablePaneProvider
    {
        private readonly TestPage page = new TestPage("A - cached Page", Brushes.LightGreen, 1);
        public void SetupDockablePane(DockablePaneProviderData data)
        {
            Journal.Write("A SetupDockablePane");
            data.FrameworkElement = page;
            data.InitialState = new DockablePaneState { DockPosition = DockPosition.Right };
            data.VisibleByDefault = false;
        }
    }

    internal sealed class CreatorProvider : IDockablePaneProvider, IFrameworkElementCreator
    {
        private int count;
        public void SetupDockablePane(DockablePaneProviderData data)
        {
            Journal.Write("B SetupDockablePane");
            data.FrameworkElement = null;
            data.FrameworkElementCreator = this;
            data.InitialState = new DockablePaneState { DockPosition = DockPosition.Right };
            data.VisibleByDefault = false;
        }

        public FrameworkElement CreateFrameworkElement()
        {
            Journal.Write("B CreateFrameworkElement");
            return new TestPage("B - Creator", Brushes.LightBlue, ++count);
        }
    }

    public sealed class App : IExternalApplication
    {
        internal static readonly DockablePaneId A = new DockablePaneId(new Guid("a6ab36b8-2b9f-45a1-95fa-50fc6b6f4f40"));
        internal static readonly DockablePaneId B = new DockablePaneId(new Guid("b75c57eb-66d4-4595-9d79-a7b32737276f"));

        // Strong references for the lifetime of the Revit session.
        private CachedProvider cached;
        private CreatorProvider creator;

        public Result OnStartup(UIControlledApplication app)
        {
            try
            {
                Journal.Write("=== SESSION START 0.1.0 Revit=" + app.ControlledApplication.VersionNumber +
                    " build=" + app.ControlledApplication.VersionBuild + " ===");
                Journal.Assemblies();
                cached = new CachedProvider();
                creator = new CreatorProvider();
                app.RegisterDockablePane(A, "WFAS Test A", cached);
                app.RegisterDockablePane(B, "WFAS Test B", creator);
                var panel = app.CreateRibbonPanel("WFAS Docking Test");
                var dll = typeof(App).Assembly.Location;
                panel.AddItem(new PushButtonData("WFASDockTestA", "Test A", dll, typeof(ShowA).FullName));
                panel.AddItem(new PushButtonData("WFASDockTestB", "Test B", dll, typeof(ShowB).FullName));
                panel.AddItem(new PushButtonData("WFASDockTestState", "Status", dll, typeof(Status).FullName));
                Journal.Write("Startup completed");
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                Journal.Write("Startup failed: " + ex.GetType().FullName + " " + ex.Message);
                return Result.Failed;
            }
        }

        public Result OnShutdown(UIControlledApplication app)
        {
            Journal.Write("=== SESSION END ===");
            return Result.Succeeded;
        }
    }

    internal static class PaneActions
    {
        internal static string State(UIApplication ui, DockablePaneId id, string label)
        {
            bool registered = DockablePane.PaneIsRegistered(id);
            bool exists = DockablePane.PaneExists(id);
            bool shown = exists && ui.GetDockablePane(id).IsShown();
            string state = $"{label}: registered={registered}; exists={exists}; shown={shown}";
            Journal.Write(state);
            return state;
        }

        internal static Result Show(UIApplication ui, DockablePaneId id, string label)
        {
            try
            {
                Journal.Assemblies();
                State(ui, id, label + " before Show");
                if (!DockablePane.PaneExists(id))
                {
                    TaskDialog.Show("WFAS Docking Test", label + ": native pane does not exist. See docking.log.");
                    return Result.Cancelled;
                }
                ui.GetDockablePane(id).Show();
                State(ui, id, label + " after Show");
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                Journal.Write(label + " Show failed: " + ex.GetType().FullName + " " + ex.Message);
                TaskDialog.Show("WFAS Docking Test", label + ": " + ex.Message);
                return Result.Cancelled;
            }
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class ShowA : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
            => PaneActions.Show(data.Application, App.A, "A");
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class ShowB : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
            => PaneActions.Show(data.Application, App.B, "B");
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class Status : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            try
            {
                Journal.Assemblies();
                var a = PaneActions.State(data.Application, App.A, "A");
                var b = PaneActions.State(data.Application, App.B, "B");
                TaskDialog.Show("WFAS Docking Test", a + "\n" + b);
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                Journal.Write("Status failed: " + ex.GetType().FullName + " " + ex.Message);
                return Result.Cancelled;
            }
        }
    }
}
