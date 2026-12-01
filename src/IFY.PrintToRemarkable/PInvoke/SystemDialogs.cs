using System.Diagnostics.CodeAnalysis;

namespace IFY.PrintToRemarkable.PInvoke;

internal static class SystemDialogs
{
    public const uint MB_YESNO = 0x00000004;
    public const uint MB_ICONQUESTION = 0x00000020;
    public const int ID_YES = 6;

    /// <summary>
    /// Displays a question dialog with Yes and No buttons.
    /// </summary>
    /// <param name="ownerHwnd">The handle of the window that owns the dialog.</param>
    /// <param name="text">The message to display.</param>
    /// <param name="caption">The dialog title.</param>
    /// <returns>true if the user selects Yes; otherwise, false.</returns>
    public static bool AskQuestion(nint ownerHwnd, string text, string caption)
        => Win32Ui.MessageBoxW(ownerHwnd, text, caption, MB_YESNO | MB_ICONQUESTION) == ID_YES;

    /// <summary>
    /// Displays a file selection dialog and indicates whether the selected file exists.
    /// </summary>
    /// <param name="ownerHwnd">The handle of the window that owns the dialog.</param>
    /// <param name="filters">The file type filter entries, supplied as display-name and file-pattern pairs.</param>
    /// <param name="title">The title displayed in the dialog.</param>
    /// <param name="path">When this method returns true, the selected file path; otherwise, the selected path or null if no path was
    /// selected.</param>
    /// <returns>true if a non-whitespace path was selected and the file exists; otherwise, false.</returns>
    public static unsafe bool BrowseForFile(nint ownerHwnd, string[] filters, string title, [NotNullWhen(true)] out string? path)
    {
        path = null;

        // Show the file open dialog to locate the executable
        var fileBuffer = new char[1024];
        fixed (char* pFile = fileBuffer)
        fixed (char* pFilter = $"{string.Join("\0", filters)}\0")
        fixed (char* pTitle = $"{title}\0")
        {
            var ofn = new Win32Ui.OPENFILENAMEW
            {
                lStructSize = (uint)sizeof(Win32Ui.OPENFILENAMEW),
                hwndOwner = ownerHwnd,
                lpstrFilter = pFilter,
                lpstrFile = pFile,
                nMaxFile = (uint)fileBuffer.Length,
                lpstrTitle = pTitle,
                Flags = 0x00001800 /* OFN_FILEMUSTEXIST | OFN_PATHMUSTEXIST */
            };

            if (Win32Ui.GetOpenFileNameW(ref ofn))
            {
                path = new string(pFile);
            }
        }

        return !string.IsNullOrWhiteSpace(path)
            && File.Exists(path);
    }

    /// <summary>
    /// Displays an informational message box.  
    /// </summary>
    /// <param name="ownerHwnd">The handle of the owner window.</param>
    /// <param name="text">The message to display.</param>
    /// <param name="caption">The title of the message box.</param>
    public static void ShowInfo(nint ownerHwnd, string text, string caption)
        => Win32Ui.MessageBoxW(ownerHwnd, text, caption, 0x00000040 /* MB_ICONINFORMATION */);
}
