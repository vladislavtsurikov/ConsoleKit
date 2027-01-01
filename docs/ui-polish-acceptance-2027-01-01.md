# ConsoleKit UI polish acceptance, 2027-01-01

## Changes and behavior

- One ConsolePanel and ConsoleWindowHost in ConsoleKit, linked by both MCPBuilder and MCPBuilderApps; 11 UI-only source files synchronized and hash-checked. No Worker or journal protocol changes.
- Read-only detail selection, exact Ctrl+C for a selected multiline fragment, ordered multi-row copy with full details, distinct selected/visible/path commands, visible success/failure, no host-installed global clipboard hook. The clipboard sink is injectable for fixture tests; production uses the attached Avalonia TopLevel.
- Shared MenuPopup for row/detail context menus; sources are view filters, not producer Enable/Disable. Opening from a status error filters the source, selects latest warning/error, reuses one owned window, preserves log store when closed/reopened.
- Credential redaction in display and copy; bounded incremental entries and coalesced scrolling. DockSurface owns the horizontal divider. Equal Base100 neutral surfaces prevent a dark recessed detail pane; detail text top-aligned. The actual native dark role maps Base100 to RGB 38 and Base200 to RGB 24, contrary to the current web role contract; no ThemeKit palette changed.

## Headless evidence

- Release, .NET SDK 11.0.101: ConsoleKit Showroom 12/12 passed, including tested 5,000 bounded rows, filtering/clear, virtualized rows, redaction, fragment clipboard, multi-selection, visible/path copy and source-window lifecycle. A later focused interaction rerun 2/2 passed including simulated clipboard failure feedback.
- ConsoleKit core Release 49/49 passed through .NET 10 VSTest. SDK 11 built the net10.0 DLL; Program Files dotnet 10 ran it.
- 18 actual PNGs from Avalonia headless Skia, dark/light x widths 640,1080,1440 x DPI 100,125,200: artifacts/ui-polish-console-final.
- Earlier candidate 18 PNGs: artifacts/ui-polish-console. Dark 1080/100 originally list RGB38 and detail RGB24, final list/detail/toolbar RGB38; Light originally list RGB255 detail RGB240, final all RGB255. The earlier capture predates the equal-surface and top alignment adjustments.
- Shared DockSurface null-template crash reproduced by 5000-row filtering/autoscroll and fixed in AbberiaUI; final all 12 tests passed. No actual desktop window, OS clipboard, live Worker or tunnel touched.

Context-menu behavior is implemented through shared AbberiaUI Popup; real native pointer/clipboard testing is intentionally not claimed. Consumer release and wider UI acceptance are tracked by each application's own plan task.
