using IFY.PrintToRemarkable.PInvoke;

namespace IFY.PrintToRemarkable.Print;

/// <summary>
/// Dialog for choosing a document title and sending a PDF to reMarkable.
/// </summary>
internal sealed class SendDialog : BaseWindow
{
    private string? _initialFileName;
    private nint _sendTitleEdit;

    public Action<SendDialog>? OnSend { get; set; }
    public Action<SendDialog>? OnCancel { get; set; }

    public void ShowDialog(string initialFileName)
    {
        _initialFileName = initialFileName;

        Show("IFY_PrintToRemarkable_Send", "Print to reMarkable", 430, 210);
    }

    public string GetSendTitle()
    {
        return Win32Ui.GetWindowText(_sendTitleEdit);
    }

    protected override void OnCreate()
    {
        var dpi = Win32Ui.GetDpiForSystem();
        var m = Win32Ui.Scale(20, dpi);
        var cw = Win32Ui.Scale(374, dpi);

        var header = Win32Ui.CreateChild("STATIC", "Send PDF to reMarkable", Win32Ui.WS_VISIBLE | Win32Ui.WS_CHILD, m, m, cw, Win32Ui.Scale(26, dpi), HWnd, 0);
        Win32Ui.SendMessageW(header, Win32Ui.WM_SETFONT, Win32Ui.HFontHeader, 1);

        var label = Win32Ui.CreateChild("STATIC", "Document title", Win32Ui.WS_VISIBLE | Win32Ui.WS_CHILD, m, Win32Ui.Scale(54, dpi), cw, Win32Ui.Scale(20, dpi), HWnd, 0);
        Win32Ui.SendMessageW(label, Win32Ui.WM_SETFONT, Win32Ui.HFontRegular, 1);

        _sendTitleEdit = Win32Ui.CreateChild("EDIT", _initialFileName ?? "Document", Win32Ui.WS_VISIBLE | Win32Ui.WS_CHILD | Win32Ui.WS_TABSTOP | Win32Ui.ES_AUTOHSCROLL, m, Win32Ui.Scale(76, dpi), cw, Win32Ui.Scale(21, dpi), HWnd, 100, Win32Ui.WS_EX_CLIENTEDGE);
        Win32Ui.SendMessageW(_sendTitleEdit, Win32Ui.WM_SETFONT, Win32Ui.HFontRegular, 1);
        var pad = Win32Ui.Scale(6, dpi);
        Win32Ui.SendMessageW(_sendTitleEdit, Win32Ui.EM_SETMARGINS, Win32Ui.EC_LEFTMARGIN | Win32Ui.EC_RIGHTMARGIN, (pad << 16) | pad);

        var btnY = Win32Ui.Scale(122, dpi);
        var btnW = Win32Ui.Scale(145, dpi);
        var cancelW = Win32Ui.Scale(90, dpi);
        var btnH = Win32Ui.Scale(30, dpi);

        var cancelBtn = Win32Ui.CreateChild("BUTTON", "Cancel", Win32Ui.WS_VISIBLE | Win32Ui.WS_CHILD | Win32Ui.WS_TABSTOP, m + cw - btnW - cancelW - Win32Ui.Scale(8, dpi), btnY, cancelW, btnH, HWnd, (int)SendDialogAction.Cancel);
        Win32Ui.SendMessageW(cancelBtn, Win32Ui.WM_SETFONT, Win32Ui.HFontRegular, 1);

        var sendBtn = Win32Ui.CreateChild("BUTTON", "Send to reMarkable", Win32Ui.WS_VISIBLE | Win32Ui.WS_CHILD | Win32Ui.WS_TABSTOP | Win32Ui.BS_DEFPUSHBUTTON, m + cw - btnW, btnY, btnW, btnH, HWnd, (int)SendDialogAction.Send);
        Win32Ui.SendMessageW(sendBtn, Win32Ui.WM_SETFONT, Win32Ui.HFontRegular, 1);

        ActivateAndFocus(_sendTitleEdit);
        Win32Ui.SendMessageW(_sendTitleEdit, Win32Ui.EM_SETSEL, 0, -1);
    }

    protected override bool OnCommand(int id)
    {
        switch ((SendDialogAction)id)
        {
            case SendDialogAction.Send:
                OnSend?.Invoke(this);
                return true;
            case SendDialogAction.Cancel:
                OnCancel?.Invoke(this);
                return true;
        }
        return false;
    }
}
