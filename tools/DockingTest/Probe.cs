using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace WFAS.DockingTest
{
    internal sealed class Probe : IDisposable
    {
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern IntPtr GetParent(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

        private static readonly List<Probe> All = new List<Probe>();
        private static bool running;
        private static int exceptionCount;
        [ThreadStatic] private static bool inException;
        private readonly FrameworkElement element;
        private readonly string name;
        private readonly Action<bool> recovery;
        private HwndSource observed;
        private IntPtr previous;
        private bool queued, disposed, attachedOnce;
        private readonly HwndSourceHook hook;

        internal static void Start()
        {
            if (running) return;
            running = true; exceptionCount = 0;
            AppDomain.CurrentDomain.FirstChanceException += FirstChance;
        }
        internal static void Stop()
        {
            running = false;
            AppDomain.CurrentDomain.FirstChanceException -= FirstChance;
            foreach (var p in All.ToArray()) p.Dispose();
            All.Clear();
        }
        internal static void Observe(FrameworkElement element, string name, Action<bool> recovery)
        {
            if (All.Count >= 128)
            { Journal.Write(name + " observation limit reached"); return; }
            All.Add(new Probe(element, name, recovery));
        }
        private Probe(FrameworkElement element, string name, Action<bool> recovery)
        {
            this.element = element; this.name = name; this.recovery = recovery;
            hook = Message;
            element.Loaded += Loaded;
            element.Unloaded += Unloaded;
            element.IsVisibleChanged += Visible;
            PresentationSource.AddSourceChangedHandler(element, SourceChanged);
            Journal.Write(name + " created");
            Schedule();
        }

        private static void FirstChance(object sender, FirstChanceExceptionEventArgs args)
        {
            if (!running || inException || !(args.Exception is InvalidOperationException)) return;
            inException = true;
            try
            {
                var ex = args.Exception;
                var stack = ex.StackTrace ?? "";
                if (!stack.Contains("HwndHost.BuildWindow") &&
                    !stack.Contains("HwndHost.BuildOrReparentWindow") &&
                    !ex.Message.Contains("BuildWindowCore")) return;
                if (Interlocked.Increment(ref exceptionCount) > 30) return;
                // Do not access Revit or WPF objects, mutate UI, or mark exception handled here.
                Journal.Write("FIRST_CHANCE " + ex.GetType().FullName + " HResult=0x" +
                    ex.HResult.ToString("X8") + " " + ex.Message + "\n" + stack);
            }
            catch { }
            finally { inException = false; }
        }

        private static string Handle(IntPtr h)
        {
            bool valid = h != IntPtr.Zero && IsWindow(h);
            uint pid = 0;
            uint thread = valid ? GetWindowThreadProcessId(h, out pid) : 0;
            var parent = valid ? GetParent(h) : IntPtr.Zero;
            return $"0x{h.ToInt64():X} IsWindow={valid} Parent=0x{parent.ToInt64():X} Thread={thread} PID={pid}";
        }
        private static IntPtr SourceHandle(PresentationSource source)
        {
            try { return (source as HwndSource)?.Handle ?? IntPtr.Zero; } catch { return IntPtr.Zero; }
        }

        private void Loaded(object sender, RoutedEventArgs e) { Journal.Write(name + " Loaded"); Schedule(); }
        private void Unloaded(object sender, RoutedEventArgs e) { Journal.Write(name + " Unloaded"); Schedule(); }
        private void Visible(object sender, DependencyPropertyChangedEventArgs e)
        { Journal.Write(name + " Visible=" + element.IsVisible); Schedule(); }
        private void SourceChanged(object sender, SourceChangedEventArgs e)
        {
            try
            {
                Journal.Write(name + " Source old=" + Handle(SourceHandle(e.OldSource)) +
                    " new=" + Handle(SourceHandle(e.NewSource)));
                if (e.NewSource != null) attachedOnce = true;
                // Hook only the HwndSource associated with our visual; never subclass or manipulate Revit HWNDs.
                // Keep old source hook until replacement or disposal to observe destruction if delivered.
                if (e.NewSource is HwndSource source && !ReferenceEquals(source, observed))
                {
                    Unhook();
                    source.AddHook(hook);
                    observed = source;
                    previous = SourceHandle(source);
                    Journal.Write(name + " Observe HwndSource " + Handle(previous));
                }
            }
            catch (Exception ex) { Journal.Write(name + " source probe " + ex.GetType().Name); }
            Schedule();
        }

        private IntPtr Message(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            // Do not change handled or call any Revit API here.
            if (msg == 0x0002 || msg == 0x0082)
                Journal.Write(name + (msg == 0x0002 ? " WM_DESTROY " : " WM_NCDESTROY ") + Handle(hwnd));
            return IntPtr.Zero;
        }
        private void Unhook()
        {
            if (observed != null)
            {
                try { observed.RemoveHook(hook); } catch { }
                observed = null;
            }
        }

        private void Schedule()
        {
            if (disposed || queued || element.Dispatcher.HasShutdownStarted) return;
            queued = true;
            try
            {
                element.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() =>
                {
                    queued = false;
                    if (disposed) return;
                    Snapshot();
                    // Only G: never change Revit-owned root; defer changes to our own Page content.
                    try
                    {
                        var h = SourceHandle(PresentationSource.FromVisual(element));
                        if (recovery != null && attachedOnce)
                        {
                            if (h == IntPtr.Zero) recovery(false);
                            else if (IsWindow(h) && element.IsLoaded) recovery(true);
                        }
                    }
                    catch (Exception ex) { Journal.Write(name + " recovery failed " + ex.GetType().Name); }
                }));
            }
            catch (Exception ex) { queued = false; Journal.Write(name + " schedule failed " + ex.GetType().Name); }
        }

        internal static void SnapshotAll()
        {
            foreach (var p in All.ToArray())
                if (p.element.Dispatcher.CheckAccess()) p.Snapshot();
        }
        private void Snapshot()
        {
            if (disposed) return;
            try
            {
                var source = PresentationSource.FromVisual(element) as HwndSource;
                var current = SourceHandle(source);
                Journal.Write(name + " SNAPSHOT loaded=" + element.IsLoaded + " visible=" +
                    element.IsVisible + " size=" + element.ActualWidth + "x" + element.ActualHeight +
                    " current=" + Handle(current) + " previous=" + Handle(previous));
                var root = source?.RootVisual ?? element;
                var queue = new Queue<DependencyObject>();
                queue.Enqueue(root);
                int seen = 0, hosts = 0;
                while (queue.Count > 0 && seen < 512)
                {
                    var v = queue.Dequeue(); seen++;
                    if (v is HwndHost host)
                    {
                        hosts++;
                        Journal.Write(name + " HwndHost candidate=" + host.GetType().FullName +
                            " " + Handle(host.Handle));
                    }
                    if (v is Visual || v is System.Windows.Media.Media3D.Visual3D)
                        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(v) && queue.Count < 512; i++)
                            queue.Enqueue(VisualTreeHelper.GetChild(v,i));
                }
                Journal.Write(name + " scan sourceRoot=" + root.GetType().FullName +
                    " nodes=" + seen + " hosts=" + hosts + " truncated=" + (queue.Count > 0));
            }
            catch (Exception ex) { Journal.Write(name + " snapshot failed " + ex.GetType().Name); }
        }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Unhook();
            element.Loaded -= Loaded;
            element.Unloaded -= Unloaded;
            element.IsVisibleChanged -= Visible;
            PresentationSource.RemoveSourceChangedHandler(element, SourceChanged);
        }
    }
}
