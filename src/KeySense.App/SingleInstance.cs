using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows;
using System.Windows.Interop;

namespace KeySense.App;

// Own the mutex on the WPF thread for the entire lifetime of the training window.
// A second launch can signal even while the first is still loading its database.
internal sealed class SingleInstance : IDisposable
{
    static readonly string Name = @"Local\KeySense-" + WindowsIdentity.GetCurrent().User!.Value;
    readonly EventWaitHandle activate = new(false, EventResetMode.AutoReset, Name + "-activate");
    readonly Mutex gate = new(false, Name + "-gate");
    readonly Mutex running = new(false, @"Local\KeySense-Running");
    readonly MemoryMappedFile owner = MemoryMappedFile.CreateOrOpen(Name + "-owner", sizeof(int));
    RegisteredWaitHandle? listener;
    bool acquired;

    public bool Enter(bool restart, bool prepare)
    {
        try { acquired = gate.WaitOne(restart ? 15000 : 0); }
        catch (AbandonedMutexException) { acquired = true; }
        using var id = owner.CreateViewAccessor(0, sizeof(int));
        if (acquired) id.Write(0, Environment.ProcessId);
        else if (!prepare)
        {
            var pid = id.ReadInt32(0);
            if (pid > 0) AllowSetForegroundWindow(pid);
            activate.Set();
        }
        return acquired;
    }

    public void Listen(Window window)
    {
        listener = ThreadPool.RegisterWaitForSingleObject(activate, (_, _) =>
            window.Dispatcher.InvokeAsync(() =>
            {
                if (!window.IsVisible) return;
                if (window.WindowState == WindowState.Minimized)
                    ShowWindow(new WindowInteropHelper(window).Handle, 9); // SW_RESTORE
                window.Activate();
            }), null, Timeout.Infinite, false);
    }

    public void Dispose()
    {
        listener?.Unregister(null);
        if (acquired) gate.ReleaseMutex();
        gate.Dispose();
        running.Dispose();
        activate.Dispose();
        owner.Dispose();
    }

    [DllImport("user32.dll")]
    static extern bool AllowSetForegroundWindow(int processId);

    [DllImport("user32.dll")]
    static extern bool ShowWindow(IntPtr handle, int command);
}
