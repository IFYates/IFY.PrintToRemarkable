using IFY.PrintToRemarkable.PInvoke;
using Microsoft.Win32;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

namespace IFY.PrintToRemarkable.Setup;

/// <summary>
/// Provides methods for installing and uninstalling the "Print to reMarkable" application, including creating a virtual printer, setting up a scheduled task, and managing installation directories and registry entries.
/// </summary>
internal static partial class SetupService
{
    /// <summary>
    /// Indicates the installation state.
    /// </summary>
    public enum SetupState
    {
        NotInstalled,
        PartiallyInstalled,
        Installed
    }

    /// <summary>
    /// The name of the printer that will be created by this installer. This is the name that will appear in the Windows "Printers & Scanners" settings.
    /// </summary>
    private const string PRINTER_NAME = "Print to reMarkable";
    /// <summary>
    /// The name of the local port that will be created by this installer. This port will be used by the "Print to reMarkable" printer to write PDF files to a known location on disk, where they can be picked up by the PrintToRemarkable application.
    /// </summary>
    private const string LOCAL_MONITOR_NAME = "Local Port";
    /// <summary>
    /// The name of the print driver that will be used to create the printer. This must match an existing installed print driver on the system. The default Windows "Microsoft Print To PDF" driver is used by this installer.
    /// </summary>
    private const string PRINT_DRIVER_NAME = "Microsoft Print To PDF";
    /// <summary>
    /// The name of the scheduled task that will be created by this installer. This task will be triggered when a print job completes on the "Print to reMarkable" printer, and will launch the PrintToRemarkable application to handle the PDF file.
    /// </summary>
    private const string SCHEDULED_TASK_NAME = "PrintToRemarkableOnPrint";
    /// <summary>
    /// The registry key under which the application will register itself for uninstallation in Windows. This allows the user to uninstall the application from the "Apps & Features" settings in Windows.
    /// </summary>
    private const string UNINSTALL_REGISTRY_KEY = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PrintToRemarkable";

    /// <summary>
    /// Gets the installation directory for the application. This is where the application files will be copied during installation. The default location is "C:\Program Files\Print to reMarkable".
    /// </summary>
    public static string InstallDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Print to reMarkable");

    /// <summary>
    /// Gets the full path to the installed executable of the application. This is the path that will be used when registering the scheduled task and when launching the application from the "Apps & Features" settings in Windows.
    /// </summary>
    public static string InstalledExePath => Path.Combine(InstallDir, "IFY.PrintToRemarkable.exe");

    /// <summary>
    /// Gets the root directory for application data. This is where the application will store its data files. The default location is "C:\ProgramData\PrintToRemarkable".
    /// </summary>
    public static string ProgramDataRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "PrintToRemarkable");

    /// <summary>
    /// Gets the root directory for spooled PDF files. This is where the "Print to reMarkable" printer will write PDF files when a print job is sent to it. The default location is "C:\ProgramData\PrintToRemarkable\Spool".
    /// </summary>
    public static string SpoolRoot => Path.Combine(ProgramDataRoot, "Spool");
    /// <summary>
    /// Gets the full path to the pending PDF file. This is the file that will be created by the "Print to reMarkable" printer when a print job is sent to it. The PrintToRemarkable application will monitor this file and process it when it appears. The default location is "C:\ProgramData\PrintToRemarkable\Spool\pending.pdf".
    /// </summary>
    public static string PendingPdfPath => Path.Combine(SpoolRoot, "pending.pdf");
    /// <summary>
    /// Gets the full path to the log file for the setup process. This file will contain logs of the installation and uninstallation processes, which can be useful for troubleshooting. The default location is "C:\ProgramData\PrintToRemarkable\setup.log".
    /// </summary>
    public static string LogFilePath => Path.Combine(ProgramDataRoot, "setup.log");

    /// <summary>
    /// Determines whether the current process is running with administrator privileges. This is necessary for installing and uninstalling the application, as it requires access to system resources such as printers, scheduled tasks, and the registry.
    /// </summary>
    public static bool IsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    /// <summary>
    /// Gets the current installation state of the application. This checks whether the printer and scheduled task exist, and returns an appropriate SetupState value indicating whether the application is fully installed, partially installed, or not installed at all.
    /// </summary>
    public static SetupState GetState()
    {
        // Determine if the printer exists by attempting to open it
        var printerExists = false;
        var defaults = new PRINTER_DEFAULTSW { DesiredAccess = 0x00000008 /* PRINTER_ACCESS_USE */ };
        if (NativeMethods.OpenPrinterW(PRINTER_NAME, out nint hPrinter, ref defaults))
        {
            printerExists = true;
            NativeMethods.ClosePrinter(hPrinter);
        }

        // Determine if the scheduled task exists by querying it using schtasks.exe
        var taskExists = runProcess("schtasks.exe", $"/Query /TN \"{SCHEDULED_TASK_NAME}\"", ignoreErrors: true) == 0;

        // Return the appropriate SetupState based on the existence of the printer and scheduled task
        return printerExists && taskExists ? SetupState.Installed
               : printerExists || taskExists ? SetupState.PartiallyInstalled
               : SetupState.NotInstalled;
    }

    /// <summary>
    /// Installs the application and configures its local printer, event log, scheduled task, and uninstall
    /// registration.
    /// </summary>
    public static bool Install(Action<string> log)
    {
        var onLog = log;
        log = m => WriteLog(m, onLog);

        try
        {
            log("=== Starting Install ===");
            if (!IsAdministrator())
            {
                throw new InvalidOperationException("Administrator privileges are required.");
            }

            var selfExePath = Environment.ProcessPath
                ?? throw new InvalidOperationException("Could not determine executable path.");

            copyAppToInstallDir(selfExePath, log);
            ensureSpoolDirectoryWithUserAccess(log);

            log($"Adding local port '{PendingPdfPath}'...");
            addOrDeletePortXcv(LOCAL_MONITOR_NAME, "AddPort", PendingPdfPath, allowAlreadyExists: true);
            log("Local port ready.");

            log($"Adding printer '{PRINTER_NAME}' using '{PRINT_DRIVER_NAME}'...");
            var printerInfo = new PRINTER_INFO_2W
            {
                pPrinterName = PRINTER_NAME,
                pPortName = PendingPdfPath,
                pDriverName = PRINT_DRIVER_NAME,
                pPrintProcessor = "winprint",
                pDatatype = "RAW"
            };

            nint hPrinter = NativeMethods.AddPrinterW(null, 2, ref printerInfo);
            if (hPrinter == 0)
            {
                int err = Marshal.GetLastPInvokeError();
                const int ERROR_PRINTER_ALREADY_EXISTS = 1802;
                if (err != ERROR_PRINTER_ALREADY_EXISTS)
                {
                    throw new Win32Exception(err, $"AddPrinterW failed ({err}).");
                }

                log("Printer already exists.");
            }
            else
            {
                NativeMethods.ClosePrinter(hPrinter);
                log("Printer created.");
            }

            log("Enabling PrintService Operational event log...");
            runProcessChecked("wevtutil.exe", "sl Microsoft-Windows-PrintService/Operational /e:true");

            log($"Registering Scheduled Task '{SCHEDULED_TASK_NAME}' -> '{InstalledExePath}'...");
            registerScheduledTask(InstalledExePath);
            log("Scheduled Task registered.");

            registerWindowsUninstall(log);
            log("=== Install Complete ===");
            return true;
        }
        catch (Exception ex)
        {
            log($"Install failed: {ex}");
            return false;
        }
    }

    /// <summary>
    /// Removes the scheduled task, printer, local port, installation directory, and Windows uninstall registration.
    /// </summary>
    public static bool Uninstall(Action<string> log)
    {
        var onLog = log;
        log = m => WriteLog(m, onLog);

        try
        {
            log("=== Starting Uninstall ===");
            if (!IsAdministrator())
            {
                throw new InvalidOperationException("Administrator privileges are required.");
            }

            log($"Removing Scheduled Task '{SCHEDULED_TASK_NAME}'...");
            runProcess("schtasks.exe", $"/Delete /TN \"{SCHEDULED_TASK_NAME}\" /F", ignoreErrors: true);

            log($"Removing printer '{PRINTER_NAME}'...");
            var defaults = new PRINTER_DEFAULTSW { DesiredAccess = 0x000F000C /* PRINTER_ALL_ACCESS */ };
            if (NativeMethods.OpenPrinterW(PRINTER_NAME, out nint hPrinter, ref defaults))
            {
                try
                {
                    if (!NativeMethods.DeletePrinter(hPrinter))
                    {
                        int err = Marshal.GetLastPInvokeError();
                        log($"Warning: DeletePrinter returned {err}.");
                    }
                    else
                    {
                        log("Printer removed.");
                    }
                }
                finally
                {
                    NativeMethods.ClosePrinter(hPrinter);
                }
            }
            else
            {
                log("Printer not found (already removed).");
            }

            log($"Removing local port '{PendingPdfPath}'...");
            try
            {
                addOrDeletePortXcv(LOCAL_MONITOR_NAME, "DeletePort", PendingPdfPath, allowAlreadyExists: false, ignoreNotFound: true);
                log("Local port removed.");
            }
            catch (Exception ex)
            {
                log($"Warning: DeletePort: {ex.Message}");
            }

            removeInstallDir(log);
            unregisterWindowsUninstall(log);
            log("=== Uninstall Complete ===");
            return true;
        }
        catch (Exception ex)
        {
            log($"Uninstall failed: {ex}");
            return false;
        }
    }

    /// <summary>
    /// Copies the application files to the installation directory.
    /// </summary>
    private static void copyAppToInstallDir(string selfExePath, Action<string> log)
    {
        var sourceDir = Path.GetFullPath(Path.GetDirectoryName(selfExePath)!).TrimEnd(Path.DirectorySeparatorChar);
        var targetDir = Path.GetFullPath(InstallDir).TrimEnd(Path.DirectorySeparatorChar);

        if (string.Equals(sourceDir, targetDir, StringComparison.OrdinalIgnoreCase))
        {
            log($"Already running from '{InstallDir}'; skipping file copy.");
            return;
        }

        log($"Copying application files to '{InstallDir}'...");
        Directory.CreateDirectory(InstallDir);

        foreach (var file in Directory.EnumerateFiles(sourceDir))
        {
            var ext = Path.GetExtension(file);
            if (ext.Equals(".pdb", StringComparison.OrdinalIgnoreCase) ||
                ext.Equals(".xml", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var destFile = Path.Combine(InstallDir, Path.GetFileName(file));
            File.Copy(file, destFile, overwrite: true);
        }

        if (!File.Exists(InstalledExePath))
        {
            throw new FileNotFoundException($"Expected executable was not copied to '{InstalledExePath}'.");
        }
    }

    /// <summary>
    /// Removes the installation directory and its contents.If the current process is running from the installation directory, schedules a cleanup command to run after exit.
    /// </summary>
    private static void removeInstallDir(Action<string> log)
    {
        if (!Directory.Exists(InstallDir))
        {
            return;
        }

        var selfDir = Path.GetFullPath(AppContext.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar);
        var targetDir = Path.GetFullPath(InstallDir).TrimEnd(Path.DirectorySeparatorChar);

        if (string.Equals(selfDir, targetDir, StringComparison.OrdinalIgnoreCase))
        {
            log($"Scheduling cleanup of '{InstallDir}' after exit...");
            try
            {
                Process.Start(new ProcessStartInfo("cmd.exe", $"/c timeout /t 2 /nobreak >nul & rmdir /s /q \"{InstallDir}\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = Path.GetTempPath()
                });
            }
            catch (Exception ex)
            {
                log($"Warning: Could not schedule cleanup of '{InstallDir}': {ex.Message}");
            }

            return;
        }

        try
        {
            Directory.Delete(InstallDir, recursive: true);
            log($"Removed '{InstallDir}'.");
        }
        catch (Exception ex)
        {
            log($"Warning: Could not remove '{InstallDir}': {ex.Message}");
        }
        /// <summary>
    }

    /// <summary>
    /// Writes a log message to the setup log file and optionally invokes a callback with the log message.
    /// </summary>
    private static void registerWindowsUninstall(Action<string> log)
    {
        using var key = Registry.LocalMachine.CreateSubKey(UNINSTALL_REGISTRY_KEY);
        key.SetValue("DisplayName", "Print to reMarkable");
        key.SetValue("DisplayVersion", "1.0.0");
        key.SetValue("Publisher", "IFY");
        key.SetValue("DisplayIcon", $"{InstalledExePath},0");
        key.SetValue("InstallLocation", InstallDir);
        key.SetValue("UninstallString", $"\"{InstalledExePath}\" --uninstall");
        key.SetValue("QuietUninstallString", $"\"{InstalledExePath}\" --uninstall");
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        log("Registered in Windows Installed Apps.");
    }

    /// <summary>
    /// Removes the uninstall registry key for the application.
    /// </summary>
    private static void unregisterWindowsUninstall(Action<string> log)
    {
        try
        {
            Registry.LocalMachine.DeleteSubKeyTree(UNINSTALL_REGISTRY_KEY, throwOnMissingSubKey: false);
            log("Removed Windows Installed Apps entry.");
        }
        catch (Exception ex)
        {
            log($"Warning: Could not remove uninstall registry key: {ex.Message}");
        }
    }

    /// <summary>
    /// Writes a log message to the setup log file and optionally invokes a callback with the log message.
    /// </summary>
    public static void WriteLog(string message, Action<string>? onLog = null)
    {
        var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}";
        onLog?.Invoke(line);

        try
        {
            Directory.CreateDirectory(ProgramDataRoot);
            File.AppendAllText(LogFilePath, line + Environment.NewLine);
        }
        catch
        {
            // Never fail setup on log write error
        }
    }

    /// <summary>
    /// Ensures the spool directory exists and grants modify access to all users.
    /// </summary>
    private static void ensureSpoolDirectoryWithUserAccess(Action<string> log)
    {
        var dirInfo = Directory.CreateDirectory(SpoolRoot);
        try
        {
            var security = dirInfo.GetAccessControl();
            var usersSid = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);
            security.AddAccessRule(new FileSystemAccessRule(
                usersSid,
                FileSystemRights.Modify,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None,
                AccessControlType.Allow));
            dirInfo.SetAccessControl(security);
        }
        catch (Exception ex)
        {
            log($"Warning: Could not update ACL on '{SpoolRoot}': {ex.Message}");
        }
    }

    /// <summary>
    /// Registers a scheduled task to launch the application when a PDF print job completes.
    /// </summary>
    private static void registerScheduledTask(string appExePath)
    {
        var subscription = SecurityElement.Escape(
            $"<QueryList><Query Id=\"0\" Path=\"Microsoft-Windows-PrintService/Operational\">" +
            $"<Select Path=\"Microsoft-Windows-PrintService/Operational\">" +
            $"*[System[(EventID=307)] and UserData[DocumentPrinted[Param5='{PRINTER_NAME}']]]" +
            $"</Select></Query></QueryList>");

        var escapedExe = SecurityElement.Escape(appExePath);
        var escapedArgs = SecurityElement.Escape($"--file \"{PendingPdfPath}\" --title \"$(DocTitle)\"");

        var xml = $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.3" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo>
                <Description>Launches Print to reMarkable confirmation dialog when a PDF print job completes.</Description>
              </RegistrationInfo>
              <Triggers>
                <EventTrigger>
                  <Enabled>true</Enabled>
                  <Subscription>{subscription}</Subscription>
                  <ValueQueries>
                    <Value name="DocTitle">UserData/DocumentPrinted/Param2</Value>
                  </ValueQueries>
                </EventTrigger>
              </Triggers>
              <Principals>
                <Principal id="Author">
                  <GroupId>S-1-5-32-545</GroupId>
                  <RunLevel>LeastPrivilege</RunLevel>
                </Principal>
              </Principals>
              <Settings>
                <MultipleInstancesPolicy>Queue</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <AllowHardTerminate>true</AllowHardTerminate>
                <StartWhenAvailable>false</StartWhenAvailable>
                <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
                <AllowStartOnDemand>true</AllowStartOnDemand>
                <Enabled>true</Enabled>
                <Hidden>false</Hidden>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
              </Settings>
              <Actions Context="Author">
                <Exec>
                  <Command>{escapedExe}</Command>
                  <Arguments>{escapedArgs}</Arguments>
                </Exec>
              </Actions>
            </Task>
            """;

        var tempXml = Path.Combine(Path.GetTempPath(), $"PrintToRemarkable_{Guid.NewGuid():N}.xml");
        try
        {
            File.WriteAllText(tempXml, xml, Encoding.Unicode);
            runProcessChecked("schtasks.exe", $"/Create /TN \"{SCHEDULED_TASK_NAME}\" /XML \"{tempXml}\" /F");
        }
        finally
        {
            try { File.Delete(tempXml); } catch { }
        }
    }

    /// <summary>
    /// Runs a process and throws an exception if it fails.
    /// </summary>
    private static void runProcessChecked(string fileName, string arguments)
    {
        runProcess(fileName, arguments, ignoreErrors: false);
    }

    /// <summary>
    /// Runs a process and optionally ignores errors.
    /// </summary>
    private static int runProcess(string fileName, string arguments, bool ignoreErrors)
    {
        var psi = new ProcessStartInfo(fileName, arguments)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        using var proc = Process.Start(psi) ?? throw new InvalidOperationException($"Failed to start {fileName}.");
        var stdout = proc.StandardOutput.ReadToEnd();
        var stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit();

        if (proc.ExitCode != 0 && !ignoreErrors)
        {
            throw new InvalidOperationException($"{fileName} {arguments} failed ({proc.ExitCode}): {stdout} {stderr}".Trim());
        }

        return proc.ExitCode;
    }

    /// <summary>
    /// Adds or deletes a port using the XcvDataW API.
    /// </summary>
    private static unsafe void addOrDeletePortXcv(string monitorName, string command, string portName, bool allowAlreadyExists, bool ignoreNotFound = false)
    {
        var defaults = new PRINTER_DEFAULTSW { DesiredAccess = 0x000F0003 /* SERVER_ALL_ACCESS */ };
        if (!NativeMethods.OpenPrinterW($",XcvMonitor {monitorName}", out nint hXcv, ref defaults))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError(), $"OpenPrinterW(',XcvMonitor {monitorName}') failed.");
        }

        try
        {
            var inputBytes = Encoding.Unicode.GetBytes(portName + "\0");
            fixed (byte* pInput = inputBytes)
            {
                var ok = NativeMethods.XcvDataW(
                    hXcv,
                    command,
                    pInput,
                    (uint)inputBytes.Length,
                    null,
                    0u,
                    out var needed,
                    out var status);
                if (!ok)
                {
                    throw new Win32Exception(Marshal.GetLastPInvokeError(), $"XcvDataW('{command}') failed.");
                }

                const uint ERROR_FILE_NOT_FOUND = 2u;
                const uint ERROR_ALREADY_EXISTS = 183u;
                if (status != 0)
                {
                    if ((!allowAlreadyExists || status != ERROR_ALREADY_EXISTS)
                        && (!ignoreNotFound || status != ERROR_FILE_NOT_FOUND))
                    {
                        throw new Win32Exception((int)status, $"XcvDataW('{command}') returned status {status}.");
                    }
                    return;
                }
            }
        }
        finally
        {
            NativeMethods.ClosePrinter(hXcv);
        }
    }
}
