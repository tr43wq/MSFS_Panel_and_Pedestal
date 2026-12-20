# MSFS_PAP (MSFS Panel and Pedestal)

A stand-alone Windows panel for aircraft in MSFS 2020: controls worked with the mouse, and slots for the sim's
pop-out displays. Data comes straight from the sim over SimConnect. For now it has one aircraft, the A320
(FlyByWire A32NX).

The app has an aircraft picker, a card per aircraft it has a panel for, so that more can be added later. It shows
the first time, and after that the app opens the aircraft picked last at once (`aircraft=` in `MSFS_PAP.ini`).
Back to the picker: the grid button left of the window-mode and close buttons on the strip that appears at the
top in full screen, or "기체 선택" in the right-click menu. The snapped pop-outs get their frames back while the
picker is up, and go back into the same slots when the panel opens again. Click a card (or pick it with the arrow
keys and press Enter) to open that aircraft's panel; Esc or closing the picker ends the app. An aircraft is added
with its own panel and an entry in `Aircrafts.All` in `MSFS_PAP.cs`.

## The A320 panel (FlyByWire A32NX)

A control column and four slots for the pop-out displays (PFD, ND, E/WD, SD).

- Control column, three panels: thrust levers with ENG MODE, ENG MASTER 1 / 2, the 1+2 and A/THR lamps and the
  pitch trim wheels; rudder trim, parking brake, the TCAS panel's TRAFFIC selector, speed brake and flaps; RMP 1,
  landing gear, autobrake, brake pressure, BRK FAN and A/SKID & N/W STRG. BRK FAN is a key (a click; HOT and ON
  light as on the panel), A/SKID & N/W STRG a switch dragged up (ON) or down (OFF). TRAFFIC (THRT / ALL / ABV /
  BLW) turns when dragged left or right, or straight to a position when its legend is clicked. RMP 1 shows ACTIVE
  and STBY/CRS side by side with the transfer key between them, and its keys under them: VHF 1 / 2 / 3 pick the
  VHF it shows (and set the A32NX's RMP 1 to it), LOAD loads the frequency the ATSU offers, HF 1, HF 2 and AM do
  nothing (as in the A32NX); SEL lights as on the panel. STBY NAV: NAV hands the navaids' tuning to the RMP (as in
  the A32NX), then VOR / ILS / ADF show their frequencies; the transfer key tunes the standby one (VOR 1, ILS (with
  NAV on both RMPs), ADF 1) and then shows the course (C-ddd), which the next transfer sets. GLS and MLS show
  808.080, as in the A32NX. A click on a window lets a frequency be typed for the VHF shown (for VOR, ILS and ADF
  the standby one, or the course while it is shown). The rudder trim knob right of its number turns NOSE L or
  NOSE R while held (drag it left or right, or hold the mouse down on NOSE L / NOSE R) and springs back when let
  go; a click on the number (a button) sets the trim back to 0. How each control is worked and what it sends: the
  "controls" section of `MSFS_PAP.cs`. A panel is moved by the grip in its top-left corner (into another place, or
  to the other side of the window).
- Display slots: a pop-out window dropped onto a free slot is snapped into it (frame removed) and follows the
  window; one whose title names its display (PFD / ND / EWD / SD) goes to its slot by itself. Dragging a
  snapped one away takes it out again.
- Overhead strip (four-display layout only): the EXT LT switches (STROBE, BEACON, WING, NAV & LOGO, RWY TURN OFF,
  LAND L / R, NOSE) and two cabin signs (SEAT BELTS, NO PORTABLE ELEC DEVICE), at the top; under them the ECAM
  control panel's keys (T.O CONFIG, EMER CANC under its guard, and the SD page keys ENG .. F CTL and ALL, lit as
  the panel lights them), down to the bottom of the strip. Drag a switch up or down as the column's
  levers (or turn the mouse wheel over it for one position); click a key (EMER CANC: a first click lifts its
  guard). NAV & LOGO, NOSE and the ECAM keys do not need the A32NX's own input events, which the sim does not
  always list. The grip in its top-left corner moves the strip:
  between the displays and the column, beside the column's outer side, or beside the displays' outer side. The
  four displays sit in square cells, so the strip takes the black margins beside the square A32NX displays and
  the displays keep their size.
- The window's shape picks the layout: four displays and the column, two displays and the column, the column
  alone, or two displays side by side and the thrust panel. Right-click for full screen (F11), releasing all
  pop-outs, resetting the column's order, its side, and which two displays the two-display layouts show. The
  column's order starts (and resets to) landing gear at the top, thrust in the middle and speed brake at the
  bottom. Settings (the window, the column's order and side, the strip's place) are kept in `MSFS_PAP.ini` next
  to the exe.
- The window repaints only what changed: each of the column's three panels and the strip is drawn again only when
  a value it shows changes (values that drift all the time, as brake pressures, are kept to under a pixel of what
  is drawn), or under the mouse. Nothing changing, it uses next to no CPU.

## Running

1. Start MSFS 2020 with the FlyByWire A32NX.
2. Run `dist\MSFS_PAP\MSFS_PAP.exe` (the first time, pick the A320). The panel connects by itself (again after the
   sim restarts) and shows "WAITING FOR MSFS2020" until then. The exe is the whole app and can be copied anywhere;
   it keeps its settings in `MSFS_PAP.ini` beside itself. It carries the SimConnect libraries: each run writes
   them (with its `SimConnect.cfg`) to `%LOCALAPPDATA%\MSFS_PAP\run-<process id>`, and a second, windowless
   MSFS_PAP process deletes that folder once the panel has ended, closed or not. A folder left anyway (both
   processes killed, the PC switched off) is deleted when the panel next starts.
3. Pop out the displays in the sim and drop them onto the slots.

With the environment variable `MSFS_PAP_DRYRUN` set to a file (for tests), the app writes its commands there
instead of sending them, and leaves the sim's pop-out windows alone. `MSFS_PAP_DRYRUN_POPUPS` can then name a
process whose pop-out-like windows (class AceApp, owned) stand in for the sim's.

## Building

Run `MSFS_PAP\build.cmd`: it compiles `MSFS_PAP.cs` (C# 5, .NET Framework 4, x64) into a single
`dist\MSFS_PAP\MSFS_PAP.exe` with the SimConnect libraries from `MSFS_PAP\lib` embedded in it, and removes copies
of them that older builds left beside the exe. Close MSFS_PAP first. `build.cmd <folder>` builds into another
folder.

## Files

- `MSFS_PAP.cs`: the whole app, in sections: start (common to all aircraft: the app, settings, libraries, the
  aircraft list and picker), then the A320's: window, controls, overhead (the strip's switches and keys), pop-out
  windows, sim (SimConnect), art (the images of the column and the overhead strip, drawn when the app starts)
- `build.cmd`: the build
- `lib\`: the SimConnect libraries (and the C++ runtime they use), embedded in the exe by the build
