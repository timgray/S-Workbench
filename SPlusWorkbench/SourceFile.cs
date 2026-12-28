using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;

namespace SPlusWorkbench;

/// <summary>
/// Owns source text, its original encoding and the last known file contents.
/// </summary>
internal sealed class SourceFile
{
    private Encoding encoding = new UTF8Encoding(false, true);
    private byte[]? savedHash;
    private string newline = "\r\n";

    public string? Path { get; private set; }
    public string Text { get; private set; } = "";

    /// <summary>
    /// Reads a module without changing its original encoding or newline convention.
    /// </summary>
    public static SourceFile Read(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        SourceFile file = new SourceFile();
        file.Path = System.IO.Path.GetFullPath(path);
        file.savedHash = SHA256.HashData(bytes);
        int offset = 0;

        // Keep the original encoding and BOM rather than silently upgrading legacy modules.
        if (StartsWith(bytes, new byte[] { 0xEF, 0xBB, 0xBF }))
        {
            file.encoding = new UTF8Encoding(true, true);
            offset = 3;
        }
        else if (StartsWith(bytes, new byte[] { 0xFF, 0xFE }))
        {
            file.encoding = new UnicodeEncoding(false, true, true);
            offset = 2;
        }
        else if (StartsWith(bytes, new byte[] { 0xFE, 0xFF }))
        {
            file.encoding = new UnicodeEncoding(true, true, true);
            offset = 2;
        }
        else
        {
            try
            {
                file.encoding.GetString(bytes);
            }
            catch (DecoderFallbackException)
            {
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                file.encoding = Encoding.GetEncoding(1252,
                    EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
            }
        }

        file.Text = file.encoding.GetString(bytes, offset, bytes.Length - offset);
        if (!file.Text.Contains("\r\n") && file.Text.Contains('\n'))
            file.newline = "\n";
        else if (!file.Text.Contains('\n') && file.Text.Contains('\r'))
            file.newline = "\r";

        return file;
    }

    /// <summary>
    /// Loads a template as a new untitled module so Save cannot overwrite the template file.
    /// </summary>
    public static SourceFile ReadTemplate(string path)
    {
        // Preserve the template encoding and newlines, but detach its identity.
        SourceFile file = Read(path);
        file.Path = null;
        file.savedHash = null;
        return file;
    }

    /// <summary>
    /// Saves a named file only if it is still the same file we last read or saved. Returns false if saving would be unsafe.
    /// </summary>
    public bool TryAutoSave(string text)
    {
        // Never create a file for an untitled buffer, recreate a deleted source,
        // or overwrite changes another editor has already made on disk.
        string? path = Path;
        if (path == null || savedHash == null || !File.Exists(path))
            return false;

        byte[] diskHash = SHA256.HashData(File.ReadAllBytes(path));
        if (!diskHash.AsSpan().SequenceEqual(savedHash))
            return false;

        Save(path, text);
        return true;
    }

    /// <summary>
    /// Writes a complete temporary file before replacing the original, preserving the source encoding.
    /// </summary>
    public void Save(string path, string text)
    {
        string normalized = text.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", newline);
        byte[] preamble = encoding.GetPreamble();
        byte[] content = encoding.GetBytes(normalized);
        byte[] bytes = new byte[preamble.Length + content.Length];
        Buffer.BlockCopy(preamble, 0, bytes, 0, preamble.Length);
        Buffer.BlockCopy(content, 0, bytes, preamble.Length, content.Length);

        // Write the temporary file beside the target so a failed write leaves the original intact.
        string fullPath = System.IO.Path.GetFullPath(path);
        string temporary = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, bytes);
            File.Move(temporary, fullPath, true);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }

        Path = fullPath;
        Text = normalized;
        savedHash = SHA256.HashData(bytes);
    }

    private static bool StartsWith(byte[] data, byte[] prefix)
    {
        if (data.Length < prefix.Length)
            return false;

        for (int i = 0; i < prefix.Length; i++)
            if (data[i] != prefix[i])
                return false;

        return true;
    }
}
