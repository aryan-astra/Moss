using Moss.Windows;

internal static class FilePocketChecks
{
    public static void Run()
    {
        static void Check(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException($"File pocket {reason}");
        }

        // Deliberately synthetic paths. A drop must work without touching the source.
        const string file = @"Z:\Sketch book\雪 🌱.png";
        const string folder = @"D:\Photo sets\été\";
        const string extended = @"\\?\Z:\Moss\Long name.txt";
        var pocket = new FilePocket();
        Check(pocket.Add([file, folder, @"z:\SKETCH BOOK\雪 🌱.PNG"]) == 2, "counted a duplicate");
        Check(pocket.Add(["d:/photo sets/ÉTÉ", extended, @"Z:\Moss\Long name.txt"]) == 1,
            "did not recognize equivalent Windows paths");
        Check(pocket.Count == 3 && pocket.Paths.SequenceEqual([file, folder, extended]),
            "changed the order or spelling of the original drop");
        Check(new FilePocket().Count == 0, "carried paths into a new session");

        Check(pocket.Remove(@"D:\Photo sets\ÉTÉ") && !pocket.Remove(folder) && !pocket.Remove(""),
            "did not remove exactly one matching path");
        Check(pocket.Add([folder]) == 1 && pocket.Paths.SequenceEqual([file, extended, folder]),
            "did not append a previously removed path");
        pocket.Clear();
        Check(pocket.Count == 0 && pocket.Paths.Count == 0, "retained paths after clearing");

        Check(pocket.Add([
            null!, "", " ", "photo.png", @"C:photo.png", @"\rooted", "https://example.org/a",
            "file:///C:/photo.png", "shell:Downloads", @"\\server\share\photo.png", @"\\.\pipe\moss",
            @"\\?\UNC\server\share", @"C:\*.png", @"C:\file:stream", "C:\\bad\0name", @"C:\..\file", file
        ]) == 1 && pocket.Paths.Single() == file, "failed to isolate invalid items in a mixed drop");
        Check(pocket.Add([@"C:\", @"\\?\D:\"]) == 0 && FilePocket.PathKey(@"C:\") == @"C:\",
            "should allow drive roots only as copy destinations");

        var batch = Enumerable.Range(0, 4096).Select(i => $@"Z:\Photos\{i}.png").ToArray();
        Check(pocket.Add(batch) == batch.Length && pocket.Add(batch) == 0 &&
            pocket.Paths.Skip(1).SequenceEqual(batch), "truncated, duplicated or reordered a large selection");
    }
}
