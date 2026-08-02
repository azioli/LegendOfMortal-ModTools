# Upstream provenance

- Project: [LOM Save Slot Expander](https://gitlab.com/ame-chan/lom_saveslotexpander)
- Author: ame-chan
- Imported release: `v1.2.0`
- Imported commit: `6358e4356b359cea1adfd73e969894805ddf57dd`
- License: MIT; see `LICENSE.txt`.

The source is kept in its original `LOM.SaveSlotExpander` namespace so future upstream changes can be compared directly.

Local integration changes:

- The slot count remains the upstream v1.2.0 default of `100`.
- `EnableComments` defaults to `false`, so the F2 comment editor is not created.
- A separate `EnableSorting` setting was added and defaults to `false`, so the F3 sorting listener is not created.
- When sorting is disabled, a stale `RecentFirst` value cannot reorder the slot list.
- The module is built by the root `build.ps1` and ships its MIT license beside the DLL.
