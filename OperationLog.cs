using System.Text;

namespace Sprzataczka;

internal sealed class OperationLog : IDisposable
{
    private readonly StreamWriter writer;
    internal string? Error { get; private set; }

    internal OperationLog(string folder)
    {
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, $"sprzataczka-{DateTime.Now:yyyy-MM-dd_HH-mm-ss-fff}-{Guid.NewGuid():N}.log");
        writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read), new UTF8Encoding(true));
        Write($"Sprzątaczka {typeof(OperationLog).Assembly.GetName().Version} | {Environment.OSVersion.Version}");
    }

    internal void Write(string message)
    {
        if (Error is not null)
            return;
        try
        {
            writer.WriteLine($"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff zzz}  {message}");
            writer.Flush();
        }
        catch (Exception ex) when (CleanupPaths.IsFileError(ex))
        {
            Error = ex.Message;
        }
    }

    public void Dispose()
    {
        try { writer.Dispose(); }
        catch (Exception ex) when (CleanupPaths.IsFileError(ex)) { Error ??= ex.Message; }
    }
}
