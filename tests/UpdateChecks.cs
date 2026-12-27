using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Sprzataczka;

internal static class UpdateChecks
{
    internal static async Task Run(string folder)
    {
        Require(UpdateService.DisplayVersion(new(1, 0, 0, 0)) == "1.0" &&
            UpdateService.DisplayVersion(new(1, 0, 1, 0)) == "1.01", "The display uses the release naming convention.");
        string destination = Path.Combine(folder, UpdateService.AssetName);
        File.Copy(typeof(UpdateService).Assembly.Location, destination);
        byte[] binary = await File.ReadAllBytesAsync(destination);
        Version published = UpdateService.VersionOf(FileVersionInfo.GetVersionInfo(destination));
        Version previous = new(0, 9, 99, 0);
        string asset = $"{UpdateService.Repository}/releases/download/v{published.ToString(3)}/{UpdateService.AssetName}";
        string digest = Convert.ToHexString(SHA256.HashData(binary));
        byte[] Metadata(string url, string hash, bool prerelease = false) => JsonSerializer.SerializeToUtf8Bytes(new
        {
            tag_name = $"v{published.ToString(3)}", draft = false, prerelease, body = "## Polski\n- Wydanie testowe\n## English\n- Test release",
            assets = new[] { new { name = UpdateService.AssetName, state = "uploaded", size = binary.Length, digest = "sha256:" + hash, browser_download_url = url } }
        });

        byte[] body = Metadata(asset, digest);
        Require(UpdateService.ParseRelease(body, published) is null && UpdateService.ParseRelease(body, new(99, 0, 0, 0)) is null,
            "Current versions and downgrades must not be offered.");
        await Reject(() => Task.FromResult(UpdateService.ParseRelease(Metadata(asset, digest, prerelease: true), previous)));
        await Reject(() => Task.FromResult(UpdateService.ParseRelease(Metadata("https://example.org/update.exe", digest), previous)));
        await Reject(() => Task.FromResult(UpdateService.ParseRelease(Metadata(asset, new string('?', 64)), previous)));

        var defaults = PortableSettings.Load(folder, out _);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        Require(defaults.AutomaticUpdates && defaults.ShouldCheckForUpdates(now, now), "Automatic checks default to every startup.");
        var weekly = defaults with { UpdateIntervalDays = 7 };
        weekly.Save(folder);
        var saved = PortableSettings.Load(folder, out _);
        Require(saved.UpdateIntervalDays == 7 && !saved.ShouldCheckForUpdates(now, now.AddDays(-6)) &&
            saved.ShouldCheckForUpdates(now, now.AddDays(-8)) &&
            !(saved with { AutomaticUpdates = false }).ShouldCheckForUpdates(now, null), "The updater retains its interval and opt-out.");

        const string cdn = "https://release-assets.githubusercontent.com/sprzataczka-fixture";
        string redirect = cdn;
        byte[] download = binary;
        using var http = new HttpClient(new Fixture(uri =>
        {
            if (uri.Host == "api.github.com")
                return Response(body);
            if (uri.AbsoluteUri == asset)
                return new(HttpStatusCode.Found) { Headers = { Location = new(redirect) } };
            if (uri.AbsoluteUri == cdn)
                return Response(download);
            throw new InvalidOperationException("Unexpected update request.");
        }));
        var service = new UpdateService(destination, previous, http);
        ReleaseUpdate release = await service.CheckAsync() ?? throw new InvalidOperationException("The update was not offered.");
        Require(release.NotesFor("pl") == "• Wydanie testowe" && release.NotesFor("en") == "• Test release",
            "Release notes should match the selected language.");
        redirect = "https://example.org/untrusted";
        await Reject(() => service.DownloadAsync(release, null, default));
        redirect = cdn;
        download = binary[..^1];
        await Reject(() => service.DownloadAsync(release, null, default));
        download = (byte[])binary.Clone();
        download[^1] ^= 1;
        await Reject(() => service.DownloadAsync(release, null, default));
        download = binary;
        try
        {
            await service.DownloadAsync(release, null, new CancellationToken(canceled: true));
            throw new InvalidOperationException("The download should have been canceled.");
        }
        catch (OperationCanceledException) { }
        Require(Directory.GetFiles(folder, ".sprzataczka-update-*").Length == 0, "Failed downloads left staging files.");
        var progress = new ProgressLog();
        string staged = await service.DownloadAsync(release, progress, default);
        Require(progress.Values.SequenceEqual(Enumerable.Range(0, 101)) &&
            SHA256.HashData(await File.ReadAllBytesAsync(staged)).SequenceEqual(Convert.FromHexString(digest)),
            "The verified staged file and its progress do not match.");
        File.Delete(staged);
        Console.WriteLine("PASS — GitHub metadata, update schedule, localized notes, redirects, file size, SHA-256, cancellation and progress");
    }

    internal static async Task CheckPublic(string folder, string file)
    {
        string destination = Path.Combine(folder, UpdateService.AssetName);
        File.Copy(file, destination);
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
        Version installed = UpdateService.VersionOf(FileVersionInfo.GetVersionInfo(destination));
        var current = new UpdateService(destination, installed, http);
        Require(await current.CheckAsync() is null, "The released version offers itself as an update.");
        Version older = installed.Build > 0 ? new(installed.Major, installed.Minor, installed.Build - 1, 0) : new(0, 9, 99, 0);
        var previous = new UpdateService(destination, older, http);
        ReleaseUpdate release = await previous.CheckAsync() ?? throw new InvalidOperationException("Public release missing.");
        string polish = release.NotesFor("pl"), english = release.NotesFor("en");
        Require(release.Version == installed && polish.Length > 0 && english.Length > 0 && polish != english,
            "Public version or localized release notes do not match.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        string staged = await previous.DownloadAsync(release, null, timeout.Token);
        await using var a = File.OpenRead(destination);
        await using var b = File.OpenRead(staged);
        byte[] expected = await SHA256.HashDataAsync(a);
        byte[] received = await SHA256.HashDataAsync(b);
        Require(expected.SequenceEqual(received),
            "The public updater downloaded an unexpected binary.");
        Console.WriteLine($"PASS — public unauthenticated updater downloaded the verified release {release.Version}.");
    }

    private static async Task Reject(Func<Task> action)
    {
        try { await action(); }
        catch (InvalidDataException) { return; }
        throw new InvalidOperationException("Invalid update was accepted.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static HttpResponseMessage Response(byte[] bytes) => new(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };

    private sealed class Fixture(Func<Uri, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(respond(request.RequestUri!));
        }
    }

    private sealed class ProgressLog : IProgress<int>
    {
        internal List<int> Values { get; } = [];
        public void Report(int value) => Values.Add(value);
    }
}
