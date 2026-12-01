using IFY.PrintToRemarkable.PInvoke;
using System.Diagnostics;
using System.Text;

namespace IFY.PrintToRemarkable.Print;

internal static class SendToRemarkable
{
    /// <summary>
    /// Processes a PDF file received from the print spooler.
    /// </summary>
    internal static bool ShowSendDialog(string filePath, string[] args)
    {
        if (!File.Exists(filePath))
        {
            SystemDialogs.ShowInfo(0, $"Staged PDF not found:\n{filePath}", "Print to reMarkable");
            return false;
        }

        // Determine the title for the document
        var titleArgIdx = args.IndexOf("--title");
        var title = titleArgIdx >= 0 && titleArgIdx + 1 < args.Length ? args[titleArgIdx + 1] : null;
        if (string.IsNullOrWhiteSpace(title) || title == "$(DocTitle)")
        {
            // If the title is not provided or is a placeholder, use the file name without extension
            title = Path.GetFileNameWithoutExtension(filePath);
        }

        var stagedPath = claimPendingPdf(filePath);

        // Show the dialog
        var dialog = new SendDialog();
        dialog.OnSend = (action) =>
        {
            var sendTitle = dialog.GetSendTitle();
            handleSend(stagedPath, sendTitle, dialog.HWnd);
        };
        dialog.OnCancel = _ =>
        {
            cleanupStagedFolder(stagedPath);
            dialog.Close();
        };
        dialog.ShowDialog(title);

        cleanupStaleSpoolFiles();
        return true;
    }

    /// <summary>
    /// Handles the "Send" action.
    /// </summary>
    private static void handleSend(string stagedPath, string title, nint hwnd)
    {
        // Use the configured path to reMarkable.exe, or ask the user to locate it if not found
        var config = AppConfig.Load();
        var exePath = AppConfig.DiscoverRemarkableExe(config);
        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
        {
            // Ask if the user wants to locate the executable
            if (!SystemDialogs.AskQuestion(hwnd,
                    "Could not find reMarkable.exe automatically. Would you like to locate it now?",
                    "reMarkable Not Found")
                || !SystemDialogs.BrowseForFile(hwnd,
                    [
                        "reMarkable Desktop (reMarkable.exe)", "reMarkable.exe",
                        "Executables (*.exe)", "*.exe"
                    ],
                    "Select reMarkable.exe",
                    out exePath))
            {
                return;
            }

            // Save the user-selected path to the configuration
            config.RemarkableExePath = exePath;
            config.Save();
        }

        var finalPdfPath = renamePdfForTitle(stagedPath, title);

        try
        {
            Process.Start(new ProcessStartInfo(exePath, $"\"{finalPdfPath}\"") { UseShellExecute = true });
            Win32Ui.DestroyWindow(hwnd);
        }
        catch (Exception ex)
        {
            SystemDialogs.ShowInfo(hwnd, $"Failed to launch reMarkable:\n{ex.Message}", "Launch Error");
        }
    }

    /// <summary>
    /// Renames the staged PDF file to match the specified title, ensuring that the file name is safe for the file system.
    /// </summary>
    private static string renamePdfForTitle(string stagedPdfPath, string rawTitle)
    {
        var dir = Path.GetDirectoryName(stagedPdfPath)!;
        var safeTitle = sanitiseFileName(rawTitle);
        if (!safeTitle.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            safeTitle += ".pdf";
        }

        var targetPath = Path.Combine(dir, safeTitle);
        if (!string.Equals(stagedPdfPath, targetPath, StringComparison.OrdinalIgnoreCase))
        {
            File.Move(stagedPdfPath, targetPath, overwrite: true);
        }

        return targetPath;
    }

    /// <summary>
    /// Sanitizes the provided title to create a valid file name by replacing invalid characters with underscores and trimming whitespace.
    /// </summary>
    private static string sanitiseFileName(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return "Document";
        }

        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(title.Length);
        foreach (var ch in title.Trim())
        {
            sb.Append(Array.IndexOf(invalid, ch) >= 0 || char.IsControl(ch) ? '_' : ch);
        }

        var result = sb.ToString().Trim().TrimEnd('.');
        return string.IsNullOrWhiteSpace(result) ? "Document" : result;
    }

    /// <summary>
    /// Claims a "pending.pdf" file by moving it to a unique subdirectory, so that multiple print jobs can be processed concurrently without conflicts.
    /// </summary>
    private static string claimPendingPdf(string sourcePath)
    {
        if (!string.Equals(Path.GetFileName(sourcePath), "pending.pdf", StringComparison.OrdinalIgnoreCase))
        {
            return sourcePath;
        }

        var spoolRoot = Path.GetDirectoryName(sourcePath)!;
        var jobFolder = Path.Combine(spoolRoot, Guid.NewGuid().ToString("N")[..16]);
        Directory.CreateDirectory(jobFolder);
        var claimedPath = Path.Combine(jobFolder, "pending.pdf");

        // Attempt to move the file, retrying a few times if it fails due to file locks
        for (var attempt = 0; attempt < 10; ++attempt)
        {
            try
            {
                File.Copy(sourcePath, claimedPath, overwrite: true);
                return claimedPath;
            }
            catch (IOException) when (attempt < 9)
            {
                Thread.Sleep(150);
            }
        }

        return sourcePath;
    }

    /// <summary>
    /// Cleans up the staged folder containing the PDF file after the send operation is complete or canceled.
    /// </summary>
    private static void cleanupStagedFolder(string? pdfPath)
    {
        try
        {
            var dir = Path.GetDirectoryName(pdfPath);
            if (dir != null && Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
        catch
        {
        }
    }

    /// <summary>
    /// Cleans up stale spool files that are older than 1 hour.
    /// This should only really happen if the application crashes before cleanup can occur.
    /// </summary>
    private static void cleanupStaleSpoolFiles()
    {
        try
        {
            var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            var spoolRoot = Path.Combine(programData, "PrintToRemarkable", "Spool");
            if (!Directory.Exists(spoolRoot))
            {
                return;
            }

            var cutoff = DateTime.UtcNow.AddHours(-1);
            foreach (var dir in Directory.EnumerateDirectories(spoolRoot))
            {
                if (Directory.GetCreationTimeUtc(dir) < cutoff)
                {
                    try { Directory.Delete(dir, recursive: true); } catch { } // Ignore errors during cleanup
                }
            }
        }
        catch { } // Ignore errors during cleanup
    }
}
