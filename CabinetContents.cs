using System.Runtime.InteropServices;

namespace Sprzataczka;

internal static class CabinetContents
{
    internal static bool IsCbsLogArchive(string file)
    {
        int entries = 0;
        bool valid = true;
        uint Callback(IntPtr _, uint notification, IntPtr param1, IntPtr __)
        {
            const uint fileInCabinet = 0x11;
            const uint needNewCabinet = 0x12;
            if (notification == needNewCabinet)
            {
                valid = false;
                return 13; // ERROR_INVALID_DATA. Never follow another cabinet.
            }
            if (notification != fileInCabinet)
                return 0;
            // NameInCabinet is the first field of FILE_IN_CABINET_INFO_W.
            string? name = Marshal.PtrToStringUni(Marshal.ReadIntPtr(param1));
            entries++;
            valid &= name is not null && name.Equals(Path.GetFileName(name), StringComparison.Ordinal)
                && name.StartsWith("CbsPersist_", StringComparison.OrdinalIgnoreCase)
                && name.EndsWith(".log", StringComparison.OrdinalIgnoreCase);
            return 2; // FILEOP_SKIP. Inspect metadata only.
        }

        return SetupIterateCabinetW(file, 0, Callback, IntPtr.Zero) && valid && entries == 1;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate uint FileCallback(IntPtr context, uint notification, IntPtr param1, IntPtr param2);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupIterateCabinetW(string cabinet, uint reserved, FileCallback callback, IntPtr context);
}
