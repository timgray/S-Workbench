using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;

namespace SPlusWorkbench;

/// <summary>
/// Remembers the five most recently opened SIMPL+ files across editor sessions.
/// </summary>
internal static class RecentFileHistory
{
    private const int MaximumFiles = 5;
    private static string HistoryFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SPlusWorkbench", "recent-files.json");

    /// <summary>
    /// Reads a fresh snapshot, newest first, without duplicating paths.
    /// </summary>
    public static List<string> Load()
    {
        List<string> files = new List<string>();
        try
        {
            if (!File.Exists(HistoryFile))
                return files;

            // Allow another editor to atomically replace the file while this
            // menu is reading its previous snapshot.
            using FileStream stream = new FileStream(HistoryFile, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            List<string>? saved = JsonSerializer.Deserialize<List<string>>(stream);
            if (saved == null)
                return files;

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in saved)
            {
                if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
                    continue;
                string fullPath = Path.GetFullPath(path);
                if (!seen.Add(fullPath))
                    continue;
                files.Add(fullPath);
                if (files.Count == MaximumFiles)
                    break;
            }
        }
        catch (IOException)
        {
            // A missing or inaccessible history must not stop the editor.
        }
        catch (UnauthorizedAccessException)
        {
        }
        catch (JsonException)
        {
        }
        catch (ArgumentException)
        {
        }
        return files;
    }

    /// <summary>
    /// Moves an opened file to the top and writes the updated history.
    /// </summary>
    public static void Record(string path)
    {
        string fullPath = Path.GetFullPath(path);
        // Explorer can launch another WorkBench process. Keep history separate
        // from the preferences so closing an older window cannot undo new opens.
        using Mutex historyLock = new Mutex(false, @"Local\SPlusWorkbench.RecentFiles");
        bool ownsLock = false;
        try
        {
            try
            {
                ownsLock = historyLock.WaitOne(TimeSpan.FromSeconds(1));
            }
            catch (AbandonedMutexException)
            {
                ownsLock = true;
            }
            if (!ownsLock)
                throw new IOException("Recent files history is busy.");

            List<string> files = Load();
            for (int i = files.Count - 1; i >= 0; i--)
            {
                if (string.Equals(files[i], fullPath, StringComparison.OrdinalIgnoreCase))
                    files.RemoveAt(i);
            }
            files.Insert(0, fullPath);
            while (files.Count > MaximumFiles)
                files.RemoveAt(files.Count - 1);

            Directory.CreateDirectory(Path.GetDirectoryName(HistoryFile)!);
            string temporary = HistoryFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, JsonSerializer.Serialize(files,
                    new JsonSerializerOptions { WriteIndented = true }));
                File.Move(temporary, HistoryFile, true);
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }
        finally
        {
            if (ownsLock)
                historyLock.ReleaseMutex();
        }
    }
}
