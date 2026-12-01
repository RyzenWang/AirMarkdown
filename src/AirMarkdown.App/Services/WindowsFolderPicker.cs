using System.Runtime.InteropServices;
using System.Text;

namespace AirMarkdown.App.Services;

/// <summary>
/// A small shell folder picker for Windows. Avalonia's StorageProvider folder dialog
/// goes through a COM path that has produced an InvalidCastException in NativeAOT after
/// cancel/reopen on some Windows builds; SHBrowseForFolder is stable here and has no
/// managed object lifetime to carry between dialogs.
/// </summary>
internal static class WindowsFolderPicker
{
    private const uint BifReturnOnlyFsDirs = 0x00000001;
    private const uint BifEditBox = 0x00000010;
    private const uint BifNewDialogStyle = 0x00000040;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct BrowseInfo
    {
        public IntPtr Owner;
        public IntPtr Root;
        public IntPtr DisplayName;
        public string Title;
        public uint Flags;
        public IntPtr Callback;
        public IntPtr CallbackData;
        public int Image;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = false)]
    private static extern IntPtr SHBrowseForFolder(ref BrowseInfo info);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = false)]
    private static extern bool SHGetPathFromIDList(IntPtr pidl, StringBuilder path);

    public static string? Pick(IntPtr owner, string title)
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        var displayName = Marshal.AllocHGlobal(260 * sizeof(char));
        try
        {
            var info = new BrowseInfo
            {
                Owner = owner,
                DisplayName = displayName,
                Title = title,
                Flags = BifReturnOnlyFsDirs | BifEditBox | BifNewDialogStyle
            };

            var pidl = SHBrowseForFolder(ref info);
            if (pidl == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                var path = new StringBuilder(260);
                return SHGetPathFromIDList(pidl, path) && path.Length > 0
                    ? path.ToString()
                    : null;
            }
            finally
            {
                Marshal.FreeCoTaskMem(pidl);
            }
        }
        catch
        {
            return null;
        }
        finally
        {
            Marshal.FreeHGlobal(displayName);
        }
    }
}
