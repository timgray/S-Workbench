using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace SPlusWorkbench;

// This class runs in a second instance of SPlusWorkbench.exe. It never runs
// inside the editor process, so Windows HTML Help cannot block the editor.
/// <summary>
/// Runs the legacy Windows HTML Help viewer outside the editor process.
/// </summary>
internal sealed class HelpHost
{
    // These command values come from the Windows HTML Help and Win32 APIs.
    // Keep them here rather than putting bare numbers in the P/Invoke calls.
    private const uint DisplayTopic = 0x0000;
    private const uint CloseAll = 0x0012;
    private const uint WindowClose = 0x0010;
    private const int RestoreWindow = 9;

    private readonly string pipeName;
    private readonly int parentProcessId;
    private readonly Dispatcher dispatcher;
    private IntPtr helpWindow;
    private string? currentHelpFile;

    /// <summary>
    /// Creates the helper with the private pipe name and the editor process it belongs to.
    /// </summary>
    public HelpHost(string pipeName, int parentProcessId, Dispatcher dispatcher)
    {
        this.pipeName = pipeName;
        this.parentProcessId = parentProcessId;
        this.dispatcher = dispatcher;
    }

    /// <summary>
    /// Starts the request listener and the monitor that exits when the owning editor closes.
    /// </summary>
    public void Start()
    {
        CrashLog.Write("Persistent help host started. PID: " + Environment.ProcessId);
        _ = Task.Run(ListenAsync);
        _ = Task.Run(MonitorEditorAsync);
    }

    private async Task ListenAsync()
    {
        while (true)
        {
            try
            {
                using NamedPipeServerStream server = new NamedPipeServerStream(
                    pipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

                await server.WaitForConnectionAsync().ConfigureAwait(false);

                using StreamReader reader = new StreamReader(server, Encoding.UTF8,
                    detectEncodingFromByteOrderMarks: false, bufferSize: 1024, leaveOpen: true);

                // A broken or incomplete request cannot hold the listener forever.
                using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                string? json = await reader.ReadLineAsync(timeout.Token).ConfigureAwait(false);

                if (string.IsNullOrWhiteSpace(json) || json.Length > 32768)
                    continue;

                HelpHostRequest? request = JsonSerializer.Deserialize<HelpHostRequest>(json);
                if (request == null)
                    continue;

                // HTML Help is called on the helper's own message-pump thread.
                // The listener does not wait for the viewer to return.
                _ = dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(DisplayRequest));

                void DisplayRequest()
                {
                    Display(request);
                }
            }
            catch (Exception ex)
            {
                CrashLog.Error("Help host pipe", ex);
                await Task.Delay(250).ConfigureAwait(false);
            }
        }
    }

    private async Task MonitorEditorAsync()
    {
        try
        {
            using Process parent = Process.GetProcessById(parentProcessId);
            await parent.WaitForExitAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            CrashLog.Error("Help host editor monitor", ex);
        }

        // This disposable process contains no editor documents. If the IDE exits,
        // close the independent help host even if its viewer is unresponsive.
        Environment.Exit(0);
    }

    private void Display(HelpHostRequest request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.HelpPath) ||
                !Path.GetExtension(request.HelpPath).Equals(".chm", StringComparison.OrdinalIgnoreCase) ||
                !File.Exists(request.HelpPath))
                throw new InvalidDataException("The configured CHM help file is unavailable.");

            if (request.Topic != null && (!request.Topic.StartsWith('/') ||
                request.Topic.Contains("::", StringComparison.Ordinal) ||
                request.Topic.Contains('>') ||
                !(request.Topic.EndsWith(".htm", StringComparison.OrdinalIgnoreCase) ||
                  request.Topic.EndsWith(".html", StringComparison.OrdinalIgnoreCase))))
                throw new InvalidDataException("Invalid internal CHM topic path.");

            if (currentHelpFile != null &&
                !string.Equals(currentHelpFile, request.HelpPath, StringComparison.OrdinalIgnoreCase))
            {
                // Changing to a different CHM must not leave a second help window.
                HtmlHelp(IntPtr.Zero, null, CloseAll, UIntPtr.Zero);
                helpWindow = IntPtr.Zero;
            }

            string topic = HelpService.BuildViewerArgument(request.HelpPath, request.Topic);
            IntPtr previous = helpWindow;

            // The same CHM/default window type is used for every request within
            // this process. HTML Help replaces the topic in its existing window.
            IntPtr result = HtmlHelp(IntPtr.Zero, topic, DisplayTopic, UIntPtr.Zero);

            if (result == IntPtr.Zero)
                throw new InvalidOperationException("Windows HTML Help did not return a viewer window.");

            currentHelpFile = request.HelpPath;
            helpWindow = result;

            // In case a particular CHM creates a new default window, close only
            // the previous viewer belonging to this help host.
            if (previous != IntPtr.Zero && previous != result && IsWindow(previous))
            {
                GetWindowThreadProcessId(previous, out uint previousProcess);
                if (previousProcess == (uint)Environment.ProcessId)
                    PostMessage(previous, WindowClose, UIntPtr.Zero, IntPtr.Zero);
            }

            if (IsIconic(result))
                ShowWindowAsync(result, RestoreWindow);

            // F1 is user initiated. Ask Windows to bring the existing viewer
            // forward; do not make the window topmost or force focus.
            SetForegroundWindow(result);
            CrashLog.Write("Help host displayed topic: " + topic +
                "; window: " + result + "; reused: " + (previous == result));
        }
        catch (Exception ex)
        {
            CrashLog.Error("Help host display", ex);
        }
    }

    [DllImport("hhctrl.ocx", EntryPoint = "HtmlHelpW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern IntPtr HtmlHelp(IntPtr caller, string? file, uint command, UIntPtr data);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(IntPtr window);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr window, uint message, UIntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindowAsync(IntPtr window, int command);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr window);
}
