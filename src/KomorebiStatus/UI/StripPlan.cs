using KomorebiStatus.Komorebi;

namespace KomorebiStatus.UI;

internal sealed record StripPlan(int[] Visible, int[] Lengths, int LayoutLength,
    int StackLength, int MoreLength, int BadgeLength, int LauncherLength)
{
    public const int SeparatorLength = 13;
    public const int IconLength = 28;
    public bool Collapsed => Visible.Length > Lengths.Length;
    public int Length => LauncherLength != 0 ? LauncherLength : Lengths.Sum() + LayoutLength +
        StackLength + 2 * SeparatorLength + MoreLength + BadgeLength;

    public static int OfflineLength(int available, bool vertical) => !vertical && available >= 152 ? 152 : 32;

    public static string Name(Preferences preferences, Workspace ws, int index) =>
        preferences.Numbered ? (index + 1).ToString() : ws.Name;

    public static StripPlan Fit(MonitorState screen, Preferences prefs, bool preview, int available, bool vertical = false)
    {
        int[] visible = Enumerable.Range(0, screen.Workspaces.Length).Where(i => !prefs.HideEmpty ||
            i == screen.Active || screen.Workspaces[i].WindowCount > 0).ToArray();
        int badge = preview ? (vertical ? 32 : 48) : 0;
        int budget = available - 2 * SeparatorLength - badge;
        int minStack = vertical || prefs.Compact ? IconLength : 62;
        int minLayout = vertical ? 32 : 34;
        if (budget < minStack + minLayout + (vertical ? 26 : 32))
            return new(visible, [], 0, 0, 0, 0, Math.Min(available, vertical ? 90 : 112));

        int[] lengths = visible.Select(i =>
        {
            if (vertical) return prefs.Compact ? 26 : 32;
            var name = Name(prefs, screen.Workspaces[i], i);
            int estimate = name.Take(12).Sum(c => c switch
            {
                'I' or 'i' or 'l' => 4, >= '\u2e80' => 14, 'W' or 'M' => 12, _ => 8
            });
            return Math.Clamp(estimate + 14, prefs.Compact ? 25 : 31, prefs.Compact ? 48 : 88);
        }).ToArray();
        int workspaceRoom = budget - minStack - minLayout;
        if (lengths.Sum() > workspaceRoom)
        {
            if (visible.Length * 23 <= workspaceRoom)
            {
                int cap = workspaceRoom / visible.Length;
                lengths = lengths.Select(w => Math.Min(w, cap)).ToArray();
            }
            else lengths = [Math.Min(vertical ? 32 : 72, workspaceRoom)];
        }

        int remaining = budget - lengths.Sum();
        if (vertical)
        {
            // Side taskbars keep icons upright. Reserve a settings button when
            // possible, then fit whole stack items before adding the layout caption.
            int menu = !prefs.Compact && remaining >= minStack + minLayout + 30 ? 30 : 0;
            int icons = Math.Min((remaining - minLayout - menu) / IconLength, Math.Max(1, screen.Current.Stack.Length));
            int glyph = !prefs.Compact && remaining - menu - icons * IconLength >= 50 ? 50 : minLayout;
            return new(visible, lengths, glyph, icons * IconLength, menu, badge, 0);
        }
        int layout = !prefs.Compact && remaining >= minStack + 90 ? 86 : minLayout;
        remaining -= layout;
        int more = !prefs.Compact && remaining >= 126 ? 30 : 0;
        // Compact stacks use a whole number of icons, with one slot for an empty workspace.
        int stack = prefs.Compact
            ? IconLength * Math.Min(remaining / IconLength, Math.Max(1, screen.Current.Stack.Length))
            : Math.Min(remaining - more, prefs.ShowTitle ? 276 : 82);
        return new(visible, lengths, layout, stack, more, badge, 0);
    }
}
