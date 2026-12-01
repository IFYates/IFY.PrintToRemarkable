using System.Runtime.InteropServices;

#pragma warning disable IDE1006 // Naming Styles
namespace IFY.PrintToRemarkable.PInvoke;

/// <summary>
/// Specifies the default data type, printer settings, and access rights used when opening a printer.
/// </summary>
/// <remarks>Corresponds to the Unicode PRINTER_DEFAULTS structure.</remarks>
[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct PRINTER_DEFAULTSW
{
    /// <summary>
    /// The data type used to record a print job.
    /// </summary>
    [MarshalAs(UnmanagedType.LPWStr)] public string? pDatatype;
    /// <summary>
    /// A pointer to a <c>DEVMODE</c> structure.
    /// </summary>
    public nint pDevMode;
    /// <summary>
    /// The access rights requested for the printer.
    /// </summary>
    public uint DesiredAccess;
}

