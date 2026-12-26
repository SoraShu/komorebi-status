using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using KomorebiStatus.UI;

namespace KomorebiStatus.Shell;

internal sealed class TaskbarHosts : IDisposable
{
    private readonly Dictionary<nint, TaskbarHost> _hosts = new();
    private bool _warned;

    public TaskbarHost? Find(nint handle) => _hosts.GetValueOrDefault(handle);

    // Return true only on entry into a confirmed out-of-space state.
    public bool Refresh(IReadOnlyList<TaskbarInfo> bars, StatusModel model, Palette palette, bool redraw,
        Action<TaskbarInfo, Tab, FrameworkElement> open)
    {
        var keep = new HashSet<nint>();
        bool eligible = false, allFull = true;
        foreach (var bar in bars)
        {
            if (model.State != null ? model.Screen(bar) == null : !bar.Primary) continue;
            eligible = true;
            try
            {
                var host = Find(bar.Handle);
                if (host is { Valid: false }) host = null;
                var action = Placement.Decide(bar, host?.Bar);
                if (action == PlacementAction.Full) continue;
                allFull = false;
                if (action == PlacementAction.Wait) continue;
                if (action == PlacementAction.Keep)
                {
                    host!.DeferRefresh();
                    keep.Add(bar.Handle);
                    continue;
                }

                if (host == null)
                {
                    if (_hosts.Remove(bar.Handle, out var previous)) previous.Dispose();
                    _hosts[bar.Handle] = host = new TaskbarHost(bar, model, open);
                }
                if (host.Update(bar, palette, redraw)) keep.Add(bar.Handle);
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or COMException)
            {
                // Explorer may replace a handle between discovery and attachment.
                allFull = false;
            }
        }
        foreach (var handle in _hosts.Keys.Except(keep).ToArray())
        {
            _hosts[handle].Dispose();
            _hosts.Remove(handle);
        }

        if (_hosts.Count > 0) _warned = false;
        if (!eligible || !allFull || _warned) return false;
        _warned = true;
        return true;
    }

    public void Dispose()
    {
        foreach (var host in _hosts.Values) host.Dispose();
        _hosts.Clear();
    }
}
