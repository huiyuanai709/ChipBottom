namespace ChipBottom.App.Services;

public static class SamplePaths
{
    public static string Find()
    {
        var bundled = Path.Combine(AppContext.BaseDirectory, "samples");
        if (File.Exists(Path.Combine(bundled, "universe.csv")))
            return bundled;

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "samples");
            if (File.Exists(Path.Combine(candidate, "universe.csv")))
                return candidate;
            dir = dir.Parent;
        }

        return bundled;
    }

    public static string CacheRoot()
    {
        var path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ChipBottom",
            "cache");
        Directory.CreateDirectory(path);
        return path;
    }

    public static string CacheKlines()
    {
        var path = Path.Combine(CacheRoot(), "klines");
        Directory.CreateDirectory(path);
        return path;
    }
}
