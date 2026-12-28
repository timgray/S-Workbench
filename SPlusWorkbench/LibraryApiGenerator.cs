using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SPlusWorkbench;

// Generate the same .api format as the SIMPL+ editor using the installed
// Crestron header API. SPlusUtilities targets the desktop .NET Framework and
// may be x86, so do not load it into the .NET 10 x64 editor process.
/// <summary>
/// Creates API files using the installed Crestron header generator in a separate process.
/// </summary>
internal static class LibraryApiGenerator
{
    private const string HeaderCommand = """
        $ErrorActionPreference = 'Stop'
        try {
            $assembly = [Reflection.Assembly]::LoadFrom($env:SPW_UTILITIES)
            $header = $assembly.GetType('SPlusUtilities.SPlusHeader', $true)
            $create = $header.GetMethod('CreateSPlusHeader', [type[]]@([string], [string]))
            $getErrors = $header.GetMethod('GetErrorList', [type[]]@())
            if ($null -eq $create -or $null -eq $getErrors) {
                throw 'The installed SPlusUtilities assembly does not expose the expected header methods.'
            }
            $null = $create.Invoke($null, [object[]]@($env:SPW_LIBRARY_DLL, $env:SPW_API_OUTPUT))
            $messages = $getErrors.Invoke($null, [object[]]@())
            if ($messages -and $messages.Count -gt 0) {
                foreach ($message in $messages) { [Console]::WriteLine($message) }
                exit 1
            }
            if (-not [IO.File]::Exists($env:SPW_API_OUTPUT)) {
                throw 'The Crestron header API did not produce an output file.'
            }
            exit 0
        } catch {
            [Console]::Error.WriteLine($_.Exception.ToString())
            exit 1
        }
        """;

    /// <summary>
    /// Generates referenced library API files on a worker thread. Returns false if any library could not be generated.
    /// </summary>
    public static Task<bool> GenerateAsync(string compiler, string module, string source,
        bool force, Action<string> output)
    {
        // Archive extraction and process setup must not run on the editor UI thread.
        return Task.Run(GenerateOnWorkerAsync);

        async Task<bool> GenerateOnWorkerAsync()
        {
            List<string> names = LibraryApiFiles.ReferencedNames(source);
            if (names.Count == 0)
                return true;

            string directory = Path.GetDirectoryName(module)!;
            string utilities = Path.Combine(Path.GetDirectoryName(compiler)!, "SPlusUtilities.dll");
            string workFolder = FindWorkFolder(directory);
            string? powershell = FindWindowsPowerShell();
            bool success = true;

            foreach (string name in names)
            {
                string? temp = null;
                try
                {
                    string apiPath = FindFile(workFolder, name + ".api") ??
                        Path.Combine(workFolder, name + ".api");
                    string? clz = FindFile(directory, name + ".clz");
                    string? compiledDll = FindFile(workFolder, name + ".dll");
                    string? input = clz ?? compiledDll;

                    if (!force && File.Exists(apiPath) &&
                        (input == null || File.GetLastWriteTimeUtc(apiPath) >= File.GetLastWriteTimeUtc(input)))
                        continue;

                    if (input == null)
                    {
                        output("API warning: " + name + ": no local CLZ or matching compiled library DLL found.");
                        success = false;
                        continue;
                    }

                    if (!File.Exists(utilities) || powershell == null)
                    {
                        output("API warning: " + name +
                            ": the installed SPlusUtilities.dll or Windows PowerShell was not found.");
                        success = false;
                        continue;
                    }

                    output("Generating SIMPL# API: " + name);
                    // Use a fresh directory so unpacking a CLZ cannot overwrite
                    // the compiler's DLLs or a previously generated API.
                    temp = Path.Combine(Path.GetTempPath(), "SPlusWorkbench-API-" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(temp);
                    string dll;

                    if (clz != null)
                    {
                        ExtractLibrary(clz, temp);
                        dll = FindFile(temp, name + ".dll") ??
                            throw new InvalidDataException("The CLZ does not contain " + name + ".dll.");
                    }
                    else
                    {
                        // When a library is found only in the compiler's work
                        // folder, use that DLL and leave it untouched.
                        dll = compiledDll!;
                    }

                    string stagedApi = Path.Combine(temp, name + ".api");
                    int result = await InvokeHeaderAsync(powershell, utilities, dll, stagedApi, output);
                    if (result != 0 || !File.Exists(stagedApi))
                        throw new InvalidOperationException("Crestron API generation returned exit code " + result + ".");

                    Directory.CreateDirectory(workFolder);
                    File.Copy(stagedApi, apiPath, true);
                    output("API available: " + apiPath);
                }
                catch (Exception ex)
                {
                    CrashLog.Error("Generate API for " + name, ex);
                    output("API warning: " + name + ": " + ex.Message);
                    success = false;
                }
                finally
                {
                    if (temp != null)
                    {
                        try { Directory.Delete(temp, true); }
                        catch (IOException ex)
                        {
                            CrashLog.Error("Removing temporary API files", ex);
                        }
                        catch (UnauthorizedAccessException ex)
                        {
                            CrashLog.Error("Removing temporary API files", ex);
                        }
                    }
                }
            }

            return success;
        }
    }

    private static string FindWorkFolder(string directory)
    {
        string primary = Path.Combine(directory, "SPlsWork");
        string alternate = Path.Combine(directory, "SPIsWork");
        return Directory.Exists(primary) || !Directory.Exists(alternate) ? primary : alternate;
    }

    private static string? FindFile(string directory, string name)
    {
        if (!Directory.Exists(directory))
            return null;

        foreach (string file in Directory.EnumerateFiles(directory, "*", SearchOption.TopDirectoryOnly))
            if (string.Equals(Path.GetFileName(file), name, StringComparison.OrdinalIgnoreCase))
                return file;
        return null;
    }

    private static string? FindWindowsPowerShell()
    {
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string x86 = Path.Combine(windows, "SysWOW64", "WindowsPowerShell", "v1.0", "powershell.exe");
        string native = Path.Combine(windows, "System32", "WindowsPowerShell", "v1.0", "powershell.exe");
        // The legacy header utility may be 32-bit. Prefer the 32-bit
        // Windows PowerShell host and use the native host as a fallback.
        if (File.Exists(x86))
            return x86;
        if (File.Exists(native))
            return native;
        return null;
    }

    // CLZ is a ZIP container. The header utility expects the named library
    // and its dependency assemblies alongside each other. Flatten file entries
    // into our private work directory, rejecting ambiguous or unsafe names.
    /// <summary>
    /// Extracts a CLZ into a private directory, rejecting duplicate or unsafe filenames.
    /// </summary>
    internal static void ExtractLibrary(string archivePath, string destination)
    {
        using ZipArchive archive = ZipFile.OpenRead(archivePath);
        HashSet<string> files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            if (entry.Name.Length == 0)
                continue;

            string name = entry.Name;
            if (name == "." || name == ".." || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                name.Contains('/') || name.Contains('\\') || !files.Add(name))
                throw new InvalidDataException("Invalid or duplicate CLZ file name: " + name);

            entry.ExtractToFile(Path.Combine(destination, name), overwrite: false);
        }
    }

    private static async Task<int> InvokeHeaderAsync(string powershell, string utilities,
        string dll, string api, Action<string> output)
    {
        ProcessStartInfo start = new ProcessStartInfo
        {
            FileName = powershell,
            WorkingDirectory = Path.GetDirectoryName(dll)!,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        // Pass paths as environment variables, never as interpolated script text.
        start.Environment["SPW_UTILITIES"] = utilities;
        start.Environment["PATH"] = Path.GetDirectoryName(utilities) + Path.PathSeparator +
            Environment.GetEnvironmentVariable("PATH");
        start.Environment["SPW_LIBRARY_DLL"] = dll;
        start.Environment["SPW_API_OUTPUT"] = api;
        start.ArgumentList.Add("-NoProfile");
        start.ArgumentList.Add("-NonInteractive");
        start.ArgumentList.Add("-EncodedCommand");
        start.ArgumentList.Add(Convert.ToBase64String(Encoding.Unicode.GetBytes(HeaderCommand)));

        using Process process = Process.Start(start) ??
            throw new InvalidOperationException("Could not start the Windows header utility host.");
        // Start reading both pipes before waiting for the process. Otherwise
        // a full output pipe can keep PowerShell from exiting.
        Task<string> stdout = process.StandardOutput.ReadToEndAsync();
        Task<string> stderr = process.StandardError.ReadToEndAsync();
        using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));

        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
            throw new TimeoutException("Crestron API generation timed out.");
        }

        WriteLines(await stdout, output);
        WriteLines(await stderr, output);
        return process.ExitCode;
    }

    private static void WriteLines(string text, Action<string> output)
    {
        using StringReader reader = new StringReader(text);
        string? line;
        while ((line = reader.ReadLine()) != null)
            if (!string.IsNullOrWhiteSpace(line))
                output("API: " + line);
    }
}
