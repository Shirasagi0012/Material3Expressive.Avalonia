namespace Material3Expressive.Parity;

// Bundle paths in JSON/YAML use forward slashes. The caller owns the manifest format,
// additional exclusions and ordering (capture hashes predate result manifests).
internal static class ArtifactFiles
{
    public static string Inside(string directory, string relative, string error)
    {
        var root = Path.GetFullPath(directory);
        if (!Path.EndsInDirectorySeparator(root)) root += Path.DirectorySeparatorChar;
        var path = Path.GetFullPath(Path.Combine(root, relative));
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (path.Length <= root.Length || !path.StartsWith(root, comparison))
            throw new InvalidDataException(error);
        return path;
    }

    public static IEnumerable<string> Content(string directory)
    {
        var manifest = Path.GetFullPath(Path.Combine(directory, "manifest.json"));
        return Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)
            .Where(path => Path.GetFullPath(path) != manifest);
    }

    public static string Relative(string directory, string path) =>
        Path.GetRelativePath(directory, path).Replace('\\', '/');
}
