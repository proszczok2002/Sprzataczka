using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Sprzataczka;

internal static class CleanupPaths
{
    internal static bool IsFileError(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or Win32Exception;

    internal static string FailureReason(Exception error)
    {
        uint hresult = unchecked((uint)error.HResult);
        int code = (hresult >> 16) == 0x8007 ? (int)(hresult & 0xFFFF) : 0;
        if (error is Win32Exception native)
            code = native.NativeErrorCode;
        if (error is FileNotFoundException or DirectoryNotFoundException)
            code = 2;
        else if (error is UnauthorizedAccessException)
            code = 5;

        return code switch
        {
            2 or 3 => UiText.T("Pliku lub folderu już nie ma pod tą ścieżką.", "The file or folder is no longer at this path."),
            5 => UiText.T("Windows odmówił dostępu do pliku lub folderu.", "Windows denied access to the file or folder."),
            32 or 33 or 1224 => UiText.T("Inny proces ma otwarty plik. Zamknij aplikację, która z niego korzysta, i ponów analizę.",
                "Another process has the file open. Close the app using it and scan again."),
            145 => UiText.T("Folder nadal zawiera pliki lub podfoldery.", "The folder still contains files or subfolders."),
            _ => error.Message
        };
    }

    internal static bool IsLocalAbsolute(string path) => path.Length >= 3 && char.IsAsciiLetter(path[0])
        && path[1] == ':' && (path[2] == '\\' || path[2] == '/');

    internal static bool IsBelow(string path, string folder) =>
        path.Length > folder.Length && path.StartsWith(
            Path.EndsInDirectorySeparator(folder) ? folder : folder + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase);

    internal static bool HasPlainAncestors(string path)
    {
        if (!IsLocalAbsolute(path) || path.AsSpan(2).Contains(':'))
            return false;
        string full = Path.GetFullPath(path);
        if (new DriveInfo(Path.GetPathRoot(full)!).DriveType is not (DriveType.Fixed or DriveType.Removable or DriveType.Ram))
            return false;
        for (string? current = full; current is not null; current = Path.GetDirectoryName(current))
        {
            if ((File.GetAttributes(current) & (FileAttributes.ReparsePoint | FileAttributes.Offline)) != 0)
                return false;
        }
        return true;
    }

    internal static bool CanRemove(FileAttributes attributes) =>
        (attributes & (FileAttributes.Directory | FileAttributes.ReadOnly | FileAttributes.ReparsePoint |
            FileAttributes.Offline | FileAttributes.System | FileAttributes.Device)) == 0;
}

internal readonly record struct FileStamp(long Size, long LastWrite, long Created, uint Volume, ulong Index);

internal static class CheckedFile
{
    private const uint ReadAttributes = 0x80;
    private const uint DeleteAccess = 0x00010000;
    private const uint OpenReparsePoint = 0x00200000;
    private const uint BackupSemantics = 0x02000000;

    internal static FileStamp Snapshot(string path, bool directory = false)
    {
        // Check the file with the same access the cleanup will need, without marking it for deletion.
        using SafeFileHandle handle = directory
            ? Open(path, ReadAttributes, FileShare.ReadWrite | FileShare.Delete, OpenReparsePoint | BackupSemantics)
            : Open(path, ReadAttributes | DeleteAccess, FileShare.None, OpenReparsePoint);
        return Stamp(Info(handle), directory);
    }

    internal static void Delete(string path, FileStamp expected, bool directory = false)
    {
        // Keep the entire parent chain open without delete sharing. A rename or junction
        // replacement cannot redirect the path between validation and deletion.
        Stack<string> parents = new();
        for (string? folder = Path.GetDirectoryName(path); folder is not null; folder = Path.GetDirectoryName(folder))
            parents.Push(folder);
        List<SafeFileHandle> guards = [];
        try
        {
            foreach (string folder in parents)
            {
                var guard = Open(folder, ReadAttributes, FileShare.ReadWrite, OpenReparsePoint | BackupSemantics);
                guards.Add(guard);
                FileAttributes attributes = Info(guard).Attributes;
                if ((attributes & (FileAttributes.ReparsePoint | FileAttributes.Offline)) != 0 ||
                    (attributes & FileAttributes.Directory) == 0)
                    throw new IOException(UiText.T("Ścieżka katalogu zmieniła się od skanowania albo prowadzi przez dowiązanie.",
                        "The directory path changed after scanning or leads through a link."));
            }

            using SafeFileHandle handle = Open(path, ReadAttributes | DeleteAccess, FileShare.None,
                OpenReparsePoint | (directory ? BackupSemantics : 0));
            FileStamp actual = Stamp(Info(handle), directory);
            if (directory ? actual.Volume != expected.Volume || actual.Index != expected.Index || actual.Created != expected.Created
                : actual != expected)
                throw new IOException(UiText.T("Pozycja zmieniła się od skanowania.", "The item changed after scanning."));
            byte deleteDisposition = 1;
            if (!SetFileInformationByHandle(handle, 4, ref deleteDisposition, 1))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        finally
        {
            for (int i = guards.Count - 1; i >= 0; i--)
                guards[i].Dispose();
        }
    }

    private static FileStamp Stamp(FileInformation info, bool directory)
    {
        if (((info.Attributes & FileAttributes.Directory) != 0) != directory ||
            !CleanupPaths.CanRemove(info.Attributes & ~FileAttributes.Directory))
            throw new IOException(UiText.T("Pozycja ma atrybut chroniony albo jest dowiązaniem.",
                "The item has a protected attribute or is a link."));
        if (!directory && info.NumberOfLinks != 1)
            throw new IOException(UiText.T("Plik ma więcej niż jedno dowiązanie twarde albo system nie podał ich liczby.",
                "The file has more than one hard link or Windows did not report the link count."));
        return new((long)Join(info.SizeHigh, info.SizeLow), (long)Join(info.WriteHigh, info.WriteLow),
            (long)Join(info.CreationHigh, info.CreationLow), info.VolumeSerialNumber, Join(info.IndexHigh, info.IndexLow));
    }

    private static ulong Join(uint high, uint low) => ((ulong)high << 32) | low;

    private static SafeFileHandle Open(string path, uint access, FileShare share, uint flags)
    {
        SafeFileHandle handle = CreateFileW(@"\\?\" + path, access, share, IntPtr.Zero, 3, flags, IntPtr.Zero);
        if (!handle.IsInvalid)
            return handle;
        var error = new Win32Exception(Marshal.GetLastWin32Error());
        handle.Dispose();
        throw error;
    }

    private static FileInformation Info(SafeFileHandle handle) =>
        GetFileInformationByHandle(handle, out FileInformation info)
            ? info : throw new Win32Exception(Marshal.GetLastWin32Error());

    [StructLayout(LayoutKind.Sequential)]
    private struct FileInformation
    {
        internal FileAttributes Attributes;
        internal uint CreationLow, CreationHigh, AccessLow, AccessHigh, WriteLow, WriteHigh;
        internal uint VolumeSerialNumber, SizeHigh, SizeLow, NumberOfLinks, IndexHigh, IndexLow;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, FileShare share, IntPtr security,
        uint disposition, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle handle, out FileInformation info);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetFileInformationByHandle(SafeFileHandle handle, int informationClass, ref byte info, uint size);
}
