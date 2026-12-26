using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using KomorebiStatus.Komorebi;
using KomorebiStatus.Shell;
using static KomorebiStatus.UI.Visuals;

namespace KomorebiStatus.UI;

internal enum Tab { Workspaces, Layouts, Stack, Settings }

internal sealed class Strip(StatusModel model, Palette colors, TaskbarInfo bar, Action<Tab, FrameworkElement> open)
{
    private readonly Preferences _prefs = model.Preferences;

    public FrameworkElement Create(MonitorState? screen, int available, int thickness)
    {
        bool side = bar.Vertical;
        var body = Axis();
        // Rounding each stacked button independently accumulates several pixels
        // at 125/175%. Keep the logical lengths and let the root snap the drawing.
        if (side) body.UseLayoutRounding = false;
        int cross = side && !_prefs.Compact ? Math.Max(20, thickness - 4) : Math.Min(32, thickness);
        string Name(Workspace workspace, int index)
        {
            string name = StripPlan.Name(_prefs, workspace, index);
            if (!side) return name;
            // Prefer a stable workspace number over a column of identical ellipses.
            var text = Label(name, colors.Text, 13, true);
            text.Measure(new Size(double.PositiveInfinity, 32));
            return text.DesiredSize.Width <= cross - 4 ? name : (index + 1).ToString();
        }
        bool paused = model.State?.Paused == true;
        void Show(Tab tab, FrameworkElement trigger) => open(paused ? Tab.Settings : tab, trigger);
        void Do(Command command)
        {
            if (screen == null) return;
            if (paused && command.Op != Operation.Pause) { open(Tab.Settings, body); return; }
            model.Dispatch(screen, command);
        }

        body.MouseRightButtonUp += (_, e) => { e.Handled = true; open(Tab.Settings, body); };
        if (screen == null)
        {
            string status = model.Starting ? "正在连接…" : "启动 komorebi";
            var line = Row(new LayoutGlyph("VerticalStack", colors.Accent, 19, 16));
            int length = StripPlan.OfflineLength(available, side);
            if (length >= 152)
            {
                line.Children.Add(Label(status, colors.Text, 13, true).Space(9));
                line.Children.Add(Symbol("\uE70E", colors.Muted, 10).Space(9));
            }
            body.Children.Add(StripButton(line, status, button => open(Tab.Settings, button),
                length, cross, tip:"komorebi 尚未连接，点击查看启动选项"));
            return body;
        }

        var plan = StripPlan.Fit(screen, _prefs, model.IsPreview, available, side);
        var ws = screen.Current;
        string mode = paused ? "Paused" : ws.Mode;
        string stackNumber = $"{ws.Active + 1}/{ws.Stack.Length}";
        string currentName = Name(ws, screen.Active);
        string layoutLabel = Layout.Display(mode);
        string detail = $"工作区 {ws.Name}  ·  {layoutLabel}  ·  {ws.WindowCount} 个窗口";
        if (plan.LauncherLength != 0)
        {
            var single = Axis(Label(model.IsPreview ? "预" : currentName, colors.OnAccent, 13, true));
            single.MaxWidth = side ? cross - 4 : plan.LauncherLength - 6;
            if (plan.LauncherLength >= (side ? 52 : 82))
                single.Children.Add(Along(new LayoutGlyph(mode, colors.OnAccent, 17, 14), 8));
            if (plan.LauncherLength >= (side ? 78 : 105) && ws.Current != null)
            {
                if (side || _prefs.Compact)
                    single.Children.Add(Along(WindowIcons.View(ws.Current, colors.OnAccent, 16), 8));
                else if (ws.Stack.Length > 1)
                    single.Children.Add(Label(stackNumber, colors.OnAccent, 11).Space(8));
            }
            body.Children.Add(StripButton(single, detail, button => Show(Tab.Workspaces, button), plan.Length, cross,
                colors.Accent, detail));
            return body;
        }

        if (model.IsPreview)
        {
            var badge = Label(side && cross < 26 ? "预" : "预览", colors.Warning, 12, true);
            body.Children.Add(StripButton(badge, "退出预览", _ => model.TogglePreview(),
                plan.BadgeLength, cross, tip:"模拟数据 · 点击退出预览"));
        }

        var workspaces = Axis();
        if (plan.Collapsed)
        {
            var row = Row(Label(currentName, colors.OnAccent, 13, true));
            if (!side) row.Children.Add(Symbol("\uE70E", colors.OnAccent, 9).Space(5));
            row.MaxWidth = (side ? cross : plan.Lengths[0]) - 4;
            workspaces.Children.Add(StripButton(row, detail, button => Show(Tab.Workspaces, button),
                plan.Lengths[0], cross, colors.Accent, detail));
        }
        else
        {
            for (int slot = 0; slot < plan.Visible.Length; slot++)
            {
                int index = plan.Visible[slot];
                var space = screen.Workspaces[index];
                bool selected = index == screen.Active;
                string name = Name(space, index);
                int length = plan.Lengths[slot];
                var ink = selected ? colors.OnAccent : space.WindowCount > 0 ? colors.Text : colors.Muted;
                var label = Label(name, ink, 13, selected || space.WindowCount > 0);
                label.MaxWidth = side ? cross - 4 : length - 6;
                label.HorizontalAlignment = HorizontalAlignment.Center;
                var mark = new Grid { Height = side ? length - 2 : cross, Width = side ? cross : length - 2 };
                mark.Children.Add(label);
                if (!selected && space.WindowCount > 0)
                {
                    var dot = Dot(colors.Accent, 3).Space(0, 0, 0, side ? 1 : 3);
                    if (side) label.Margin = new(0, 0, 0, 3);
                    dot.VerticalAlignment = VerticalAlignment.Bottom;
                    mark.Children.Add(dot);
                }
                string hint = $"{space.Name}  ·  {Layout.Display(space.Mode)}  ·  {space.WindowCount} 个窗口";
                var target = StripButton(mark, $"工作区 {hint}", button =>
                {
                    if (selected) Show(Tab.Workspaces, button);
                    else if (!model.IsPreview && Keyboard.Modifiers == ModifierKeys.Shift)
                        Do(new(Operation.SendToWorkspace, index));
                    else Do(new(Operation.Workspace, index));
                }, length - 2, cross, selected ? colors.Accent : null,
                    hint + (selected ? "\n点击查看全部工作区" : "\n点击切换  ·  滚轮浏览"));
                workspaces.Children.Add(Along(target, 1, 1));
            }
        }
        Wheel(workspaces, step =>
        {
            int slot = Array.IndexOf(plan.Visible, screen.Active);
            Do(new(Operation.Workspace, plan.Visible[Layout.Wrap(slot + step, plan.Visible.Length)]));
        });
        body.Children.Add(workspaces);
        body.Children.Add(Separator(colors, side));

        var layout = Axis(new LayoutGlyph(mode, paused ? colors.Warning : colors.Accent));
        if (plan.LayoutLength > 40)
        {
            var label = Label(side && paused ? "暂停" : layoutLabel, colors.Text, side ? 11 : 13, true);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            if (side) label.Measure(new Size(double.PositiveInfinity, 24));
            else label.MaxWidth = 44;
            if (!side || label.DesiredSize.Width <= cross - 2)
                layout.Children.Add(Along(label, side ? 3 : 7));
            if (!side) layout.Children.Add(Symbol("\uE70E", colors.Muted, 9).Space(6));
        }
        string layoutHint = layoutLabel == ws.Layout
            ? Layout.All.FirstOrDefault(l => l.Key == ws.Layout)?.Description ?? layoutLabel
            : layoutLabel;
        var layoutButton = StripButton(layout, $"布局 {layoutLabel}", button => Show(Tab.Layouts, button),
            plan.LayoutLength, cross, tip:paused ? "已暂停 · 点击打开恢复选项" :
            $"{layoutHint}  ·  {ws.Layout}\n点击选择布局，滚轮切换");
        Wheel(layoutButton, step => Do(new(Operation.Layout, Key:Layout.Next(ws.Layout, step))));
        body.Children.Add(layoutButton);
        body.Children.Add(Separator(colors, side));

        var group = Axis();
        bool iconStack = side || _prefs.Compact;
        // Keep the selected icon visible even when a stack is too large to fit.
        const int slotLength = StripPlan.IconLength;
        int slots = iconStack
            ? Math.Min(ws.Stack.Length, plan.StackLength / slotLength)
            : ws.Stack.Length > 1 && plan.StackLength >= 160
                ? Math.Min(ws.Stack.Length, Math.Min(4, (plan.StackLength - 94) / slotLength)) : 0;
        int first = Math.Clamp(ws.Active - slots / 2, 0, ws.Stack.Length - slots);
        for (int i = first; i < first + slots; i++)
        {
            int index = i;
            var window = ws.Stack[i];
            bool selected = index == ws.Active;
            bool highlight = selected && ws.Stack.Length > 1;
            FrameworkElement content = WindowIcons.View(window, colors.Text, iconStack ? 18 : 16);
            if (side && !_prefs.Compact && _prefs.ShowTitle && cross >= 88)
                content = Row(content, Label(window.Label, colors.Text, 12, selected, cross - 38).Space(7));
            string hint = selected ? $"{window.Label}\n点击展开堆叠" : window.Label;
            if (side && ws.Stack.Length > 1)
                hint = $"{window.Label}\n堆叠 {i+1}/{ws.Stack.Length}  ·  {(selected ? "点击展开" : "点击切换")}";
            var item = StripButton(content, $"聚焦堆叠窗口 {i+1} {window.Label}", button =>
            {
                if (selected) Show(Tab.Stack, button);
                else Do(new(Operation.Stack, index));
            }, slotLength - 2, cross, highlight ? colors.Tint : null, hint);
            if (highlight)
            {
                item.BorderBrush = colors.Accent;
                item.BorderThickness = new(1);
            }
            group.Children.Add(Along(item, 1, 1));
        }
        if (iconStack)
        {
            if (slots == 0)
                group.Children.Add(StripButton(Symbol("\uE737", colors.Hint, 16), "空工作区",
                    button => Show(Tab.Stack, button), plan.StackLength, cross, tip:"当前工作区没有窗口"));
        }
        else
        {
            group.Children.Add(StackLabel(ws, slots, plan.StackLength, cross, button => Show(Tab.Stack, button)));
        }
        if (ws.Stack.Length > 1)
            Wheel(group, step => Do(new(Operation.Stack, Layout.Wrap(ws.Active + step, ws.Stack.Length))));
        body.Children.Add(group);
        if (plan.MoreLength > 0)
            body.Children.Add(StripButton(Symbol("\uE712", colors.Muted, 16), "更多选项",
                button => open(Tab.Settings, button), plan.MoreLength, cross, tip:"设置与更多操作"));
        return body;
    }

    private Button StackLabel(Workspace ws, int slots, int width, int h, Action<Button> show)
    {
        string stackNumber = $"{ws.Active + 1}/{ws.Stack.Length}";
        int labelWidth = width - slots * StripPlan.IconLength;
        var stack = Row();
        bool showTitle = width >= 110;
        if (slots == 0 && showTitle)
        {
            if (ws.Current == null) stack.Children.Add(Symbol("\uE737", colors.Hint, 16));
            else stack.Children.Add(WindowIcons.View(ws.Current, colors.Text, 17));
        }
        else if (slots == 0) stack.Children.Add(Symbol("\uE81E", colors.Text));
        if (ws.Stack.Length > 1)
            stack.Children.Add(Label(stackNumber, colors.Accent, 12, true).Space(7));
        if (ws.Locked || ws.FloatingLayer || ws.IsFloating || ws.Maximized)
            stack.Children.Add(Symbol(ws.Locked ? "\uE72E" : ws.Maximized ? "\uE922" : "\uE8A7",
                colors.Accent, 12).Space(6));
        if (showTitle)
        {
            stack.Measure(new Size(double.PositiveInfinity, h));
            var title = Label(ws.Current?.Label ?? "空工作区", ws.Current == null ? colors.Hint : colors.Text,
                13, false, Math.Max(0, labelWidth - stack.DesiredSize.Width - 20));
            stack.Children.Add(title.Space(8));
        }
        else if (ws.Stack.Length <= 1 && !ws.Locked && !ws.FloatingLayer)
            stack.Children.Add(Label($"{ws.Stack.Length}", colors.Text, 12).Space(6));
        string stackHint = ws.Current == null ? "当前工作区没有窗口" :
            $"{ws.Current.Label}\n堆叠 {stackNumber}  ·  点击展开{(ws.Stack.Length > 1 ? "，滚轮切换" : "")}";
        return StripButton(stack, $"堆叠 {stackHint}", show, labelWidth, h, tip:stackHint);
    }

    private StackPanel Axis(params UIElement[] items) => bar.Vertical ? Column(items) : Row(items);

    private T Along<T>(T child, int before, int after = 0) where T : FrameworkElement =>
        bar.Vertical ? child.Space(0, before, 0, after) : child.Space(before, 0, after);

    private Button StripButton(UIElement content, string name, Action<Button> action, double length,
        double thickness, System.Windows.Media.Brush? background = null, string? tip = null)
    {
        var button = Visuals.Button(content, name, action, bar.Vertical ? thickness : length,
            bar.Vertical ? length : thickness, background, tip);
        if (tip != null)
            button.ToolTip = TaskbarTip.Create(button, tip, colors, bar);
        return button;
    }

    private static void Wheel(UIElement target, Action<int> action)
    {
        int accumulated = 0;
        target.PreviewMouseWheel += (_, e) =>
        {
            e.Handled = true;
            accumulated += e.Delta;
            if (Math.Abs(accumulated) < Mouse.MouseWheelDeltaForOneLine) return;
            action(-Math.Sign(accumulated));
            accumulated = 0;
        };
    }
}
