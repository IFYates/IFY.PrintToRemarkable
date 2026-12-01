using IFY.PrintToRemarkable.PInvoke;
using System.Collections.Concurrent;
using System.Diagnostics;

namespace IFY.PrintToRemarkable.Setup;

internal sealed class SetupDialog : BaseWindow
{
    // Custom window messages for logging and completion
    public const int WM_APP = 0x8000;
    public const int WM_APP_LOG = WM_APP + 1;
    public const int WM_APP_DONE_SUCCESS = WM_APP + 2;
    public const int WM_APP_DONE_FAILURE = WM_APP + 3;

    private nint _setupStatusLabel;
    private nint _setupInstallBtn;
    private nint _setupUninstallBtn;
    private nint _setupRefreshBtn;
    private nint _setupLogEdit;
    private bool _setupBusy;
    private string _setupActionName = string.Empty;
    private readonly ConcurrentQueue<string> _logQueue = new();

    public void ShowDialog()
    {
        Show("IFY_PrintToRemarkable_Setup", "Print to reMarkable Setup", 560, 420);
    }

    protected override void OnCreate()
    {
        uint dpi = Win32Ui.GetDpiForSystem();
        int m = Win32Ui.Scale(20, dpi);
        int cw = Win32Ui.Scale(504, dpi);

        var header = Win32Ui.CreateChild("STATIC", "Print to reMarkable Setup", Win32Ui.WS_VISIBLE | Win32Ui.WS_CHILD, m, m, cw, Win32Ui.Scale(28, dpi), HWnd, 0);
        Win32Ui.SendMessageW(header, Win32Ui.WM_SETFONT, Win32Ui.HFontHeader, 1);

        _setupStatusLabel = Win32Ui.CreateChild("STATIC", "Checking status...", Win32Ui.WS_VISIBLE | Win32Ui.WS_CHILD, m, Win32Ui.Scale(52, dpi), cw, Win32Ui.Scale(20, dpi), HWnd, 0);
        Win32Ui.SendMessageW(_setupStatusLabel, Win32Ui.WM_SETFONT, Win32Ui.HFontRegular, 1);

        int btnY = Win32Ui.Scale(82, dpi);
        int btnH = Win32Ui.Scale(30, dpi);
        _setupInstallBtn = Win32Ui.CreateChild("BUTTON", "Install", Win32Ui.WS_VISIBLE | Win32Ui.WS_CHILD | Win32Ui.WS_TABSTOP | Win32Ui.BS_DEFPUSHBUTTON, m, btnY, Win32Ui.Scale(120, dpi), btnH, HWnd, (int)SetupDialogAction.Install);
        _setupUninstallBtn = Win32Ui.CreateChild("BUTTON", "Uninstall", Win32Ui.WS_VISIBLE | Win32Ui.WS_CHILD | Win32Ui.WS_TABSTOP, m + Win32Ui.Scale(130, dpi), btnY, Win32Ui.Scale(105, dpi), btnH, HWnd, (int)SetupDialogAction.Uninstall);
        _setupRefreshBtn = Win32Ui.CreateChild("BUTTON", "Refresh", Win32Ui.WS_VISIBLE | Win32Ui.WS_CHILD | Win32Ui.WS_TABSTOP, m + Win32Ui.Scale(245, dpi), btnY, Win32Ui.Scale(90, dpi), btnH, HWnd, (int)SetupDialogAction.Refresh);
        Win32Ui.SendMessageW(_setupInstallBtn, Win32Ui.WM_SETFONT, Win32Ui.HFontRegular, 1);
        Win32Ui.SendMessageW(_setupUninstallBtn, Win32Ui.WM_SETFONT, Win32Ui.HFontRegular, 1);
        Win32Ui.SendMessageW(_setupRefreshBtn, Win32Ui.WM_SETFONT, Win32Ui.HFontRegular, 1);

        _setupLogEdit = Win32Ui.CreateChild("EDIT", "", Win32Ui.WS_VISIBLE | Win32Ui.WS_CHILD | Win32Ui.WS_VSCROLL | Win32Ui.ES_MULTILINE | Win32Ui.ES_READONLY | Win32Ui.ES_AUTOVSCROLL, m, Win32Ui.Scale(124, dpi), cw, Win32Ui.Scale(206, dpi), HWnd, 105, Win32Ui.WS_EX_CLIENTEDGE);
        Win32Ui.SendMessageW(_setupLogEdit, Win32Ui.WM_SETFONT, Win32Ui.HFontMono, 1);

        var logPathLabel = Win32Ui.CreateChild("STATIC", $"Log: {SetupService.LogFilePath}", Win32Ui.WS_VISIBLE | Win32Ui.WS_CHILD, m, Win32Ui.Scale(344, dpi), cw - Win32Ui.Scale(120, dpi), Win32Ui.Scale(20, dpi), HWnd, 0);
        Win32Ui.SendMessageW(logPathLabel, Win32Ui.WM_SETFONT, Win32Ui.HFontRegular, 1);

        var openLogBtn = Win32Ui.CreateChild("BUTTON", "Open Log File", Win32Ui.WS_VISIBLE | Win32Ui.WS_CHILD | Win32Ui.WS_TABSTOP, m + cw - Win32Ui.Scale(110, dpi), Win32Ui.Scale(338, dpi), Win32Ui.Scale(110, dpi), Win32Ui.Scale(28, dpi), HWnd, (int)SetupDialogAction.OpenLog);
        Win32Ui.SendMessageW(openLogBtn, Win32Ui.WM_SETFONT, Win32Ui.HFontRegular, 1);

        refreshSetupState();
    }

    protected override bool OnCommand(int id)
    {
        if (_setupBusy)
        {
            return true; // Ignore commands while busy
        }

        switch ((SetupDialogAction)id)
        {
            case SetupDialogAction.Install:
                runSetupActionAsync(() => SetupService.Install(queueLog), "Install");
                return true;
            case SetupDialogAction.Uninstall:
                runSetupActionAsync(() => SetupService.Uninstall(queueLog), "Uninstall");
                return true;
            case SetupDialogAction.Refresh:
                refreshSetupState();
                return true;
            case SetupDialogAction.OpenLog:
                if (File.Exists(SetupService.LogFilePath))
                {
                    Process.Start(new ProcessStartInfo(SetupService.LogFilePath) { UseShellExecute = true });
                }
                else
                {
                    SystemDialogs.ShowInfo(HWnd, "No setup log has been written yet.", "Setup Log");
                }
                return true;
        }
        return false;   
    }

    protected override bool OnWindowEvent(uint msg)
    {
        switch (msg)
        {
            case WM_APP_LOG:
                drainLogQueue();
                return true;

            case WM_APP_DONE_SUCCESS:
                completeSetupAction(succeeded: true);
                return true;

            case WM_APP_DONE_FAILURE:
                completeSetupAction(succeeded: false);
                return true;
        }
        return false;
    }

    private void refreshSetupState()
    {
        var state = SetupService.GetState();
        if (state == SetupService.SetupState.Installed)
        {
            Win32Ui.SetWindowTextW(_setupStatusLabel, "Status: Installed");
            Win32Ui.SetWindowTextW(_setupInstallBtn, "Install");
            Win32Ui.EnableWindow(_setupInstallBtn, false);
            Win32Ui.EnableWindow(_setupUninstallBtn, !_setupBusy);
        }
        else if (state == SetupService.SetupState.PartiallyInstalled)
        {
            Win32Ui.SetWindowTextW(_setupStatusLabel, $"Status: Partially installed");
            Win32Ui.SetWindowTextW(_setupInstallBtn, "Repair / Install");
            Win32Ui.EnableWindow(_setupInstallBtn, !_setupBusy);
            Win32Ui.EnableWindow(_setupUninstallBtn, !_setupBusy);
        }
        else
        {
            Win32Ui.SetWindowTextW(_setupStatusLabel, "Status: Not installed");
            Win32Ui.SetWindowTextW(_setupInstallBtn, "Install");
            Win32Ui.EnableWindow(_setupInstallBtn, !_setupBusy);
            Win32Ui.EnableWindow(_setupUninstallBtn, false);
        }

        Win32Ui.EnableWindow(_setupRefreshBtn, !_setupBusy);
    }

    private void runSetupActionAsync(Func<bool> action, string actionName)
    {
        _setupActionName = actionName;
        _setupBusy = true;
        refreshSetupState();

        _ = Task.Run(() =>
        {
            bool succeeded;
            try
            {
                succeeded = action();
            }
            catch (Exception ex)
            {
                SetupService.WriteLog($"ERROR: {ex}", queueLog);
                succeeded = false;
            }

            Win32Ui.PostMessageW(HWnd, succeeded ? WM_APP_DONE_SUCCESS : WM_APP_DONE_FAILURE, 0, 0);
        });
    }

    private void completeSetupAction(bool succeeded)
    {
        drainLogQueue();
        _setupBusy = false;
        refreshSetupState();

        var message = succeeded
            ? $"{_setupActionName} completed."
            : $"{_setupActionName} failed. Check the setup log for details.";
        SystemDialogs.ShowInfo(HWnd, message, "Setup");
    }

    private void queueLog(string line)
    {
        _logQueue.Enqueue(line);
        Win32Ui.PostMessageW(HWnd, WM_APP_LOG, 0, 0);
    }

    private unsafe void drainLogQueue()
    {
        while (_logQueue.TryDequeue(out var line))
        {
            Win32Ui.SendMessageW(_setupLogEdit, Win32Ui.EM_SETSEL, int.MaxValue, int.MaxValue);
            fixed (char* pText = line + "\r\n")
            {
                Win32Ui.SendMessageW(_setupLogEdit, Win32Ui.EM_REPLACESEL, 0, (nint)pText);
            }
        }
    }
}
