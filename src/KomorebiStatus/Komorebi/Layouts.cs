namespace KomorebiStatus.Komorebi;

internal record Layout(string Key, string Label, string Description)
{
    public static readonly Layout[] All =
    [
        new("BSP", "BSP", "二分平铺"),
        new("Columns", "分栏", "等宽列"),
        new("Rows", "分行", "等高行"),
        new("VerticalStack", "左主", "主窗口在左，其余纵向排列"),
        new("HorizontalStack", "上主", "主窗口在上，其余横向排列"),
        new("RightMainVerticalStack", "右主", "主窗口在右，其余纵向排列"),
        new("UltrawideVerticalStack", "居中", "主窗口居中，两侧纵向排列"),
        new("Grid", "网格", "网格平铺"),
        new("Scrolling", "滚动", "可水平滚动的列")
    ];

    public static string Display(string key) => key switch
    {
        "Monocle" => "独占",
        "Floating" => "浮动",
        "Paused" => "已暂停",
        "Custom" => "自定义",
        _ => All.FirstOrDefault(l => l.Key == key)?.Label ?? key
    };

    public static int Wrap(int value, int count) => (value % count + count) % count;
    public static string Next(string key, int step)
    {
        int index = Array.FindIndex(All, l => l.Key == key);
        return All[Wrap(index < 0 ? (step > 0 ? 0 : -1) : index + step, All.Length)].Key;
    }
}
