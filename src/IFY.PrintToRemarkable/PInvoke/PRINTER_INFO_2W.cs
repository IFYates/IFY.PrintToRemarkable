using System.Runtime.InteropServices;

#pragma warning disable IDE1006 // Naming Styles
namespace IFY.PrintToRemarkable.PInvoke;

/// <summary>
/// Contains information about a printer.
/// </summary>
[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct PRINTER_INFO_2W
{
    [MarshalAs(UnmanagedType.LPWStr)] public string? pServerName;
    [MarshalAs(UnmanagedType.LPWStr)] public string pPrinterName;
    [MarshalAs(UnmanagedType.LPWStr)] public string? pShareName;
    [MarshalAs(UnmanagedType.LPWStr)] public string pPortName;
    [MarshalAs(UnmanagedType.LPWStr)] public string pDriverName;
    [MarshalAs(UnmanagedType.LPWStr)] public string? pComment;
    [MarshalAs(UnmanagedType.LPWStr)] public string? pLocation;
    public nint pDevMode;
    [MarshalAs(UnmanagedType.LPWStr)] public string? pSepFile;
    [MarshalAs(UnmanagedType.LPWStr)] public string? pPrintProcessor;
    [MarshalAs(UnmanagedType.LPWStr)] public string? pDatatype;
    [MarshalAs(UnmanagedType.LPWStr)] public string? pParameters;
    public nint pSecurityDescriptor;
    public uint Attributes;
    public uint Priority;
    public uint DefaultPriority;
    public uint StartTime;
    public uint UntilTime;
    public uint Status;
    public uint cJobs;
    public uint AveragePPM;
}

