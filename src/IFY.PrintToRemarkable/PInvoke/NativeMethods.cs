using System.Runtime.InteropServices;

#pragma warning disable SYSLIB1054 // Use 'LibraryImportAttribute' instead of 'DllImportAttribute' to generate P/Invoke marshalling code at compile time
namespace IFY.PrintToRemarkable.PInvoke;

/// <summary>
/// Provides native interop declarations for managing printers and communicating with Windows print monitors.
/// </summary>
/// <remarks>Printer handles returned by these declarations should be closed with ClosePrinter when no longer
/// needed.</remarks>
internal static partial class NativeMethods
{
    /// <summary>
    /// Adds a printer to the specified print server.
    /// </summary>
    /// <remarks>Close the returned handle by calling ClosePrinter.</remarks>
    /// <param name="pName">The name of the print server. Use null to add the printer to the local computer.</param>
    /// <param name="level">The information level of the printer structure. Must be 2 for a PRINTER_INFO_2W structure.</param>
    /// <param name="pPrinter">A PRINTER_INFO_2W structure containing the printer configuration.</param>
    /// <returns>A handle to the printer if successful; otherwise, null. Call GetLastError to retrieve the error code.</returns>
    [DllImport("winspool.drv", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern nint AddPrinterW(string? pName, uint level, ref PRINTER_INFO_2W pPrinter);

    /// <summary>
    /// Deletes the specified printer.
    /// </summary>
    /// <remarks>The printer is deleted after all open handles to it are closed. Any jobs associated with the
    /// printer are deleted.</remarks>
    /// <param name="hPrinter">A handle to the printer to delete, typically obtained by calling OpenPrinter.</param>
    /// <returns>true if the printer was successfully marked for deletion; otherwise, false.</returns>
    [LibraryImport("winspool.drv", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DeletePrinter(nint hPrinter);

    /// <summary>
    /// Opens a printer or print server and retrieves a handle.
    /// </summary>
    /// <remarks>Close the returned handle with ClosePrinter when it is no longer needed. Printer handles are
    /// not thread-safe.</remarks>
    /// <param name="pPrinterName">The name of the printer or print server to open.</param>
    /// <param name="phPrinter">Receives a handle to the printer or print server.</param>
    /// <param name="pDefault">Specifies the desired data type and access rights for the printer handle.</param>
    /// <returns>true if the function succeeds; otherwise, false. Call GetLastError to retrieve the error code.</returns>
    [DllImport("winspool.drv", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool OpenPrinterW(string pPrinterName, out nint phPrinter, ref PRINTER_DEFAULTSW pDefault);

    /// <summary>
    /// Closes a handle to a printer object.
    /// </summary>
    /// <param name="hPrinter">A handle to the printer object.</param>
    /// <returns><see langword="true"/> if the handle is closed successfully; otherwise, <see langword="false"/>.</returns>
    [LibraryImport("winspool.drv", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool ClosePrinter(nint hPrinter);

    /// <summary>
    /// Sends data to an Xcv monitor.
    /// </summary>
    /// <param name="hXcv">A handle to the Xcv monitor.</param>
    /// <param name="pszDataName">The name of the data to send to the monitor.</param>
    /// <param name="pInputData">A pointer to the input data.</param>
    /// <param name="cbInputData">The size, in bytes, of the input data.</param>
    /// <param name="pOutputData">A pointer to the buffer that receives output data.</param>
    /// <param name="cbOutputData">The size, in bytes, of the output buffer.</param>
    /// <param name="pcbOutputNeeded">Receives the number of bytes required for the output data.</param>
    /// <param name="pdwStatus">Receives the status returned by the Xcv monitor.</param>
    /// <returns>true if the call succeeds; otherwise, false.</returns>
    [LibraryImport("winspool.drv", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static unsafe partial bool XcvDataW(
        nint hXcv,
        string pszDataName,
        byte* pInputData,
        uint cbInputData,
        byte* pOutputData,
        uint cbOutputData,
        out uint pcbOutputNeeded,
        out uint pdwStatus);
}

