using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Text;

namespace SPlusWorkbench;

/// <summary>
/// Resolves SIMPL+ help topics and sends requests to the separate HTML Help process.
/// </summary>
internal static class HelpService
{
    private static readonly string hostPipeName = "SPlusWorkbench.Help." +
        Environment.ProcessId + "." + Guid.NewGuid().ToString("N");

    private static readonly object hostLock = new object();
    private static Process? helpHost;
    // These aliases cover language keywords that share a single documentation topic.
    private static readonly Dictionary<string, string> aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "FUNCTION", "Function_Definition" },
        { "INTEGER_FUNCTION", "Function_Definition" },
        { "LONG_INTEGER_FUNCTION", "Function_Definition" },
        { "SIGNED_INTEGER_FUNCTION", "Function_Definition" },
        { "SIGNED_LONG_INTEGER_FUNCTION", "Function_Definition" },
        { "STRING_FUNCTION", "Function_Definition" },
        { "IF", "IF_-_ELSE" },
        { "ELSE", "IF_-_ELSE" },
        { "DO", "DO_-_UNTIL" },
        { "UNTIL", "DO_-_UNTIL" },
        { "RETURN", "Returning_a_Value" },
        { "STRUCTURE", "STRUCTURES" },
        { "#HELP_BEGIN", "_HELP" },
        { "#HELP_END", "_HELP" }
    };

    /// <summary>
    /// Looks up the requested keyword and sends it to the existing help host, without waiting for the viewer.
    /// </summary>
    public static string Open(string helpPath, string keyword, bool contextSensitive)
    {
        // This entire method runs on a worker thread. No file I/O or process launch
        // takes place on the editor's UI thread.
        CrashLog.Write("Help requested: " + (keyword.Length == 0 ? "(reference)" : keyword));
        if (string.IsNullOrWhiteSpace(helpPath) || !File.Exists(helpPath))
            return "Configure the SIMPL+ reference file under Tools > Crestron installation.";

        string fullPath = Path.GetFullPath(helpPath);
        string? topic = null;

        if (contextSensitive && keyword.Length > 0)
        {
            List<string> topics = ReadTopics(fullPath);
            topic = FindTopic(topics, keyword);

            if (topic == null)
                return "No SIMPL+ help topic found for " + keyword + ". Use Help > language reference.";
        }

        SendToHost(new HelpHostRequest { HelpPath = fullPath, Topic = topic });

        return topic == null ? "Help reference request sent."
            : "Help request sent for " + keyword + ".";
    }

    private static void SendToHost(HelpHostRequest request)
    {
        // The editor calls this only on a worker thread. The lock protects the
        // process reference and prevents duplicate help hosts during startup.
        lock (hostLock)
        {
            if (helpHost == null || helpHost.HasExited)
            {
                helpHost?.Dispose();
                helpHost = StartHelpHost();
            }

            // Let the help process activate its own window when Windows permits.
            // This does not establish window ownership or wait for the viewer.
            AllowSetForegroundWindow((uint)helpHost.Id);

            using NamedPipeClientStream client = new NamedPipeClientStream(
                ".", hostPipeName, PipeDirection.Out, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

            try
            {
                client.Connect(5000);
            }
            catch (TimeoutException)
            {
                // Do not start a second host just because the first is slow.
                throw new TimeoutException("The help host is not responding. Try F1 again.");
            }

            byte[] message = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(request) + "\n");
            using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            client.WriteAsync(message.AsMemory(), timeout.Token).AsTask().GetAwaiter().GetResult();
            CrashLog.Write("Help request sent to host PID " + helpHost.Id + ": " +
                BuildViewerArgument(request.HelpPath, request.Topic));
        }
    }

    private static Process StartHelpHost()
    {
        string executable = Environment.ProcessPath ??
            throw new InvalidOperationException("Cannot locate the Tims S+ WorkBench executable.");

        ProcessStartInfo start = new ProcessStartInfo
        {
            FileName = executable,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        // Also support developers who run the assembly using dotnet rather than
        // launching the generated Windows app host directly.
        if (Path.GetFileNameWithoutExtension(executable).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        {
            string assembly = Path.Combine(AppContext.BaseDirectory, "SPlusWorkbench.dll");
            if (!File.Exists(assembly))
                throw new FileNotFoundException("Cannot locate the Workbench assembly.", assembly);

            start.ArgumentList.Add(assembly);
        }

        start.ArgumentList.Add("--help-host");
        start.ArgumentList.Add(hostPipeName);
        start.ArgumentList.Add(Environment.ProcessId.ToString());

        Process process = Process.Start(start) ??
            throw new InvalidOperationException("Could not start the independent help host.");

        CrashLog.Write("Started persistent help host PID " + process.Id);
        return process;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(uint processId);

    /// <summary>
    /// Builds the CHM filename and internal topic in the format expected by HTML Help.
    /// </summary>
    internal static string BuildViewerArgument(string path, string? topic)
    {
        // For HH_DISPLAY_TOPIC use the CHM filename followed by its internal
        // topic path. Reusing the same default window type updates that window.
        return topic == null ? path : path + "::" + topic;
    }

    /// <summary>
    /// Returns the selected identifier or the identifier under the caret.
    /// </summary>
    internal static string GetWord(string text, int caretOffset, string? selection = null)
    {
        if (!string.IsNullOrWhiteSpace(selection))
        {
            string selected = selection.Trim();
            bool valid = selected.Length > 0;

            foreach (char c in selected)
                if (!IsWordCharacter(c))
                    valid = false;

            if (valid)
                return selected;
        }

        int start = Math.Clamp(caretOffset, 0, text.Length);
        int end = start;

        while (start > 0 && IsWordCharacter(text[start - 1]))
            start--;

        while (end < text.Length && IsWordCharacter(text[end]))
            end++;

        return text.Substring(start, end - start);
    }

    private static bool IsWordCharacter(char c)
    {
        return char.IsLetterOrDigit(c) || c == '_' || c == '#';
    }

    /// <summary>
    /// Matches a keyword against the language reference directory and its aliases.
    /// </summary>
    internal static string? FindTopic(List<string> topics, string keyword)
    {
        string name = keyword.Trim();
        if (aliases.TryGetValue(name, out string? alias))
            name = alias;
        else if (name.StartsWith('#'))
            name = "_" + name.Substring(1);

        string? best = null;
        int bestScore = -1;

        foreach (string topic in topics)
        {
            string basename = Path.GetFileNameWithoutExtension(topic);
            if (!string.Equals(basename, name, StringComparison.OrdinalIgnoreCase))
                continue;

            // Prefer the language reference to the tutorial if filenames overlap.
            int score = topic.Contains("/Language_Constructs_", StringComparison.OrdinalIgnoreCase) ? 2 : 1;

            if (score > bestScore)
            {
                best = topic;
                bestScore = score;
            }
        }

        return best;
    }

    /// <summary>
    /// Reads HTML filenames from the CHM directory without decompressing the documentation.
    /// </summary>
    internal static List<string> ReadTopics(string path)
    {
        List<string> topics = new List<string>();

        // A CHM stores filenames in uncompressed PMGL directory blocks.
        // We only read that directory, not the compressed documentation content.
        using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);

        // Sizes and offsets below are from the CHM ITSF/ITSP/PMGL directory
        // format. The header offsets are byte offsets, not file positions.
        const int ItsfHeaderSize = 96;
        const int ItspHeaderSize = 84;
        const int PmglHeaderSize = 20;
        const int DirectoryOffsetField = 0x48;
        const int DirectoryLengthField = 0x50;
        const int MaxDirectoryBlockSize = 1024 * 1024;

        byte[] header = new byte[ItsfHeaderSize];
        stream.ReadExactly(header);
        if (!HasSignature(header, "ITSF"))
            throw new InvalidDataException("Invalid compiled help file (ITSF header missing).");

        uint version = UInt32(header, 4);
        if (version != 2 && version != 3)
            throw new InvalidDataException("Unsupported CHM directory version: " + version);

        long directoryOffset = checked((long)UInt64(header, DirectoryOffsetField));
        long directoryLength = checked((long)UInt64(header, DirectoryLengthField));

        if (directoryOffset < 0 || directoryLength < ItspHeaderSize ||
            directoryOffset > stream.Length || directoryLength > stream.Length - directoryOffset)
            throw new InvalidDataException("Invalid CHM directory bounds.");

        stream.Position = directoryOffset;
        byte[] directoryHeader = new byte[ItspHeaderSize];
        stream.ReadExactly(directoryHeader);
        if (!HasSignature(directoryHeader, "ITSP"))
            throw new InvalidDataException("Invalid CHM directory header.");

        int headerLength = checked((int)UInt32(directoryHeader, 8));
        int blockLength = checked((int)UInt32(directoryHeader, 16));
        if (headerLength < ItspHeaderSize || headerLength > directoryLength ||
            blockLength < PmglHeaderSize || blockLength > MaxDirectoryBlockSize)
            throw new InvalidDataException("Invalid CHM directory block size.");

        long directoryEnd = directoryOffset + directoryLength;

        byte[] block = new byte[blockLength];
        for (long blockOffset = directoryOffset + headerLength;
            blockOffset <= directoryEnd - blockLength; blockOffset += blockLength)
        {
            stream.Position = blockOffset;
            stream.ReadExactly(block);

            // PMGI blocks contain index pointers; PMGL blocks contain filenames.
            if (!HasSignature(block, "PMGL"))
                continue;

            int freeSpace = checked((int)UInt32(block, 4));
            int end = blockLength - freeSpace;
            int position = PmglHeaderSize;

            if (end < position || end > blockLength)
                throw new InvalidDataException("Invalid CHM directory entry bounds.");

            while (position < end)
            {
                ulong length = ReadEncodedInteger(block, ref position, end);
                if (length == 0 || length > (ulong)(end - position))
                    throw new InvalidDataException("Invalid CHM directory filename length.");

                string filename = Encoding.UTF8.GetString(block, position, (int)length);
                position += (int)length;

                // The remaining entries identify the content section, offset and length.
                ReadEncodedInteger(block, ref position, end);
                ReadEncodedInteger(block, ref position, end);
                ReadEncodedInteger(block, ref position, end);

                if (filename.StartsWith('/') &&
                    !filename.Contains('\0') &&
                    !filename.Contains("::", StringComparison.Ordinal) &&
                    (filename.EndsWith(".htm", StringComparison.OrdinalIgnoreCase) ||
                     filename.EndsWith(".html", StringComparison.OrdinalIgnoreCase)))
                    topics.Add(filename);
            }
        }

        if (topics.Count == 0)
            throw new InvalidDataException("The compiled help file has no readable HTML topic directory.");

        return topics;
    }

    private static ulong ReadEncodedInteger(byte[] block, ref int position, int end)
    {
        ulong value = 0;

        // CHM compressed integers store seven data bits per byte, high bit first.
        while (position < end)
        {
            if (value > (ulong.MaxValue >> 7))
                throw new InvalidDataException("CHM directory integer overflow.");

            byte next = block[position++];
            value = (value << 7) | (ulong)((uint)next & 0x7fU);
            if ((next & 0x80) == 0)
                return value;
        }

        throw new InvalidDataException("Truncated CHM directory integer.");
    }

    private static bool HasSignature(byte[] bytes, string signature)
    {
        return bytes.Length >= 4 && Encoding.ASCII.GetString(bytes, 0, 4) == signature;
    }

    private static uint UInt32(byte[] bytes, int offset)
    {
        return BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset, 4));
    }

    private static ulong UInt64(byte[] bytes, int offset)
    {
        return BinaryPrimitives.ReadUInt64LittleEndian(bytes.AsSpan(offset, 8));
    }
}


internal sealed class HelpHostRequest
{
    public HelpHostRequest() { }

    public string HelpPath { get; set; } = "";
    public string? Topic { get; set; }
}
