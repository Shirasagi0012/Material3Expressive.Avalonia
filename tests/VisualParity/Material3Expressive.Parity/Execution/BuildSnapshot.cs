using System.Diagnostics;

namespace Material3Expressive.Parity;

// Build snapshots keep a concurrent rebuild from changing binaries underneath a running producer.
public sealed class BuildSnapshot : IDisposable
{
    bool owned;
    public string DirectoryPath { get; }

    BuildSnapshot(string path, bool owned = false) => (DirectoryPath, this.owned) = (path, owned);

    // This entry point has always returned a reusable, persistent directory.
    public static string Create(string root, string source, string kind) =>
        ForRun(root, source, kind, keep: true).DirectoryPath;

    public static BuildSnapshot ForRun(string root, string source, string kind, bool? keep = null)
    {
        if (!Directory.Exists(source)) throw new DirectoryNotFoundException("Build the producer first: " + source);
        if (string.IsNullOrWhiteSpace(kind) || kind is "." or ".." || Path.GetFileName(kind) != kind)
            throw new ArgumentException("Expected a producer name.", nameof(kind));
        var files = Fingerprint(source);
        var builds = Builds(root, kind);
        var directory = Path.Combine(builds, ParityJson.HashValue(files));
        if (Directory.Exists(directory)) return Existing();

        // Only the random sibling belongs to this process. Never link to mutable bin/ files.
        var staging = Path.Combine(builds, "run-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        var snapshot = new BuildSnapshot(staging, owned: true);
        try
        {
            foreach (var (relative, hash) in files)
            {
                // Manifest paths always use '/', which Windows verbatim paths cannot accept.
                var native = relative.Replace('/', Path.DirectorySeparatorChar);
                var target = Path.Combine(staging, native);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(Path.Combine(source, native), target);
                if (ParityJson.Hash(target) != hash) throw new IOException("Build changed while freezing: " + relative);
            }
            keep ??= Environment.GetEnvironmentVariable("M3E_PARITY_KEEP_BUILDS") == "1";
            if (!keep.Value) return snapshot;
            try { Directory.Move(staging, directory); }
            catch (IOException) when (Directory.Exists(directory))
            {
                snapshot.Dispose();
                return Existing();
            }
            return new BuildSnapshot(directory);
        }
        catch
        {
            snapshot.Dispose();
            throw;
        }

        static Dictionary<string, string> Fingerprint(string path) =>
            Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)
                .Order(StringComparer.Ordinal).ToDictionary(p => ArtifactFiles.Relative(path, p), ParityJson.Hash);

        BuildSnapshot Existing()
        {
            var existing = Fingerprint(directory);
            if (existing.Count != files.Count || files.Any(p => existing.GetValueOrDefault(p.Key) != p.Value))
                throw new InvalidDataException("Frozen build was modified: " + directory);
            return new BuildSnapshot(directory);
        }
    }

    public void Dispose()
    {
        if (!owned) return;
        owned = false;
        try { Directory.Delete(DirectoryPath, recursive: true); }
        catch (DirectoryNotFoundException) { }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Could not remove temporary build {DirectoryPath}: {error.Message}");
        }
    }

    static string Builds(string root, string kind) =>
        Path.Combine(Path.GetFullPath(root), "artifacts", "visual-parity", "builds", kind);

    public static async Task<int?> ExecuteFrozen(string root, string[] args)
    {
        // dotnet can prefix a long assembly path even when the working directory has no prefix.
        static string Comparable(string path)
        {
            if (!OperatingSystem.IsWindows()) return path;
            if (path.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase)) return @"\\" + path[8..];
            return path.StartsWith(@"\\?\", StringComparison.Ordinal) ? path[4..] : path;
        }

        var builds = Comparable(Builds(root, "avalonia")) + Path.DirectorySeparatorChar;
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (Comparable(AppContext.BaseDirectory).StartsWith(builds, comparison)) return null;
        using var frozen = ForRun(root, AppContext.BaseDirectory, "avalonia");
        var start = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        start.ArgumentList.Add(Path.Combine(frozen.DirectoryPath, "Material3Expressive.Parity.dll"));
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new IOException("Could not start frozen runner.");
        async Task Forward(StreamReader source, TextWriter destination)
        {
            while (await source.ReadLineAsync() is { } line) await destination.WriteLineAsync(line);
        }
        var stdout = Forward(process.StandardOutput, Console.Out);
        var stderr = Forward(process.StandardError, Console.Error);
        await process.WaitForExitAsync();
        await Task.WhenAll(stdout, stderr);
        return process.ExitCode;
    }
}
