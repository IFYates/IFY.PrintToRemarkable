using IFY.PrintToRemarkable.PInvoke;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace IFY.PrintToRemarkable;

internal abstract class BaseWindow
{
    private static BaseWindow? _instance;

    public nint HWnd { get; private set; }

    protected void Show(string id, string title, int width, int height)
    {
        _instance = this;

        Win32Ui.InitUiResources();
        var dpi = Win32Ui.GetDpiForSystem();
        var w = Win32Ui.Scale(width, dpi);
        var h = Win32Ui.Scale(height, dpi);
        Win32Ui.CenterRect(w, h, out var x, out var y);

        unsafe
        {
            Win32Ui.RegisterWindowClass(id, &sendWndProc);
        }

        HWnd = Win32Ui.CreateWindowExW(
            Win32Ui.WS_EX_TOPMOST,
            id,
            title,
            Win32Ui.WS_OVERLAPPED | Win32Ui.WS_CAPTION | Win32Ui.WS_SYSMENU | Win32Ui.WS_VISIBLE,
            x, y, w, h,
            0, 0, Win32Ui.GetModuleHandleW(null), 0);

        Win32Ui.RunMessageLoop(HWnd);
        Win32Ui.CleanupUiResources();
    }

    public void Close()
    {
        if (HWnd != 0)
        {
            Win32Ui.DestroyWindow(HWnd);
        }
    }

    public void ActivateAndFocus(nint focusCtrl)
    {
        nint fg = Win32Ui.GetForegroundWindow();
        uint fgThread = fg != 0 ? Win32Ui.GetWindowThreadProcessId(fg, 0) : 0;
        uint curThread = Win32Ui.GetCurrentThreadId();
        bool attached = fgThread != 0 && fgThread != curThread && Win32Ui.AttachThreadInput(curThread, fgThread, true);
        try
        {
            Win32Ui.SetForegroundWindow(HWnd);
            Win32Ui.BringWindowToTop(HWnd);
            Win32Ui.SetActiveWindow(HWnd);
            if (focusCtrl != 0)
            {
                Win32Ui.SetFocus(focusCtrl);
            }
        }
        finally
        {
            if (attached)
            {
                Win32Ui.AttachThreadInput(curThread, fgThread, false);
            }
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint sendWndProc(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        if (msg == Win32Ui.WM_CREATE && _instance?.HWnd == 0)
        {
            _instance.HWnd = hwnd;
            _instance.OnCreate();
            return 0;
        }

        if (_instance?.HWnd != hwnd)
        {
            return Win32Ui.DefWindowProcW(hwnd, msg, wParam, lParam);
        }

        switch (msg)
        {
            case Win32Ui.WM_COMMAND:
                var id = (int)(wParam & 0xFFFF);
                if (_instance.OnCommand(id))
                {
                    return 0;
                }
                break;

            case Win32Ui.WM_CTLCOLORSTATIC:
                _ = Win32Ui.SetBkMode(wParam, 1 /* TRANSPARENT */);
                return Win32Ui.HBgBrush;
            case Win32Ui.WM_DESTROY:
                _instance.HWnd = 0;
                _instance = null;
                Win32Ui.PostQuitMessage(0);
                return 0;
        }

        if (_instance?.OnWindowEvent(msg) == true)
        {
            return 0;
        }
        return Win32Ui.DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    protected abstract void OnCreate();
    protected abstract bool OnCommand(int id);
    protected virtual bool OnWindowEvent(uint msg) => false;
}
