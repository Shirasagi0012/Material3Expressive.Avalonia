using Material3Expressive.Parity;
using Xunit;
using static Material3Expressive.Parity.Tests.ParityFixture;

namespace Material3Expressive.Parity.Tests;

public class BuildSnapshotTests
{
    [Fact]
    public void ConcurrentRunsOwnDistinctCopiesAndSurviveARebuild()
    {
        var root = Temp();
        var source = Path.Combine(root, "bin");
        var nested = Path.Combine("runtimes", "native.dll");
        Directory.CreateDirectory(Path.Combine(source, "runtimes"));
        var input = Path.Combine(source, nested);
        File.WriteAllText(input, "first");
        using var first = BuildSnapshot.ForRun(root, source, "test", keep: false);
        using var second = BuildSnapshot.ForRun(root, source, "test", keep: false);
        Assert.NotEqual(first.DirectoryPath, second.DirectoryPath);

        File.WriteAllText(input, "changed");
        Assert.Equal("first", File.ReadAllText(Path.Combine(first.DirectoryPath, nested)));
        second.Dispose();
        Assert.False(Directory.Exists(second.DirectoryPath));
        Assert.Equal("first", File.ReadAllText(Path.Combine(first.DirectoryPath, nested)));
        first.Dispose();
        Assert.False(Directory.Exists(first.DirectoryPath));
        Assert.Equal("changed", File.ReadAllText(input));
    }

    [Fact]
    public void NestedFilesRemainReadableBeyondTheWindowsLegacyPathLimit()
    {
        var root = Path.Combine(Temp(), new string('a', 100), new string('b', 100));
        var source = Path.Combine(root, "bin");
        var nested = Path.Combine("cs", "Microsoft.CodeAnalysis.CSharp.resources.dll");
        Directory.CreateDirectory(Path.Combine(source, "cs"));
        File.WriteAllText(Path.Combine(source, nested), "resource");
        // dotnet may supply an extended-length AppContext.BaseDirectory for a long DLL path.
        if (OperatingSystem.IsWindows() && source[1] == ':') source = @"\\?\" + source;
        using var run = BuildSnapshot.ForRun(root, source, "avalonia", keep: false);
        var copy = Path.Combine(run.DirectoryPath, nested);
        Assert.True(copy.Length > 260);
        Assert.Equal("resource", File.ReadAllText(copy));
        var persistent = BuildSnapshot.Create(root, source, "avalonia");
        Assert.Equal(persistent, BuildSnapshot.Create(root, source, "avalonia"));
    }

    [Fact]
    public void ReusingAPersistentBuildVerifiesItAndLeavesItIntact()
    {
        var root = Temp();
        var source = Path.Combine(root, "bin");
        Directory.CreateDirectory(source);
        File.WriteAllText(Path.Combine(source, "producer.jar"), "original");
        var persistent = BuildSnapshot.Create(root, source, "compose");
        using (var session = BuildSnapshot.ForRun(root, source, "compose", keep: false))
            Assert.Equal(persistent, session.DirectoryPath);

        var target = Path.Combine(persistent, "producer.jar");
        Assert.Equal("original", File.ReadAllText(target));
        File.WriteAllText(target, "modified");
        Assert.Throws<InvalidDataException>(() => BuildSnapshot.ForRun(root, source, "compose", keep: false));
        Assert.Equal("modified", File.ReadAllText(target));
    }
}
