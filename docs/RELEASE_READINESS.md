# Orbit release readiness

## Current status

Development preview. The Windows x64 self-contained package is a local smoke-test artifact. Signing, installation and upgrade trials, and the complete product roadmap remain open.

## Evidence

- SDK 10.0.404 built Debug and Release with zero errors and warnings. The Release suite passed 76 tests, compared with 31 at onboarding and 60 after Phase 1.
- An earlier Windows sandbox run covered dashboard startup, radial open/dismiss, creation of a radial menu, preview and installation of a built-in preset, Quick Text opening and dashboard close-to-tray. The resumed self-contained sandbox test verified startup, preset preview, saving and running a one-step workflow, and graceful Settings exit.
- SQLite tests cover additive migration preserving existing rows, transactional rollback on an injected sector write failure, valid imports of stored preset content, backup, editor persistence and saved workflow execution.
- Focus and clipboard failure paths are exercised with deterministic test doubles. External keyboard delivery, real Notepad paste, physical mixed-DPI behavior and normal-profile upgrade are release gates still pending.

## Blockers

- Complete remaining dashboard integration and Phase 3–7 feature gates. Use the [feature matrix](FEATURE_MATRIX.md).
- Validate tray-only startup, normal-profile migration and restart in a dedicated Windows test profile, and run accessibility, DPI and performance measurements.
- Prepare signing and package/upgrade verification before any external distribution. No certificates or publication were requested or performed.
- Review dependency notices and privacy documentation before release. The Windows runtime is bundled only in the self-contained preview.

See the [installation guide](INSTALLATION_GUIDE.md), [development report](FINAL_DEVELOPMENT_REPORT.md) and [runtime matrix](RUNTIME_TEST_MATRIX.md).
