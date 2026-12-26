using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Effects;
using KomorebiStatus.Komorebi;
using KomorebiStatus.Shell;
using static KomorebiStatus.UI.Visuals;

namespace KomorebiStatus.UI;

internal sealed class PanelContent(StatusModel model, Palette p, Action<Tab> navigate, Action close, Action exit, bool vertical)
{
    private const double InnerWidth = 318;
    private Preferences Prefs => model.Preferences;

    public FrameworkElement Render(Tab tab, MonitorState? screen, double maxHeight)
    {
        var main = Column();
        if (screen != null && model.State?.Paused == false)
        {
            var tabs = Row();
            foreach (Tab item in Enum.GetValues<Tab>())
            {
                string text = item switch
                {
                    Tab.Workspaces => "工作区", Tab.Layouts => "布局", Tab.Stack => "堆叠", _ => "设置"
                };
                bool selected = tab == item;
                var brush = selected ? p.Accent : p.Muted;
                var label = item == Tab.Settings ? Symbol("\uE713", brush, 16) : Label(text, brush, 13, true);
                tabs.Children.Add(Button(label, text, () => navigate(item),
                    item == Tab.Settings ? 36 : 90, 32, selected ? p.Tint : null,
                    item == Tab.Settings ? "设置" : null).Space(0,0,3));
            }
            main.Children.Add(tabs);
            main.Children.Add(Line());
        }
        else tab = Tab.Settings;

        main.Children.Add(tab switch
        {
            Tab.Workspaces => WorkspaceList(screen!),
            Tab.Layouts => LayoutPicker(screen!),
            Tab.Stack => StackList(screen!),
            _ => Settings(screen)
        });
        var outer = new Grid { Width = InnerWidth + 28, Margin = new(10), UseLayoutRounding = true };
        outer.Children.Add(new Border
        {
            CornerRadius = new(12), Background = p.Surface,
            Effect = new DropShadowEffect { ShadowDepth = 2, Opacity = .24, BlurRadius = 12, Color = Colors.Black }
        });
        outer.Children.Add(new Border
        {
            CornerRadius = new(12), Background = p.Surface, BorderBrush = p.Rule,
            BorderThickness = new(1), Padding = new(13, 12, 13, 12),
            Child = new ScrollViewer
            {
                Content = main, MaxHeight = Math.Max(120, maxHeight - 50),
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false
            }
        });
        return outer;
    }

    private Border Line() => new Border { Height = 1, Background = p.Rule }.Space(0,10,0,10);

    private void Run(MonitorState screen, Command action)
    {
        close();
        model.Dispatch(screen, action);
    }

    private Button Tile(FrameworkElement content, string name, Action action, bool active,
        double height, string? tip = null)
    {
        var button = Button(content, name, action, height:height, background:active ? p.Tint : p.Card, tip:tip);
        button.BorderBrush = active ? p.Accent : p.Rule;
        button.BorderThickness = new(.8);
        return button;
    }

    private Button Choice(string text, Action action, bool selected = false, bool enabled = true, string? tip = null)
    {
        var button = Tile(Label(text, selected ? p.Accent : p.Text, 12, selected),
            text, action, selected, 32, tip);
        button.IsEnabled = enabled;
        return button;
    }

    private static UniformGrid Across(params Button[] items)
    {
        var row = new UniformGrid { Columns = items.Length, Margin = new(-3,0,-3,0) };
        foreach (var button in items) row.Children.Add(button.Space(3,0,3));
        return row;
    }

    private static ScrollViewer List(StackPanel items) => new()
    {
        Content = items, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 330,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false
    };

    private FrameworkElement WorkspaceList(MonitorState screen)
    {
        var rows = Column();
        for (int i = 0; i < screen.Workspaces.Length; i++)
        {
            int index = i;
            var ws = screen.Workspaces[index];
            bool active = index == screen.Active;
            var color = active ? p.Accent : p.Text;
            var name = Label(StripPlan.Name(Prefs,ws,i), color, 13, true, 56);
            var caption = Label(ws.Current?.Label ?? "空工作区", ws.Current != null ? p.Muted : p.Hint, 12, false, 152);
            var content = Row(Dot(active ? p.Accent : ws.WindowCount == 0 ? p.Rule : p.Hint, 5).Space(9,0,11),
                name, caption, Label(ws.WindowCount.ToString(), p.Muted, 12, false, 24).Space(8),
                new LayoutGlyph(ws.Mode, active ? p.Accent : p.Hint, 18, 14));
            var target = Button(content, $"切换到工作区 {ws.Name}", () => Run(screen, new(Operation.Workspace, index)),
                height:36, background:active ? p.Tint : null,
                tip:$"{ws.Name}  ·  {Layout.Display(ws.Mode)}  ·  {ws.WindowCount} 个窗口");
            target.HorizontalContentAlignment = HorizontalAlignment.Left;
            rows.Children.Add(target.Space(0,0,0,2));
            if (active && screen.Workspaces.Length > 8)
                target.Loaded += (_, _) => target.BringIntoView();
        }
        var body = Column(List(rows));
        if (!model.IsPreview)
        {
            body.Children.Add(Line());
            body.Children.Add(Row(Label("Shift + 点击任务栏工作区可发送当前组", p.Muted, 11, false, 214),
                Button(Label("＋ 新工作区", p.Accent, 12, true), "新建工作区",
                    () => Run(screen, new(Operation.NewWorkspace)), 104, 32, p.Tint)));
        }
        return body;
    }

    private FrameworkElement LayoutPicker(MonitorState screen)
    {
        var ws = screen.Current;
        var grid = new UniformGrid { Columns = 3, Margin = new(-3,-3,-3,0) };
        foreach (var option in Layout.All)
        {
            bool current = ws.Mode == option.Key;
            var ink = current ? p.Accent : p.Text;
            var name = Label(option.Label, ink, 12, current);
            name.HorizontalAlignment = HorizontalAlignment.Center;
            var content = Column(new LayoutGlyph(option.Key, current ? p.Accent : p.Muted, 33, 24), name.Space(0,6));
            grid.Children.Add(Tile(content, $"切换布局 {option.Label}",
                () => Run(screen, new(Operation.Layout, Key:option.Key)),
                current, 68, $"{option.Description}  ·  {option.Key}").Space(3,3,3,3));
        }
        return Column(grid, Line(), Across(
            Choice(ws.Tiled ? "关闭平铺" : "开启平铺", () => Run(screen, new(Operation.Tiling)), !ws.Tiled),
            Choice(ws.Monocle ? "退出独占" : "独占模式", () => Run(screen, new(Operation.Monocle)),
                ws.Monocle, ws.CanStack, "仅显示当前容器 · Monocle"),
            Choice(ws.FloatingLayer ? "回到平铺层" : "切到浮动层",
                () => Run(screen, new(Operation.Layer)), ws.FloatingLayer, tip:"切换平铺窗口和浮动窗口的焦点层")));
    }

    private FrameworkElement StackList(MonitorState screen)
    {
        var ws = screen.Current;
        var body = Column();
        string heading = ws.IsFloating ? "浮动窗口" : ws.Maximized ? "最大化窗口" :
            ws.Stack.Length > 1 ? $"当前堆叠  ·  {ws.Active + 1} / {ws.Stack.Length}" : "当前窗口";
        var header = Row(Label(heading, p.Text, 14, true, 212).Space(5));
        if (ws.CanStack && !ws.Monocle)
        {
            var label = ws.Locked ? "解除锁定" : "锁定位置";
            var ink = ws.Locked ? p.Accent : p.Muted;
            header.Children.Add(Button(Row(Symbol(ws.Locked ? "\uE72E" : "\uE785", ink, 13),
                Label(label, ink, 12).Space(6)), label, () => Run(screen, new(Operation.Lock)),
                100, 30, ws.Locked ? p.Tint : null, "锁定当前容器，防止其位置被其他窗口改变"));
        }
        body.Children.Add(header.Space(0,0,0,6));
        var rows = Column();
        for (int i = 0; i < ws.Stack.Length; i++)
        {
            int index = i;
            var item = ws.Stack[index];
            bool selected = index == ws.Active;
            var caption = Column(Label(item.Label, selected ? p.Accent : p.Text, 13, selected, 203));
            if (item.App.Length > 0 && item.App != item.Label)
                caption.Children.Add(Label(item.App, p.Muted, 11, false, 203).Space(0,1));
            var row = Row(Label((i+1).ToString(), p.Muted, 12, false, 23).Space(10),
                WindowIcons.View(item, p.Text, 20), caption.Space(11));
            if (selected) row.Children.Add(Symbol("\uE73E", p.Accent, 14).Space(5));
            var button = Button(row, $"选择堆叠窗口 {i+1} {item.Label}", () =>
            {
                if (ws.CanStack) Run(screen, new(Operation.Stack, index));
                else close();
            }, height:50, background:selected ? p.Tint : null, tip:item.Label);
            button.HorizontalContentAlignment = HorizontalAlignment.Left;
            rows.Children.Add(button.Space(0,0,0,2));
            if (selected && ws.Stack.Length > 6)
                button.Loaded += (_, _) => button.BringIntoView();
        }
        if (ws.Stack.Length == 0)
            rows.Children.Add(Label("此工作区中没有聚焦的窗口。", p.Muted).Space(5,12,0,18));
        body.Children.Add(List(rows));
        if (!model.IsPreview && ws.CanStack && !ws.Monocle)
        {
            body.Children.Add(Line());
            body.Children.Add(Across(
                Choice("全部堆叠", () => Run(screen, new(Operation.StackAll)), enabled:ws.WindowCount > ws.Stack.Length,
                    tip:"将此工作区的平铺窗口放入一个堆叠"),
                Choice("移出当前", () => Run(screen, new(Operation.Unstack)), enabled:ws.Stack.Length > 1,
                    tip:"将当前窗口从堆叠中移出"),
                Choice("拆分堆叠", () => Run(screen, new(Operation.UnstackAll)), enabled:ws.Stack.Length > 1,
                    tip:"将当前堆叠拆为单独的容器")));
        }
        return body;
    }

    private FrameworkElement Settings(MonitorState? screen)
    {
        var state = model.State;
        bool paused = state?.Paused == true;
        string status = model.IsPreview ? "预览模式" : model.Starting ? "正在连接" :
            screen == null ? "未连接" : paused ? "已暂停" : "已连接";
        var body = Column(Row(new LayoutGlyph("VerticalStack", p.Accent, 21,17),
            Label("Komorebi Status", p.Text, 15, true, 200).Space(9),
            Dot(screen == null || paused || model.IsPreview ? p.Warning : p.Success, 6),
            Label(status, p.Muted, 12).Space(7)).Space(4,3,0,4));
        if (screen == null)
        {
            body.Children.Add(Label("使用现有配置启动，不加载官方 bar。", p.Muted, 12).Space(4,7,0,10));
            var start = Button(Label("启动 komorebi", p.OnAccent, 12, true), "启动 komorebi",
                () => { close(); _ = model.StartAsync(false); }, height:35, background:p.Accent);
            var both = Button(Label("同时启动 whkd", p.Accent, 12, true), "启动 komorebi 和 whkd",
                () => { close(); _ = model.StartAsync(true); }, height:35, background:p.Tint);
            start.IsEnabled = both.IsEnabled = !model.Starting;
            body.Children.Add(Across(start, both));
        }
        else
        {
            string pauseLabel = paused ? "恢复窗口管理" : "暂停窗口管理";
            var pause = Choice(pauseLabel, () => Run(screen, new(Operation.Pause)), paused);
            var item = model.IsPreview
                ? Choice("退出预览", () => { close(); model.TogglePreview(); })
                : Choice("查看工作区", () => navigate(Tab.Workspaces), enabled:!paused);
            body.Children.Add(Across(pause, item).Space(-3,10,-3));
        }
        body.Children.Add(Line());
        body.Children.Add(Selector("位置", vertical ? ["自动", "靠上", "靠下"] : ["自动", "靠左", "靠右"], (int)Prefs.Position,
            i => model.Configure(Prefs with { Position = (Anchor)i })));
        body.Children.Add(Selector("外观", ["跟随", "浅色", "深色"], (int)Prefs.Theme,
            i => model.Configure(Prefs with { Theme = (Theme)i })).Space(0,6));
        body.Children.Add(Line());
        body.Children.Add(Switch("隐藏空工作区", Prefs.HideEmpty, () => Prefs with { HideEmpty = !Prefs.HideEmpty }));
        body.Children.Add(Switch("用数字代替工作区名称", Prefs.Numbered, () => Prefs with { Numbered = !Prefs.Numbered }));
        body.Children.Add(Switch("显示窗口标题", Prefs.ShowTitle, () => Prefs with { ShowTitle = !Prefs.ShowTitle }));
        body.Children.Add(Switch("紧凑模式", Prefs.Compact, () => Prefs with { Compact = !Prefs.Compact }));
        body.Children.Add(Line());
        var footer = Row();
        if (screen == null)
            footer.Children.Add(Button(Label("试用预览", p.Accent, 12), "试用预览",
                () => { close(); model.TogglePreview(); }, 109, 30));
        else footer.Children.Add(Label("退出不会停止 komorebi", p.Muted, 11, false, 204).Space(5));
        var quit = Button(Row(Symbol("\uE7E8", p.Muted, 13), Label("退出小工具", p.Muted, 12).Space(7)),
            "退出小工具", () => { close(); exit(); }, 109, 30);
        if (screen == null) quit.Space(100);
        footer.Children.Add(quit);
        body.Children.Add(footer);
        return body;
    }

    private StackPanel Selector(string name, string[] labels, int current, Action<int> change)
    {
        var row = Row(Label(name, p.Text, 13, false, 91).Space(5));
        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            var ink = current == i ? p.Accent : p.Muted;
            row.Children.Add(Button(Label(labels[i], ink, 12, current == i), $"{name} {labels[i]}",
                () => change(index), 72, 30, current == i ? p.Tint : null).Space(2));
        }
        return row;
    }

    private Button Switch(string text, bool on, Func<Preferences> update)
    {
        var knob = Dot(on ? p.OnAccent : p.Card, 12);
        knob.HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        var track = new Border
        {
            Background = on ? p.Accent : p.Hint, CornerRadius = new(10), Padding = new(3),
            Width = 34, Height = 18, Child = knob
        };
        return Button(Row(Label(text, p.Text, 13, false, 272), track),
            $"{text}，{(on ? "开" : "关")}", () => model.Configure(update()), height:34);
    }
}
