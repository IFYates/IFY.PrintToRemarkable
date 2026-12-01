# Print to reMarkable

A Windows virtual printer in pure **C# / .NET 10** that captures print jobs as PDFs using Windows' built-in **Microsoft Print To PDF** driver and sends them to the **reMarkable Desktop** app — with no always-on background service.

## Architecture

```text
Any Windows App
  └─▶ "Print to reMarkable" (Microsoft Print To PDF driver → Local Port pending.pdf)
        └─▶ Windows PrintService Event 307 (Task Scheduler: PrintToRemarkableOnPrint)
              └─▶ IFY.PrintToRemarkable.exe (.NET 10 WPF, User Session)
                    ├─ Claims pending.pdf into a per-job spool folder
                    ├─ Prompts to confirm/rename the document title
                    └─▶ Launches reMarkable.exe "<Title>.pdf"
```

- **No custom kernel/v4 print driver**: Uses the inbox `Microsoft Print To PDF` driver, avoiding EV/WHQL driver-signing requirements and AGPL Ghostscript dependencies.
- **No always-on background service**: Uses a standard Windows Local Port (`C:\ProgramData\PrintToRemarkable\Spool\pending.pdf`) and a Task Scheduler Event 307 trigger (`PrintToRemarkableOnPrint`) to launch the confirmation dialog only when a print job completes.

## Project Structure

- `src/PrintToRemarkable.App/` — Unified .NET 10 WPF app (`IFY.PrintToRemarkable.exe`):
  - **Setup mode** (double-click / no args): auto-elevates via UAC, detects install state, installs/uninstalls the printer, local port, and Event 307 Scheduled Task, and logs to `C:\ProgramData\PrintToRemarkable\setup.log`.
  - **Print mode** (`--file` / `--title` from Task Scheduler): runs non-elevated, claims `pending.pdf`, prompts to confirm/rename the document title, auto-discovers `reMarkable.exe`, and launches it.
- `web/` — Single-page marketing website (`index.html`).
- *Planned*:
  - WiX v5 MSI installer with self-contained `.NET 10` runtime for public distribution.

## Prerequisites

- **Windows 10 / 11 (x64)**
- **.NET 10 SDK** (`10.0.402` or later, pinned in `global.json`)

## Build & Publish

Publishing outputs `IFY.PrintToRemarkable.exe` into `.\dist\` (configured via `Directory.Build.props`):

```pwsh
dotnet publish PrintToRemarkable.slnx -c Release -r win-x64
```

## Install / Uninstall

Run `.\dist\IFY.PrintToRemarkable.exe` (prompts for UAC elevation automatically) and click **Install** or **Uninstall**, or pass `--install` / `--uninstall` for headless execution.

- **Install** creates the `C:\ProgramData\PrintToRemarkable\Spool\pending.pdf` local port, adds the `"Print to reMarkable"` printer, enables the `Microsoft-Windows-PrintService/Operational` log, and registers the `PrintToRemarkableOnPrint` Scheduled Task.
- **Uninstall** removes the Scheduled Task, printer, and local port.
- Setup logs are written to `C:\ProgramData\PrintToRemarkable\setup.log`.
