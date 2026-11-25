# Orbit implementation status

Updated 24 November 2026. Phase 1 repaired radial close re-entry, shared overlay coordination, original-window identity and input gating, Quick Text registration and paste safety, dashboard-independent native hotkeys, and selected workflow and placement defects.

| Area | Current evidence |
|---|---|
| Radial and overlays | Windows STA suite passed the original close re-entry, canceled close, duplicate selection, stale context, opening competition, Escape cancellation and 50 disposable-window cycles. |
| Shortcut binding | The real WPF XAML loads five typed Int32 sector values. The generated command accepts them. |
| Hotkeys | Real native message-only registration, OS conflict reporting, disable/re-enable and cleanup passed on Windows without a dashboard. Physical activation of the configured defaults in the new app is pending. |
| Context and actions | Captured HWND/PID/thread flows through menus, action registry and workflow engine. Deterministic mocks verify no input on failed targeting and balanced partial-send cleanup. UIA and actual target activation need end-to-end testing. |
| Quick Text | Production composition resolves fresh WPF picker windows. Synthetic DPAPI snippet load, title search and copy passed with a test clipboard. Live Quick Text paste remains pending. |
| DPI and switcher | Actual placement passed on the available monitor. Coordinate tests cover negative origins and oversized windows. Mixed-DPI and switcher activation need manual validation. DWM thumbnails remain absent. |
| Build and data | Debug and Release succeeded. Release suite passed 60 tests with zero failures or skips. Existing SQLite data was left in place. |
| Typography System | Complete. Embedded official Fontshare Satoshi family (Light 300, Regular 400, Medium 500, Bold 700) as assembly resources with Segoe UI fallback. Centralized in Typography.xaml and Theme.xaml, applied full typographic hierarchy across all views, radial canvas, and overlays with 88 passing regression tests. |

The [feature matrix](FEATURE_MATRIX.md) rates all product modules. The [Phase 1 report](PHASE_1_STABILITY_REPORT.md) and [runtime matrix](RUNTIME_TEST_MATRIX.md) describe coverage and limitations.
