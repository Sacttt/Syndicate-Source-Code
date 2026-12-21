using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace SyndicateLauncher.Services;

/// <summary>
/// Checks the Season 1 runtime for missing or antivirus-blocked files.
/// Only genuinely absent files are restored from the embedded bundle. Files
/// blocked by Windows Security are reported and never restored or exempted.
/// </summary>
public static class RuntimeRecovery
{
    // ------------------------------------------------------------------ public types

    public enum RecoveryStatus
    {
        /// <summary>Everything present — nothing to do.</summary>
        Clean,
        /// <summary>One or more files were restored successfully.</summary>
        Restored,
        /// <summary>Files are missing but the bundle could not restore them.</summary>
        Failed,
    }

    public sealed class RecoveryResult
    {
        public RecoveryStatus Status     { get; init; }
        public IReadOnlyList<string> Restored { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> Failed   { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> Blocked  { get; init; } = Array.Empty<string>();
        public string? ErrorMessage           { get; init; }
    }

    // ------------------------------------------------------------------ public API

    /// <summary>
    /// Scans the Season 1 core modules and manifest. Absent files may be restored
    /// from Runtime.zip; antivirus-blocked files are reported without being replaced.
    /// </summary>
    public static async Task<RecoveryResult> CheckAndRestoreAsync(
        string runtimeRoot, string? gameDirectory = null)
    {
        var dllsDir = Path.Combine(runtimeRoot, "dlls");
        var (missing, blocked) = FindMissing(dllsDir);
        if (missing.Count == 0 && blocked.Count == 0)
            return new RecoveryResult { Status = RecoveryStatus.Clean };

        var (restored, failed, error) = missing.Count > 0
            ? await Task.Run(() => RestoreFiles(dllsDir, missing))
            : (new List<string>(), new List<string>(), (string?)null);

        if (blocked.Count > 0)
        {
            failed.AddRange(blocked);
            error = "Windows Security or another antivirus has blocked one or more runtime files. Syndicate will not restore or bypass those blocks.";
        }

        return new RecoveryResult
        {
            Status = failed.Count == 0 ? RecoveryStatus.Restored : RecoveryStatus.Failed,
            Restored = restored,
            Failed = failed,
            Blocked = blocked,
            ErrorMessage = error,
        };
    }

    // ------------------------------------------------------------------ scanning

    /// <summary>
    /// Files needed for the initial Season 1 launch path before a build is selected.
    /// </summary>
    private static readonly string[] WatchedFiles =
    {
        "Erbium.dll",
        "cobalt.dll",
        "manifest.json",
    };

    private static (List<string> Missing, List<string> Blocked) FindMissing(string dllsDir)
    {
        var missing = new List<string>();
        var blocked = new List<string>();
        foreach (var name in WatchedFiles)
        {
            var fullPath = Path.Combine(dllsDir, name);
            if (!File.Exists(fullPath))
                missing.Add(name);
            else if (IsBlocked(fullPath))
                blocked.Add(name);
        }
        return (missing, blocked);
    }

    // ------------------------------------------------------------------ restoration

    private static (List<string> Restored, List<string> Failed, string? Error)
        RestoreFiles(string dllsDir, List<string> targets)
    {
        var restored = new List<string>();
        var failed   = new List<string>();
        string? error = null;

        try
        {
            using var stream = Assembly.GetExecutingAssembly()
                .GetManifestResourceStream("SyndicateLauncher.Runtime.zip");

            if (stream is null)
            {
                error = "The embedded Runtime bundle is missing. Re-download the launcher.";
                failed.AddRange(targets);
                return (restored, failed, error);
            }

            using var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: false);

            Directory.CreateDirectory(dllsDir);

            foreach (var name in targets)
            {
                // Entries are stored as  dlls/<name>  inside the bundle.
                var entryPath = "dlls/" + name;
                var entry     = zip.GetEntry(entryPath);

                if (entry is null)
                {
                    failed.Add(name);
                    continue;
                }

                try
                {
                    var dest = Path.Combine(dllsDir, name);
                    // Write to a temp file first so we never leave a half-written DLL.
                    var tmp = dest + ".restore-" + Guid.NewGuid().ToString("N");
                    try
                    {
                        using (var src = entry.Open())
                        using (var dst = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                            src.CopyTo(dst);

                        // Replace atomically (Move overwrites on .NET).
                        File.Move(tmp, dest, overwrite: true);
                        restored.Add(name);
                    }
                    finally
                    {
                        if (File.Exists(tmp)) try { File.Delete(tmp); } catch { }
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    failed.Add(name);
                }
            }
        }
        catch (Exception ex)
        {
            error = ex.Message;
            // Any file not yet handled goes into failed.
            foreach (var name in targets)
                if (!restored.Contains(name) && !failed.Contains(name))
                    failed.Add(name);
        }

        return (restored, failed, error);
    }

    // ------------------------------------------------------------------ helpers

[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateFileW(
        string lpFileName, uint dwDesiredAccess, uint dwShareMode,
        IntPtr lpSecurityAttributes, uint dwCreationDisposition,
        uint dwFlagsAndAttributes, IntPtr hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = false)]
    private static extern bool CloseHandle(IntPtr hObject);

    private const uint GenericRead          = 0x80000000;
    private const uint FileShareReadWrite   = 0x00000003;
    private const uint OpenExisting         = 3;
    private const int  ErrorVirusInfected   = 225;
    private const int  ErrorVirusDeleted    = 226;
    private const int  ErrorAccessDenied    = 5;
    private const int  ErrorInvalidImageHash = 577;
    private static readonly IntPtr InvalidHandle = new(-1);

    /// <summary>
    /// Returns true when Windows Defender (or another AV) has the file quarantined
    /// or blocked — it exists on disk but cannot be opened for reading.
    /// </summary>
    private static bool IsBlocked(string path)
    {
        var h = CreateFileW(path, GenericRead, FileShareReadWrite,
                            IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
        if (h != InvalidHandle)
        {
            CloseHandle(h);
            return false; // opened fine
        }
        int err = Marshal.GetLastWin32Error();
        // Only treat genuine AV block/quarantine codes as "blocked". A file that is merely locked or in use
        // (ERROR_ACCESS_DENIED / ERROR_SHARING_VIOLATION - e.g. the game already has the DLL loaded) is NOT
        // quarantined: it is present and working, so do not try to restore it (overwriting a loaded DLL throws
        // "being used by another process"). This is why cobalt.dll errored when a second copy was running.
        return err is ErrorVirusInfected or ErrorVirusDeleted or ErrorInvalidImageHash;
    }
}
