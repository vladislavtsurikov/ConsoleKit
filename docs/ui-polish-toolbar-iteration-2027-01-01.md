# ConsoleKit toolbar adaptive layout, 2027-01-01

## Reproduction
Canonical ConsolePanel, fixture log entries, focused source and log path active. Avalonia.Headless with Skia, both built-in Abberia dark/light themes. Before: 640 logical px clips 7 actions (Copy selected/visible, file actions, three severity counters); 940 clips three counters; 1080/1440 fit. User would need a horizontal scrollbar. Before PNG and per-control visual bounds: artifacts/ui-polish-console-toolbar-before.

## Fix
Shared Abberia Toolbar keeps its skin, with wrapping groups (Clear/Collapse, Search, Sources, Copy actions, file actions and severity counters). At widths below 1080 the search field uses 176 instead of 220 px and folder shortcut becomes icon-only with tooltip and automation name. Primary copy/clear/search labels stay visible. All three severity counters remain grouped and named. At 640 all actions fit two rows (81 px toolbar), at 940/1080/1440 a single row (50 px). No scrollbar. Same ConsolePanel source and commands, no Worker/config changes.

## Acceptance
14/14 Release headless Showroom tests passed, including all 12 action bounds visible at 640/940/1080/1440 in both themes and actual headless mouse clicks at widths 640,940,1080 and 640 again. Selection preserved on resize; Copy Selected/Visible/Path exact fake clipboard, severity toggle and search/Clear verified. No system clipboard, native windows, Explorer, production Worker or tunnel launched. 8 after PNG and per-control bound files: artifacts/ui-polish-console-toolbar-after. 16 before/after PNG total; both themes 0 clipped at every tested width after.
