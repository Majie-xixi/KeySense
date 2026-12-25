using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using KeySense.Infrastructure;

namespace KeySense.App;

internal static class TaskbarIdentity
{
    // Keep this ID in sync with both shortcuts in KeySense.iss.
    const string AppId = "KeySense.Desktop";
    const uint Command = 2, Icon = 3, DisplayName = 4, Identity = 5;

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    readonly struct PropertyKey(uint id)
    {
        readonly Guid format = new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");
        readonly uint property = id;
    }

    // VT_LPWSTR or VT_EMPTY. Reserve space for the full native PROPVARIANT.
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    struct Variant
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(8)] public IntPtr Text;
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        void GetCount(out uint count);
        void GetAt(uint index, out PropertyKey key);
        void GetValue(in PropertyKey key, out Variant value);
        void SetValue(in PropertyKey key, in Variant value);
        void Commit();
    }

    [DllImport("shell32.dll", PreserveSig = false)]
    static extern void SHGetPropertyStoreForWindow(IntPtr hwnd, in Guid iid, out IPropertyStore store);
    [DllImport("ole32.dll")]
    static extern int PropVariantClear(ref Variant value);

    static void Set(IPropertyStore store, uint id, string? text)
    {
        var value = text == null ? default : new Variant { Type = 31, Text = Marshal.StringToCoTaskMemUni(text) };
        try { store.SetValue(new PropertyKey(id), value); }
        finally { PropVariantClear(ref value); }
    }

    static string Launcher => Path.Combine(InstallLayout.Root, "KeySense.exe");

    static void Configure(IntPtr hwnd, bool clear)
    {
        try
        {
            SHGetPropertyStoreForWindow(hwnd, typeof(IPropertyStore).GUID, out var store);
            try
            {
                // Windows consumes the relaunch properties together when the ID is set.
                Set(store, Command, clear ? null : $"\"{Launcher}\"");
                Set(store, DisplayName, clear ? null : "KeySense");
                Set(store, Icon, clear ? null : Launcher + ",0");
                Set(store, Identity, clear ? null : AppId);
                store.Commit();
            }
            finally { Marshal.ReleaseComObject(store); }
        }
        catch (COMException ex)
        {
            System.Diagnostics.Trace.WriteLine($"Taskbar property store HRESULT {ex.HResult:X8}");
        }
    }

    internal static void Attach(IntPtr hwnd)
    {
        if (!File.Exists(Launcher)) return;
        Configure(hwnd, false);
        HwndSource.FromHwnd(hwnd)?.AddHook(ClearOnDestroy);
    }

    static IntPtr ClearOnDestroy(IntPtr hwnd, int message, IntPtr w, IntPtr l, ref bool handled)
    {
        if (message == 0x0002) Configure(hwnd, true); // WM_DESTROY
        return IntPtr.Zero;
    }

    internal static void Verify(IntPtr hwnd)
    {
        if (!File.Exists(Launcher)) return;
        SHGetPropertyStoreForWindow(hwnd, typeof(IPropertyStore).GUID, out var store);
        try
        {
            foreach (var (id, expected) in new[] { (Identity, AppId), (Command, $"\"{Launcher}\""), (DisplayName, "KeySense"), (Icon, Launcher + ",0") })
            {
                store.GetValue(new PropertyKey(id), out var value);
                try
                {
                    if (value.Type != 31 || Marshal.PtrToStringUni(value.Text) != expected)
                        throw new InvalidOperationException($"Taskbar property {id} invalid (vt={value.Type}).");
                }
                finally { PropVariantClear(ref value); }
            }
        }
        finally { Marshal.ReleaseComObject(store); }
    }
}
