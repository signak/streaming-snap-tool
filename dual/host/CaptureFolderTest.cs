using System.Text.Json;

internal static partial class Program
{
    private static int CheckCaptureFolder()
    {
        string root = Path.Combine(Path.GetTempPath(), "streamsnap-folder-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string nested = Path.Combine(root, "撮影", "画像");
        string renamed = Path.Combine(root, "renamed");
        string tmp = Path.Combine(nested, "frame.tmp");
        string final = Path.Combine(nested, "frame.png");
        string unrelated = Path.Combine(root, "not-a-folder");
        try
        {
            File.WriteAllText(unrelated, "");
            bool locked = false, rejectsFile = false, matches = false;
            using (var folder = new CaptureFolder(nested))
            {
                try { Directory.Move(Path.GetDirectoryName(nested)!, renamed); }
                catch (IOException) { locked = true; }
                catch (UnauthorizedAccessException) { locked = true; }
                if (!locked) return 1;

                using (var file = new FileStream(tmp, FileMode.CreateNew))
                {
                    CheckCapturePath(file.SafeFileHandle, tmp);
                    try { CheckCapturePath(file.SafeFileHandle, final); }
                    catch (IOException) { matches = true; }
                    file.WriteByte(42);
                    file.Flush(true);
                }
                File.Move(tmp, final);
            }

            Directory.Move(Path.GetDirectoryName(nested)!, renamed);
            bool released = File.ReadAllBytes(Path.Combine(renamed, "画像", "frame.png")) is [42];
            try { using var _ = new CaptureFolder(Path.Combine(unrelated, "child")); }
            catch (IOException) { rejectsFile = true; }
            Send(new { type = "captureFolder", locked, matches, released, rejectsFile });
            return locked && matches && released && rejectsFile ? 0 : 1;
        }
        finally
        {
            foreach (string folder in new[] {nested, Path.GetDirectoryName(nested)!, Path.Combine(renamed, "画像"), renamed})
            {
                if (!Directory.Exists(folder)) continue;
                File.Delete(Path.Combine(folder, "frame.tmp"));
                File.Delete(Path.Combine(folder, "frame.png"));
                Directory.Delete(folder);
            }
            File.Delete(unrelated);
            Directory.Delete(root);
        }
    }
}
