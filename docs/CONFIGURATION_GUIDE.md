# Configure Orbit

## Assign a website link

Right-click a dial sector and choose **Assign website link…**, or use **Add website link…** inside the sector action picker. Enter the address and an optional sector label, then select **Assign** and **Save Menu**. For Gmail, use **mail.google.com** as the address and **Gmail** as the label. The saved sector opens that address in the Windows default browser.

## Assign a radial sector

1. Open **Radial Menu**, select a saved menu, then select a sector in the list or circular preview. Clicking an empty preview sector opens the picker.
2. Select **Choose action** to search by name or filter by category. The picker includes saved actions, snippets, workflows, submenus, saved bookmark and file references, and discoverable Start Menu shortcuts. Select **Assign** to update the draft.
3. Select **Create action** to open the typed action editor without leaving the menu. Saving the new definition returns it to the selected sector.
4. Edit the sector label, icon glyph or color as needed. Use **Move up** and **Move down** for keyboard-accessible reordering.
5. Select **Save Menu**. Turn on **Use as default** when this is the menu you want the main shortcut to open for its profile. **Test Radial** opens the resolved saved radial menu. Target-aware commands should be invoked with the radial shortcut from the intended application.

**Clear assignment** makes a sector intentionally empty. A disabled or missing destination is identified in the editor. Replace it or clear it and save. **Restore starter menu** asks for confirmation, creates a new eight-sector menu and makes it the current profile's default.

## Quick Text

Open **Quick Text**, select **New Snippet**, fill in the content, choose the category and insertion mode, and select **Save Snippet**. Enable DPAPI protection for data you want encrypted at rest. Select the snippet directly in the radial action picker or the shortcut target list. Use **Open Quick Text picker** as the action type when you want to choose the snippet at invocation time. Use **Use saved snippet** when you want a specific snippet. The saved snippet's mode controls copying or pasting.

## Keyboard actions and shortcuts

Create a **Send keyboard shortcut** action for the keys Orbit should send, such as `Ctrl+T`. Use **Record keys** or enter a chord. Leave the process field blank to send to the original foreground application. A named process and a short delay are optional. The native input path verifies the intended window. A mismatch or a registered Orbit trigger conflict blocks input.

On **Shortcuts**, create a shortcut, record its trigger keys and select a destination. The trigger is the chord you press to invoke Orbit. It can differ from the keys in the action. An optional current-profile restriction limits registration. Check the save status to confirm Windows accepted the registration. Use **Settings** to change the built-in radial, Quick Text and App Switcher chords.

For reusable web links, create an **Open website** action and enter an HTTP or HTTPS URL. The Windows default browser is used when the executable field is blank. To use another browser, enter its full executable path and any browser-specific launch arguments.

## Workflows and application rules

Create and save a workflow with enabled steps. A step can have typed parameters or select a saved action. The same workflow can be assigned directly to a sector or shortcut.

To open a specific menu in an application, select a profile under **Profiles** and expand **Application-specific radial menus**. Enter a process name, select a menu, and optionally enter part of the window title. The rule applies while its profile is active. When context detection provides a contextual radial, that menu has priority. Otherwise Orbit checks application rules and the active profile's default.

## Settings and current limits

| Setting | Where it applies |
|---|---|
| Radial count, radius, labels, colors, default menu | The next invocation of the saved menu |
| Built-in hotkeys | Re-registered after Save Settings. Windows reports conflicts |
| App Switcher process exclusions | The next switcher invocation |
| Context provider switches, timeout, text cap and exclusions | The next context capture |
| Minimize to tray on window close | The next dashboard close |
| Start minimized | The next Orbit start |
| Animation and notification preference | Displayed as disabled planned settings |

Text and file context options depend on what the target application exposes to Windows. General theme controls, OS auto-start, gestures, workspace editing, per-menu hotkeys and standalone bookmark and favorite library editors remain open. The application list currently discovers Start Menu shortcuts. Packaged apps without a shortcut, favorites, recents and a dynamic Applications dial are further roadmap work.
