using System.Runtime.InteropServices;
using Microsoft.Win32;
using static Sprzataczka.UiText;

namespace Sprzataczka;

internal sealed record DiskCategory(string Key, Guid Class, string Polish, string English, bool Servicing = false)
{
    internal string Name => T(Polish, English);
}

internal sealed record DiskItem(DiskCategory Category, long? Bytes);
internal sealed record DiskPlan(IReadOnlyList<DiskItem> Items, IReadOnlyList<string> Notes);
internal sealed record DiskCleanupResult(IReadOnlyList<string> Completed, IReadOnlyList<string> Warnings);

internal static class DiskCleanupTools
{
    private const string RegistryPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\VolumeCaches";
    private static readonly DiskCategory[] Categories =
    [
        new("Temporary Files", new("0B2C35D2-C8BC-4470-BFC0-D6BB1235E5CE"), "Pliki tymczasowe Windows", "Windows temporary files"),
        new("D3D Shader Cache", new("D8D133CD-3F26-402F-86DA-90B710751C2C"), "Pamięć podręczna shaderów DirectX", "DirectX shader cache"),
        new("Thumbnail Cache", new("889900c3-59f3-4c2f-ae21-a409ea01e605"), "Miniatury", "Thumbnails"),
        new("Delivery Optimization Files", new("4057C1AD-A51F-40BB-B960-22888CEB9812"), "Pliki Optymalizacji dostarczania", "Delivery Optimization files"),
        new("Update Cleanup", new("606B3777-3051-401F-974A-E66ACA82A3A3"), "Pozostałości Windows Update", "Superseded Windows Update files", true),
        new("Windows Defender", new("C0E13E61-0CC6-11d1-BBB6-0060978B2AE6"), "Pliki pomocnicze Microsoft Defender", "Microsoft Defender support files"),
        new("Windows Error Reporting Files", new("C0E13E61-0CC6-11d1-BBB6-0060978B2AE6"), "Raporty błędów Windows", "Windows error reports"),
        new("System error minidump files", new("C0E13E61-0CC6-11d1-BBB6-0060978B2AE6"), "Małe zrzuty awarii systemu", "System crash minidumps"),
        new("System error memory dump files", new("C0E13E61-0CC6-11d1-BBB6-0060978B2AE6"), "Zrzuty pamięci po awariach", "System crash memory dumps")
    ];

    internal static Task<DiskPlan> Scan(IProgress<CleanupProgress> progress, bool userScope = false) => OnSta(() =>
    {
        List<DiskItem> available = [];
        List<string> notes = [];
        var candidates = userScope ? Categories.Where(category => category.Key is "D3D Shader Cache" or "Thumbnail Cache").ToArray() : Categories;
        if (!userScope)
            RequireAdmin();
        Visit(candidates, progress, notes, (category, _, bytes, _) =>
        {
            available.Add(new(category, bytes));
        });
        return new DiskPlan(available, notes);
    });

    internal static Task<DiskCleanupResult> Clean(IReadOnlyCollection<DiskItem> selected, IProgress<CleanupProgress> progress) => OnSta(() =>
    {
        RequireAdmin();
        List<string> completed = [];
        List<string> warnings = [];
        var categories = Categories.Where(category => selected.Any(item => item.Category == category)).ToArray();
        Visit(categories, progress, warnings, (category, handler, bytes, callback) =>
        {
            if (category.Servicing && SystemTools.HasPendingRestart())
            {
                warnings.Add($"{category.Name} — " + T("Windows czeka na restart. Pominięto.", "Windows is waiting for a restart. Skipped."));
                return;
            }
            if (bytes == 0)
            {
                warnings.Add($"{category.Name} — " + T("Windows już nic tu nie zgłasza.", "Windows no longer reports files to clean."));
                return;
            }
            int result = handler.Purge(ulong.MaxValue, callback);
            CheckResult(result);
            string detail = callback.Freed is long freed ?
                T($"procedura zgłosiła {freed:N0} B.", $"the handler reported {freed:N0} B.") :
                T("procedura zakończona. Windows nie podał liczby zwolnionych bajtów.",
                    "the handler finished. Windows did not report how many bytes it freed.");
            if (bytes is long estimated)
            {
                string size = CleanupReport.FormatSize(estimated);
                detail += T($" Szacunek bezpośrednio przed czyszczeniem: {size}.",
                    $" Estimate immediately before cleanup: {size}.");
            }
            completed.Add($"{category.Name} — {detail}");
        });
        return new DiskCleanupResult(completed, warnings);
    });

    private static void Visit(DiskCategory[] categories, IProgress<CleanupProgress> progress, List<string> notes,
        Action<DiskCategory, IEmptyVolumeCache, long?, CleanupCallback> act)
    {
        string volume = Path.GetPathRoot(Environment.SystemDirectory)![..2];
        using RegistryKey? root = Registry.LocalMachine.OpenSubKey(RegistryPath);
        for (int i = 0; i < categories.Length; i++)
        {
            DiskCategory category = categories[i];
            progress.Report(new(i, categories.Length, category.Name));
            try
            {
                using RegistryKey? key = root?.OpenSubKey(category.Key);
                if (key?.GetValue(null) is not string registered || !Guid.TryParse(registered, out Guid classId) || classId != category.Class)
                {
                    notes.Add($"{category.Name} — " + T("brak obsługiwanej procedury Windows.", "the expected Windows handler is unavailable."));
                    continue;
                }
                if (category.Key == "Windows Defender" && !HasDefenderSupportScope(key))
                {
                    notes.Add($"{category.Name} — " + T("Windows zgłosił nierozpoznany zakres. Pominięto.",
                        "Windows reported an unrecognized scope. Skipped."));
                    continue;
                }
                VisitHandler(category, key, volume, act);
            }
            catch (Exception ex) when (ex is COMException or InvalidOperationException or UnauthorizedAccessException
                                       or InvalidCastException or IOException)
            {
                string reason = CleanupPaths.FailureReason(ex);
                notes.Add($"{category.Name} — {reason}" + (reason == ex.Message ? "" : $" {ex.Message}"));
            }
        }
        progress.Report(new(categories.Length, categories.Length, T("Podsumowanie", "Summary")));
    }

    private static bool HasDefenderSupportScope(RegistryKey key)
    {
        string defender = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            @"Microsoft\Windows Defender");
        if (key.GetValue("Folder") is not string folders || string.IsNullOrEmpty(defender))
            return false;
        var supported = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { Path.Combine(defender, "LocalCopy"), Path.Combine(defender, "Support") };
        string[] selected = folders.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return selected.Length > 0 && selected.All(supported.Contains);
    }

    private static void VisitHandler(DiskCategory category, RegistryKey key, string volume,
        Action<DiskCategory, IEmptyVolumeCache, long?, CleanupCallback> act)
    {
        var type = Type.GetTypeFromCLSID(category.Class, throwOnError: true)!;
        object instance = Activator.CreateInstance(type)!;
        IntPtr title = IntPtr.Zero, description = IntPtr.Zero, options = IntPtr.Zero;
        bool initialized = false;
        try
        {
            var handler = (IEmptyVolumeCache)instance;
            uint flags = 0;
            int result = instance is IEmptyVolumeCache2 extended
                ? extended.InitializeEx(key.Handle.DangerousGetHandle(), volume, category.Key,
                    out title, out description, out options, ref flags)
                : handler.Initialize(key.Handle.DangerousGetHandle(), volume, out title, out description, ref flags);
            if (result == 1) // S_FALSE. Windows omits this handler for the current system or volume.
                return;
            CheckResult(result);
            initialized = true;
            var callback = new CleanupCallback();
            CheckResult(handler.GetSpaceUsed(out ulong bytes, callback));
            act(category, handler, bytes > long.MaxValue ? null : (long)bytes, callback);
        }
        finally
        {
            Marshal.FreeCoTaskMem(title);
            Marshal.FreeCoTaskMem(description);
            Marshal.FreeCoTaskMem(options);
            if (initialized)
                _ = ((IEmptyVolumeCache)instance).Deactivate(out _);
            Marshal.FinalReleaseComObject(instance);
        }
    }

    private static void CheckResult(int result)
    {
        if (result < 0)
            Marshal.ThrowExceptionForHR(result);
        if (result != 0)
            throw new InvalidOperationException(T($"Windows nie potwierdził wyniku (0x{result:X8}).",
                $"Windows did not confirm the result (0x{result:X8})."));
    }

    private static void RequireAdmin()
    {
        if (!SystemTools.IsAdmin)
            throw new InvalidOperationException(T("Oczyszczanie plików systemowych wymaga administratora.",
                "Cleaning system files requires administrator rights."));
    }

    private static Task<TValue> OnSta<TValue>(Func<TValue> run)
    {
        var completion = new TaskCompletionSource<TValue>(TaskCreationOptions.RunContinuationsAsynchronously);
        Thread worker = new(() =>
        {
            try { completion.SetResult(run()); }
            catch (Exception ex) { completion.SetException(ex); }
        }) { IsBackground = true, Name = "Windows Disk Cleanup" };
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
        return completion.Task;
    }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    internal sealed class CleanupCallback : IEmptyVolumeCacheCallback
    {
        internal long? Freed { get; private set; }
        public int ScanProgress(ulong bytes, uint flags, string? status) => 0;
        public int PurgeProgress(ulong freed, ulong toFree, uint flags, string? status)
        {
            // Some handlers echo the all-files purge request (-1) instead of measuring bytes.
            Freed = freed <= long.MaxValue ? (long)freed : null;
            return 0;
        }
    }

    [ComImport, Guid("8FCE5227-04DA-11D1-A004-00805F8ABE06"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IEmptyVolumeCache
    {
        [PreserveSig] int Initialize(IntPtr key, [MarshalAs(UnmanagedType.LPWStr)] string volume, out IntPtr name, out IntPtr description, ref uint flags);
        [PreserveSig] int GetSpaceUsed(out ulong bytes, IEmptyVolumeCacheCallback callback);
        [PreserveSig] int Purge(ulong bytes, IEmptyVolumeCacheCallback callback);
        [PreserveSig] int ShowProperties(IntPtr window);
        [PreserveSig] int Deactivate(out uint flags);
    }

    [ComImport, Guid("02B7E3BA-4DB3-11D2-B2D9-00C04F8EEC8C"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IEmptyVolumeCache2
    {
        [PreserveSig] int Initialize(IntPtr key, [MarshalAs(UnmanagedType.LPWStr)] string volume, out IntPtr name, out IntPtr description, ref uint flags);
        [PreserveSig] int GetSpaceUsed(out ulong bytes, IEmptyVolumeCacheCallback callback);
        [PreserveSig] int Purge(ulong bytes, IEmptyVolumeCacheCallback callback);
        [PreserveSig] int ShowProperties(IntPtr window);
        [PreserveSig] int Deactivate(out uint flags);
        [PreserveSig] int InitializeEx(IntPtr key, [MarshalAs(UnmanagedType.LPWStr)] string volume,
            [MarshalAs(UnmanagedType.LPWStr)] string keyName, out IntPtr name, out IntPtr description, out IntPtr button, ref uint flags);
    }
}

[ComVisible(true), Guid("6E793361-73C6-11D0-8469-00AA00442901"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IEmptyVolumeCacheCallback
{
    [PreserveSig] int ScanProgress(ulong bytes, uint flags, [MarshalAs(UnmanagedType.LPWStr)] string? status);
    [PreserveSig] int PurgeProgress(ulong freed, ulong toFree, uint flags, [MarshalAs(UnmanagedType.LPWStr)] string? status);
}
