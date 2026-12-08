namespace ChipBottom.ChipCore.Tests;

internal static class RepoPaths
{
    public static string Root { get; } = FindRoot();

    public static string SampleKline(string code) =>
        Path.Combine(Root, "samples", "klines", code + ".csv");

    public static string Universe => Path.Combine(Root, "samples", "universe.csv");

    public static string GoldenJson => Path.Combine(Root, "docs", "reference", "xinya_002388_cyq.json");

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "ChipBottom.slnx"))
                || File.Exists(Path.Combine(dir.FullName, "ChipBottom.sln"))
                || File.Exists(Path.Combine(dir.FullName, "samples", "universe.csv"))
                    && File.Exists(Path.Combine(dir.FullName, "docs", "reference", "cyq_core.py")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new InvalidOperationException("找不到仓库根目录。");
    }
}
