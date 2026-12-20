# CupHeads setup and menu design

[Open the renderer](../../CupheadInstaller/renderer/index.html) in a browser for a local, simulated walkthrough. The same HTML, CSS and controls ship in the desktop app. Only the browser loads [sample installation states](preview.js). The installer ships without those fixtures.

## What the player sees

The window opens in dark mode. CupHeads uses red, cream and blue in one soft curve across the right side of the header. Indigo and Sunset offer the blue-violet and orange-teal treatments from the visual references. Arcade moves the color controls onto the faceplate. Open the palette to change themes. The choice stays local. Keys 1 and 2 switch CupHeads and Indigo, or select the corresponding physical button in Arcade.

The heading answers what needs to happen. The rows below show where Cuphead is installed, whether the loader works and whether the installed mod files match the bundle. A version mismatch is a file comparison. The installer cannot tell which copy is newer. The action names the bundled version before replacement. The folder path itself is clickable and the same option is available under Settings.

The default view keeps the name, action, file states and reading path fixed. The release notes and picker use short-lived frosted overlays, following [Windows backdrop guidance](https://learn.microsoft.com/en-us/windows/apps/develop/ui/system-backdrops). The main window retains native Windows controls. Each glass button leaves the center clear. A displacement map bends just the rim, with a reflection that tracks pointer movement. The map is rebuilt only when the button changes size. Text, focus rings and state icons keep the controls usable when the shadows are hard to see, following [W3C guidance on non-text contrast](https://www.w3.org/WAI/WCAG22/Understanding/non-text-contrast.html).

## Lettering and motion

* The logo is an original set of vector letters. The headline tries a locally installed Cuphead Vogue face and falls back to [Jost](https://indestructibletype.com/Jost.html), whose geometric capitals echo the menu. The controls and paths use [IBM Plex Sans](https://carbondesignsystem.com/elements/typography/overview/), also used by IBM's Carbon system. The two bundled Latin fonts have their license files [alongside them](../../CupheadInstaller/renderer/type/). The in-game UI resolves Vogue and Memphis directly through Unity.
* Press states take roughly 80 ms, labels and panels settle over 167 ms, and the progress fill takes 250 ms. These are based on the [Windows motion timings](https://learn.microsoft.com/en-us/windows/apps/design/motion/timing-and-easing). Reduced motion disables travel. There is no continuously animated background.
* The large button cues the next operation. The gradient follows its hover and quiets during verification. The Arcade option uses the physical feedback of [Playdate](https://play.date/) and the mode feedback of the [8BitDo Arcade Stick](https://www.8bitdo.com/arcade-stick/) as references. Its color buttons have no effect on player assignments.
* Real progress comes from the main process through onProgress. Keep verification in the visible operation, consistent with [Steam's downloads design](https://store.steampowered.com/oldnews/88497/?l=english). Never infer success from elapsed time. Only a verified ready state enables Launch.

## Integration and review

Keep the installer sandboxed and expose the existing preload methods. Block concurrent installs. When a write fails, recheck the selected folder and keep the detailed error visible. Exercise missing, mismatched, damaged, legacy and ready states. Confirm canceling Browse leaves the last selection intact. Test the default and minimum windows in a light Windows session as well as a dark one.

The main menu places the creator credit outside the player list. The badge uses the supplied portrait, a pink-to-blue gradient and a crisp border. It opens the same Credits panel as the menu entry. Movement activates the glove. A click must begin and end on the same label. Multiplayer actions use the displayed row ID so a lobby update cannot silently redirect a click. Test with a mouse, a keyboard and a real controller, including focus loss and return to play. See the [playtest matrix](../../tools/PLAYTEST.md).
