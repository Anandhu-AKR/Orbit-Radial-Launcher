# Orbit Glass preview

## Slower continuous turns

Preview 19 takes about 865 ms to rotate an eight-sector dial with the mouse wheel or **Ctrl+W / Ctrl+S**. A second turn in the same direction extends the motion while it is moving, so the dial can pass the first sector without stopping. Labels and icons stay upright and share the same animation as their sectors. Fractional touchpad bursts still turn one sector at a time.

Open **Orbit-keyboard-preview-19.exe** from the existing Current folder after exiting the older Orbit from the tray. This preview is for manual verification.

## Ctrl+W and Ctrl+S

In Preview 18, **Ctrl+W** turns the inner dial counterclockwise and **Ctrl+S** turns it clockwise. Add **Shift** to turn the outer pinned-app ring. Plain arrow keys move the highlight, and **Enter** runs the highlighted action.

Open **Orbit-keyboard-preview-18.exe** from the existing Current folder after exiting the older Orbit from the tray.

Debug and Release each passed 122 tests. The packaged Windows sandbox verified the updated shortcuts, Enter selection, and wheel rotation.

## Keyboard turns and responsive scrolling

Preview 17 adds **Ctrl+Left / Ctrl+Right** to turn the inner dial and **Ctrl+Shift+Left / Ctrl+Shift+Right** to turn the outer pinned-app ring when it is present. A keyboard turn highlights an action on that ring. **Enter** runs the highlight, plain arrow keys move the highlight, and **Esc** closes the dial.

An eight-sector turn takes about 330 ms with the keyboard or a mouse wheel. One extra notch can wait while the ring is moving, so a quick second scroll still responds. Scroll bursts that include fractional touchpad deltas get about 420 ms per turn, and momentum within that burst leaves the ring at one sector. Windows wheel events that contain only whole notches use the mouse-wheel behavior.

Open **Orbit-keyboard-preview-17.exe** from the existing Current folder after exiting the older Orbit from the tray.

Debug and Release each passed 122 tests. The published Windows sandbox verified quick consecutive notches, fractional momentum, both keyboard shortcuts, and Enter selection with default and forced software rendering. Physical touchpad feel remains unverified.

## Touchpad fine tuning

Preview 16 takes about 1.25 seconds for a turn on the default eight-sector dial. A new turn requires a pause of at least 450 ms between scroll events, so spaced-out momentum is less likely to start another turn. The dial uses a stationary shadow and updates the hover highlight after the turn settles. Its nearly transparent surface keeps wheel events on the dial as a gap passes under the pointer. Clicking during the turn still selects the sector at the pointer.

Open **Orbit-touchpad-preview-16.exe** from the existing Current folder after exiting the older Orbit from the tray. For animated turns, enable **Animate radial opening and rotation** in Orbit Settings and **Animation effects** in Windows Accessibility.

Debug and Release each passed 121 tests. The published Windows sandbox passed with default and forced software rendering. The test sent fractional scroll events, then spaced out the tail events to verify that they still moved the dial only one sector. Physical touchpad feel remains for manual verification.

## Touchpad scrolling

Preview 15 turns the hovered ring by one sector per scroll burst. Fractional deltas add up to a step, and momentum events cannot queue another turn. Start a new swipe after the ring settles and scrolling has paused briefly. With default settings, an eight-sector ring takes about 900 ms per step.

Open **Orbit-touchpad-preview.exe** from the existing Current folder after exiting the older Orbit from the tray.

Debug and Release each passed 121 tests. The published Windows sandbox sent fractional wheel deltas followed by a momentum burst and confirmed that the dial moved one sector. It also verified independent rotation in Applications. Physical touchpad input remains unverified.

## Edit contextual sectors in the dial

Preview 14 lets you right-click a contextual sector or click **Add action** on an empty sector. The picker shows actions compatible with the active context. Folder actions include **Terminal Here**, **Copy Folder Path**, and **Copy Folder Name**.

Choosing an action already assigned to another sector moves it to the chosen spot and swaps assignments if both sectors are occupied. **Remove action** leaves an empty sector. Changes save immediately for the current context type. Folder, selected-file, link, and selected-text layouts each have their own settings.

Debug and Release each passed 121 tests. The published Windows sandbox right-clicked an empty Folder sector, confirmed the picker offered folder actions, moved Copy Folder Path to that sector, and verified its position after reopening the dial.

## Independent ring scrolling

Preview 13 rotates the ring beneath the pointer. In Applications, scrolling the outer pin ring keeps the inner actions in place. Scrolling the inner ring keeps the pins in place. The center and the gap between rings leave both rings in place.

An eight-slot ring takes about 640 ms per step at the default setting, with a gradual start and stop. Open the preview with **Launch Orbit Rotation.cmd** from the existing Current folder.

Debug and Release each passed 120 tests. The published Windows preview verified that each Applications ring stays in place while the other rotates, and that clicking a moved sector opens the intended picker. Main and contextual rotation also passed.

## Slower wheel rotation

Preview 12 gives each sector a gradual start and stop. At the default animation setting, an eight-sector dial takes about 430 ms per step. Quick wheel movements can queue one extra step. A click or arrow-key selection stops the rotation so the sector stays in place while you choose.

Debug and Release each passed 120 tests. The published Windows sandbox verified scrolling and selection on the main dial, Applications submenu, outer ring, and contextual dial.

## Scroll to rotate the dial

Preview 11 rotates the main dial, submenus, contextual dial, and pinned outer ring with the mouse wheel. Each full notch advances by one inner sector. Labels stay upright, and a click selects the sector at its current position. Rotation follows Orbit's animation setting and the Windows animation preference.

Hold **Shift** and scroll over the **Volume** sector to adjust volume by one percentage point per notch. The dedicated level knobs retain their fine wheel control.

Debug and Release each passed 119 tests. The published Windows sandbox verified wheel rotation in the main dial, Applications submenu, outer pin ring, and selected-file contextual dial. Clicking rotated sectors opened the intended submenu and Applications picker.

## Orbit logo and finer level scrolling

Preview 10 uses the app logo at the center of the main dial, contextual dial, and submenus. The action label and menu navigation still appear around the logo.

One wheel notch adjusts the level by one percentage point. Small precision-wheel movements accumulate until they reach a notch. This applies when scrolling over the main Volume sector or using the Volume, Microphone, or Brightness knob. Keyboard and button increments continue to use the configured values.

Debug and Release each passed 115 tests. A WPF test verified fractional wheel input against a simulated device. The published Windows build showed the logo on the main dial and passed hover and menu switching checks with a selected Explorer file.

## Direct website links

In preview 9, right-click a radial sector and choose **Assign website link…**. You can also select **Add website link…** from the sector action picker. Enter an address such as **mail.google.com**, give it an optional label such as **Gmail**, then select **Assign** and **Save Menu**.

The sector opens the saved page in the Windows default browser. Bare addresses use HTTPS. Full HTTP and HTTPS links retain their path, query and fragment. The link appears in **Actions** for reuse and editing, including the optional browser override.

Debug and Release each passed 114 tests. The published Windows sandbox rejected a file URL, saved a link through the sector picker with the default-browser setting, and opened the exact synthetic URL from that sector with an isolated Chrome profile.

## Applications picker

In preview 8, **Applications → All Apps** opens with search ready. Exact and prefix name matches appear first. Use **All**, **Running**, **Recent**, or **Pinned** to narrow the list. Press **↑** or **↓** to select while the search field stays focused, then press **Enter**. You can also double-click a result or click **Open**. For a running window, the button reads **Switch to**.

**Pin to dial** is beside Open. Expand **More options** to pin a folder or drive or to browse for a portable executable.

Debug and Release each passed 106 tests. The published Windows sandbox verified the empty search state, arrow-key selection, Enter launching Notepad, pinning an app and opening it from the outer ring, and pinning a folder and drive through More options.

## Main menu access and pointer feedback

In preview 7, click **MAIN MENU** in the contextual dial's center or press **Tab** to show the regular menu for the original application. Click **CONTEXT MENU** or press **Tab** to return while the captured selection is current. The same window stays open. The shortcut continues to respect the shared or dedicated context setting.

Enabled sectors show a brighter highlight, a hand pointer and their full label on hover. Moving onto an unavailable sector clears the previous highlight. The main menu keeps its saved sectors and application rules.

Debug and Release each passed 98 tests. The published Windows sandbox used a selected Explorer file to verify that moving the real pointer updates the highlighted action on both menus, unavailable sectors clear the highlight, Tab opens the regular menu, and clicking the hub returns to contextual actions in the same window.

## Contextual dial settings

Preview 6 adds **Record** beside the App Switcher shortcut. In **Settings → Context-Aware Action Engine**, record an optional dedicated contextual shortcut and use **Edit contextual actions** to show, hide or reorder the built-in items within each selection category. Click **Apply settings** to use the changes. Leave the dedicated shortcut blank to let the main shortcut adapt to a supported selection. With a dedicated shortcut configured, the main shortcut opens the regular dial.

Run **Launch Orbit Context.cmd** from the existing Current folder after exiting the older normal instance. The launcher keeps the preview's extracted files on the build drive.

Debug and Release each passed 97 tests. The Windows sandbox recorded and registered the App Switcher and contextual shortcuts, hid Copy File Paths from a real File Explorer selection, and opened the regular dial with its existing shortcut against that same selection. The Explorer test used a 1,800 ms capture timeout after the 350 ms default timed out on this machine.

## Folder and drive actions on the main dial

In preview 5, right-click a main dial sector, choose **Assign folder or drive…**, select the location, and click **Save Menu**. Clicking **Add action** on an empty sector also opens the action picker, where **Add folder or drive…** assigns a location. In the dashboard, **Radial Menu** exposes the same folder picker for the selected sector. Click the saved sector to open File Explorer. These actions use the selected menu's regular sector assignments.

The x64 preview is `B:\CUSTOM TOOLS\Orbit builds\Current\Orbit.App.exe`.

Debug and Release each passed 96 tests. The published Windows sandbox assigned a folder through the main dial's right-click menu, assigned a drive through the action picker, saved both sectors, and opened the saved folder sector in File Explorer.

## Folder and drive pins

In preview 4, open **Applications → All Apps → Pin folder or drive…**. Choose a folder or select a drive root under **This PC**. The location is added to **Pinned to dial** and opens in File Explorer from the Applications outer ring. Apps and locations share eight slots. Select an existing pin and choose **Unpin from dial** to free a slot.

The x64 preview is \`B:\CUSTOM TOOLS\Orbit builds\Current\Orbit-air-preview-4.exe\`. Exit any older normal instance through the tray before launching the new preview with your usual profile. The source checkpoint is \`B:\CUSTOM TOOLS\Orbit backups\orbit-before-location-pins-20261125-112657.zip\`.

Debug and Release each passed 95 tests. Windows UI Automation used the native picker to pin an isolated test folder and a drive root, verified both outer-ring slots, and opened the test folder in File Explorer.

## Pinned applications and persistent media controls

Preview `1.3.0-air.preview.3` is the Windows x64 executable `B:\CUSTOM TOOLS\Orbit builds\Current\Orbit-air-preview-3.exe`. It sits beside the previous executable in the existing Current folder. Exit the previous Orbit instance from the tray before opening the preview with your normal profile. Use `--sandbox` to try it with isolated data.

- Open **Applications → All Apps**, select an application and choose **Pin to dial**. Use the **Pinned to dial** filter to browse or remove pins. Return to the Applications submenu to launch from the outer ring. The **Pin apps** sector opens the same picker when space is available. The ring shows up to eight apps and uses the existing favourites. Pins apply to application submenus without writing generated sectors into saved menus.
- Volume and Microphone open alongside the dial. Closing the controller returns to the same dial. Volume up, Volume down and Mute in Media remain in the dial. The controller closes when its dial is dismissed.
- Use **Settings → Open the dial → Record → Apply settings** to change the global shortcut. Orbit reports native registration conflicts by the shortcut that Windows could not register.
- Fresh profiles use 78% glass opacity. Saved opacity settings get a clearer gradient while 100% stays opaque. Frosted glass is simulated by WPF. The dial and dashboard use bundled Inter Display. Quick Text adds a searchable glass picker with distinct Copy and Paste labels and concealed protected previews.

Debug and Release each passed 94 tests. The Windows UI Automation run pinned packaged Notepad, launched it from an outer sector, opened Volume from the main dial and the Media submenu, saved a synthetic protected snippet, verified its masked preview and search, and changed the native activation shortcut without restarting. Volume writes, player transport and a mixed-DPI setup were outside this run. Direct Media commands use the shared executor and have STA coverage with a fake executor. The sandbox run did not change the active Orbit instance or its profile.

The source checkpoint is `B:\CUSTOM TOOLS\Orbit backups\orbit-before-pinned-dial-20261125-095513.zip`.

## Air dial refinement

The previous preview `1.3.0-air.preview.2` used a lighter translucent top tint, glass edges and backed Satoshi labels. The default opacity is 85% for fresh profiles. The material gradient also applies to saved opacity settings, and 100% remains opaque. Publishing reuses `B:\CUSTOM TOOLS\Orbit builds\Current`.

Debug built cleanly and all 89 Release tests passed. The focused WPF test also verified that the label resolves to the bundled Satoshi font. The published Windows sandbox opened the dial, displayed labels and dismissed it. The captured dial is `B:\CUSTOM TOOLS\Orbit builds\Current\radial.png`.

## Using the preview

Run `scripts/Launch-Orbit.ps1` for a sandbox. Use `-Normal` when a normal instance is no longer running and you want to open the existing profile. Existing menus keep their assignments. To add the Glass starter to an existing profile, open Radial Menu and choose **Restore starter menu**. Orbit creates a new profile default and keeps the older menus.

The fresh starter opens Applications, Volume, Brightness, Quick Text, Windows, Media, Tools and Orbit Settings. Applications, Windows, Media and Tools contain saved submenus. The Applications submenu links to All Apps, running windows, Notepad and Calculator. The Media submenu contains verified audio controls and Windows Settings. Player transport is future work.

**Get started** opens an optional dashboard panel with direct paths to activation and appearance, the application library and volume control. Use the existing radial editor to change a sector. Right-click a saved floating sector to choose replacement or open its editor. Click **Add action** on an empty sector to open its assignment path. Selecting a replacement updates the draft. Select **Save Menu** to commit the complete assignment transaction. **Lock floating menus** disables floating edit entry points.

Mouse activation defaults to Off. Opt in to a roughly 400 ms hold on the middle, back or forward button. The gesture observes the hardware button state without blocking its normal events. Some applications may react to a held button before the dial appears. Optional release-to-execute uses the pointer position in the active mouse-opened dial. Keyboard and mouse activation share the existing kill switch.

## Implementation

- The existing WPF radial control renders translucent gradients, rounded segmented edges and an illuminated hub. Hit tests use the same rounded geometry as the drawn sectors. The existing monitor placement and overlay coordinator remain in use. Selected shortcuts and pointer controls do not change the display configuration until saved.
- Settings exposes six appearance choices and controls for opacity, spacing, icon size, hub size, labels, shadow and animation duration. The dial obeys Windows high contrast and animation policies. The materials are simulated glass on the transparent WPF surface. Native desktop blur and a blur-intensity control remain open.
- Volume and Microphone use Core Audio endpoints. The controller lists active devices by name, can adjust the chosen endpoint and keeps reading state while open. Changing the selected controller device changes which endpoint Orbit adjusts. The Windows default audio route and per-application mixer are separate remaining work. [Core Audio API](https://learn.microsoft.com/en-us/windows/win32/api/endpointvolume/nn-endpointvolume-iaudioendpointvolume)
- Brightness discovers active internal-display WMI providers and DDC/CI-capable external monitors. Each adjustment runs off the UI thread. UI requests are coalesced, then the controller reads the percentage back. An unsupported display gets a capability explanation and disabled adjustment controls. [Internal display WMI](https://learn.microsoft.com/en-us/windows/win32/wmicoreprov/wmimonitorbrightnessmethods) · [DDC/CI brightness](https://learn.microsoft.com/en-us/windows/win32/api/highlevelmonitorconfigurationapi/nf-highlevelmonitorconfigurationapi-getmonitorbrightness)
- All Applications combines per-user and shared Start Menu shortcuts with packaged Windows apps, uses Shell icons and supports portable executable browsing. The picker offers running-window activation and locally saved favourites and recent launches. The radial and shortcut assignment editors discover the same catalog. [Windows application identifiers](https://learn.microsoft.com/en-us/windows/configuration/store/find-aumid)

## Scope still open

Native backdrop blur, fully live dashboard theming, direct-edit commands for duplicating and moving a sector, configurable application groups and radial collection paging remain open. Audio route changes, per-app mixing, media transport, window snapping and monitor movement also remain open. No new sleep, restart or shutdown buttons are exposed. The full existing-feature audit and physical mixed-DPI coverage still need work.

## Rollback

The source-only backup is `B:\CUSTOM TOOLS\Orbit backups\Glass-20261124-202010-955` with 212 checksum-verified files. Live databases and personal snippets were excluded. The previous configuration preview remains in its original versioned publish folder.
