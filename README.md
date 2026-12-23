# Quick Drop for Premiere Pro

Press **Ctrl + Space** in Premiere Pro, type a few letters, press **Enter**. Quick Drop finds and applies effects, transitions, your own presets, sound effects and songs without leaving the keyboard.

## [⬇ Download Quick Drop for Windows](https://github.com/aayuedits/quick-drop-premiere/releases/latest/download/QuickDrop_Setup.exe)

Close Premiere Pro, run the downloaded file, and click **Install**. You don't need the green **Code** button, which is for the source code.

![Quick Drop popup](docs/popup.png)

## What it does

- **Effects and transitions:** every one that Premiere Pro reports, including installed plugins. Small typos still match ("gausian" finds Gaussian Blur).
- **Your presets:** reads the presets you saved in Premiere Pro and rebuilds them on the clip with their values, keyframes and easing. Presets that scripts cannot rebuild (masks, curves) are marked **⚠ Drag in Premiere** in the list: press Enter and Quick Drop finds the preset in the Effects panel for you to drag.
- **Light and fast:** about 30-50 MB of memory, and the preset list loads from a cache in a fraction of a second.
- **Premiere Pro's own presets:** the built-in effect presets and Lumetri looks are in the list too.
- **Several clips at once:** select the clips, press Enter, and all of them get the effect or preset.
- **SFX and songs:** add as many folders of each as you like. Sounds go to the playhead, on the first free audio track, so nothing gets overwritten.
- **Folders:** type `pop`, press Enter on the Pop folder, and browse only those sounds.
- **Preview and favourites:** listen before you add. Click the star on a row and it appears in the **Favourites** tab.
- **Runs only with Premiere Pro:** Quick Drop starts when Premiere Pro opens and closes when Premiere Pro closes.

## Install

You need Windows and Premiere Pro. It is tested on Premiere Pro 2026 (26.3) with Windows 11. It is set up to load in Premiere Pro 2020 and later, but older versions are untested.

1. Download [QuickDrop_Setup.exe](https://github.com/aayuedits/quick-drop-premiere/releases/latest/download/QuickDrop_Setup.exe). If your browser warns about it, choose to keep the file.
2. Close Premiere Pro.
3. Run `QuickDrop_Setup.exe` and click **Install**. No admin rights are needed.
4. Open Premiere Pro and your project, then press **Ctrl + Space**.
5. Click **Settings** in the popup and add your SFX and music folders.

Windows may show "Windows protected your PC" because the app is not code-signed. Click **More info**, then **Run anyway**. If you would rather not, build it yourself with the steps below.

Already downloaded the project with **Code > Download ZIP**? Extract it and run `dist\QuickDrop_Setup.exe`.

## Versions

- **Latest version:** the download link at the top always gives you the newest one.
- **Older versions:** open the [Releases page](https://github.com/aayuedits/quick-drop-premiere/releases), find the version you want, and download `QuickDrop_Setup.exe` under **Assets**.
- **Switch versions:** close Premiere Pro and run the other installer. It replaces the installed version and keeps your folders and favourites.
- **Check your version:** look for Quick Drop in **Windows Settings > Apps > Installed apps**.

## Shortcuts

| Key | Action |
| --- | --- |
| Ctrl + Space | Open Quick Drop (you can change this in Settings) |
| Up / Down | Choose a result |
| Enter | Apply it, or open a folder |
| Ctrl + Enter | Apply it and keep Quick Drop open |
| Tab | Preview a sound |
| Ctrl + F, or click the star | Add or remove a favourite |
| Ctrl + 1 to 7 | Switch between All, Effects, Transitions, Presets, SFX, Songs and Favourites |
| Backspace | Leave a folder when the search box is empty |
| Esc | Close |

Where things go:

- **Effect or preset:** the selected clips, or the clip under the playhead if nothing is selected.
- **Transition:** the edge of the clip nearest the playhead.
- **SFX or song:** the playhead, on the first free audio track.

## How it works

Quick Drop has two parts:

1. **A small Windows app** (`helper/`, C#) draws the popup and the settings window. It registers the shortcut only while Premiere Pro is in front, so the keys work normally in other apps.
2. **A hidden Premiere Pro extension** (`extension/`, CEP and ExtendScript) applies things inside Premiere Pro. The app talks to it over `127.0.0.1`, and it accepts only a short list of Quick Drop commands.

Premiere Pro has no scripting command for applying a saved preset. Quick Drop reads your preset file, adds each effect, and copies its settings and keyframes. Scripts cannot write curved easing, so Quick Drop adds extra keyframes along the curve. The movement matches, but you will see more keyframes than in the original preset. Presets saved in older Premiere Pro versions are mapped to the newest effect layout.

Quick Drop does not send anything to the internet. Your sound files stay where they are.

## What the installer changes

Everything is installed for the current Windows user only:

- The extension in `%APPDATA%\Adobe\CEP\extensions\com.quickdrop`
- The app in `%LOCALAPPDATA%\Programs\QuickDrop`. It does not start with Windows. Premiere Pro starts it, and it closes with Premiere Pro
- Your Quick Drop settings in `%APPDATA%\QuickDrop`
- Adobe's `PlayerDebugMode` setting, turned on so that Premiere Pro loads this unsigned extension. It lets **other unsigned extensions load too**, so only install extensions you trust.

To remove it, go to **Windows Settings > Apps > Installed apps > Quick Drop for Premiere Pro > Uninstall**. This leaves your Quick Drop settings and `PlayerDebugMode` in place.

## Known limits

- **Masks and curves:** presets with a mask, Lumetri curves or colour wheels cannot be rebuilt by scripts. They are marked **⚠ Drag in Premiere**; press Enter to find them in the Effects panel, then drag them onto the clip.
- **Input LUTs:** Quick Drop loads a preset's input LUT where it can. If the colours look wrong, press Ctrl + Z and drag the preset from the Effects panel.
- **Easing graph:** keyframe movement matches the preset, but the speed graph has extra keyframes instead of Bezier handles.
- **Speed:** a preset with many keyframes can take about 3 seconds to apply.
- Some plugins store settings in a private format that cannot be copied. Quick Drop tells you when an effect or setting it tried to copy did not apply, but it cannot detect these private settings.
- Effects and transitions use an undocumented part of Premiere Pro's scripting, so a future update could break them.
- Windows only.

## Troubleshooting

- **Ctrl + Space does nothing:** wait a few seconds after Premiere Pro opens, then check that the blue Quick Drop icon is near the clock. If it isn't, open **Window > Extensions > Quick Drop** in Premiere Pro to start it.
- **Settings shows "Premiere Pro not connected":** close Premiere Pro and open it again.
- **A new preset or plugin is missing:** click **Scan effects** in Settings.

## Build it yourself

The build uses the C# compiler that comes with Windows (.NET Framework 4), so there is nothing else to install. In PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

The installer is created at `dist\QuickDrop_Setup.exe`.

## License

[MIT](LICENSE)

---

Quick Drop is an independent project and is not affiliated with Adobe. Premiere Pro is a trademark of Adobe.
