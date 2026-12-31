using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

internal static partial class Program
{
    private sealed class CaptureFolder : IDisposable
    {
        private readonly List<SafeFileHandle> handles = [];
        internal string PathName { get; }

        internal CaptureFolder(string directory)
        {
            if (!LocalFolder(directory)) throw new IOException("Non-local destination");
            PathName = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
            string root = Path.GetPathRoot(PathName)!;
            string[] components = PathName[root.Length..].Split('\\', StringSplitOptions.RemoveEmptyEntries);
            if (components.Any(part => part.EndsWith('.') || part.EndsWith(' ') ||
                part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
                throw new IOException("Invalid destination");

            try
            {
                string path = root;
                Hold(path, create: false);
                foreach (string part in components)
                {
                    path = Path.Combine(path, part);
                    Hold(path, create: true);
                }
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        private void Hold(string path, bool create)
        {
            const uint fileReadAttributes = 0x80, openExisting = 3;
            const uint backupSemantics = 0x02000000, openReparsePoint = 0x00200000;
            var handle = CreateFileW(path, fileReadAttributes, FileShare.Read, 0,
                                     openExisting, backupSemantics | openReparsePoint, 0);
            int error = Marshal.GetLastWin32Error();
            if (handle.IsInvalid && create && error == 2)
            {
                handle.Dispose();
                Directory.CreateDirectory(path);
                handle = CreateFileW(path, fileReadAttributes, FileShare.Read, 0,
                                     openExisting, backupSemantics | openReparsePoint, 0);
                error = Marshal.GetLastWin32Error();
            }
            handles.Add(handle);
            if (handle.IsInvalid) throw new IOException("Cannot hold destination", new Win32Exception(error));
            const int fileAttributeTagInfo = 9;
            if (!GetFileInformationByHandleEx(handle, fileAttributeTagInfo, out var info, 8) ||
                (info.Attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != FileAttributes.Directory)
                throw new IOException("Redirected or invalid destination");
        }

        public void Dispose()
        {
            for (int index = handles.Count - 1; index >= 0; --index) handles[index].Dispose();
        }
    }

    private static void CheckCapturePath(SafeFileHandle handle, string path)
    {
        var buffer = new StringBuilder(512);
        uint length = GetFinalPathNameByHandleW(handle, buffer, (uint)buffer.Capacity, 0);
        if (length >= buffer.Capacity)
        {
            if (length > 32768) throw new IOException("Invalid capture path");
            buffer.EnsureCapacity((int)length + 1);
            length = GetFinalPathNameByHandleW(handle, buffer, (uint)buffer.Capacity, 0);
        }
        if (length == 0 || length >= buffer.Capacity ||
            !string.Equals(buffer.ToString(), @"\\?\" + path, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Capture destination changed");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FileAttributeTagInfo
    {
        public FileAttributes Attributes;
        public uint ReparseTag;
    }

    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string fileName, uint access, FileShare share,
        nint security, uint disposition, uint flags, nint template);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandleEx(SafeFileHandle file, int infoClass,
        out FileAttributeTagInfo info, uint size);

    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetFinalPathNameByHandleW(SafeFileHandle file, StringBuilder path,
        uint size, uint flags);
}
