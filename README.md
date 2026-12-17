# Alpine

Alpine adds a macOS-style menu bar to the primary display on 64-bit Windows. It combines a frosted Control Center, app search, media controls and customizable menus. The Windows taskbar stays available.

![Alpine Control Center in the browser preview](Preview.png)

## Launch

From a Git checkout, use Node 22.12 or newer and npm on Windows. Run the following from the project folder.

```powershell
npm ci
npm run desktop
.\release\Alpine.exe
```

The app is built into `release\`. Keep the executable together with the DLLs and the `ui` folder. If you already have a portable ZIP, extract it completely and open `Alpine.exe`. The build is unsigned.

Target environment is Windows 11 x64 with .NET Framework 4.8 and Microsoft Edge WebView2 Runtime. No Node installation is needed to run the compiled app.

- Click the Windows logo for system tools, settings, and **Quit Alpine**. The blue mountain icon in the notification area also has a quit option.
- Use **Ctrl + Alt + Space** or the magnifying glass to search Start menu shortcuts and menu commands. If another application owns that shortcut, use the magnifying glass.
- Click the switch icon near the clock for Control Center. Select Wi-Fi or Bluetooth to see connections and radio switches. The speaker inside the sound slider mutes and unmutes playback.
- Choose **Window** to switch, minimize, restore, or snap windows. **Go** opens folders in Explorer.
- Use **Menu Bar Settings** to select icons, clock format, the light or dark bar, and optional sign-in launch. Leave the app in its permanent location before enabling sign-in launch.
- Press **Esc** or click outside a panel to close it. Use the arrows to navigate menus.

## Wi-Fi and Bluetooth

- [Wi-Fi](Wi-Fi.png) shows the connected network first, followed by available networks with signal strength, security, and saved status. **Connect to a network** opens the Windows network picker. If Windows blocks discovery, the panel links to location access settings.
- In Wi-Fi, use the **Mobile hotspot** switch to start or stop sharing. Click its label for Windows hotspot settings. If Windows does not expose direct controls, use the settings link.
- [Bluetooth](Bluetooth.png) groups devices into Connected, Paired, and Nearby. For a new accessory, enable pairing mode and select **Pair or manage devices**. To pin the Bluetooth icon, turn on **Bluetooth** in Menu Bar Settings.
- Discovery runs locally while the corresponding panel is open. Refresh restarts discovery. The lists depend on Windows permissions, hardware, and which devices are discoverable. Names are not saved to preferences.

## Customize the bar

Right-click the bar to open **Menu Bar Settings**, or double-click the Alpine tray icon even when the bar is hidden. Changes save automatically. Your existing clock, appearance and icon preferences carry over on upgrade.

- **Customize layout** lets you drag items directly onto the bar or between Left, Center, Right and Hidden. Select an item and use the placement list and arrows for precise changes. Choose **Pin app** to add a Start menu shortcut, then move it like any other item. Choose **Unpin** to remove a pinned app. **Reset layout** returns to the standard arrangement.
- The Focus item appears during a session. Battery appears when hardware is available. When the bar fills up, **•••** contains the remaining items and a settings shortcut.
- **Transparent menu bar** removes the background and switches the bar to white lettering with shadows. Pop-up panels retain their background.
- **Height** ranges from 22 to 120 logical pixels. **Width** ranges from 15 to 100 percent, with a minimum of 220 logical pixels when the screen permits. A shorter bar stays centered. **Reset size** restores the original dimensions.

| Visibility | Behavior |
| --- | --- |
| Docked | The original behavior. Windows reserves a full-width strip at the selected height, even when the visible bar is narrower. |
| Auto-hide | Move the pointer to the top edge of the primary display and pause briefly. The bar slides down, including over a maximized window. It stays visible while a menu is open and slides away when you leave. It reserves no screen space. |
| Auto-hide when maximized | The bar stays visible on the desktop and over restored windows. When a window is maximized or covers the primary display, the bar hides and you can reveal it at the top edge. Restore or minimize the last maximized window to keep the bar visible again. |
| Desktop only | The bar hides when a visible window is maximized or covers the primary display. It returns when those windows are restored or minimized. No work area is reserved. |

Choose either auto-hide mode to adjust **Reveal delay** and **Hide delay**. Use the sliders or type a value from 0 to 5,000 milliseconds. Zero skips the wait before the animation. **Reset delays** restores 80 ms for reveal and 260 ms for hide. The two modes share these values. Search and tray settings work while the bar is hidden.

[Visibility and delay settings](Visibility.png) · [Layout editor](Customize-layout.png) · [Dark appearance](Dark.png) · [Transparent bar](Appearance.png)

## Integration and limits

Alpine targets the last active window with standard Windows shortcuts for File, Edit, and View. Applications decide which shortcuts they handle. Elevated apps may reject input from a normally running bar. The menu is curated and does not mirror every program's own menu.

Brightness uses the WMI monitor interface, generally available on integrated displays. Volume uses the default multimedia endpoint. Radio controls use Windows Runtime APIs. Windows settings links are provided for unsupported hardware and permissions. Nearby Sharing and projection use Windows' own controls. Media information depends on an active Windows media session. Playback buttons send system media keys.

Alpine renders its frosted surfaces inside the bar and menus using a local wallpaper tint. Dark Mode changes Alpine's appearance. Focus is a countdown with a completion notification. Neither feature changes Windows-wide preferences.

Preferences and the WebView2 profile live under `%LOCALAPPDATA%\AlpineMenu`. The optional sign-in setting uses the current user's Run key, value `Alpine`. To remove the app, turn off sign-in launch, quit, and remove its folder. You may also remove the local profile. Alpine uses a low-resolution color sample from the current wallpaper locally at startup. The browser preview wallpaper is excluded from the Windows bundle.

## Development

Use Node 22.12+ and npm. The Windows build script uses the inbox .NET Framework C# compiler, Windows Runtime metadata, and a SHA-256 checked Microsoft WebView2 SDK from NuGet.

```powershell
npm ci
npm run dev
npm run desktop
```

The development URL serves an interactive browser preview with sample devices and synthesized music. Windows-only commands explain how to use the native app. Quit the running desktop app before rebuilding. `npm start` builds and launches it.

- `src/` contains the React, TypeScript and Tailwind interface. `system.ts` connects to the WebView2 message bridge.
- `native/` contains the WinForms host, AppBar registration, device and shell integrations. The host restricts navigation to the bundled interface and maps named actions to desktop operations.
- `scripts/build.ps1` packages the desktop app, dependencies and license files.
- [Preview wallpaper source and generation prompt](ARTWORK.md)

## Tests

```powershell
npm run build
npm test
```

The Playwright suite uses installed Microsoft Edge. To test a desktop build, run the following with Alpine closed.

```powershell
$test = Start-Process .\release\Alpine.exe -ArgumentList '--smoke-test' -WindowStyle Hidden -PassThru -Wait
$test.ExitCode
```

Use `--radio-test` to check Wi-Fi and Bluetooth discovery. It opens the panels in an isolated WebView2 test profile, reports counts without printing names, and leaves radio and hotspot settings unchanged.

An exit code of zero indicates success. Replace `--smoke-test` with `--appbar-test` to exercise resizing, auto-hide and desktop visibility using a temporary test window. The test supplies pointer coordinates to the native visibility logic without moving your mouse. It checks the actual screen color and mouse target below the bar and beside an open menu, then verifies that Windows restores the original work area. The test uses a separate WebView2 profile.
