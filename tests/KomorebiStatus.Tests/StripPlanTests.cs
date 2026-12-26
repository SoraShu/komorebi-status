using KomorebiStatus.Komorebi;
using KomorebiStatus.UI;

namespace KomorebiStatus.Tests;

internal static partial class Tests
{
    private static void StripPlanTests()
    {
        var desktop = Preview.Create();
        var screen = desktop.Focused;
        var prefs = new Preferences();
        var selectedEmpty = screen with { Active = 2 };
        var hidden = StripPlan.Fit(selectedEmpty, prefs with { HideEmpty = true }, false, 600);
        Check(hidden.Visible.SequenceEqual([0,1,2,3]), "hide empty except selected");
        Check(StripPlan.Fit(screen, prefs, false, 88).LauncherLength == 88, "tiny gap stays operable");
        Check(StripPlan.Fit(screen, prefs, false, 211).Collapsed, "collapse names into picker");
        var compact = prefs with { Compact = true };
        Check(StripPlan.Fit(screen, compact, false, 660).StackLength == 3 * StripPlan.IconLength, "compact width for three icons");
        Check(StripPlan.Fit(screen with { Active = 1 }, compact, false, 660).StackLength == StripPlan.IconLength,
            "compact width for one window");
        var longStack = screen.Current with { Stack = Enumerable.Repeat(screen.Current.Stack[0], 15).ToArray(), Active = 14 };
        var packed = screen with { Workspaces = [longStack] };
        Check(StripPlan.Fit(packed, compact, false, 660).StackLength == 15 * StripPlan.IconLength, "all compact icons when space permits");
        var narrow = StripPlan.Fit(packed, compact, false, 190);
        Check(narrow.StackLength >= StripPlan.IconLength && narrow.StackLength % StripPlan.IconLength == 0 && narrow.Length <= 190,
            "only whole icons in a constrained compact stack");
        Check(StripPlan.Name(prefs with { Numbered = true }, screen.Current, 5) == "6", "numeric workspace labels");
        var many = screen with
        {
            Workspaces = Enumerable.Range(0,51).Select(i => screen.Current with { Name = $"开发工作区 # {i}" }).ToArray()
        };
        foreach (bool side in new[] { true, false })
        foreach (bool preview in new[] { true, false })
        foreach (var sample in new[] { screen, many, selectedEmpty })
        foreach (var settings in new[] { prefs, prefs with { Compact = true }, prefs with { ShowTitle = false }, prefs with { HideEmpty = true } })
        for (int budget = 32; budget <= 1366; budget++)
        {
            var plan = StripPlan.Fit(sample, settings, preview, budget, side);
            if (plan.Length > budget || plan.Length <= 0 || !plan.Visible.Contains(sample.Active) ||
                (side && plan.LauncherLength == 0 && (plan.StackLength < StripPlan.IconLength ||
                    plan.StackLength % StripPlan.IconLength != 0 || plan.LayoutLength < 32)))
                throw new Exception($"Bad strip @ {budget}, length={plan.Length}, side={side}");
        }
        Check(true, "64,080 horizontal and vertical responsive layouts");
        var paused = Preview.Apply(desktop, new(Operation.Pause));
        Check(Preview.Apply(paused, new(Operation.Workspace, 2)).Focused.Active == screen.Active, "pause blocks navigation");
        var resumed = Preview.Apply(paused, new(Operation.Pause));
        Check(Preview.Apply(resumed, new(Operation.Workspace, 2)).Focused.Active == 2, "resume restores navigation");
        var monocle = Preview.Apply(desktop, new(Operation.Monocle));
        Check(Commands.Build(monocle, monocle.Focused, new(Operation.Layout, Key:"Grid"))
           .Select(m=>m.Type).SequenceEqual(["ToggleMonocle","WorkspaceLayout"]), "leave monocle before layout switch");
        var floating = Preview.Apply(desktop, new(Operation.Tiling));
        Check(Commands.Build(floating, floating.Focused, new(Operation.Layout, Key:"Grid"))
           .Select(m=>m.Type).SequenceEqual(["ToggleTiling","WorkspaceLayout"]), "restore tiling before layout switch");
    }
}
