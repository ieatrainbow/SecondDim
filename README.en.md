# SecondDim

[Русский](README.md) | **English**

SecondDim controls the brightness of the selected monitors through DDC/CI. While there is no activity on the selected monitors, their brightness decreases smoothly. When activity returns, the base brightness of each monitor is restored. By default, dimming turns on only while a fullscreen app runs on a monitor outside the selected list. You can turn this option off to dim after the delay without activity.

The app is portable: one exe, no installation. It runs on Windows with .NET Framework 4.8.

Download: [SecondDim.exe](https://github.com/ieatrainbow/SecondDim/releases/latest).

## Launch

Download `SecondDim.exe` or build it with `build.cmd`. Run the file.

- A regular launch opens the settings window.
- Starting the app again opens the window of the running instance. A second instance is not created.
- `SecondDim.exe --tray` starts the app in the tray without a window. Autostart uses this option when "Start minimized to tray" is enabled.

At launch, the app reads the current brightness of each selected monitor that is found, separately. If the monitor brightness is equal to the dimmed level, below it, or above it by no more than 2 percentage points, the app restores the saved base brightness of that monitor. Otherwise the current brightness becomes its base brightness.

## Settings window

Dark theme. Settings are saved automatically. There is no "Save" button. At high DPI, the interface scales with the Windows display scale.

All elements are keyboard accessible. Tab moves the focus, arrow keys change slider values, Space toggles check boxes and the On/off switch, and Space or Enter presses buttons.

| Element | Description |
| --- | --- |
| Monitors | A drop-down list with check boxes. You can select one or more monitors. The list shows the hardware code, port, and resolution. The primary monitor is marked. If one monitor is selected, the field shows its name; if several are selected, it shows "Selected: N of M". A missing monitor stays in the list marked "not found". The button on the right refreshes the list and state |
| Base brightness | Brightness as a DDC/CI percentage, 1 to 100%. Each monitor has its own base brightness. The field shows the value of the first selected monitor that is found. Changing the value sets the new base brightness for all selected monitors. To change only one monitor, leave only that monitor selected. Set with the slider or the number field |
| Dimmed brightness | Brightness after dimming, 0% to base minus 1%. Shared by all selected monitors. If a monitor base brightness is below or equal to the dimmed level, the monitor uses base minus 1%. Set with the slider or the number field |
| Delay | Time without activity, 5 to 3600 seconds. The slider scale is nonlinear; mouse selection snaps to 5-second steps |
| Only with a fullscreen app | Dimming turns on only while a monitor outside the selected list shows a fullscreen window. If all monitors are selected, the condition is not met. If this option is off, dimming starts after the delay without activity, even without a fullscreen window. It is on by default |
| Start with Windows | Autostart through `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. At launch, the registry path is checked against the current exe and updated if needed. If the entry cannot be changed, the check box is cleared |
| Start minimized to tray | The window does not open on autostart. This option does not affect a regular launch |
| Status | An indicator at the top of the window and a label: not dimmed, dimmed, paused, or monitor not found. The dot on the left glows yellow when dimming is applied. A DDC/CI error replaces the state with a message and turns the dot red; the full text is shown in a tooltip. If the window is hidden, a tray notification appears once per launch |
| About | The "i" button opens a short description of the app, the version, and the license |
| RU / EN | Switches the language. The button shows the language it switches to |
| Test | Dims all found selected monitors to the dimmed level, holds for 2.5 seconds, then restores the base level. The button is unavailable when no selected monitor is found or a transition is running |
| On/off | Turns automatic dimming on and off. It is on at startup |

The selected monitors dim and restore together. If one of them does not respond to DDC/CI commands, the app continues with the others, does not dim the failed monitor, and shows an error. On exit, the app restores the brightness of every monitor it changed.

If a selected monitor is not found, its key stays in the settings and the list keeps a checked "not found" row. Clear the check box to remove that monitor from the selection. Another monitor is not substituted for the missing one. If none of the selected monitors is found, the app shows "Monitor not found". On the first launch without a saved choice, the app selects the first non-primary monitor. If you clear all check boxes, the selection stays empty on the next launch.

The list updates after a monitor is connected or disconnected and after display settings change. The brightness state is also reapplied after the computer resumes from sleep.

The monitor selection cannot be changed and the Test button is unavailable while a brightness transition or test is running.

Closing the window hides it in the tray. A one-time notification appears on the first close. To exit, use the tray menu.

## Tray menu

- The "Open settings" item shows the window. Double-clicking the icon does the same.
- The "On/off" item turns automatic dimming on or off. A check mark means automatic dimming is on. The state matches the switch in the window.
- The "Test" item dims all found selected monitors, holds for 2.5 seconds, then restores the base level. The item is unavailable when no selected monitor is found or a transition is running.
- The "Exit" item closes the app. If the app lowered the brightness, it first restores the base level.

The tray icon tooltip shows the current state: normal brightness, dimmed, paused, or selected monitors not found.

## Dimming conditions

Dimming turns on when all conditions are met:

1. Automatic dimming is on.
2. At least one selected monitor is found.
3. There is no activity on the selected found monitors for longer than the configured delay. Activity means cursor movement on any selected monitor, the cursor returning to it, or a focused window on any of them.
4. If "Only with a fullscreen app" is on, a visible fullscreen window is open on a monitor outside the selected list. The window width and height are at least 99% of the monitor size, so the window also covers the taskbar area. The window is not maximized with the "Maximize" button; minimized and tool windows do not count.

"Only with a fullscreen app" requires at least one monitor outside the selected list. If the option is off, dimming works with one monitor as well. A fullscreen video on a monitor outside the selected list does not create activity on the selected monitors. If one monitor does not respond to DDC/CI commands, the others continue to dim and restore.

After the computer resumes from sleep, the app reapplies the current brightness state.

## Settings and log

- Settings: `%APPDATA%\SecondDim\settings.json`.
- Log: `%APPDATA%\SecondDim\app.log`. When the file is larger than 256 KB, it is replaced with `app.log.old`.

You can edit the JSON manually. Close the app before editing; changes take effect after a restart. If the file is damaged, the app saves it as `settings.json.bad`, uses default values, and shows a message. Settings from earlier versions with one monitor are migrated automatically.

## Files

| Path | Purpose |
| --- | --- |
| `src\` | Source code |
| `SecondDim.sln`, `SecondDim.csproj` | Visual Studio solution and project |
| `build.cmd`, `build.ps1` | Builds the portable exe |
| `test.cmd`, `test.ps1` | Automated checks that do not need a monitor |
| `tests\` | Source code of the automated checks |
| `TESTING.md` | Manual test checklist |
| `LICENSE` | MIT License terms |
| `.github\workflows\build.yml` | Build and checks in GitHub Actions |
| `assets\app.ico` | App and tray icon. Generated by `tools\make-icon.ps1` |
| `tools\make-icon.ps1` | Generates the `assets\app.ico` icon |
| `dist\SecondDim.exe` | Ready-to-run file. Not stored in Git |

## Build

`build.cmd` builds `dist\SecondDim.exe` with `csc.exe` and creates `assets\app.ico` when needed. Requires Windows with .NET Framework 4.8. Visual Studio is not required. Close the app before building: tray → "Exit". If the file is in use, the build stops with a message.

In Visual Studio, open `SecondDim.sln` and press F5. The debug build is created in `bin\Debug`. Visual Studio builds only the files in `SecondDim.csproj`, while `build.cmd` compiles all `src\*.cs` files. Add new files to the project.

`test.cmd` runs automated checks that do not need a monitor. The manual checklist is in `TESTING.md`. GitHub Actions runs `test.cmd` and `build.cmd` on every push and pull request.

## Limitations

- DDC/CI support is required. Some monitors and adapters do not support it.
- The same DDC/CI brightness value looks different on different monitors.
- DDC/CI commands are sent to monitors one after another, so a transition for several monitors takes longer than for one monitor.
- Brightness reads sometimes fail even when brightness writes work. In that case the transition is not smooth.
- If the monitor does not report its DDC/CI scale, the app uses the last scale saved for it or the 0–100 range. The actual brightness may differ from the configured value in this case.
- The app runs in the user session. It exits when the user signs out.
- On monitors with different display scales, the interface follows the Windows system scale. The window may look stretched; per-monitor scaling is not supported.
- The code is not signed. SmartScreen may warn once on the first launch.
- If you force-quit the process, the brightness may stay reduced. On the next launch, the app restores the saved base brightness of each monitor if its current value is near the dimmed level (see "Launch").

## License

The project is distributed under the MIT License. See `LICENSE`.
