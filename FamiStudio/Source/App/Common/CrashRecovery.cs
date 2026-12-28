using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace FamiStudio
{
    // FamicloneStudio : an error in the app must never cost anybody a song. Instead of closing, it undoes what was
    // being done, writes down what happened and goes on. See FamiStudio.RecoverFromError().
    public static class CrashGuard
    {
        private const int    MaxRecentErrors = 20;
        private const double RecentSeconds   = 5.0;

        private static readonly Queue<DateTime> recentErrors = new Queue<DateTime>();

        // Only the app with a window uses it. The command line and the tests need to see the errors.
        public static bool Enabled { get; set; }

        public static bool ShouldHandle => Enabled && !Debugger.IsAttached;
        public static int  RecentErrors => recentErrors.Count;
        public static bool TooManyErrors => recentErrors.Count >= MaxRecentErrors;

        public static event Action<Exception> ErrorReported;

        public static string LogFilename => Path.Combine(Settings.GetCrashFilesPath(), "CrashLog.txt");

        // The file is open in another program, is read-only, the disk is full...
        public static bool IsFileError(Exception ex)
        {
            return ex is IOException || ex is UnauthorizedAccessException;
        }

        public static void Report(Exception ex)
        {
            var now = DateTime.UtcNow;

            recentErrors.Enqueue(now);
            while ((now - recentErrors.Peek()).TotalSeconds > RecentSeconds)
                recentErrors.Dequeue();

            ErrorReported?.Invoke(ex);

            // The same error again and again (when drawing, for example) is written only a few times.
            if (recentErrors.Count <= 3)
                WriteLog(ex);
        }

        public static void WriteLog(object error)
        {
            try
            {
                const int MaxLogSize = 512 * 1024;

                Directory.CreateDirectory(Settings.GetCrashFilesPath());

                if (File.Exists(LogFilename) && new FileInfo(LogFilename).Length > MaxLogSize)
                    File.Move(LogFilename, Path.ChangeExtension(LogFilename, ".old.txt"), true);

                File.AppendAllText(LogFilename,
                    $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}, FamicloneStudio {Platform.ApplicationVersion}, {Environment.OSVersion}{Environment.NewLine}" +
                    $"{error}{Environment.NewLine}{Environment.NewLine}");
            }
            catch
            {
                // Nothing else can be done.
            }
        }
    }

    // FamicloneStudio : while there are changes that aren't saved, there is always a copy of them on the disk, a few
    // seconds old. It goes away when the project is saved or the app is closed, so if one is found when starting, the
    // app (or the graphics driver, or the computer) died with unsaved changes, and the copy is offered.
    public class RecoveryCopy
    {
        private const double SecondsBetweenCopies = 10.0;
        private const int    MaxKeptCopies        = 20;

        private readonly object fileLock = new object();
        private FileStream session; // Open (and locked) while the app is alive. That's how the others know.
        private string copyFilename;
        private DateTime lastCopyTime;
        private bool changed;
        private volatile bool writing;
        private volatile int generation;

        public struct FoundCopy
        {
            public string CopyFilename;
            public string SessionFilename;
            public string ProjectFilename; // Empty if it was never saved.
            public DateTime Time;
        }

        public string CopyFilename => copyFilename;

        public void Start()
        {
            try
            {
                var path = Settings.GetCrashFilesPath();
                var name = Path.Combine(path, $"{DateTime.Now:yyyyMMdd-HHmmss}-{Environment.ProcessId}");

                Directory.CreateDirectory(path);
                session = new FileStream(name + ".session", FileMode.Create, FileAccess.ReadWrite, FileShare.None);
                copyFilename = name + ".fms";
            }
            catch
            {
                session = null; // Can't write there. Everything else works the same.
            }
        }

        // The app is closing normally, and the user already chose what to do with the changes.
        public void Stop()
        {
            if (session != null)
            {
                Clear();

                var filename = session.Name;
                session.Dispose();
                session = null;

                try { File.Delete(filename); } catch { }
            }
        }

        public void NotifyChanged()
        {
            changed = true;
        }

        // Nothing to recover : the project was just saved or opened.
        public void Clear()
        {
            changed = false;
            generation++;

            if (session != null)
            {
                lock (fileLock)
                {
                    try { File.Delete(copyFilename); } catch { }
                }
            }
        }

        public void Tick(Project project, bool canCopy)
        {
            if (changed && canCopy && !writing && Settings.AutoSaveCopy && (DateTime.UtcNow - lastCopyTime).TotalSeconds >= SecondsBetweenCopies)
                Copy(project, true);
        }

        public bool Copy(Project project, bool background)
        {
            if (session == null || project == null)
                return false;

            try
            {
                // Taking the picture of the project is quick, the slow part doesn't need the project.
                var data = ProjectFile.SerializeProject(project, out var version);
                var projectFilename = project.Filename ?? "";
                var copyGeneration = generation;

                changed = false;
                lastCopyTime = DateTime.UtcNow;

                if (background)
                {
                    writing = true;
                    Task.Run(() =>
                    {
                        try { Write(data, version, projectFilename, copyGeneration); }
                        catch { }
                        finally { writing = false; }
                    });
                }
                else
                {
                    Write(data, version, projectFilename, copyGeneration);
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        private void Write(byte[] data, int version, string projectFilename, int copyGeneration)
        {
            lock (fileLock)
            {
                if (copyGeneration != generation || session == null)
                    return; // Saved in the meantime.

                var bytes = Encoding.UTF8.GetBytes(projectFilename);
                session.SetLength(0);
                session.Write(bytes, 0, bytes.Length);
                session.Flush();

                ProjectFile.WriteProject(copyFilename, data, version);
            }
        }

        public static List<FoundCopy> FindCopies()
        {
            var copies = new List<FoundCopy>();

            try
            {
                var path = Settings.GetCrashFilesPath();

                if (Directory.Exists(path))
                {
                    foreach (var sessionFilename in Directory.GetFiles(path, "*.session"))
                    {
                        string projectFilename;

                        try
                        {
                            using (var stream = new FileStream(sessionFilename, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                            using (var reader = new StreamReader(stream, Encoding.UTF8))
                                projectFilename = reader.ReadToEnd();
                        }
                        catch
                        {
                            continue; // Another FamicloneStudio is using it.
                        }

                        var copyFilename = Path.ChangeExtension(sessionFilename, ".fms");

                        if (File.Exists(copyFilename))
                        {
                            copies.Add(new FoundCopy()
                            {
                                CopyFilename = copyFilename,
                                SessionFilename = sessionFilename,
                                ProjectFilename = projectFilename,
                                Time = File.GetLastWriteTime(copyFilename)
                            });
                        }
                        else
                        {
                            File.Delete(sessionFilename);
                        }
                    }
                }
            }
            catch
            {
                // Nothing to offer then.
            }

            return copies.OrderByDescending(c => c.Time).ToList();
        }

        // Whatever the answer was, the copy isn't thrown away : it goes with the automatic saves.
        public static void KeepCopy(FoundCopy copy)
        {
            try
            {
                var path = Settings.GetAutoSaveFilePath();
                var name = string.IsNullOrEmpty(copy.ProjectFilename) ? "" : Path.GetFileNameWithoutExtension(copy.ProjectFilename) + " ";

                Directory.CreateDirectory(path);
                File.Move(copy.CopyFilename, Path.Combine(path, $"Recovered {name}{copy.Time:yyyy-MM-dd HH-mm-ss}.fms"), true);
                File.Delete(copy.SessionFilename);

                foreach (var old in new DirectoryInfo(path).GetFiles("Recovered *.fms").OrderByDescending(f => f.LastWriteTime).Skip(MaxKeptCopies))
                    old.Delete();
            }
            catch
            {
                // It will be offered again the next time.
            }
        }
    }
}
