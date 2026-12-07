<div align="center">

<img src="assets/branding/orbit-app-icon-128.png" alt="Orbit Logo" width="110" />

<br />

# O R B I T

**L A U N C H &nbsp; A N Y T H I N G &nbsp; A T &nbsp; Y O U R &nbsp; C U R S O R**

<br />

<a href="#core-features">Features</a> &nbsp; ⯁ &nbsp; <a href="#browser-context-controls">Browser</a> &nbsp; ⯁ &nbsp; <a href="#built-in-dials--tools">Dials</a> &nbsp; ⯁ &nbsp; <a href="#lightweight-footprint">Memory</a> &nbsp; ⯁ &nbsp; <a href="#install--configure">Install</a> &nbsp; ⯁ &nbsp; <a href="docs/USER_GUIDE.md">Docs</a>

<br />
<br />

> Orbit is a local-first radial launcher and rotary control hub for Windows. It brings apps, folders, snippets, hardware dials, and window actions directly beneath your cursor through a fast translucent glass wheel — with zero cloud dependency.

<br />

<img src="assets/branding/orbit-dial-preview.png" alt="Orbit Radial Dial Preview" width="520" />

</div>

<br />
<p align="center">⸻ ✧ ⸻</p>
<br />

<h2 align="center" id="core-features">C O R E &nbsp; F E A T U R E S</h2>

<br />

<table align="center" width="100%">
  <tr>
    <td width="50%" valign="top">
      <b>⯁ Context-Aware Radial Dial</b><br/>
      Summons around your cursor with 4–12 customizable sectors, nested submenus, and smooth <kbd>Q</kbd> / <kbd>E</kbd> or scroll-wheel rotation.
    </td>
    <td width="50%" valign="top">
      <b>⯁ Rotary Hardware Dials</b><br/>
      20-block circular meters for Master Volume, Microphone level, and Monitor Brightness (DDC/CI) paired with a sleek glass HUD capsule.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <b>⯁ Center-Hub Power Menu</b><br/>
      Click and drag the center Orbit logo to trigger Sleep, Restart, Shut Down, Close All Open Windows, Sign Out, or Lock PC.
    </td>
    <td width="50%" valign="top">
      <b>⯁ Smart Text &amp; Clipboard</b><br/>
      Context-aware tools (Math, Hex↔RGB, JSON, Epoch, JWT Decoder, Base64, URL Decode) plus Quick Text snippets protected with Windows DPAPI.
    </td>
  </tr>
</table>

<br />
<p align="center">⸻ ✧ ⸻</p>
<br />

<h2 align="center">T H E &nbsp; P H I L O S O P H Y</h2>

<br />

<p align="center">Desktop control shouldn't require hunting through menus or memorizing dozens of chords. Orbit puts everything one flick away.</p>

<div align="center">

<br />

` S H O R T C U T `
<br />↓<br />
` C O N T E X T `
<br />↓<br />
` R A D I A L  D I A L `
<br />↓<br />
` I N S T A N T  A C T I O N `

<br />

**The goal is simple:**
<br />
<i>Summon it. Flick it. Done.</i>

</div>

<br />
<p align="center">⸻ ✧ ⸻</p>
<br />

<h2 align="center" id="browser-context-controls">B R O W S E R &nbsp; C O N T E X T &nbsp; C O N T R O L S</h2>

<br />

<p align="center">When Chrome, Edge, Firefox, Brave, Vivaldi, Opera, Opera GX, or Chromium is active, Orbit automatically surfaces native browser controls around your cursor — no browser extension required.</p>

<div align="center">
<br />
<img src="assets/branding/orbit-browser-ring.png" alt="Orbit Browser Context Ring Preview" width="640" />
</div>

<br />
<p align="center">⸻ ✧ ⸻</p>
<br />

<h2 align="center" id="built-in-dials--tools">B U I L T - I N &nbsp; D I A L S &nbsp; &amp; &nbsp; T O O L S</h2>

<br />

<p align="center">Focused desktop controls engineered for single-flick speed and zero clutter.</p>

<br />

<table align="center" width="100%">
  <tr>
    <td width="33%">▪ Applications Launcher</td>
    <td width="33%">▪ Live Folder Dial</td>
    <td width="33%">▪ App Switcher (Alt+Space)</td>
  </tr>
  <tr>
    <td width="33%">▪ 20-Block Volume Dial</td>
    <td width="33%">▪ 20-Block Brightness Dial</td>
    <td width="33%">▪ Media Controls Ring</td>
  </tr>
  <tr>
    <td width="33%">▪ Quick Text Snippets</td>
    <td width="33%">▪ Clipboard History Ring</td>
    <td width="33%">▪ Screen Capture &amp; Color Picker</td>
  </tr>
  <tr>
    <td width="33%">▪ Window Snap &amp; Monitor Move</td>
    <td width="33%">▪ Focus Timer &amp; Workspaces</td>
    <td width="33%">▪ Center-Drag Power Menu</td>
  </tr>
  <tr>
    <td width="33%">▪ Multi-Step Workflows</td>
    <td width="33%">▪ App-Specific Auto Rings</td>
    <td width="33%">▪ <i>and more...</i></td>
  </tr>
</table>

<br />
<p align="center">⸻ ✧ ⸻</p>
<br />

<h2 align="center" id="lightweight-footprint">L I G H T W E I G H T &nbsp; F O O T P R I N T</h2>

<br />

<p align="center">Built on .NET 10 and native Win32 APIs with idle working-set trimming on tray launch and overlay dismissal — keeping background RAM minimal.</p>

<div align="center">
<br />
<img src="assets/branding/orbit-ram-footprint.png" alt="Orbit Idle RAM Footprint" width="640" />
</div>

<br />
<p align="center">⸻ ✧ ⸻</p>
<br />

<h2 align="center" id="install--configure">I N S T A L L &nbsp; &amp; &nbsp; C O N F I G U R E</h2>

<br />

**Requirements:** Windows 10 / 11 (x64) and [.NET 10.0 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
git clone https://github.com/Anandhu-AKR/Orbit-Radial-Launcher.git
cd Orbit-Radial-Launcher
dotnet publish .\src\Orbit.App\Orbit.App.csproj -c Release -r win-x64 --self-contained true -o .\publish\win-x64
.\publish\win-x64\Orbit.App.exe
```

> Pass `--tray` to start silently in the system tray, or `--sandbox` to test with an isolated temporary profile.

**Quick Configuration**

- **Storage** — Auto-creates `%LOCALAPPDATA%\Orbit\orbit.db` on first run (no account needed).
- **Sectors** — Open **Radial Menu** from the tray dashboard or right-click any sector to assign apps, folders, websites, snippets, or dials.
- **Shortcuts** — Default triggers: <kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>Space</kbd> (Radial), <kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>Q</kbd> (Quick Text), <kbd>Alt</kbd>+<kbd>Space</kbd> (App Switcher). Rebind anytime in **Settings**.
- **App Rules** — Configure **Application-specific radial menus** under **Profiles** to adapt the outer ring per foreground app.

<br />
<p align="center">⸻ ✧ ⸻</p>
<br />

<h2 align="center">A R C H I T E C T U R E &nbsp; &amp; &nbsp; P R I V A C Y</h2>

<br />

**Privacy First**  
Orbit is completely local-first. All menus, workflows, and snippets stay on your machine in SQLite, and protected Quick Text entries are encrypted with **Windows DPAPI** tied to your Windows account.

▹ [Read the Privacy Policy](PRIVACY.md) &nbsp;·&nbsp; [Security Policy](SECURITY.md) &nbsp;·&nbsp; [Architecture Overview](docs/ARCHITECTURE.md)

**Documentation**  
For complete setup guides, configuration options, and shortcut references, explore the project docs.

▹ [User Guide](docs/USER_GUIDE.md) &nbsp;·&nbsp; [Configuration Guide](docs/CONFIGURATION_GUIDE.md) &nbsp;·&nbsp; [Installation Guide](docs/INSTALLATION_GUIDE.md)

<br />
<br />

<div align="center">

<img src="assets/branding/orbit-logo-horizontal.svg" alt="Orbit" width="150" />

<br /><br />

[GitHub](https://github.com/Anandhu-AKR/Orbit-Radial-Launcher) &nbsp; | &nbsp; [Privacy](PRIVACY.md) &nbsp; | &nbsp; [Security](SECURITY.md) &nbsp; | &nbsp; [Contributing](CONTRIBUTING.md) &nbsp; | &nbsp; [Code of Conduct](CODE_OF_CONDUCT.md) &nbsp; | &nbsp; [MIT License](LICENSE)

<br />

<sub>Built as an independent Windows productivity tool focused on fast, rotary desktop control.</sub>

</div>
