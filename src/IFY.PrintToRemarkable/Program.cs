using IFY.PrintToRemarkable.Print;
using IFY.PrintToRemarkable.Setup;
using System.Diagnostics;

namespace IFY.PrintToRemarkable;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // Receiving a file path from the print spooler
        // Show a dialog to send the PDF to reMarkable
        var fileArgIdx = args.IndexOf("--file");
        if (fileArgIdx >= 0 && fileArgIdx + 1 < args.Length)
        {
            var filePath = args[fileArgIdx + 1];
            return SendToRemarkable.ShowSendDialog(filePath, args) ? 0 : 1;
        }

        // All other command line arguments require admin privileges
        if (!SetupService.IsAdministrator())
        {
            relaunchElevated(args);
            return 0;
        }

        // Install the service
        if (args.Any(a => a is "install" or "--install"))
        {
            return SetupService.Install(_ => { }) ? 0 : 1;
        }

        // Uninstall the service
        if (args.Any(a => a is "uninstall" or "--uninstall"))
        {
            return SetupService.Uninstall(_ => { }) ? 0 : 1;
        }

        // Show the setup window
        var setupDialog = new SetupDialog();
        setupDialog.ShowDialog();
        return 0;
    }

    /// <summary>
    /// Restarts the current process with elevated privileges.  
    /// </summary>
    /// <param name="arguments">The command-line arguments to pass to the elevated process.</param>
    private static void relaunchElevated(IEnumerable<string> arguments)
    {
        var exePath = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exePath))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(exePath, arguments)
            {
                UseShellExecute = true,
                Verb = "runas"
            });
        }
        catch
        {
            // User declined UAC prompt
        }
    }
}
