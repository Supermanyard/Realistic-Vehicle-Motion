# Notices and attribution — Realistic Vehicle Motion (RVM)

Realistic Vehicle Motion is a mod for Cities: Skylines and is distributed under
the GNU General Public License, version 2 (GPLv2). See the `LICENSE` file for
the full license text.

## Derived work

RVM incorporates and modifies code from **Advanced Vehicle Options (AVO)**,
a mod created by **SamsamTS** and maintained by its subsequent contributors
(including Tim / FiCa). AVO is published under the GNU GPL v2.

We gratefully acknowledge:

- **SamsamTS** — original author of Advanced Vehicle Options, and of the
  UI utility code (`UIUtils.cs`) used in this project.
- **The AVO contributors** — for the vehicle tuning system, vehicle
  categorisation, list/preview controls and panel layout from which RVM's
  vehicle-parameter subsystem is derived.

The following files are derived, in whole or in part, from AVO and carry a
modification notice in their source header:

- `UIUtils.cs`
- `UIFastList.cs`
- `VehiclePreviewRenderer.cs`
- `VehicleRow.cs`
- `VehicleTuningPanel.cs`
- `TuningOptionPanel.cs`
- `VehicleTuning.cs`
- `VehiclePresets.cs`
- `GlassStyle.cs`
- `UUIIntegration.cs`
- `MainToolbarButton.cs`

Substantial modifications were made by **Ra6mt** during 2026 (RVM versions
1.0.x through 1.2.0), including but not limited to: translation and extension
of the interface to nine languages, new driving-behaviour systems (smooth lane
changes, junction guards, heading smoothing, driver reaction, merging yield,
emergency speed limiting, bump compensation), a live statistics panel,
diagnostic logging and export, and performance presets.

## Third-party components

- **Harmony / CitiesHarmony** — used for runtime patching (separately licensed).
- **TM:PE** — optional integration; RVM reads its per-lane speed limits when
  present. TM:PE is not bundled with this mod.
- **Chart.js** — embedded only in the standalone analysis report
  (`变道平顺性分析报告.html`), not in the mod itself (MIT license).

## No additional restrictions

This distribution adds no restrictions beyond the GPLv2. You may use, modify
and redistribute RVM under the same terms.
