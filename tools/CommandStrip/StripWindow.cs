using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace WFAS.CommandStrip
{
    internal sealed class StripWindow : Window
    {
        private static Brush B(string hex) => (Brush)new BrushConverter().ConvertFromString(hex);
        private readonly Brush Surface=B("#F8FAFC"), Ink=B("#172435"), Muted=B("#52647A"),
            BorderBrushSoft=B("#D9E1E9"), Accent=B("#1766BF"), BlueBg=B("#E6F0FC"),
            Red=B("#A92432"), RedBg=B("#FDE9EC"), Amber=B("#855000"), AmberBg=B("#FFF1D6");
        private readonly IntPtr owner;
        private readonly StackPanel root, tasksRow, visibilityRow;
        private readonly ScrollViewer taskScroll, visibilityScroll;
        private readonly Popup flyout;
        private readonly DispatcherTimer openTimer, closeTimer;
        private Button active, pending;
        private Func<FrameworkElement> pendingBuild;
        private readonly Border flyoutBody;
        private bool pinned, top, closed;
        private StripDensity density;
        private readonly StackPanel service;
        private readonly Button densityButton;
        private DateTime taskDate=DateTime.Today;
        private readonly List<DemoTask> tasks;
        private readonly Dictionary<string,List<DemoItem>> groups;
        private readonly Dictionary<Button,Func<FrameworkElement>> menus=new Dictionary<Button,Func<FrameworkElement>>();
        private string lastPlacement="";
        private sealed class DemoTask
        {
            internal string Title, Code;
            internal DateTime Due;
            internal bool Done, Mine;
        }
        private sealed class DemoItem
        {
            internal string Name;
            internal bool Visible;
        }

        internal StripWindow(IntPtr owner, bool dark)
        {
            this.owner=owner; top=Local.LoadTop(); density=Local.LoadDensity();
            if (dark)
            {
                Surface=B("#303947");Ink=B("#E6EDF5");Muted=B("#B7C4D3");
                BorderBrushSoft=B("#536173");Accent=B("#88BBFA");BlueBg=B("#29476B");
                Red=B("#FFD2D7");RedBg=B("#733B45");Amber=B("#FFE3A5");AmberBg=B("#624D2F");
            }
            Title="WFAS Command Strip · DEMO";
            WindowStyle=WindowStyle.None;
            ResizeMode=ResizeMode.NoResize;
            ShowInTaskbar=false;
            ShowActivated=false;
            Topmost=false;
            Background=Surface;
            Foreground=Ink;
            FontFamily=new FontFamily("Segoe UI");
            FontSize=12;
            Width=780; Height=StripHeight;
            UseLayoutRounding=true;
            SnapsToDevicePixels=true;
            WindowStartupLocation=WindowStartupLocation.Manual;

            tasks=new List<DemoTask> {
                new DemoTask{Code="T-101",Title="Проверить отметки труб",Due=taskDate.AddDays(-2),Mine=true},
                new DemoTask{Code="T-102",Title="Устранить пересечение",Due=taskDate.AddDays(-1),Mine=true},
                new DemoTask{Code="T-103",Title="Согласовать ввод В1",Due=taskDate,Mine=true},
                new DemoTask{Code="T-104",Title="Проверить шахту",Due=taskDate.AddDays(1)},
                new DemoTask{Code="T-105",Title="Обновить схему",Due=taskDate.AddDays(4),Mine=true}
            };
            groups=new Dictionary<string,List<DemoItem>> {
                ["Аннотации"]=Items("Размеры","Отметки","Текст","Оси","Уровни","Марки","Выноски"),
                ["Элементы"]=Items("Трубы","Соединительные детали труб","Арматура труб","Сантехника","Воздуховоды","Оборудование","Кабельные лотки"),
                ["Связи"]=Items("АР — Архитектура","КР — Конструкции","ОВ — Отопление и вентиляция","ЭОМ — Электрика"),
                ["Помещения"]=Items("Помещения","Пространства","Зоны"),
                ["Раб. наборы"]=Items("ВК","ОВ","Общие уровни и оси","Связанные модели"),
                ["DWG"]=Items("Подложка АР","Подложка КР"),
                ["Фильтры"]=Items("В1 — холодная вода","Т3 — горячая вода","К1 — канализация","Проверка коллизий"),
                ["Пресеты"]=Items("Все включены","Только инженерные сети","Без аннотаций")
            };

            root=new StackPanel { Margin=new Thickness(5,1,5,1) };
            var chrome=new Border { BorderBrush=BorderBrushSoft,BorderThickness=new Thickness(1),Background=Surface,Child=root };
            Content=chrome;
            var topGrid=new Grid();
            topGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
            topGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            tasksRow=new StackPanel{Orientation=Orientation.Horizontal};
            taskScroll=Scroll(tasksRow);
            topGrid.Children.Add(taskScroll);
            service=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
            Grid.SetColumn(service,1); topGrid.Children.Add(service);
            var move=Button("⇅",Muted,Surface);move.ToolTip="Переместить вверх / вниз";
            move.Click+=(s,e)=>{CloseMenu();top=!top;Local.SaveTop(top);Local.Log("Position "+(top?"top":"bottom"));};
            service.Children.Add(move);
            densityButton=Button("Размер",Muted,Surface);
            densityButton.Click+=(s,e)=>{
                CloseMenu();
                density=density==StripDensity.Standard?StripDensity.Compact:
                    density==StripDensity.Compact?StripDensity.Minimal:StripDensity.Standard;
                ApplyDensity();
                Local.SaveDensity(density);
                Local.Log("Density "+density);
            };
            service.Children.Add(densityButton);
            var exit=Button("×",Muted,Surface);exit.ToolTip="Закрыть командную строку";
            exit.Click+=(s,e)=>Close();service.Children.Add(exit);
            root.Children.Add(topGrid);
            visibilityRow=new StackPanel{Orientation=Orientation.Horizontal};
            visibilityScroll=Scroll(visibilityRow);
            root.Children.Add(visibilityScroll);

            flyoutBody=new Border {Background=Surface,BorderBrush=BorderBrushSoft,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8),Padding=new Thickness(10),MaxHeight=350,MinWidth=270,MaxWidth=390};
            flyout=new Popup {AllowsTransparency=false,StaysOpen=true,Child=flyoutBody,Placement=PlacementMode.Top};
            openTimer=new DispatcherTimer(DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(180)};
            closeTimer=new DispatcherTimer(DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(350)};
            openTimer.Tick+=(s,e)=>{openTimer.Stop();if(pending!=null&&pending.IsMouseOver)OpenMenu(pending,pendingBuild,false);};
            closeTimer.Tick+=(s,e)=>{closeTimer.Stop();if(!pinned && !(active?.IsMouseOver??false) && !flyoutBody.IsMouseOver)CloseMenu();};
            flyoutBody.MouseEnter+=(s,e)=>closeTimer.Stop();
            flyoutBody.MouseLeave+=(s,e)=>ScheduleClose();
            flyoutBody.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){CloseMenu();e.Handled=true;}};
            PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){CloseMenu();e.Handled=true;}};
            Closed+=(s,e)=>{closed=true;CloseMenu();openTimer.Stop();closeTimer.Stop();};
            ApplyDensity();
            Local.Log("DEMO data initialized; density="+density);
        }
        private int StripHeight => density==StripDensity.Standard?60:density==StripDensity.Compact?44:26;
        private void SizeStripButton(Button b)
        {
            int height=density==StripDensity.Standard?26:density==StripDensity.Compact?20:22;
            b.MinHeight=0;
            b.Height=height;
            b.FontSize=density==StripDensity.Standard?12:11;
            b.Padding=new Thickness(density==StripDensity.Standard?7:5,0,density==StripDensity.Standard?7:5,0);
            b.Margin=new Thickness(1,density==StripDensity.Standard?1:0,1,density==StripDensity.Standard?1:0);
        }
        private void ApplyDensity()
        {
            densityButton.Content=density==StripDensity.Standard?"Стандартный":
                density==StripDensity.Compact?"Компактный":"Минимальный";
            densityButton.ToolTip="Высота панели: "+densityButton.Content+". Нажмите для переключения режима";
            foreach(var b in service.Children.OfType<Button>())SizeStripButton(b);
            visibilityScroll.Visibility=density==StripDensity.Minimal?Visibility.Collapsed:Visibility.Visible;
            RenderTasks();
            RenderVisibility();
            lastPlacement="";
        }
        private void AddStripLabel(StackPanel row,string title,Brush color,bool bold)
        {
            var label=Label(title,color,bold);
            label.FontSize=density==StripDensity.Standard?12:11;
            label.Margin=new Thickness(3,0,3,0);
            label.TextWrapping=TextWrapping.NoWrap;
            row.Children.Add(label);
        }
        private static List<DemoItem> Items(params string[] labels)=>labels.Select((n,i)=>new DemoItem{Name=n,Visible=i%4!=3}).ToList();
        private static ScrollViewer Scroll(StackPanel child)
        {
            var scroll=new ScrollViewer{Content=child,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false};
            scroll.PreviewMouseWheel+=(s,e)=>{scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset-e.Delta/2.0);e.Handled=true;};
            return scroll;
        }
        private Button Button(string label,Brush fg,Brush bg)
        {
            var b=new Button{Content=label,Foreground=fg,Background=bg,BorderBrush=BorderBrushSoft,BorderThickness=new Thickness(1),Padding=new Thickness(8,3,8,3),Margin=new Thickness(2,2,2,2),MinHeight=27,Cursor=Cursors.Hand};
            var factory=new FrameworkElementFactory(typeof(Border));
            factory.SetValue(Border.CornerRadiusProperty,new CornerRadius(5));
            factory.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
            factory.SetBinding(Border.BorderBrushProperty,new System.Windows.Data.Binding("BorderBrush"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
            factory.SetBinding(Border.BorderThicknessProperty,new System.Windows.Data.Binding("BorderThickness"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
            var presenter=new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetBinding(FrameworkElement.MarginProperty,new System.Windows.Data.Binding("Padding"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
            factory.AppendChild(presenter);
            var template=new ControlTemplate(typeof(Button)){VisualTree=factory};
            var hover=new Trigger{Property=UIElement.IsMouseOverProperty,Value=true};hover.Setters.Add(new Setter(Control.BorderBrushProperty,Accent));template.Triggers.Add(hover);
            var focus=new Trigger{Property=UIElement.IsKeyboardFocusedProperty,Value=true};focus.Setters.Add(new Setter(Control.BorderBrushProperty,Accent));template.Triggers.Add(focus);
            b.Template=template;
            return b;
        }
        private static TextBlock Label(string s,Brush color,bool bold=false)=>new TextBlock{Text=s,Foreground=color,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(5,0,5,0),TextWrapping=TextWrapping.Wrap};
        private void AddMenu(StackPanel row,string title,Brush fg,Brush bg,Func<FrameworkElement> build)
        {
            var button=Button(title,fg,bg);
            SizeStripButton(button);
            menus[button]=build;
            button.MouseEnter+=(s,e)=>{if(pinned)return;closeTimer.Stop();pending=button;pendingBuild=build;openTimer.Stop();openTimer.Start();};
            button.MouseLeave+=(s,e)=>{if(ReferenceEquals(pending,button))openTimer.Stop();ScheduleClose();};
            button.Click+=(s,e)=>{openTimer.Stop();if(ReferenceEquals(active,button)&&pinned)CloseMenu();else OpenMenu(button,build,true);};
            row.Children.Add(button);
        }
        private void ClearRow(StackPanel row)
        {
            foreach(var b in row.Children.OfType<Button>())menus.Remove(b);
            row.Children.Clear();
        }
        private void RenderTasks()
        {
            ClearRow(tasksRow);
            AddStripLabel(tasksRow,"WFAS · DEMO",Accent,true);
            var now=DateTime.Today;var opened=tasks.Where(t=>!t.Done).ToList();
            var late=opened.Where(t=>t.Due<now).ToList();
            var today=opened.Where(t=>t.Due==now).ToList();
            AddMenu(tasksRow,"Задачи  "+opened.Count,Accent,BlueBg,()=>TaskMenu("Все открытые",tasks.Where(t=>!t.Done)));
            AddMenu(tasksRow,"Просрочено  "+late.Count,Red,RedBg,()=>TaskMenu("Просроченные",tasks.Where(t=>!t.Done&&t.Due<DateTime.Today)));
            AddMenu(tasksRow,"Сегодня  "+today.Count,Amber,AmberBg,()=>TaskMenu("На сегодня",tasks.Where(t=>!t.Done&&t.Due==DateTime.Today)));
            AddMenu(tasksRow,"Мои  "+opened.Count(t=>t.Mine),Ink,Surface,()=>TaskMenu("Мои открытые",tasks.Where(t=>!t.Done&&t.Mine)));
            if(density==StripDensity.Minimal)
            {
                AddMenu(tasksRow,"Видимость ▾",Ink,Surface,VisibilityOverview);
                return;
            }
            foreach(var t in opened.OrderBy(t=>t.Due))
            {
                var fg=t.Due<now?Red:t.Due==now?Amber:Ink;var bg=t.Due<now?RedBg:t.Due==now?AmberBg:Surface;
                AddMenu(tasksRow,t.Code+" · "+t.Due.ToString("dd.MM"),fg,bg,()=>TaskMenu(t.Code,new[]{t}));
            }
        }
        private void RenderVisibility()
        {
            ClearRow(visibilityRow);
            AddStripLabel(visibilityRow,"Видимость",Muted,true);
            foreach(var group in groups)
            {
                string key=group.Key;
                AddMenu(visibilityRow,key+" ▾",Ink,Surface,()=>VisibilityMenu(key));
            }
            var reset=Button("Сброс",Accent,Surface);
            reset.Click+=(s,e)=>{CloseMenu();foreach(var items in groups.Values)foreach(var item in items)item.Visible=true;Local.Log("DEMO visibility reset");};
            SizeStripButton(reset);
            visibilityRow.Children.Add(reset);
        }
        private StackPanel MenuHeader(string title)
        {
            var stack=new StackPanel();
            var header=new DockPanel{Margin=new Thickness(0,0,0,6)};
            var close=Button("×",Muted,Surface);DockPanel.SetDock(close,Dock.Right);header.Children.Add(close);close.Click+=(s,e)=>CloseMenu();
            header.Children.Add(Label(title+" · DEMO",Ink,true));
            stack.Children.Add(header);
            return stack;
        }
        private FrameworkElement TaskMenu(string title,IEnumerable<DemoTask> source)
        {
            var stack=MenuHeader(title);
            foreach(var t in source.OrderBy(x=>x.Due).ToList())
            {
                var due=t.Due-DateTime.Today;
                var color=due.Days<0?Red:due.Days==0?Amber:Muted;
                stack.Children.Add(Label(t.Code+" · "+t.Title,Ink,true));
                stack.Children.Add(Label("Срок "+t.Due.ToString("dd.MM.yyyy")+(due.Days<0?" · просрочено "+(-due.Days)+" дн.":due.Days==0?" · сегодня":"")+(t.Mine?" · моя":"") ,color));
                var done=Button("Завершить (демо)",Accent,BlueBg);
                done.Click+=(s,e)=>{t.Done=true;Local.Log("DEMO complete "+t.Code);CloseMenu();RenderTasks();};
                stack.Children.Add(done);
            }
            if(stack.Children.Count==1)stack.Children.Add(Label("Нет задач",Muted));
            var reset=Button("Вернуть тестовые задачи",Muted,Surface);
            reset.Click+=(s,e)=>{foreach(var task in tasks)task.Done=false;CloseMenu();RenderTasks();};
            stack.Children.Add(reset);
            return new ScrollViewer{Content=stack,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=320};
        }
        private FrameworkElement VisibilityOverview()
        {
            var stack=MenuHeader("Видимость");
            foreach(var key in groups.Keys)
            {
                string group=key;
                var button=Button(group+" ▸",Ink,Surface);
                button.Click+=(s,e)=>{pinned=true;flyoutBody.Child=VisibilityMenu(group);Local.Log("Flyout "+group);};
                stack.Children.Add(button);
            }
            var reset=Button("Сброс видимости",Accent,BlueBg);
            reset.Click+=(s,e)=>{foreach(var items in groups.Values)foreach(var item in items)item.Visible=true;Local.Log("DEMO visibility reset");CloseMenu();};
            stack.Children.Add(reset);
            return new ScrollViewer{Content=stack,MaxHeight=320,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        }
        private FrameworkElement VisibilityMenu(string key)
        {
            var stack=MenuHeader(key);
            if(density==StripDensity.Minimal)
            {
                var back=Button("‹ Все группы",Accent,Surface);
                back.Click+=(s,e)=>{flyoutBody.Child=VisibilityOverview();};
                stack.Children.Add(back);
            }
            var items=groups[key];
            if(key=="Пресеты")
            {
                foreach(var item in items)
                {
                    var b=Button(item.Name,Ink,Surface);
                    b.Click+=(s,e)=>{
                        foreach(var group in groups.Where(g=>g.Key!="Пресеты"))
                            foreach(var x in group.Value)x.Visible=item.Name=="Все включены"||
                                (item.Name=="Без аннотаций"&&group.Key!="Аннотации")||
                                (item.Name=="Только инженерные сети"&&group.Key=="Элементы");
                        Local.Log("DEMO preset "+item.Name);CloseMenu();
                    };stack.Children.Add(b);
                }
                return stack;
            }
            var buttons=new StackPanel{Orientation=Orientation.Horizontal};
            var all=Button("Включить всё",Accent,BlueBg);var none=Button("Выключить всё",Muted,Surface);
            buttons.Children.Add(all);buttons.Children.Add(none);stack.Children.Add(buttons);
            var list=new StackPanel();var checks=new List<CheckBox>();
            foreach(var item in items)
            {
                var check=new CheckBox{Content=item.Name,IsChecked=item.Visible,Foreground=Ink,Margin=new Thickness(6,5,6,5),VerticalContentAlignment=VerticalAlignment.Center};
                check.Checked+=(s,e)=>{item.Visible=true;Local.Log("DEMO visibility "+key+" / "+item.Name+"=on");};
                check.Unchecked+=(s,e)=>{item.Visible=false;Local.Log("DEMO visibility "+key+" / "+item.Name+"=off");};
                list.Children.Add(check);checks.Add(check);
            }
            all.Click+=(s,e)=>{foreach(var c in checks)c.IsChecked=true;};
            none.Click+=(s,e)=>{foreach(var c in checks)c.IsChecked=false;};
            if(items.Count>5)
            {
                var search=new TextBox{Background=Surface,Foreground=Ink,CaretBrush=Ink,BorderBrush=BorderBrushSoft,Margin=new Thickness(3),Padding=new Thickness(5),ToolTip="Поиск по названию"};
                search.TextChanged+=(s,e)=>{foreach(var c in checks)c.Visibility=c.Content.ToString().IndexOf(search.Text,StringComparison.CurrentCultureIgnoreCase)>=0?Visibility.Visible:Visibility.Collapsed;};
                stack.Children.Add(search);
            }
            stack.Children.Add(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=235});
            return stack;
        }
        private void OpenMenu(Button b,Func<FrameworkElement> build,bool pin)
        {
            if(closed||!IsVisible||b==null||build==null)return;
            closeTimer.Stop();
            if(!ReferenceEquals(active,b)||!flyout.IsOpen)
            {
                flyout.IsOpen=false;
                flyoutBody.Child=build();
                flyout.PlacementTarget=b;
                flyout.Placement=top?PlacementMode.Bottom:PlacementMode.Top;
                active=b;
                flyout.IsOpen=true;
                Local.Log("Flyout "+b.Content);
            }
            pinned=pin;
        }
        private void ScheduleClose(){if(!pinned){closeTimer.Stop();closeTimer.Start();}}
        private void CloseMenu()
        {
            openTimer.Stop();closeTimer.Stop();flyout.IsOpen=false;flyout.PlacementTarget=null;flyoutBody.Child=null;
            active=null;pending=null;pendingBuild=null;pinned=false;
        }
        internal void Suspend()
        {
            if(closed)return;
            CloseMenu();if(IsVisible)Hide();lastPlacement="";
        }
        internal void Place(int l,int t,int r,int b)
        {
            if(closed)return;
            int width=r-l,height=b-t;
            if(width<280||height<160||!Native.IsWindow(owner)){Suspend();return;}
            if(taskDate!=DateTime.Today){taskDate=DateTime.Today;CloseMenu();RenderTasks();}
            uint fg=0,own=0;Native.GetWindowThreadProcessId(Native.GetForegroundWindow(),out fg);Native.GetWindowThreadProcessId(owner,out own);
            if(fg!=own&&flyout.IsOpen)CloseMenu();
            var h=new WindowInteropHelper(this).EnsureHandle();
            uint dpi=Native.GetDpiForWindow(owner);
            if(dpi==0)dpi=96;
            int margin=Math.Max(8,(int)Math.Round(12*dpi/96.0));
            int targetWidth=width-2*margin;
            int targetHeight=(int)Math.Ceiling(StripHeight*dpi/96.0);
            int x=l+margin,y=top?t+margin:b-targetHeight-margin;
            string placement=x+","+y+","+targetWidth+","+targetHeight+" dpi="+dpi;
            if(lastPlacement!=placement||!IsVisible)
            {
                CloseMenu();
                if(!IsVisible)Show();
                if(!Native.SetWindowPos(h,IntPtr.Zero,x,y,targetWidth,targetHeight,Native.NoActivateNoZOrder))
                    throw new System.ComponentModel.Win32Exception(System.Runtime.InteropServices.Marshal.GetLastWin32Error());
                lastPlacement=placement;
                Local.Log("Position "+placement);
            }
        }
    }
}
