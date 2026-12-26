namespace KomorebiStatus.Komorebi;

/// <summary>A local interactive sample. No window handles or commands leave this mode.</summary>
internal static class Preview
{
    public static Desktop Create()
    {
        Workspace Example(string name, string layout, int selected, params ClientWindow[] windows) =>
            new(name, layout, true, false, false, false, windows.Length, windows, selected);
        Workspace[] spaces =
        [
            Example("I", "BSP", 1, new(0, "项目文件", "文件资源管理器"),
                new(0, "README.md — Code", "Code"), new(0, "PowerShell", "终端")),
            Example("II", "VerticalStack", 0, new ClientWindow(0, "komorebi 文档", "浏览器")),
            Example("III", "HorizontalStack", 0),
            Example("IV", "UltrawideVerticalStack", 0, new(0, "设计草稿", "画图"), new(0, "参考笔记", "记事本")),
            Example("V", "Rows", 0),
            Example("VI", "Grid", 0),
            Example("VII", "RightMainVerticalStack", 0)
        ];
        return new([new(0, 0, 0, 0, 0, 0, spaces, 0)], 0, false, false);
    }

    public static Desktop Apply(Desktop before, Command command)
    {
        var screen = before.Focused;
        if (Commands.Build(before, screen, command).Count == 0) return before;
        if (command.Op == Operation.Pause) return before with { Paused = !before.Paused };
        if (command.Op == Operation.Workspace)
            return before with { Monitors = [screen with { Active = command.Index }] };

        var spaces = screen.Workspaces.ToArray();
        var ws = screen.Current;
        spaces[screen.Active] = command.Op switch
        {
            Operation.Layout => ws with { Layout = command.Key!, Monocle = false, Tiled = true },
            Operation.Stack => ws with { Active = command.Index },
            Operation.Tiling => ws with { Tiled = !ws.Tiled },
            Operation.Monocle => ws with { Monocle = !ws.Monocle },
            Operation.Lock => ws with { Locked = !ws.Locked },
            Operation.Layer => ws with { FloatingLayer = !ws.FloatingLayer },
            _ => ws
        };
        return before with { Monitors = [screen with { Workspaces = spaces }] };
    }
}
