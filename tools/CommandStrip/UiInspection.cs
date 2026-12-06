using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Grid = System.Windows.Controls.Grid;
using System.Windows.Interop;
using System.Windows.Media;
using Autodesk.Revit.UI;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;

namespace WFAS.CommandStrip
{
    // One explicit, bounded snapshot. No UI layout writes, reflection calls into Revit,
    // message hooks, forcing layout, reparenting, or native window manipulation.
    internal static class UiInspection
    {
        private delegate bool EnumProc(IntPtr hwnd,IntPtr data);
        [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumChildWindows(IntPtr parent,EnumProc callback,IntPtr data);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hwnd,StringBuilder buffer,int max);
        [DllImport("user32.dll")] private static extern IntPtr GetParent(IntPtr hwnd);
        [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowVisible(IntPtr hwnd);

        private static string H(IntPtr h)=>"0x"+h.ToInt64().ToString("X");
        private static string N(double n)=>n.ToString("0.#",CultureInfo.InvariantCulture);
        private static string ClassName(IntPtr h)
        {
            var b=new StringBuilder(160);
            GetClassName(h,b,b.Capacity);
            return b.ToString();
        }
        private static string Bounds(IntPtr h)
        {
            return Native.GetWindowRect(h,out var r) ? $"{r.Left},{r.Top},{r.Right},{r.Bottom}" : "unavailable";
        }
        private static string TypeName(DependencyObject o)=>o?.GetType().FullName ?? "(null)";

        internal static string Capture(UIApplication ui)
        {
            var clock=Stopwatch.StartNew();
            var output=new StringBuilder(65536);
            var main=ui.MainWindowHandle;
            output.AppendLine("=== WFAS UI inspection 0.2.0 "+DateTime.Now.ToString("O")+" ===");
            output.AppendLine("Revit="+ui.Application.VersionNumber+" build="+ui.Application.VersionBuild+" theme="+UIThemeManager.CurrentTheme);
            output.AppendLine("Main "+H(main)+" rect="+Bounds(main)+" DPI="+Native.GetDpiForWindow(main));
            using(var drawing=ui.DrawingAreaExtents)
                output.AppendLine($"DrawingAreaExtents={drawing.Left},{drawing.Top},{drawing.Right},{drawing.Bottom}");
            var doc=ui.ActiveUIDocument;
            output.AppendLine("ActiveDocument="+(doc!=null));
            if(doc!=null)
            {
                var views=doc.GetOpenUIViews();
                try
                {
                    int i=0;
                    foreach(var view in views)
                    {
                        using(var r=view.GetWindowRectangle())
                            output.AppendLine($"UIView #{++i} active={view.ViewId==doc.ActiveView?.Id} rect={r.Left},{r.Top},{r.Right},{r.Bottom}");
                    }
                }
                finally{foreach(var view in views)view.Dispose();}
            }

            // HwndSource.FromHwnd locates existing WPF presentation sources, never creates them.
            var roots=new List<Visual>();
            var seenRoots=new HashSet<Visual>();
            var sources=new List<IntPtr>{main};
            int nativeCount=0;
            uint mainPid;Native.GetWindowThreadProcessId(main,out mainPid);
            EnumProc callback=(h,p)=>{
                try
                {
                    if(nativeCount>=600||clock.ElapsedMilliseconds>1000)return false;
                    Native.GetWindowThreadProcessId(h,out var pid);
                    if(pid!=mainPid)return true;
                    nativeCount++;
                    output.AppendLine($"HWND {H(h)} parent={H(GetParent(h))} class={ClassName(h)} visible={IsWindowVisible(h)} rect={Bounds(h)}");
                    sources.Add(h);
                    return true;
                }
                catch{return false;}
            };
            EnumChildWindows(main,callback,IntPtr.Zero);
            output.AppendLine("Native nodes="+nativeCount+" (bounded; may be incomplete)");
            foreach(var h in sources)
            {
                if(clock.ElapsedMilliseconds>1800||roots.Count>=32)break;
                try
                {
                    var src=HwndSource.FromHwnd(h);
                    var root=src?.RootVisual;
                    if(root!=null&&root.Dispatcher.CheckAccess()&&seenRoots.Add(root))
                    {
                        output.AppendLine($"ROOT #{roots.Count} HWND={H(h)} type={TypeName(root)}");
                        roots.Add(root);
                    }
                }
                catch(Exception ex){output.AppendLine("Source observation failed: "+ex.GetType().Name);}
            }
            var queue=new Queue<(DependencyObject Node,string Path,int Depth)>();
            for(int i=0;i<roots.Count;i++)queue.Enqueue((roots[i],"R"+i,0));
            int count=0;
            var seen=new HashSet<DependencyObject>();
            while(queue.Count>0&&count<3200&&clock.ElapsedMilliseconds<2500)
            {
                var entry=queue.Dequeue();
                if(!seen.Add(entry.Node))continue;
                count++;
                try
                {
                    var node=entry.Node;
                    var line=new StringBuilder(entry.Path+" "+TypeName(node));
                    if(node is FrameworkElement f)
                    {
                        // Never read Text, Header, Title, DataContext, document names or file paths.
                        line.Append(" visible=").Append(f.IsVisible).Append(" loaded=").Append(f.IsLoaded);
                        line.Append(" size=").Append(N(f.ActualWidth)).Append("x").Append(N(f.ActualHeight));
                        line.Append(" grid=").Append(Grid.GetRow(f)).Append(",").Append(Grid.GetColumn(f))
                            .Append(" span=").Append(Grid.GetRowSpan(f)).Append(",").Append(Grid.GetColumnSpan(f));
                        if(f.IsVisible&&PresentationSource.FromVisual(f)!=null)
                        {
                            try
                            {
                                var a=f.PointToScreen(new System.Windows.Point(0,0));
                                var b=f.PointToScreen(new System.Windows.Point(f.ActualWidth,f.ActualHeight));
                                line.Append(" screen=").Append(N(a.X)).Append(",").Append(N(a.Y)).Append(",").Append(N(b.X)).Append(",").Append(N(b.Y));
                            }
                            catch(InvalidOperationException){line.Append(" screen=unavailable");}
                        }
                    }
                    if(node is Grid grid)
                    {
                        line.Append(" rows=[");
                        for(int i=0;i<Math.Min(grid.RowDefinitions.Count,32);i++)
                        {
                            var row=grid.RowDefinitions[i];
                            line.Append(row.Height).Append(":").Append(N(row.ActualHeight)).Append(";");
                        }
                        line.Append("] cols=[");
                        for(int i=0;i<Math.Min(grid.ColumnDefinitions.Count,32);i++)
                        {
                            var col=grid.ColumnDefinitions[i];
                            line.Append(col.Width).Append(":").Append(N(col.ActualWidth)).Append(";");
                        }
                        line.Append("]");
                    }
                    if(node is DockPanel dock)line.Append(" LastChildFill=").Append(dock.LastChildFill);
                    if(node is HwndHost host)line.Append(" host=").Append(H(host.Handle)).Append(" valid=").Append(Native.IsWindow(host.Handle));
                    output.AppendLine(line.ToString());
                    if(entry.Depth>=48)continue;
                    if(node is Visual || node is System.Windows.Media.Media3D.Visual3D)
                    {
                        var children=VisualTreeHelper.GetChildrenCount(node);
                        for(int i=0;i<children&&queue.Count<4000;i++)
                            queue.Enqueue((VisualTreeHelper.GetChild(node,i),entry.Path+"."+i,entry.Depth+1));
                    }
                }
                catch(Exception ex){output.AppendLine(entry.Path+" observation failed: "+ex.GetType().Name);}
            }
            output.AppendLine($"END visualNodes={count} roots={roots.Count} remaining={queue.Count} elapsedMs={clock.ElapsedMilliseconds}; bounded scan");
            Directory.CreateDirectory(Local.Folder);
            var path=Path.Combine(Local.Folder,"ui-layout-0.2.0.log");
            if(File.Exists(path)&&new FileInfo(path).Length>4*1024*1024)File.Delete(path);
            File.AppendAllText(path,output.ToString(),Encoding.UTF8);
            return path;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class InspectUi : IExternalCommand
    {
        public Result Execute(ExternalCommandData data,ref string message,ElementSet elements)
        {
            try
            {
                var path=UiInspection.Capture(data.Application);
                Local.Log("UI inspection saved");
                TaskDialog.Show("WFAS Command Strip","Диагностика интерфейса сохранена:\n"+path);
                return Result.Succeeded;
            }
            catch(Exception ex)
            {
                Local.Log("UI inspection failed: "+ex);
                TaskDialog.Show("WFAS Command Strip","Не удалось получить структуру интерфейса. См. журнал.");
                return Result.Cancelled;
            }
        }
    }
}
