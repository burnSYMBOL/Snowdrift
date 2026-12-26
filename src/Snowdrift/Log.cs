namespace Snowdrift;

/// <summary>A small text file that says what went wrong, for when snow doesn't show up.</summary>
static class Log
{
    static readonly Lock Gate = new();
    public static string Path => System.IO.Path.Combine(Store.Folder, "log.txt");

    public static void Write(string line)
    {
        lock (Gate)
            try
            {
                Directory.CreateDirectory(Store.Folder);
                if (File.Exists(Path) && new FileInfo(Path).Length > 200_000) File.Delete(Path);
                File.AppendAllText(Path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {line}{Environment.NewLine}");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
