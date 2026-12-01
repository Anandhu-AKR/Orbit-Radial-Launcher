[CmdletBinding()]
param([string]$BuildRoot = 'B:\CUSTOM TOOLS\Orbit builds', [switch]$VerifyNotepadLaunch, [switch]$VerifyCustomShortcut,
    [switch]$VerifyAssignments, [switch]$SoftwareRendering, [switch]$VerifyWebsite, [string]$PreviousExecutable,
    [switch]$VerifyGlass, [switch]$VerifyDial, [switch]$VerifyPinnedDial, [switch]$VerifyLocationPins, [switch]$VerifySectorLocation, [switch]$VerifyContextSettings, [switch]$VerifyContextEditing, [switch]$VerifyRotation, [string]$Executable, [string]$ScreenshotDirectory)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class OrbitSmokeNative {
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(Point point);
    public static IntPtr WindowAt(int x, int y) { return WindowFromPoint(new Point { X = x, Y = y }); }
    [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
    public static void Wheel(int delta) { mouse_event(0x800, 0, 0, unchecked((uint)delta), UIntPtr.Zero); }
    [DllImport("user32.dll")] public static extern int CountClipboardFormats();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
    public static void Key(byte key, bool released) { keybd_event(key, 0, released ? 2u : 0u, UIntPtr.Zero); }
    public static bool CloseOwnedWindow(IntPtr hwnd, uint expectedProcessId) {
        uint owner;
        return GetWindowThreadProcessId(hwnd, out owner) != 0 && owner == expectedProcessId &&
            PostMessage(hwnd, 0x0010, IntPtr.Zero, IntPtr.Zero);
    }
}
"@
if ($VerifyGlass -or $VerifyDial -or $VerifyPinnedDial -or $VerifySectorLocation -or $VerifyContextSettings -or $VerifyContextEditing -or $VerifyRotation) { $null = [OrbitSmokeNative]::SetThreadDpiAwarenessContext([IntPtr](-4)) }

function Find-Window([string]$Title) {
    $condition = [Windows.Automation.PropertyCondition]::new(
        [Windows.Automation.AutomationElement]::ProcessIdProperty, [int]$app.Id)
    foreach ($window in [Windows.Automation.AutomationElement]::RootElement.FindAll(
        [Windows.Automation.TreeScope]::Children, $condition)) {
        if ($window.Current.Name -match 'Startup Error|Application Error|Unhandled Exception') {
            throw "Unexpected dialog owned by sandbox PID $($app.Id)."
        }
        if ($window.Current.Name -eq $Title) { return $window }
    }
    if ($Title -notin @('Choose an action','Create action','Assign website link','Orbit Volume','Orbit Microphone','Choose a folder or drive to pin','Choose a folder or drive for this sector')) { return }
    $name = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty, $Title)
    $kind = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty,
        [Windows.Automation.ControlType]::Window)
    $filter = [Windows.Automation.AndCondition]::new($condition, $name, $kind)
    [Windows.Automation.AutomationElement]::RootElement.FindFirst([Windows.Automation.TreeScope]::Descendants, $filter)
}
function Find-Control($Window, [string]$Id) {
    $condition = [Windows.Automation.PropertyCondition]::new(
        [Windows.Automation.AutomationElement]::AutomationIdProperty, $Id)
    $Window.FindFirst([Windows.Automation.TreeScope]::Descendants, $condition)
}
function Wait-For([string]$Label, [scriptblock]$Check) {
    $expiry = [DateTime]::UtcNow.AddSeconds(12)
    do {
        if ($app.HasExited) { throw "Sandbox exited during $Label with code $($app.ExitCode)." }
        try {
            $checkResult = & $Check
            if ($checkResult) { return $checkResult }
        } catch [Windows.Automation.ElementNotAvailableException] {}
        Start-Sleep -Milliseconds 100
    } while ([DateTime]::UtcNow -lt $expiry)
    throw "Timed out waiting for $Label in sandbox PID $($app.Id)."
}
function Invoke-Control($Window, [string]$Id) {
    $control = Wait-For $Id { Find-Control $Window $Id }
    $control.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
}
function Send-OwnedKeys($Window, [byte[]]$Keys, $Focus = $null) {
    if ($Window.Current.ProcessId -ne $app.Id) { throw 'Refusing to send keys to a non-sandbox window.' }
    $hwnd = [IntPtr]$Window.Current.NativeWindowHandle
    $null = [OrbitSmokeNative]::SetForegroundWindow($hwnd)
    if ($Focus) { $Focus.SetFocus() }
    $null = Wait-For 'verified sandbox foreground' { [OrbitSmokeNative]::GetForegroundWindow() -eq $hwnd }
    $pressed = [Collections.Generic.List[byte]]::new()
    try {
        foreach ($key in $Keys) {
            if ([OrbitSmokeNative]::GetForegroundWindow() -ne $hwnd) { throw 'Sandbox lost foreground.' }
            [OrbitSmokeNative]::Key($key, $false)
            $pressed.Add($key)
        }
    } finally {
        for ($i = $pressed.Count - 1; $i -ge 0; $i--) {
            [OrbitSmokeNative]::Key($pressed[$i], $true)
        }
    }
}
function Navigate($Window, [string]$Page, [string]$Ready) {
    $nav = Wait-For "navigation $Page" { Find-Control $Window "Orbit.Navigate.$Page" }
    Send-OwnedKeys $Window @(0x20) $nav
    $null = Wait-For "$Page page" { Find-Control $Window $Ready }
}
function Exit-Sandbox($Window) {
    Navigate $Window 'Settings' 'Orbit.Exit'
    Invoke-Control $Window 'Orbit.Exit'
    if (-not $app.WaitForExit(12000)) { throw "Sandbox PID $($app.Id) did not exit." }
    if ($app.ExitCode -ne 0) { throw "Sandbox exit code: $($app.ExitCode)." }
}
function Wait-Workflow($Window) {
    $null = Wait-For 'workflow result' {
        $status = Find-Control $Window 'Orbit.Workflow.Status'
        $status -and $status.Current.Name -match 'Completed.*1 steps.*0 unsuccessful'
    }
}

function Find-Named($Window, [string]$Name) {
    $Window.FindFirst([Windows.Automation.TreeScope]::Descendants,
        [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty, $Name))
}
function Find-Toast([string]$Message) {
    $windows = [Windows.Automation.AutomationElement]::RootElement.FindAll([Windows.Automation.TreeScope]::Children,
        [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ProcessIdProperty,[int]$app.Id))
    foreach ($window in $windows) {
        $label = Find-Named $window $Message
        if ($label) { return $label }
    }
}
function Set-Field($Window, [string]$Id, [string]$Value) {
    $field = Wait-For $Id { Find-Control $Window $Id }
    $field.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($Value)
}
function Find-Selectable($Container, [string]$Name) {
    $items = $Container.FindAll([Windows.Automation.TreeScope]::Descendants,
        [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::IsSelectionItemPatternAvailableProperty, $true))
    foreach ($item in $items) {
        if ($item.Current.Name -eq $Name -or (Find-Named $item $Name)) { return $item }
    }
}
function Find-Combo($Container, [string]$Name) {
    $label = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty, $Name)
    $kind = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty,
        [Windows.Automation.ControlType]::ComboBox)
    $filter = [Windows.Automation.AndCondition]::new($label, $kind)
    $Container.FindFirst([Windows.Automation.TreeScope]::Descendants, $filter)
}
function Wait-Status($Window, [string]$Id, [string]$Value) {
    $null = Wait-For $Value {
        $field = Find-Control $Window $Id
        $field -and $field.Current.Name -eq $Value
    }
}
function Set-RadialSector($Window, [int]$Index) {
    $list = Wait-For 'radial sector list' { Find-Control $Window 'Orbit.Radial.Sectors' }
    $items = $list.FindAll([Windows.Automation.TreeScope]::Children,
        [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty,
            [Windows.Automation.ControlType]::ListItem))
    if ($Index -ge $items.Count) { throw "Sector index $Index unavailable in UI ($($items.Count) items)." }
    $selection = $items[$Index].GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern)
    if (-not $selection.Current.IsSelected) { $selection.Select() }
}
function Choose-Assignment($Window, [string]$Name, [string]$Category) {
    $choose = Wait-For 'choose action button' { Find-Control $Window 'Orbit.Radial.Choose' }
    Send-OwnedKeys $Window @(0x20) $choose
    $picker = Wait-For 'action picker' { Find-Window 'Choose an action' }
    Set-Field $picker 'SearchBox' $Name
    $item = Wait-For "picker choice $Name" {
        $list = Find-Control $picker 'Orbit.Picker.Choices'
        $child = $list.FindAll([Windows.Automation.TreeScope]::Children,
            [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty,
                [Windows.Automation.ControlType]::ListItem))
        foreach ($candidate in $child) {
            if ((Find-Named $candidate $Name) -and (Find-Named $candidate $Category)) { return $candidate }
        }
    }
    $item.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Invoke-Control $picker 'Orbit.Picker.Assign'
    $null = Wait-For 'picker closed' { -not (Find-Window 'Choose an action') }
}
function Invoke-Sector($Radial, [int]$Index) {
    Send-OwnedKeys $Radial @(0x24)
    Start-Sleep -Milliseconds 85
    for ($i = 0; $i -lt $Index; $i++) { Send-OwnedKeys $Radial @(0x27); Start-Sleep -Milliseconds 85 }
    Send-OwnedKeys $Radial @(0x0D)
}
function Invoke-ControlledHotkey($Target, [int]$OwnerProcessId, [byte]$Key) {
    $hwnd = [IntPtr]$Target.Current.NativeWindowHandle
    if ($hwnd -eq [IntPtr]::Zero -or $Target.Current.ProcessId -ne $OwnerProcessId) {
        throw 'The controlled window identity changed.'
    }
    $null = [OrbitSmokeNative]::SetForegroundWindow($hwnd)
    $null = Wait-For 'controlled target foreground' { [OrbitSmokeNative]::GetForegroundWindow() -eq $hwnd }
    $held = [Collections.Generic.List[byte]]::new()
    try {
        foreach ($inputKey in @(0x11, 0x12, 0x10, $Key)) {
            if ([OrbitSmokeNative]::GetForegroundWindow() -ne $hwnd) { throw 'Controlled target lost foreground.' }
            [OrbitSmokeNative]::Key($inputKey, $false)
            $held.Add($inputKey)
        }
    } finally {
        for ($i = $held.Count - 1; $i -ge 0; $i--) { [OrbitSmokeNative]::Key($held[$i], $true) }
    }
}
function Test-NotepadTarget {
    if (Get-Process notepad -ErrorAction SilentlyContinue) {
        'NOT RUN A insertion and C: Notepad was already running'
        return
    }
    $path = Join-Path ([IO.Path]::GetTempPath()) ("Orbit-verification-$($fixture.ToString('N')).txt")
    $sample = 'Orbit verified keyboard fixture'
    [IO.File]::WriteAllText($path, $sample)
    $null = Start-Process notepad.exe -ArgumentList ('"{0}"' -f $path) -PassThru
    $target = $null
    try {
        $notepad = Wait-For 'controlled Notepad with synthetic file' {
            Get-Process notepad -ErrorAction SilentlyContinue |
                Where-Object { $_.MainWindowHandle -ne [IntPtr]::Zero -and $_.MainWindowTitle -like "*$([IO.Path]::GetFileNameWithoutExtension($path))*" } |
                Select-Object -First 1
        }
        $target = [Windows.Automation.AutomationElement]::FromHandle($notepad.MainWindowHandle)
        $edit = Wait-For 'Notepad synthetic text editor' {
            $controls = $target.FindAll([Windows.Automation.TreeScope]::Descendants,
                [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::IsTextPatternAvailableProperty, $true))
            foreach ($control in $controls) {
                $pattern = $control.GetCurrentPattern([Windows.Automation.TextPattern]::Pattern)
                if ($pattern.DocumentRange.GetText(-1).TrimEnd("`r", "`n") -eq $sample) { return $control }
            }
        }
        $text = $edit.GetCurrentPattern([Windows.Automation.TextPattern]::Pattern)
        $edit.SetFocus()
        Invoke-ControlledHotkey $target $notepad.Id 0x78
        $radial = Wait-For 'radial from Notepad' { Find-Window 'Orbit Radial Menu' }
        Invoke-Sector $radial 2
        $null = Wait-For 'Ctrl+A selected exact Notepad text' {
            ([OrbitSmokeNative]::GetForegroundWindow() -eq $notepad.MainWindowHandle) -and
            ($text.GetSelection()[0].GetText(-1).TrimEnd("`r", "`n") -eq $sample)
        }
        'PASS C: the saved radial Ctrl+A action selected the exact text in controlled Notepad'
        if ([OrbitSmokeNative]::CountClipboardFormats() -ne 0) {
            'NOT RUN A insertion: the desktop clipboard contains existing data'
            return
        }
        # Collapse the selection without changing the synthetic fixture, then invoke the paste sector.
        $range = $text.DocumentRange.Clone()
        $range.MoveEndpointByRange([Windows.Automation.Text.TextPatternRangeEndpoint]::End, $range,
            [Windows.Automation.Text.TextPatternRangeEndpoint]::Start)
        $range.Select()
        Invoke-ControlledHotkey $target $notepad.Id 0x78
        $radial = Wait-For 'paste radial from Notepad' { Find-Window 'Orbit Radial Menu' }
        if ([OrbitSmokeNative]::CountClipboardFormats() -ne 0) {
            Send-OwnedKeys $radial @(0x1B)
            'NOT RUN A insertion: clipboard became populated before execution'
            return
        }
        Invoke-Sector $radial 0
        $null = Wait-For 'exact synthetic multiline paste' {
            $actual = $text.DocumentRange.GetText(-1).TrimEnd("`r", "`n").Replace("`r`n", "`n")
            $actual -eq (($script:address + $sample).Replace("`r`n", "`n"))
        }
        'PASS A: the assigned protected snippet inserted its exact multiline text into controlled Notepad'
    } finally {
        if ($target -and $target.Current.ProcessId -eq $notepad.Id) {
            $target.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern).Close()
            # A successful paste changes only the synthetic fixture. Discard its unsaved edit.
            if ($notepad.WaitForExit(1500) -eq $false) {
                try {
                    $discard = Find-Named $target "Don't save"
                    if ($discard) { $discard.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() }
                } catch [Windows.Automation.ElementNotAvailableException] {}
            }
        }
        if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path }
    }
}
function New-InlineAction($Dashboard, [string]$Name, [string]$Type, [string]$Target,
                           [string]$BrowserExecutable = '', [string]$BrowserArguments = '') {
    Invoke-Control $Dashboard 'Orbit.Radial.CreateAction'
    $editor = Wait-For 'inline action editor' { Find-Window 'Create action' }
    $types = Wait-For 'action type list' { Find-Combo $editor 'Action type' }
    $expand = $types.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern)
    $expand.Expand()
    $choice = Wait-For "action type $Type" { Find-Selectable $types $Type }
    $choice.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
    $expand.Collapse()
    Set-Field $editor 'Orbit.Action.Name' $Name
    Set-Field $editor 'Orbit.Action.Target' $Target
    if ($BrowserExecutable) {
        Set-Field $editor 'Orbit.Action.Browser' $BrowserExecutable
        Set-Field $editor 'Orbit.Action.BrowserArguments' $BrowserArguments
    }
    Invoke-Control $editor 'Orbit.Action.Save'
    $null = Wait-For 'inline action saved and editor closed' { -not (Find-Window 'Create action') }
    Wait-Status $Dashboard 'Orbit.Radial.Assignment' "Action · $Name"
}

function Test-Website($Dashboard) {
    $browser = Join-Path $env:ProgramFiles 'Google\Chrome\Application\chrome.exe'
    if (-not (Test-Path -LiteralPath $browser -PathType Leaf)) {
        throw 'Chrome is unavailable for the isolated browser fixture.'
    }
    $fixtureName = "Orbit-browser-$($fixture.ToString('N'))"
    $profile = Join-Path ([IO.Path]::GetTempPath()) $fixtureName
    $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
    $listener.Start()
    try {
        $path = "/$fixtureName"
        $url = "http://127.0.0.1:$($listener.LocalEndpoint.Port)$path"
        $browserArguments = '--user-data-dir="{0}" --no-first-run --no-default-browser-check --disable-background-networking --disable-extensions --disable-sync --disable-background-mode --disable-gpu --renderer-process-limit=2 --no-proxy-server' -f $profile
        Navigate $Dashboard 'RadialMenu' 'Orbit.Radial.Sectors'
        Set-RadialSector $Dashboard 3
        $choose = Wait-For 'choose a sector action' { Find-Control $Dashboard 'Orbit.Radial.Choose' }
        Send-OwnedKeys $Dashboard @(0x20) $choose
        $picker = Wait-For 'sector action picker' { Find-Window 'Choose an action' }
        $add = Wait-For 'add website link inside the action picker' { Find-Control $picker 'Orbit.Picker.AddWebsite' }
        Send-OwnedKeys $picker @(0x20) $add
        $web = Wait-For 'direct website link dialog' { Find-Window 'Assign website link' }
        Set-Field $web 'Orbit.Website.Address' 'file:///C:/fixture.txt'
        $assign = Find-Control $web 'Orbit.Website.Assign'
        Send-OwnedKeys $web @(0x20) $assign
        $null = Wait-For 'validation rejects unsupported links' {
            $error = Find-Control $web 'Orbit.Website.Validation'
            $error -and $error.Current.Name -like '*HTTP or HTTPS*'
        }
        Set-Field $web 'Orbit.Website.Address' $url
        Set-Field $web 'Orbit.Website.Label' 'Orbit browser fixture'
        Send-OwnedKeys $web @(0x20) $assign
        $save = Wait-For 'radial editor ready after assigning website' {
            $button = Find-Control $Dashboard 'Orbit.Radial.Save'
            if ($button -and $button.Current.IsEnabled) { $button }
        }
        Send-OwnedKeys $Dashboard @(0x20) $save
        Wait-Status $Dashboard 'Orbit.Radial.Status' 'Menu saved.'

        Navigate $Dashboard 'Actions' 'Orbit.Action.Status'
        $search = Wait-For 'saved action search' { Find-Named $Dashboard 'Search actions' }
        $search.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('Orbit browser fixture')
        $savedActions = Wait-For 'saved actions list' { Find-Named $Dashboard 'Saved actions' }
        $listItem = [Windows.Automation.PropertyCondition]::new(
            [Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::ListItem)
        $link = Wait-For 'website created as a saved action' {
            $savedActions.FindFirst([Windows.Automation.TreeScope]::Children, $listItem)
        }
        $link.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
        $target = Wait-For 'saved website address' { Find-Control $Dashboard 'Orbit.Action.Target' }
        if ($target.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).Current.Value -ne $url) {
            throw 'The directly assigned website did not preserve the requested URL.'
        }
        $defaultBrowser = Wait-For 'optional browser override' { Find-Control $Dashboard 'Orbit.Action.Browser' }
        if ($defaultBrowser.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).Current.Value -ne '') {
            throw 'The new website unexpectedly overrode the Windows default browser.'
        }
        Set-Field $Dashboard 'Orbit.Action.Browser' $browser
        Set-Field $Dashboard 'Orbit.Action.BrowserArguments' $browserArguments
        Invoke-Control $Dashboard 'Orbit.Action.Save'
        Wait-Status $Dashboard 'Orbit.Action.Status' 'Action saved.'
        Show-DialForPinnedTest $Dashboard
        $radial = Wait-For 'radial website action' { Find-Window 'Orbit Radial Menu' }
        Invoke-Sector $radial 3
        $expires = [DateTime]::UtcNow.AddSeconds(18)
        while ([DateTime]::UtcNow -lt $expires) {
            if (-not $listener.Pending()) {
                Start-Sleep -Milliseconds 100
                continue
            }
            $client = $listener.AcceptTcpClient()
            try {
                $stream = $client.GetStream()
                $stream.ReadTimeout = 1500
                $buffer = [byte[]]::new(4096)
                $length = 0
                $lineEnd = -1
                try {
                    while ($lineEnd -lt 0 -and $length -lt $buffer.Length) {
                        $received = $stream.Read($buffer, $length, $buffer.Length - $length)
                        if ($received -eq 0) { break }
                        $length += $received
                        $lineEnd = [Array]::IndexOf($buffer, [byte]10, 0, $length)
                    }
                }
                catch [IO.IOException] { continue }
                if ($lineEnd -lt 0) { continue }
                $request = [Text.Encoding]::ASCII.GetString($buffer, 0, $lineEnd).TrimEnd([char]13)
                if ($request -notmatch ('^GET ' + [regex]::Escape($path) + ' HTTP/1\.[01]$')) { continue }
                $body = 'Orbit browser fixture'
                $response = "HTTP/1.1 200 OK`r`nContent-Type: text/plain`r`nContent-Length: $($body.Length)`r`nConnection: close`r`n`r`n$body"
                $bytes = [Text.Encoding]::ASCII.GetBytes($response)
                $stream.Write($bytes, 0, $bytes.Length)
                'PASS directly assigned website sector opened its exact loopback URL in a dedicated Chrome profile'
                return
            } finally { $client.Dispose() }
        }
        throw 'The controlled browser did not request the configured URL.'
    } finally {
        $listener.Stop()
        foreach ($process in Get-CimInstance Win32_Process -Filter "Name='chrome.exe'") {
            if ($process.ExecutablePath -eq $browser -and $process.CommandLine -like "*$fixtureName*" -and
                $process.CommandLine -notmatch '(?:^|\s)--type=') {
                $ownedBrowser = Get-Process -Id $process.ProcessId -ErrorAction SilentlyContinue
                if ($ownedBrowser -and $ownedBrowser.MainWindowHandle -ne [IntPtr]::Zero) {
                    $null = [OrbitSmokeNative]::CloseOwnedWindow($ownedBrowser.MainWindowHandle, $ownedBrowser.Id)
                    $null = $ownedBrowser.WaitForExit(5000)
                }
            }
        }
    }
}

function Test-Assignments($Dashboard) {
    Navigate $Dashboard 'RadialMenu' 'Orbit.Radial.Sectors'
    Wait-Status $Dashboard 'Orbit.Radial.Assignment' 'Action · Notepad'
    'PASS K: fresh profile contains a populated starter menu'
    foreach ($starter in @(@(5, 'Orbit App Switcher'), @(6, 'Orbit Quick Text'))) {
        Invoke-Control $Dashboard 'Orbit.OpenRadial'
        $radial = Wait-For 'starter radial for picker' { Find-Window 'Orbit Radial Menu' }
        Invoke-Sector $radial $starter[0]
        $picker = Wait-For $starter[1] { Find-Window $starter[1] }
        if (Find-Window 'Orbit Radial Menu') { throw 'The radial and its assigned picker overlapped.' }
        Send-OwnedKeys $picker @(0x1B)
        $null = Wait-For 'assigned picker dismissal' { -not (Find-Window $starter[1]) }
    }
    'PASS starter radial opened Quick Text and App Switcher as separate overlay sessions'

    $change = Wait-For '4 sector count' { Find-Named $Dashboard '4 Sectors' }
    $change.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    Invoke-Control $Dashboard 'Orbit.Radial.Save'
    Wait-Status $Dashboard 'Orbit.Radial.Status' 'Menu saved.'
    $change = Wait-For '8 sector count' { Find-Named $Dashboard '8 Sectors' }
    $change.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    Set-RadialSector $Dashboard 7
    Wait-Status $Dashboard 'Orbit.Radial.Assignment' 'Unassigned'
    Invoke-Control $Dashboard 'Orbit.Radial.Save'
    Wait-Status $Dashboard 'Orbit.Radial.Status' 'Menu saved.'
    Invoke-Control $Dashboard 'Orbit.OpenRadial'
    $radial = Wait-For 'expanded radial' { Find-Window 'Orbit Radial Menu' }
    Invoke-Sector $radial 7
    $null = Wait-For 'empty sector keeps radial visible' {
        (Find-Window 'Orbit Radial Menu') -and (Find-Named $radial 'Unassigned')
    }
    if (Find-Toast 'This sector has no available action. Assign one in Radial Menu settings.') {
        throw 'The unassigned sector displayed the historical error.'
    }
    Send-OwnedKeys $radial @(0x1B)
    'PASS H: saved sector count applied to the next radial invocation and empty sector stayed quiet'

    Navigate $Dashboard 'QuickText' 'Orbit.Snippet.New'
    Invoke-Control $Dashboard 'Orbit.Snippet.New'
    Set-Field $Dashboard 'Orbit.Snippet.Title' 'Orbit verification address'
    $script:address = "27 Example Lane`r`nOrbit Test City 00000"
    Set-Field $Dashboard 'Orbit.Snippet.Content' $script:address
    (Wait-For 'protect snippet' { Find-Control $Dashboard 'Orbit.Snippet.Protect' }).
        GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle()
    Invoke-Control $Dashboard 'Orbit.Snippet.Save'
    Wait-Status $Dashboard 'Orbit.Snippet.Status' 'Snippet saved.'

    Navigate $Dashboard 'Workflows' 'Orbit.Workflow.New'
    Invoke-Control $Dashboard 'Orbit.Workflow.New'
    Invoke-Control $Dashboard 'Orbit.Workflow.AddStep'
    Invoke-Control $Dashboard 'Orbit.Workflow.Save'
    Wait-Status $Dashboard 'Orbit.Workflow.Status' 'Workflow saved.'

    Navigate $Dashboard 'RadialMenu' 'Orbit.Radial.Sectors'
    $menus = Wait-For 'saved menu list' { Find-Named $Dashboard 'Saved radial menus' }
    $newMenu = Wait-For 'new radial menu' { Find-Named $Dashboard 'New' }
    $newMenu.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    Wait-Status $Dashboard 'Orbit.Radial.Status' 'Menu created.'
    $expand = $menus.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern)
    $expand.Expand()
    $main = Wait-For 'Main Menu selector item' { Find-Selectable $menus 'Main Menu' }
    $main.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
    $expand.Collapse()

    Set-RadialSector $Dashboard 0
    Choose-Assignment $Dashboard 'Orbit verification address' 'Quick Text'
    Wait-Status $Dashboard 'Orbit.Radial.Assignment' 'Action · Orbit verification address'
    Set-RadialSector $Dashboard 1
    Choose-Assignment $Dashboard 'Calculator' 'Applications'
    Wait-Status $Dashboard 'Orbit.Radial.Assignment' 'Action · Calculator'
    Set-RadialSector $Dashboard 2
    New-InlineAction $Dashboard 'Orbit verification select all' 'Send keyboard shortcut' 'Ctrl+A'
    Set-RadialSector $Dashboard 3
    New-InlineAction $Dashboard 'Orbit verification bookmark' 'Open website' 'https://example.com/'
    Set-RadialSector $Dashboard 4
    Choose-Assignment $Dashboard 'New workflow' 'Workflows'
    Wait-Status $Dashboard 'Orbit.Radial.Assignment' 'Workflow · New workflow'
    Set-RadialSector $Dashboard 5
    Choose-Assignment $Dashboard 'New menu' 'Submenus'
    Wait-Status $Dashboard 'Orbit.Radial.Assignment' 'Submenu · New menu'
    Invoke-Control $Dashboard 'Orbit.Radial.Save'
    Wait-Status $Dashboard 'Orbit.Radial.Status' 'Menu saved.'
    'PASS UI creation and assignment: protected Quick Text, Calculator, Ctrl+A, HTTP bookmark action, workflow and submenu'

    Invoke-Control $Dashboard 'Orbit.OpenRadial'
    $radial = Wait-For 'assigned radial' { Find-Window 'Orbit Radial Menu' }
    Invoke-Sector $radial 5
    $null = Wait-For 'submenu hub' { Find-Named $radial 'BACK' }
    Send-OwnedKeys $radial @(0x08)
    $null = Wait-For 'parent radial resumed' { Find-Named $radial 'Calculator' }
    Invoke-Sector $radial 4
    $null = Wait-For 'radial workflow outcome' {
        Find-Toast 'Completed 1 workflow step(s).'
    }
    'PASS E and F: radial workflow produced a completed result and submenu navigated in and back'

    if (-not (Get-Process CalculatorApp -ErrorAction SilentlyContinue | Where-Object MainWindowHandle -ne ([IntPtr]::Zero))) {
        Invoke-Control $Dashboard 'Orbit.OpenRadial'
        $radial = Wait-For 'Calculator launch radial' { Find-Window 'Orbit Radial Menu' }
        Invoke-Sector $radial 1
        $calc = Wait-For 'new Calculator' {
            Get-Process CalculatorApp -ErrorAction SilentlyContinue | Where-Object MainWindowHandle -ne ([IntPtr]::Zero) |
                Select-Object -First 1
        }
        'PASS B: Calculator opened from its saved sector'
        if (-not [OrbitSmokeNative]::CloseOwnedWindow($calc.MainWindowHandle, $calc.Id)) {
            throw 'Could not close the controlled Calculator window.'
        }
    } else { 'NOT RUN B: Calculator was already open' }
    Test-NotepadTarget
}

function Save-GlassCapture($Window, $Dashboard, [string]$Name) {
    if (-not $ScreenshotDirectory) { return }
    Add-Type -AssemblyName System.Drawing
    $bounds = $Window.Current.BoundingRectangle
    $backdrop = $Dashboard.Current.BoundingRectangle
    $hwnd = [IntPtr]$Window.Current.NativeWindowHandle
    if ($Window.Current.ProcessId -ne $app.Id -or $Dashboard.Current.ProcessId -ne $app.Id) {
        throw 'The capture window is not owned by the sandbox.'
    }
    $null = [OrbitSmokeNative]::SetForegroundWindow($hwnd)
    if ([OrbitSmokeNative]::GetForegroundWindow() -ne $hwnd -and $hwnd -eq [IntPtr]$Dashboard.Current.NativeWindowHandle) {
        (Find-Control $Dashboard 'Orbit.OpenRadial').SetFocus()
    }
    if ([OrbitSmokeNative]::GetForegroundWindow() -ne $hwnd) {
        "SKIP capture $Name because the sandbox window could not take foreground."
        return
    }
    if ($bounds.IsEmpty -or $bounds.Width -le 0 -or $bounds.Height -le 0 -or
        $bounds.Left -lt $backdrop.Left -or $bounds.Top -lt $backdrop.Top -or
        $bounds.Right -gt $backdrop.Right -or $bounds.Bottom -gt $backdrop.Bottom) {
        throw 'The capture is outside the controlled foreground window and its sandbox backdrop.'
    }
    $width = [int][Math]::Floor($bounds.Width)
    $height = [int][Math]::Floor($bounds.Height)
    $bitmap = [Drawing.Bitmap]::new($width, $height)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.CopyFromScreen([int][Math]::Ceiling($bounds.X), [int][Math]::Ceiling($bounds.Y), 0, 0, [Drawing.Size]::new($width, $height))
        $bitmap.Save((Join-Path $ScreenshotDirectory "$Name.png"), [Drawing.Imaging.ImageFormat]::Png)
    } finally { $graphics.Dispose(); $bitmap.Dispose() }
}

function Open-GlassSector($Dashboard, [int]$Index, [string]$Title) {
    $bounds = $Dashboard.Current.BoundingRectangle
    $null = [OrbitSmokeNative]::SetCursorPos([int]($bounds.Left + $bounds.Width / 2), [int]($bounds.Top + $bounds.Height / 2))
    Invoke-Control $Dashboard 'Orbit.OpenRadial'
    $dial = Wait-For 'Glass radial' { Find-Window 'Orbit Radial Menu' }
    $rect = $dial.Current.BoundingRectangle
    $radians = ($Index + 0.5) * [Math]::PI / 4
    $screenX = [int]($rect.Left + (0.5 + 0.2875 * [Math]::Sin($radians)) * $rect.Width)
    $screenY = [int]($rect.Top + (0.5 - 0.2875 * [Math]::Cos($radians)) * $rect.Height)
    if ([OrbitSmokeNative]::GetForegroundWindow() -ne [IntPtr]$dial.Current.NativeWindowHandle) {
        throw 'Refusing to click outside the foreground Glass dial.'
    }
    $null = [OrbitSmokeNative]::SetCursorPos($screenX, $screenY)
    Start-Sleep -Milliseconds 140
    [OrbitSmokeNative]::mouse_event(0x2, 0, 0, 0, [UIntPtr]::Zero)
    [OrbitSmokeNative]::mouse_event(0x4, 0, 0, 0, [UIntPtr]::Zero)
    Wait-For $Title { Find-Window $Title }
}

function Get-LevelSlider($Window) {
    $control = Wait-For 'hardware level slider' {
        $element = Find-Named $Window 'Level percentage'
        if ($element -and $element.Current.IsEnabled) { $element }
    }
    $control.GetCurrentPattern([Windows.Automation.RangeValuePattern]::Pattern)
}

function Wait-Level($Window, [double]$Expected) {
    $null = Wait-For "hardware level $Expected" {
        [Math]::Abs((Get-LevelSlider $Window).Current.Value - $Expected) -lt 0.7
    }
}

function Test-AudioLevel($Dashboard) {
    $window = Open-GlassSector $Dashboard 1 'Orbit Volume'
    $slider = Get-LevelSlider $window
    $baseline = $slider.Current.Value
    $change = if ($baseline -ge 5) { $baseline - 4 } else { $baseline + 3 }
    Save-GlassCapture $window $Dashboard 'volume'
    $muted = [bool](Find-Named $window 'Unmute')
    try {
        $slider.SetValue($change)
        $null = Wait-For 'volume input reflected' { [Math]::Abs($slider.Current.Value - $change) -lt 0.7 }
        Start-Sleep -Milliseconds 600
        Send-OwnedKeys $window @(0x1B)
        $window = Open-GlassSector $Dashboard 1 'Orbit Volume'
        Wait-Level $window $change
        $buttonName = if ($muted) { 'Unmute' } else { 'Mute' }
        $opposite = if ($muted) { 'Mute' } else { 'Unmute' }
        (Wait-For $buttonName { Find-Named $window $buttonName }).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
        $null = Wait-For 'audio mute changed' { Find-Named $window $opposite }
        'PASS Core Audio level read back in a fresh overlay and mute changed'
    } finally {
        $window = Find-Window 'Orbit Volume'
        if (-not $window) { $window = Open-GlassSector $Dashboard 1 'Orbit Volume' }
        $restoreControl = Get-LevelSlider $window
        $restoreControl.SetValue($baseline)
        Start-Sleep -Milliseconds 650
        $restoreMute = if ($muted) { 'Mute' } else { 'Unmute' }
        $button = Find-Named $window $restoreMute
        if ($button) { $button.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() }
        $expectedMute = if ($muted) { 'Unmute' } else { 'Mute' }
        $null = Wait-For 'mute restored' { Find-Named $window $expectedMute }
        Send-OwnedKeys $window @(0x1B)
        $window = Open-GlassSector $Dashboard 1 'Orbit Volume'
        Wait-Level $window $baseline
        Send-OwnedKeys $window @(0x1B)
    }
}

function Test-DisplayLevel($Dashboard) {
    $baseline = Get-CimInstance -Namespace root/wmi -ClassName WmiMonitorBrightness -ErrorAction SilentlyContinue |
        Where-Object Active | Select-Object -First 1
    $window = Open-GlassSector $Dashboard 2 'Orbit Brightness'
    if (-not $baseline) {
        $null = Wait-For 'brightness capability feedback' {
            $slider = Find-Named $window 'Level percentage'
            $status = Find-Control $window 'Orbit.Level.Status'
            $status.Current.Name -match 'No connected monitor' -or ($slider -and $slider.Current.IsEnabled)
        }
        Send-OwnedKeys $window @(0x1B)
        'NOT RUN internal brightness write: Windows WMI did not report an active display'
        return
    }
    $percent = [int]$baseline.CurrentBrightness
    $expected = $baseline.Level | Where-Object { $_ -ne $percent } |
        Sort-Object { [Math]::Abs([int]$_ - $percent) } | Select-Object -First 1
    if ($null -eq $expected) { throw 'Brightness device reports no alternate levels.' }
    $hardware = {
        (Get-CimInstance -Namespace root/wmi -ClassName WmiMonitorBrightness |
            Where-Object InstanceName -eq $baseline.InstanceName).CurrentBrightness
    }
    try {
        Wait-Level $window $percent
        Save-GlassCapture $window $Dashboard 'brightness'
        (Get-LevelSlider $window).SetValue([double]$expected)
        $null = Wait-For 'internal panel brightness independently confirmed' { (& $hardware) -eq $expected }
        'PASS Orbit changed internal panel brightness, confirmed independently through Windows WMI'
    } finally {
        if ((& $hardware) -ne $percent) {
            (Get-LevelSlider $window).SetValue($percent)
            try { $null = Wait-For 'internal panel brightness restored' { (& $hardware) -eq $percent } }
            catch {
                $method = Get-CimInstance -Namespace root/wmi -ClassName WmiMonitorBrightnessMethods |
                    Where-Object InstanceName -eq $baseline.InstanceName
                $null = Invoke-CimMethod -InputObject $method -MethodName WmiSetBrightness -Arguments @{Timeout=[uint32]0;Brightness=[byte]$percent}
                $null = Wait-For 'internal panel brightness recovered' { (& $hardware) -eq $percent }
                throw
            }
        }
        Send-OwnedKeys $window @(0x1B)
    }
}

function Test-Glass($Dashboard) {
    if ($ScreenshotDirectory) {
        $null = New-Item -ItemType Directory -Path $ScreenshotDirectory -Force -ErrorAction Stop
        Save-GlassCapture $Dashboard $Dashboard 'dashboard'
    }
    Invoke-Control $Dashboard 'Orbit.OpenRadial'
    $first = Wait-For 'dashboard Glass radial' { Find-Window 'Orbit Radial Menu' }
    Send-OwnedKeys $first @(0x1B)
    $null = Wait-For 'dashboard radial closed' { -not (Find-Window 'Orbit Radial Menu') }
    $bounds = $Dashboard.Current.BoundingRectangle
    $null = [OrbitSmokeNative]::SetCursorPos([int]($bounds.Left + $bounds.Width / 2), [int]($bounds.Top + $bounds.Height / 2))
    $timer = [Diagnostics.Stopwatch]::StartNew()
    Send-OwnedKeys $Dashboard @(0x11,0x12,0x10,0x78) (Find-Control $Dashboard 'Orbit.OpenRadial')
    $dial = Wait-For 'native Glass radial' { Find-Window 'Orbit Radial Menu' }
    "Glass native hotkey visible in $($timer.ElapsedMilliseconds) ms (UI Automation polling, one run)"
    $null = Wait-For 'new starter sector labels' { Find-Named $dial 'Brightness' }
    Start-Sleep -Milliseconds 250
    Save-GlassCapture $dial $Dashboard 'radial'
    Invoke-Sector $dial 0
    $null = Wait-For 'applications submenu' { Find-Named $dial 'All Apps' }
    Invoke-Sector $dial 0
    $apps = Wait-For 'All Applications' { Find-Window 'Orbit All Applications' }
    Set-Field $apps 'SearchBox' 'notepad'
    $null = Wait-For 'discovered Notepad search result' { Find-Named $apps 'Notepad' }
    Start-Sleep -Milliseconds 350
    Save-GlassCapture $apps $Dashboard 'applications'
    if (-not (Get-Process notepad -ErrorAction SilentlyContinue)) {
        Send-OwnedKeys $apps @(0x0D) (Find-Control $apps 'SearchBox')
        $notepad = Wait-For 'packaged Notepad launched from All Applications' {
            Get-Process notepad -ErrorAction SilentlyContinue |
                Where-Object MainWindowHandle -ne ([IntPtr]::Zero) | Select-Object -First 1
        }
        $null = [OrbitSmokeNative]::CloseOwnedWindow($notepad.MainWindowHandle, $notepad.Id)
        'PASS packaged Notepad launched from its search result'
    } else { Send-OwnedKeys $apps @(0x1B) }
    'PASS native hotkey, starter Applications submenu and searchable Windows library'
    Test-AudioLevel $Dashboard
    Test-DisplayLevel $Dashboard
    for ($i = 0; $i -lt 8; $i++) {
        Invoke-Control $Dashboard 'Orbit.OpenRadial'
        $dial = Wait-For 'repeated dial' { Find-Window 'Orbit Radial Menu' }
        Send-OwnedKeys $dial @(0x1B)
        $null = Wait-For 'repeated dismissal' { -not (Find-Window 'Orbit Radial Menu') }
    }
    'PASS eight consecutive opens and animated dismissals'
    Test-GlassAppearanceAndMouse $Dashboard
}

function Test-GlassAppearanceAndMouse($Dashboard) {
    Navigate $Dashboard 'Settings' 'Orbit.Exit'
    $appearance = Wait-For 'appearance preset' { Find-Combo $Dashboard 'Dial appearance' }
    $chooser = $appearance.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern)
    $chooser.Expand()
    $light = Wait-For 'Light Glass' { Find-Selectable $appearance 'Light Glass' }
    $light.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
    $chooser.Collapse()
    $advanced = Wait-For 'mouse configuration' { Find-Named $Dashboard 'Mouse activation and direct shortcuts' }
    $advanced.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    $mouse = Wait-For 'mouse activation choices' { Find-Combo $Dashboard 'Mouse activation' }
    $chooser = $mouse.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern)
    $chooser.Expand()
    $middle = Wait-For 'middle button hold option' { Find-Selectable $mouse 'Middle button hold' }
    $middle.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
    $chooser.Collapse()
    $save = Wait-For 'save Glass settings' { Find-Named $Dashboard 'Save Settings' }
    $save.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    $null = Wait-For 'Glass settings saved' { Find-Named $Dashboard 'Settings saved.' }

    $bounds = $Dashboard.Current.BoundingRectangle
    $null = [OrbitSmokeNative]::SetCursorPos([int]($bounds.Left + $bounds.Width / 2), [int]($bounds.Top + $bounds.Height / 2))
    if ([OrbitSmokeNative]::GetForegroundWindow() -ne [IntPtr]$Dashboard.Current.NativeWindowHandle) {
        throw 'Refusing to send mouse input outside the sandbox dashboard.'
    }
    [OrbitSmokeNative]::mouse_event(0x20, 0, 0, 0, [UIntPtr]::Zero)
    [OrbitSmokeNative]::mouse_event(0x40, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 500
    if (Find-Window 'Orbit Radial Menu') { throw 'A short middle click opened Orbit.' }
    [OrbitSmokeNative]::mouse_event(0x20, 0, 0, 0, [UIntPtr]::Zero)
    try {
        $dial = Wait-For 'radial opened with a held middle button' { Find-Window 'Orbit Radial Menu' }
    } finally { [OrbitSmokeNative]::mouse_event(0x40, 0, 0, 0, [UIntPtr]::Zero) }
    Start-Sleep -Milliseconds 300
    Save-GlassCapture $dial $Dashboard 'light-glass'
    Send-OwnedKeys $dial @(0x1B)
    'PASS saved Light Glass and opt-in middle hold. A short click did not activate the dial.'
}

function Show-DialForPinnedTest($Dashboard) {
    (Find-Control $Dashboard 'Orbit.OpenRadial').SetFocus()
    $bounds = $Dashboard.Current.BoundingRectangle
    $null = [OrbitSmokeNative]::SetCursorPos([int]($bounds.Left + $bounds.Width / 2), [int]($bounds.Top + $bounds.Height / 2))
    Send-OwnedKeys $Dashboard @(0x20)
}

function Test-PinnedDial($Dashboard) {
    Show-DialForPinnedTest $Dashboard
    $dial = Wait-For 'initial pinned dial' { Find-Window 'Orbit Radial Menu' }
    Start-Sleep -Milliseconds 250
    Save-GlassCapture $dial $Dashboard 'radial'
    Invoke-Sector $dial 0
    Wait-Status $dial 'Orbit.Radial.Pin.0' 'Add pins'
    Invoke-Sector $dial 0
    $apps = Wait-For 'All Apps' { Find-Window 'Orbit All Applications' }
    $results = Wait-For 'picker results' { Find-Control $apps 'Orbit.Applications.Results' }
    Set-Field $apps 'SearchBox' 'orbit-fixture-no-application-match'
    $null = Wait-For 'search empty state' { Find-Named $apps 'No matches. Try a different search.' }
    $open = Find-Control $apps 'Orbit.Applications.Open'
    if ($open.Current.IsEnabled) { throw 'Open was enabled with no matching application.' }
    Set-Field $apps 'SearchBox' 'n'
    $selection = $results.GetCurrentPattern([Windows.Automation.SelectionPattern]::Pattern)
    $first = Wait-For 'first matching application' { $selection.Current.GetSelection() | Select-Object -First 1 }
    $search = Find-Control $apps 'SearchBox'
    Send-OwnedKeys $apps @(0x28) $search
    $null = Wait-For 'Down selects the next result' {
        $current = $selection.Current.GetSelection() | Select-Object -First 1
        $current -and -not [Windows.Automation.Automation]::Compare($current, $first)
    }
    Send-OwnedKeys $apps @(0x26) $search
    $null = Wait-For 'Up returns to the best result' {
        $current = $selection.Current.GetSelection() | Select-Object -First 1
        $current -and [Windows.Automation.Automation]::Compare($current, $first)
    }
    'PASS Applications search empty state, disabled Open button, and arrow selection'
    Set-Field $apps 'SearchBox' 'notepad'
    $null = Wait-For 'Notepad and available pin button' {
        $button = Find-Control $apps 'Orbit.Applications.Pin'
        if ($button.Current.IsEnabled -and (Find-Named $apps 'Notepad')) { $button }
    }
    Invoke-Control $apps 'Orbit.Applications.Pin'
    Wait-Status $apps 'Orbit.Applications.Pin' 'Unpin from dial'
    if (-not (Get-Process notepad -ErrorAction SilentlyContinue)) {
        Send-OwnedKeys $apps @(0x0D) $search
        $launched = Wait-For 'Enter launched Notepad from the picker' {
            Get-Process notepad -ErrorAction SilentlyContinue |
                Where-Object MainWindowHandle -ne ([IntPtr]::Zero) | Select-Object -First 1
        }
        $null = [OrbitSmokeNative]::CloseOwnedWindow($launched.MainWindowHandle, $launched.Id)
        $null = Wait-For 'controlled Notepad window closed' {
            $active = Get-Process -Id $launched.Id -ErrorAction SilentlyContinue
            (-not $active) -or $active.MainWindowHandle -eq [IntPtr]::Zero
        }
        'PASS Enter opened the selected application'
    } else { Send-OwnedKeys $apps @(0x1B) }
    $null = Wait-For 'application picker closed' { -not (Find-Window 'Orbit All Applications') }

    Show-DialForPinnedTest $Dashboard
    $dial = Wait-For 'reopened dial' { Find-Window 'Orbit Radial Menu' }
    Invoke-Sector $dial 0
    Wait-Status $dial 'Orbit.Radial.Pin.0' 'Notepad'
    Save-GlassCapture $dial $Dashboard 'pinned-apps'
    if (-not (Get-Process notepad -ErrorAction SilentlyContinue)) {
        Invoke-Sector $dial 4
        $notepad = Wait-For 'Notepad launched from the outer ring' {
            Get-Process notepad -ErrorAction SilentlyContinue |
                Where-Object MainWindowHandle -ne ([IntPtr]::Zero) | Select-Object -First 1
        }
        $null = [OrbitSmokeNative]::CloseOwnedWindow($notepad.MainWindowHandle, $notepad.Id)
        'PASS outer ring launched pinned Notepad'
    } else { Send-OwnedKeys $dial @(0x1B) }
    $null = Wait-For 'radial closed after app selection' { -not (Find-Window 'Orbit Radial Menu') }
    'PASS pinning Notepad from All Apps populated its outer sector'

    (Find-Control $Dashboard 'Orbit.OpenRadial').SetFocus()
    $volume = Open-GlassSector $Dashboard 1 'Orbit Volume'
    $dial = Wait-For 'dial remains beside Volume' { Find-Window 'Orbit Radial Menu' }
    $dialHandle = $dial.Current.NativeWindowHandle
    Send-OwnedKeys $volume @(0x1B)
    $null = Wait-For 'volume closed without closing its dial' {
        $stillOpen = Find-Window 'Orbit Radial Menu'
        $stillOpen -and $stillOpen.Current.NativeWindowHandle -eq $dialHandle -and -not (Find-Window 'Orbit Volume')
    }
    Invoke-Sector $dial 5
    $null = Wait-For 'Media submenu' { Find-Named $dial 'Mute / unmute' }
    Invoke-Sector $dial 0
    $volume = Wait-For 'Volume from Media' { Find-Window 'Orbit Volume' }
    Send-OwnedKeys $volume @(0x1B)
    $null = Wait-For 'Media dial remains after closing Volume' {
        (Find-Window 'Orbit Radial Menu') -and -not (Find-Window 'Orbit Volume')
    }
    Send-OwnedKeys $dial @(0x1B)
    $null = Wait-For 'Media dial closed' { -not (Find-Window 'Orbit Radial Menu') }
    'PASS the same radial stayed open through Volume from the main dial and Media submenu'

    Navigate $Dashboard 'QuickText' 'Orbit.Snippet.New'
    Invoke-Control $Dashboard 'Orbit.Snippet.New'
    Set-Field $Dashboard 'Orbit.Snippet.Title' 'Example address'
    Set-Field $Dashboard 'Orbit.Snippet.Content' '27 Example Lane'
    (Wait-For 'protect snippet' { Find-Control $Dashboard 'Orbit.Snippet.Protect' }).
        GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle()
    Invoke-Control $Dashboard 'Orbit.Snippet.Save'
    Wait-Status $Dashboard 'Orbit.Snippet.Status' 'Snippet saved.'
    Save-GlassCapture $Dashboard $Dashboard 'quick-text-editor'
    Show-DialForPinnedTest $Dashboard
    $dial = Wait-For 'dial for Quick Text' { Find-Window 'Orbit Radial Menu' }
    Invoke-Sector $dial 3
    $picker = Wait-For 'Quick Text picker' { Find-Window 'Orbit Quick Text' }
    $null = Wait-For 'protected preview label' { Find-Named $picker 'Protected snippet' }
    if (Find-Named $picker '27 Example Lane') { throw 'Protected content appeared in the picker preview.' }
    Save-GlassCapture $picker $Dashboard 'quick-text'
    Set-Field $picker 'SearchBox' 'example address'
    $null = Wait-For 'Quick Text search filters the visible list' {
        (Find-Named $picker 'Example address') -and -not (Find-Named $picker 'Date Stamp')
    }
    Send-OwnedKeys $picker @(0x1B)
    $null = Wait-For 'picker closed' { -not (Find-Window 'Orbit Quick Text') }
    'PASS Quick Text UI saved a protected snippet and concealed the content in the picker'

    Navigate $Dashboard 'Settings' 'Orbit.Settings.RadialShortcut'
    Set-Field $Dashboard 'Orbit.Settings.RadialShortcut' 'Ctrl+Alt+Shift+L'
    Invoke-Control $Dashboard 'Orbit.Settings.ApplyDial'
    $null = Wait-For 'updated dial shortcut saved' { Find-Named $Dashboard 'Settings saved.' }
    Send-OwnedKeys $Dashboard @(0x11, 0x12, 0x10, 0x4C) (Find-Control $Dashboard 'Orbit.OpenRadial')
    $dial = Wait-For 'dial opened with the updated global shortcut' { Find-Window 'Orbit Radial Menu' }
    Send-OwnedKeys $dial @(0x1B)
    $null = Wait-For 'rebound dial closed' { -not (Find-Window 'Orbit Radial Menu') }
    'PASS edited dial shortcut registered immediately'
}

function Select-NativeFolder($dialog, [string]$Path) {
    $editType = [Windows.Automation.PropertyCondition]::new(
        [Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Edit)
    $field = Wait-For 'native folder path field' {
        $dialog.FindAll([Windows.Automation.TreeScope]::Descendants, $editType) |
            Where-Object { $_.Current.Name -match 'Folder|File name' -and $_.Current.IsEnabled } |
            Select-Object -First 1
    }
    $field.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($Path)
    $confirm = Wait-For 'Select Folder button' { Find-Named $dialog 'Select Folder' }
    Send-OwnedKeys $dialog @(0x20) $confirm
}

function Add-LocationPin($Apps, [string]$Path, [string]$Label) {
    $more = Find-Control $Apps 'Orbit.Applications.More'
    if ($more) { $more.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Expand() }
    $button = Wait-For 'available Pin folder or drive button' {
        $candidate = Find-Control $Apps 'Orbit.Applications.PinLocation'
        if ($candidate -and $candidate.Current.IsEnabled) { $candidate }
    }
    Send-OwnedKeys $Apps @(0x20) $button
    $dialog = Wait-For 'native folder picker' { Find-Window 'Choose a folder or drive to pin' }
    Select-NativeFolder $dialog $Path
    $null = Wait-For "$Label selected in the pinned list" {
        $pinButton = Find-Control $Apps 'Orbit.Applications.Pin'
        $pinButton -and $pinButton.Current.IsEnabled -and $pinButton.Current.Name -eq 'Unpin from dial'
    }
}

function Test-LocationPins($Dashboard, [string]$SandboxId) {
    $quietFolder = Join-Path ([IO.Path]::GetTempPath()) "Orbit-sandboxes\$SandboxId\Orbit pin test"
    $null = New-Item -ItemType Directory -Path $quietFolder
    $drive = [IO.Path]::GetPathRoot($quietFolder)
    $driveName = $drive.TrimEnd('\')

    Show-DialForPinnedTest $Dashboard
    $dial = Wait-For 'dial for location pins' { Find-Window 'Orbit Radial Menu' }
    Invoke-Sector $dial 0
    Wait-Status $dial 'Orbit.Radial.Pin.0' 'Add pins'
    Invoke-Sector $dial 4
    $apps = Wait-For 'picker for location pins' { Find-Window 'Orbit All Applications' }
    Add-LocationPin $apps $quietFolder 'Orbit pin test'
    Add-LocationPin $apps $drive $driveName
    Send-OwnedKeys $apps @(0x1B)
    $null = Wait-For 'location picker closed' { -not (Find-Window 'Orbit All Applications') }

    Show-DialForPinnedTest $Dashboard
    $dial = Wait-For 'reopened dial with locations' { Find-Window 'Orbit Radial Menu' }
    Invoke-Sector $dial 0
    Wait-Status $dial 'Orbit.Radial.Pin.0' 'Orbit pin test'
    Wait-Status $dial 'Orbit.Radial.Pin.1' $driveName

    $shell = New-Object -ComObject Shell.Application
    Invoke-Sector $dial 4
    $null = Wait-For 'File Explorer opened the pinned location' {
        @($shell.Windows()) | Where-Object {
            $_.LocationURL -like 'file:*' -and
                ([uri]$_.LocationURL).LocalPath.TrimEnd('\') -eq $quietFolder
        } | Select-Object -First 1
    }
    'PASS native folder picker pinned a folder and a drive root. The outer ring opened the test folder in File Explorer.'
}

function Test-SectorLocation($Dashboard, [string]$SandboxId) {
    $folder = Join-Path ([IO.Path]::GetTempPath()) "Orbit-sandboxes\$SandboxId\Orbit sector folder"
    $null = New-Item -ItemType Directory -Path $folder
    $drive = [IO.Path]::GetPathRoot($folder)
    $driveName = $drive.TrimEnd('\')

    Show-DialForPinnedTest $Dashboard
    $dial = Wait-For 'main dial for the folder assignment' { Find-Window 'Orbit Radial Menu' }
    $bounds = $dial.Current.BoundingRectangle
    $angle = 3.5 * [Math]::PI / 4
    $x = [int]($bounds.Left + (0.5 + 0.2875 * [Math]::Sin($angle)) * $bounds.Width)
    $y = [int]($bounds.Top + (0.5 - 0.2875 * [Math]::Cos($angle)) * $bounds.Height)
    $null = Wait-For 'sandbox dial foreground' { [OrbitSmokeNative]::GetForegroundWindow() -eq [IntPtr]$dial.Current.NativeWindowHandle }
    $null = [OrbitSmokeNative]::SetCursorPos($x, $y)
    [OrbitSmokeNative]::mouse_event(0x8, 0, 0, 0, [UIntPtr]::Zero)
    [OrbitSmokeNative]::mouse_event(0x10, 0, 0, 0, [UIntPtr]::Zero)

    $process = [Windows.Automation.PropertyCondition]::new(
        [Windows.Automation.AutomationElement]::ProcessIdProperty, [int]$app.Id)
    $kind = [Windows.Automation.PropertyCondition]::new(
        [Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::MenuItem)
    $label = [Windows.Automation.PropertyCondition]::new(
        [Windows.Automation.AutomationElement]::NameProperty, "Assign folder or drive$([char]0x2026)")
    $match = [Windows.Automation.AndCondition]::new($process, $kind, $label)
    $item = Wait-For 'assign folder shortcut on the floating sector' {
        [Windows.Automation.AutomationElement]::RootElement.FindFirst([Windows.Automation.TreeScope]::Descendants, $match)
    }
    $item.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    $dialog = Wait-For 'folder picker reached from the main dial' { Find-Window 'Choose a folder or drive for this sector' }
    Select-NativeFolder $dialog $folder
    $null = Wait-For 'editor available after the folder picker' {
        $button = Find-Control $Dashboard 'Orbit.Radial.Choose'
        $button -and $button.Current.IsEnabled
    }
    Set-RadialSector $Dashboard 2
    $choose = Wait-For 'choose a sector action' { Find-Control $Dashboard 'Orbit.Radial.Choose' }
    Send-OwnedKeys $Dashboard @(0x20) $choose
    $picker = Wait-For 'radial action picker' { Find-Window 'Choose an action' }
    $add = Wait-For 'add folder inside the action picker' { Find-Control $picker 'Orbit.Picker.AddFolder' }
    Send-OwnedKeys $picker @(0x20) $add
    $dialog = Wait-For 'drive picker reached from the action picker' { Find-Window 'Choose a folder or drive for this sector' }
    Select-NativeFolder $dialog $drive
    $null = Wait-For 'editor available after the drive picker' {
        $button = Find-Control $Dashboard 'Orbit.Radial.Save'
        $button -and $button.Current.IsEnabled
    }
    Invoke-Control $Dashboard 'Orbit.Radial.Save'
    Wait-Status $Dashboard 'Orbit.Radial.Status' 'Menu saved.'

    Show-DialForPinnedTest $Dashboard
    $dial = Wait-For 'reopened main dial with the assigned locations' { Find-Window 'Orbit Radial Menu' }
    $null = Wait-For 'folder label in the main dial' { Find-Named $dial 'Orbit sector folder' }
    $null = Wait-For 'drive label in the main dial' { Find-Named $dial $driveName }
    $shell = New-Object -ComObject Shell.Application
    Invoke-Sector $dial 3
    $null = Wait-For 'File Explorer opened the assigned main sector folder' {
        @($shell.Windows()) | Where-Object {
            $_.LocationURL -like 'file:*' -and ([uri]$_.LocationURL).LocalPath.TrimEnd('\') -eq $folder
        } | Select-Object -First 1
    }
    'PASS right-click assigned a folder directly to a main sector, the action picker assigned a drive to another, and the saved main dial opened the folder.'
}

function Move-OverDialSector($Dial, [int]$Index, [int]$Count, [double]$Radius = 0.2875, [double]$Offset = 0.5) {
    if ($Dial.Current.ProcessId -ne $app.Id) { throw 'The dial is not owned by the sandbox.' }
    $handle = [IntPtr]$Dial.Current.NativeWindowHandle
    $bounds = $Dial.Current.BoundingRectangle
    $angle = ($Index + $Offset) * 2 * [Math]::PI / $Count
    $x = [int]($bounds.Left + (0.5 + $Radius * [Math]::Sin($angle)) * $bounds.Width)
    $y = [int]($bounds.Top + (0.5 - $Radius * [Math]::Cos($angle)) * $bounds.Height)
    $null = Wait-For 'dial surface at the pointer target' { [OrbitSmokeNative]::WindowAt($x, $y) -eq $handle }
    $null = [OrbitSmokeNative]::SetCursorPos($x, $y)
}

function Send-DialWheel($Dial, [int]$Delta) {
    if ($Dial.Current.ProcessId -ne $app.Id) { throw 'The dial is not owned by the sandbox.' }
    Add-Type -AssemblyName System.Windows.Forms
    $point = [Windows.Forms.Cursor]::Position
    if ([OrbitSmokeNative]::WindowAt($point.X, $point.Y) -ne [IntPtr]$Dial.Current.NativeWindowHandle) {
        throw 'Refusing to scroll outside the sandbox dial.'
    }
    [OrbitSmokeNative]::Wheel($Delta)
}

function Click-DialSectorAtPointer($Dial) {
    if ($Dial.Current.ProcessId -ne $app.Id) { throw 'The dial is not owned by the sandbox.' }
    $point = [Windows.Forms.Cursor]::Position
    if ([OrbitSmokeNative]::WindowAt($point.X, $point.Y) -ne [IntPtr]$Dial.Current.NativeWindowHandle) {
        throw 'Refusing to click outside the sandbox dial.'
    }
    [OrbitSmokeNative]::mouse_event(0x2, 0, 0, 0, [UIntPtr]::Zero)
    [OrbitSmokeNative]::mouse_event(0x4, 0, 0, 0, [UIntPtr]::Zero)
}

function Test-DialRotation($Dashboard) {
    Show-DialForPinnedTest $Dashboard
    $dial = Wait-For 'main dial for rotation' { Find-Window 'Orbit Radial Menu' }
    Move-OverDialSector $dial 0 8
    Wait-Status $dial 'Orbit.Radial.Highlight' 'Applications'
    foreach ($delta in @(30, 30, 30, 30, 120, 120, 120)) {
        Send-DialWheel $dial $delta
        Start-Sleep -Milliseconds 15
    }
    foreach ($pause in @(210, 320, 270, 330, 300)) {
        Start-Sleep -Milliseconds $pause
        Send-DialWheel $dial 120
    }
    try { Wait-Status $dial 'Orbit.Radial.Highlight' 'Volume' }
    catch {
        Write-Host "Dial highlight after wheel: $((Find-Control $dial 'Orbit.Radial.Highlight').Current.Name)"
        Save-GlassCapture $dial $Dashboard 'radial-rotation-diagnostic'
        throw
    }
    Start-Sleep -Milliseconds 1600
    if ((Find-Control $dial 'Orbit.Radial.Highlight').Current.Name -ne 'Volume') {
        throw 'One synthetic touchpad burst moved the main dial by more than one sector.'
    }
    'PASS fractional wheel deltas and momentum move the dial by just one sector'
    Move-OverDialSector $dial 7 8
    Wait-Status $dial 'Orbit.Radial.Highlight' 'Applications'
    Send-DialWheel $dial -120
    Send-DialWheel $dial -120
    Move-OverDialSector $dial 1 8
    Wait-Status $dial 'Orbit.Radial.Highlight' 'Applications'
    Send-DialWheel $dial 120
    Send-DialWheel $dial 120
    Move-OverDialSector $dial 7 8
    Wait-Status $dial 'Orbit.Radial.Highlight' 'Applications'
    'PASS consecutive mouse notches turn the dial without waiting for touchpad idle'
    if ($ScreenshotDirectory) {
        $null = New-Item -ItemType Directory -Path $ScreenshotDirectory -Force
        Save-GlassCapture $dial $Dashboard 'radial-rotated'
    }
    Click-DialSectorAtPointer $dial
    $allApps = Wait-For 'rotated Applications sector opened the right submenu' { Find-Named $dial 'All Apps' }
    $pin = Wait-For 'pin sector in the Applications outer ring' { Find-Control $dial 'Orbit.Radial.Pin.0' }
    $pinBefore = $pin.Current.BoundingRectangle
    $appBefore = $allApps.Current.BoundingRectangle
    $dialBounds = $dial.Current.BoundingRectangle
    $centerX = $dialBounds.Left + $dialBounds.Width / 2
    $expectedX = 2 * $centerX - ($appBefore.Left + $appBefore.Width / 2)
    $expectedY = $appBefore.Top + $appBefore.Height / 2

    Move-OverDialSector $dial 0 4
    Wait-Status $dial 'Orbit.Radial.Highlight' 'All Apps'
    Send-DialWheel $dial 120
    Wait-Status $dial 'Orbit.Radial.Highlight' 'Running windows'
    $null = Wait-For 'Applications inner ring finishes rotating' {
        $bounds = $allApps.Current.BoundingRectangle
        [Math]::Abs($bounds.Left + $bounds.Width / 2 - $expectedX) -lt 3 -and
            [Math]::Abs($bounds.Top + $bounds.Height / 2 - $expectedY) -lt 3
    }
    if ($pin.Current.BoundingRectangle -ne $pinBefore) {
        throw 'Scrolling the Applications inner ring moved the outer pin.'
    }

    $settledApp = $allApps.Current.BoundingRectangle
    Move-OverDialSector $dial 0 8 0.4 0
    Send-DialWheel $dial 120
    $null = Wait-For 'outer ring moves independently when hovered' {
        $bounds = $pin.Current.BoundingRectangle
        $bounds.Left -lt $pinBefore.Left - 40 -and $bounds.Top -gt $pinBefore.Top + 20
    }
    $appAfter = $allApps.Current.BoundingRectangle
    if ([Math]::Abs($appAfter.Left - $settledApp.Left) -gt 3 -or [Math]::Abs($appAfter.Top - $settledApp.Top) -gt 3) {
        throw 'Scrolling the Applications outer ring moved the inner ring.'
    }

    Move-OverDialSector $dial 3 4
    Wait-Status $dial 'Orbit.Radial.Highlight' 'All Apps'
    $pinAfterWheel = $pin.Current.BoundingRectangle
    Send-OwnedKeys $dial @(0x11,0x10,0x53)
    $null = Wait-For 'Ctrl+Shift+S restores the outer pin' {
        $bounds = $pin.Current.BoundingRectangle
        [Math]::Abs($bounds.Left - $pinBefore.Left) -lt 2 -and [Math]::Abs($bounds.Top - $pinBefore.Top) -lt 2
    }
    if ($allApps.Current.BoundingRectangle -ne $settledApp) {
        throw 'The outer ring keyboard shortcut moved the inner ring.'
    }
    Send-OwnedKeys $dial @(0x11,0x10,0x57)
    $null = Wait-For 'Ctrl+Shift+W rotates the outer pin back' {
        $bounds = $pin.Current.BoundingRectangle
        [Math]::Abs($bounds.Left - $pinAfterWheel.Left) -lt 2 -and [Math]::Abs($bounds.Top - $pinAfterWheel.Top) -lt 2
    }
    $null = [OrbitSmokeNative]::SetCursorPos([int]$centerX, [int]($dialBounds.Top + $dialBounds.Height / 2))
    Send-OwnedKeys $dial @(0x11,0x53)
    $null = Wait-For 'Ctrl+S restores the inner ring' {
        $bounds = $allApps.Current.BoundingRectangle
        [Math]::Abs($bounds.Left - $appBefore.Left) -lt 2 -and [Math]::Abs($bounds.Top - $appBefore.Top) -lt 2
    }
    Wait-Status $dial 'Orbit.Radial.Highlight' 'All Apps'
    Send-OwnedKeys $dial @(0x0D)
    $apps = Wait-For 'Enter opened the keyboard-highlighted application picker' { Find-Window 'Orbit All Applications' }
    Send-OwnedKeys $apps @(0x1B)
    'PASS independent rings, pointer selection, Ctrl+W/S rotation, and Enter selection'
}

function Find-ContextEditorItem([string]$Name) {
    $process = [Windows.Automation.PropertyCondition]::new(
        [Windows.Automation.AutomationElement]::ProcessIdProperty, [int]$app.Id)
    $kind = [Windows.Automation.PropertyCondition]::new(
        [Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::MenuItem)
    $label = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty, $Name)
    $match = [Windows.Automation.AndCondition]::new($process, $kind, $label)
    [Windows.Automation.AutomationElement]::RootElement.FindFirst([Windows.Automation.TreeScope]::Descendants, $match)
}

function Test-FolderContextEditing($Explorer, $Item, $Target) {
    $null = Wait-For 'regular dial closed' { -not (Find-Window 'Orbit Radial Menu') }
    $Explorer.Document.SelectItem($Item, 0)
    $null = Wait-For 'no file selected in the test folder' { $Explorer.Document.SelectedItems().Count -eq 0 }
    Invoke-ControlledHotkey $Target $Target.Current.ProcessId 0x77
    $dial = Wait-For 'folder contextual dial' { Find-Window 'Orbit Radial Menu' }
    $null = Wait-For 'folder action on the dial' { Find-Named $dial 'Copy Folder Name' }
    Send-OwnedKeys $dial @(0x24)
    Move-OverDialSector $dial 3 4
    Add-Type -AssemblyName System.Windows.Forms
    $point = [Windows.Forms.Cursor]::Position
    if ([OrbitSmokeNative]::WindowAt($point.X, $point.Y) -ne [IntPtr]$dial.Current.NativeWindowHandle) {
        throw 'Refusing to right-click outside the sandbox dial.'
    }
    [OrbitSmokeNative]::mouse_event(0x8, 0, 0, 0, [UIntPtr]::Zero)
    [OrbitSmokeNative]::mouse_event(0x10, 0, 0, 0, [UIntPtr]::Zero)
    $choice = Wait-For 'folder-specific action in the inline editor' { Find-ContextEditorItem 'Copy Folder Path' }
    if ((Find-ContextEditorItem 'Copy Filenames') -or (Find-ContextEditorItem 'Copy Plain Text')) {
        throw 'The folder menu offered an unrelated action.'
    }
    $choice.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    $null = Wait-For 'editor hidden after selecting a folder action' { -not (Find-ContextEditorItem 'Copy Folder Path') }
    Move-OverDialSector $dial 3 4
    Wait-Status $dial 'Orbit.Radial.Highlight' 'Copy Folder Path'
    Send-OwnedKeys $dial @(0x1B)
    $null = Wait-For 'edited folder dial closed' { -not (Find-Window 'Orbit Radial Menu') }

    Invoke-ControlledHotkey $Target $Target.Current.ProcessId 0x77
    $dial = Wait-For 'saved folder layout reopened' { Find-Window 'Orbit Radial Menu' }
    Move-OverDialSector $dial 3 4
    Wait-Status $dial 'Orbit.Radial.Highlight' 'Copy Folder Path'
    Send-OwnedKeys $dial @(0x1B)
    'PASS edited a folder sector in the dial, offered only folder actions, and retained the chosen position after reopening'
}

function Test-ContextSettings($Dashboard, [string]$SandboxId) {
    Navigate $Dashboard 'Settings' 'Orbit.Exit'
    $record = Wait-For 'App Switcher recorder' { Find-Control $Dashboard 'Orbit.Settings.RecordSwitcher' }
    Send-OwnedKeys $Dashboard @(0x20) $record
    $null = Wait-For 'App Switcher recording armed' { $record.Current.Name -eq 'Press keys (Esc cancels)' }
    Send-OwnedKeys $Dashboard @(0x11,0x12,0x10,0x76)
    $switcherField = Find-Control $Dashboard 'SwitcherKey'
    $null = Wait-For 'App Switcher shortcut recorded' {
        $switcherField.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).Current.Value -eq 'Ctrl+Alt+Shift+F7'
    }

    $record = Wait-For 'contextual dial recorder' { Find-Control $Dashboard 'Orbit.Settings.RecordContext' }
    Send-OwnedKeys $Dashboard @(0x20) $record
    $null = Wait-For 'context recording armed' { $record.Current.Name -eq 'Press keys (Esc cancels)' }
    Send-OwnedKeys $Dashboard @(0x11,0x12,0x10,0x77)
    $field = Find-Control $Dashboard 'ContextKey'
    $null = Wait-For 'context shortcut recorded' {
        $field.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).Current.Value -eq 'Ctrl+Alt+Shift+F8'
    }

    $expander = Wait-For 'context action editor' { Find-Named $Dashboard 'Edit contextual actions' }
    $expander.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    $list = Wait-For 'editable contextual options' { Find-Control $Dashboard 'Orbit.Settings.ContextActions' }
    $type = [Windows.Automation.PropertyCondition]::new(
        [Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::CheckBox)
    $option = Wait-For 'Copy File Paths option' {
        $list.FindAll([Windows.Automation.TreeScope]::Descendants, $type) |
            Where-Object { $_.Current.Name -like '*Copy File Paths*' } | Select-Object -First 1
    }
    $option.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle()
    $edit = [Windows.Automation.PropertyCondition]::new(
        [Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Edit)
    foreach ($control in $Dashboard.FindAll([Windows.Automation.TreeScope]::Descendants, $edit)) {
        $pattern = $null
        if ($control.TryGetCurrentPattern([Windows.Automation.ValuePattern]::Pattern, [ref]$pattern) -and
            $pattern.Current.Value -eq '350') {
            $control.SetFocus()
            $pattern.SetValue('1800')
            break
        }
    }
    $apply = Wait-For 'apply contextual settings button' { Find-Control $Dashboard 'Orbit.Settings.ApplyContext' }
    Send-OwnedKeys $Dashboard @(0x20) $apply
    $null = Wait-For 'context and shortcut settings saved' { Find-Named $Dashboard 'Settings saved.' }

    Send-OwnedKeys $Dashboard @(0x11,0x12,0x10,0x76) (Find-Control $Dashboard 'Orbit.OpenRadial')
    $switcher = Wait-For 'switcher opened from the recorded shortcut' { Find-Window 'Orbit App Switcher' }
    Send-OwnedKeys $switcher @(0x1B)
    $null = Wait-For 'switcher closed' { -not (Find-Window 'Orbit App Switcher') }
    'PASS App Switcher shortcut recorder and native shortcut'

    $folder = Join-Path ([IO.Path]::GetTempPath()) "Orbit-sandboxes\$SandboxId\Context example"
    $null = New-Item -ItemType Directory -Path $folder
    $fixturePath = Join-Path $folder 'orbit-example.txt'
    'Synthetic selection' | Set-Content -LiteralPath $fixturePath
    Start-Process explorer.exe -ArgumentList ('"' + $folder + '"')
    $shell = New-Object -ComObject Shell.Application
    $explorer = Wait-For 'Explorer opened the isolated fixture' {
        @($shell.Windows()) | Where-Object {
            $_.LocationURL -like 'file:*' -and ([uri]$_.LocationURL).LocalPath.TrimEnd('\') -eq $folder
        } | Select-Object -First 1
    }
    $item = $explorer.Document.Folder.ParseName('orbit-example.txt')
    $explorer.Document.SelectItem($item, 29)
    $null = Wait-For 'synthetic file selected in Explorer' {
        $selected = $explorer.Document.SelectedItems()
        $selected.Count -eq 1 -and $selected.Item(0).Path -eq $fixturePath
    }
    $target = [Windows.Automation.AutomationElement]::FromHandle([IntPtr]$explorer.HWND)
    Invoke-ControlledHotkey $target $target.Current.ProcessId 0x77
    $dial = Wait-For 'contextual dial via the recorded shortcut' {
        if (Find-Toast 'No contextual actions are available for this selection.') {
            throw 'Orbit received the recorded shortcut, but Explorer did not yield contextual actions in the sandbox.'
        }
        Find-Window 'Orbit Radial Menu'
    }
    $null = Wait-For 'file selection actions displayed' { Find-Named $dial 'Copy Filenames' }
    if (Find-Named $dial 'Copy File Paths') { throw 'The contextual dial displayed a disabled action.' }
    Move-OverDialSector $dial 0 6
    Wait-Status $dial 'Orbit.Radial.Highlight' 'Copy Filenames'
    if ($VerifyRotation) {
        Send-OwnedKeys $dial @(0x24)
        Move-OverDialSector $dial 0 6
        $oldPosition = (Find-Named $dial 'Open Folder').Current.BoundingRectangle
        Send-DialWheel $dial 120
        try { Wait-Status $dial 'Orbit.Radial.Highlight' 'Open Folder' }
        catch {
            $position = (Find-Named $dial 'Open Folder').Current.BoundingRectangle
            Write-Host "Context highlight: $((Find-Control $dial 'Orbit.Radial.Highlight').Current.Name). Folder bounds before $oldPosition after $position."
            throw
        }
        Send-DialWheel $dial -120
        Wait-Status $dial 'Orbit.Radial.Highlight' 'Copy Filenames'
        'PASS contextual dial rotated forward and back with pointer feedback'
    }
    Move-OverDialSector $dial 1 6
    Wait-Status $dial 'Orbit.Radial.Highlight' 'Open Folder'
    Move-OverDialSector $dial 5 6
    Wait-Status $dial 'Orbit.Radial.Highlight' '1 Files'

    Send-OwnedKeys $dial @(0x09)
    $null = Wait-For 'main shortcuts available from the contextual session' { Find-Named $dial 'Applications' }
    Move-OverDialSector $dial 1 8
    Wait-Status $dial 'Orbit.Radial.Highlight' 'Volume'

    $bounds = $dial.Current.BoundingRectangle
    $null = [OrbitSmokeNative]::SetCursorPos([int]($bounds.Left + $bounds.Width / 2), [int]($bounds.Top + $bounds.Height / 2))
    if ([OrbitSmokeNative]::GetForegroundWindow() -ne [IntPtr]$dial.Current.NativeWindowHandle) {
        throw 'Refusing to click outside the sandbox dial.'
    }
    [OrbitSmokeNative]::mouse_event(0x2, 0, 0, 0, [UIntPtr]::Zero)
    [OrbitSmokeNative]::mouse_event(0x4, 0, 0, 0, [UIntPtr]::Zero)
    $null = Wait-For 'center hub returns to the contextual dial' { Find-Named $dial 'Copy Filenames' }
    'PASS pointer hover highlights contextual and regular sectors, clears over an unavailable sector, and both dial layers open in one session'
    Send-OwnedKeys $dial @(0x1B)
    $null = Wait-For 'contextual dial dismissed' { -not (Find-Window 'Orbit Radial Menu') }

    Invoke-ControlledHotkey $target $target.Current.ProcessId 0x78
    $dial = Wait-For 'main shortcut opens the regular dial beside the same selection' { Find-Window 'Orbit Radial Menu' }
    $null = Wait-For 'main dial in separated shortcut mode' { Find-Named $dial 'Applications' }
    Send-OwnedKeys $dial @(0x1B)
    'PASS separate context shortcut and live contextual action visibility against a selected Explorer file'
    if ($VerifyContextEditing) { Test-FolderContextEditing $explorer $item $target }
}

$fixture = [guid]::NewGuid()
$launch = Join-Path $PSScriptRoot 'Launch-Orbit.ps1'
if ($Executable) {
    $target = (Resolve-Path -LiteralPath $Executable).Path
    $arguments = @('--sandbox', "--sandbox-id=$($fixture.ToString('N'))")
    if ($SoftwareRendering) { $arguments += '--software-rendering' }
    $app = Start-Process -FilePath $target -WorkingDirectory (Split-Path -Parent $target) -ArgumentList $arguments -PassThru
} elseif ($PreviousExecutable) {
    $previous = (Resolve-Path -LiteralPath $PreviousExecutable).Path
    $arguments = @('--sandbox', "--sandbox-id=$($fixture.ToString('N'))")
    $app = Start-Process -FilePath $previous -WorkingDirectory (Split-Path -Parent $previous) -ArgumentList $arguments -PassThru
} else {
    $app = & $launch -BuildRoot $BuildRoot -SandboxId $fixture -PassThru -SoftwareRendering:$SoftwareRendering
}
try {
    $dashboard = Wait-For 'sandbox dashboard' { Find-Window 'Orbit Sandbox' }
    if ($VerifyContextSettings -or $VerifyContextEditing) {
        Test-ContextSettings $dashboard $fixture.ToString('N')
        Exit-Sandbox $dashboard
        return
    }
    if ($VerifySectorLocation) {
        Test-SectorLocation $dashboard $fixture.ToString('N')
        Exit-Sandbox $dashboard
        return
    }
    if ($VerifyLocationPins) {
        Test-LocationPins $dashboard $fixture.ToString('N')
        Exit-Sandbox $dashboard
        return
    }
    if ($VerifyPinnedDial) {
        Test-PinnedDial $dashboard
        Exit-Sandbox $dashboard
        return
    }
    if ($VerifyRotation) {
        Test-DialRotation $dashboard
        Exit-Sandbox $dashboard
        return
    }
    if ($VerifyDial) {
        $bounds = $dashboard.Current.BoundingRectangle
        $null = [OrbitSmokeNative]::SetCursorPos([int]($bounds.Left + $bounds.Width / 2), [int]($bounds.Top + $bounds.Height / 2))
        Invoke-Control $dashboard 'Orbit.OpenRadial'
        $dial = Wait-For 'published radial dial' { Find-Window 'Orbit Radial Menu' }
        $null = Wait-For 'radial label' { Find-Named $dial 'Applications' }
        if ($ScreenshotDirectory) {
            $null = New-Item -ItemType Directory -Path $ScreenshotDirectory -Force
            Start-Sleep -Milliseconds 300
            Save-GlassCapture $dial $dashboard 'radial'
        }
        Send-OwnedKeys $dial @(0x1B)
        $null = Wait-For 'radial dismissed' { -not (Find-Window 'Orbit Radial Menu') }
        Exit-Sandbox $dashboard
        'PASS published radial opened, displayed its labels, and dismissed'
        return
    }
    if ($VerifyGlass) {
        Test-Glass $dashboard
        Exit-Sandbox $dashboard
        return
    }
    if ($PreviousExecutable) {
        $nav = Wait-For 'previous Radial Menu navigation' { Find-Named $dashboard 'Radial Menu' }
        Send-OwnedKeys $dashboard @(0x20) $nav
        $count = Wait-For 'previous 4 Sectors button' { Find-Named $dashboard '4 Sectors' }
        $count.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
        $save = Wait-For 'previous Save Menu button' { Find-Named $dashboard 'Save Menu' }
        $save.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
        $null = Wait-For 'previous profile customization saved' { Find-Named $dashboard 'Menu saved.' }
        Exit-Sandbox $dashboard

        $app = & $launch -BuildRoot $BuildRoot -SandboxId $fixture -PassThru -SoftwareRendering:$SoftwareRendering
        $dashboard = Wait-For 'updated sandbox dashboard' { Find-Window 'Orbit Sandbox' }
        Navigate $dashboard 'RadialMenu' 'Orbit.Radial.Sectors'
        $null = Wait-For 'custom sector count after upgrade' { Find-Named $dashboard 'Sectors in this menu: 4' }
        Wait-Status $dashboard 'Orbit.Radial.Assignment' 'Action · Notepad'
        Exit-Sandbox $dashboard
        'PASS L: a profile customized in the prior published build retained its four sectors and first assignment after upgrade'
        return
    }
    if ($VerifyWebsite) {
        Test-Website $dashboard
        Exit-Sandbox $dashboard
        return
    }
    if ($VerifyAssignments) {
        Test-Assignments $dashboard
        Exit-Sandbox $dashboard
        $app = & $launch -BuildRoot $BuildRoot -SandboxId $fixture -PassThru -SoftwareRendering:$SoftwareRendering
        $dashboard = Wait-For 'restarted configuration dashboard' { Find-Window 'Orbit Sandbox' }
        Navigate $dashboard 'RadialMenu' 'Orbit.Radial.Sectors'
        $expected = 'Action · Orbit verification address','Action · Calculator','Action · Orbit verification select all',
            'Action · Orbit verification bookmark','Workflow · New workflow','Submenu · New menu'
        for ($i = 0; $i -lt $expected.Count; $i++) {
            Set-RadialSector $dashboard $i
            Wait-Status $dashboard 'Orbit.Radial.Assignment' $expected[$i]
        }
        Set-RadialSector $dashboard 7
        Wait-Status $dashboard 'Orbit.Radial.Assignment' 'Unassigned'
        'PASS I: six assignments and expanded sector count survived restart'
        Navigate $dashboard 'Actions' 'Orbit.Navigate.Actions'
        $actions = Wait-For 'saved actions' { Find-Named $dashboard 'Saved actions' }
        $action = Wait-For 'saved Ctrl+A action' { Find-Selectable $actions 'Orbit verification select all' }
        $action.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
        $enabled = Wait-For 'enabled checkbox' { Find-Control $dashboard 'Orbit.Action.Enabled' }
        $enabled.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle()
        Invoke-Control $dashboard 'Orbit.Action.Save'
        Wait-Status $dashboard 'Orbit.Action.Status' 'Action saved.'
        Invoke-Control $dashboard 'Orbit.OpenRadial'
        $radial = Wait-For 'radial with disabled action' { Find-Window 'Orbit Radial Menu' }
        Invoke-Sector $radial 2
        $null = Wait-For 'disabled action report' { Find-Toast 'The assigned action is disabled.' }
        Exit-Sandbox $dashboard
        $app = & $launch -BuildRoot $BuildRoot -SandboxId $fixture -PassThru -SoftwareRendering:$SoftwareRendering
        $dashboard = Wait-For 'dashboard with the saved disabled action' { Find-Window 'Orbit Sandbox' }
        Navigate $dashboard 'RadialMenu' 'Orbit.Radial.Sectors'
        Set-RadialSector $dashboard 2
        Wait-Status $dashboard 'Orbit.Radial.Assignment' 'Disabled · Orbit verification select all'
        'PASS J: disabling a referenced action preserved its assignment and blocked execution'
        Choose-Assignment $dashboard 'Menu help' 'Windows and utilities'
        Wait-Status $dashboard 'Orbit.Radial.Assignment' 'Action · Menu help'
        Invoke-Control $dashboard 'Orbit.Radial.Save'
        Wait-Status $dashboard 'Orbit.Radial.Status' 'Menu saved.'
        Invoke-Control $dashboard 'Orbit.OpenRadial'
        $radial = Wait-For 'radial reassigned without restart' { Find-Window 'Orbit Radial Menu' }
        Invoke-Sector $radial 2
        $null = Wait-For 'new action result' { Find-Toast 'Open Radial Menu in Orbit to change your starter actions.' }
        'PASS M: radial used the replacement action on its next invocation'
        Exit-Sandbox $dashboard
        return
    }
    Invoke-Control $dashboard 'Orbit.OpenRadial'
    $radial = Wait-For 'dashboard radial overlay' { Find-Window 'Orbit Radial Menu' }
    Send-OwnedKeys $radial @(0x1B)
    $null = Wait-For 'radial dismissal' { -not (Find-Window 'Orbit Radial Menu') }
    'PASS dashboard radial and Escape'

    Send-OwnedKeys $dashboard @(0x11, 0x12, 0x10, 0x78)
    $radial = Wait-For 'native F9 radial hotkey' { Find-Window 'Orbit Radial Menu' }
    Send-OwnedKeys $radial @(0x1B)
    $null = Wait-For 'hotkey radial dismissal' { -not (Find-Window 'Orbit Radial Menu') }
    Send-OwnedKeys $dashboard @(0x11, 0x12, 0x10, 0x79)
    $picker = Wait-For 'native F10 Quick Text hotkey' { Find-Window 'Orbit Quick Text' }
    Send-OwnedKeys $picker @(0x1B)
    $null = Wait-For 'Quick Text dismissal' { -not (Find-Window 'Orbit Quick Text') }
    Send-OwnedKeys $dashboard @(0x11, 0x12, 0x10, 0x7A)
    $switcher = Wait-For 'native F11 App Switcher hotkey' { Find-Window 'Orbit App Switcher' }
    Send-OwnedKeys $switcher @(0x1B)
    $null = Wait-For 'App Switcher dismissal' { -not (Find-Window 'Orbit App Switcher') }
    'PASS native radial, Quick Text and switcher hotkeys'

    if ($VerifyNotepadLaunch -and -not (Get-Process notepad -ErrorAction SilentlyContinue)) {
        Invoke-Control $dashboard 'Orbit.OpenRadial'
        $radial = Wait-For 'radial application test' { Find-Window 'Orbit Radial Menu' }
        Send-OwnedKeys $radial @(0x24)
        Send-OwnedKeys $radial @(0x0D)
        $notepad = Wait-For 'new Notepad window' {
            Get-Process notepad -ErrorAction SilentlyContinue |
                Where-Object { $_.MainWindowHandle -ne [IntPtr]::Zero } | Select-Object -First 1
        }
        $window = [Windows.Automation.AutomationElement]::FromHandle($notepad.MainWindowHandle)
        if ($window.Current.ProcessId -ne $notepad.Id) { throw 'Unexpected Notepad window owner.' }
        $window.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern).Close()
        'PASS application launch from a radial sector and controlled Notepad cleanup'
    } elseif ($VerifyNotepadLaunch) {
        'NOT RUN application launch: an existing Notepad process is present'
    }

    Navigate $dashboard 'Settings' 'Orbit.Exit'
    $editCondition = [Windows.Automation.PropertyCondition]::new(
        [Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Edit)
    $shortcutField = $dashboard.FindAll([Windows.Automation.TreeScope]::Descendants, $editCondition) | ForEach-Object {
        $pattern = $_.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern)
        if ($pattern.Current.Value -eq 'Ctrl+Alt+Shift+F9') { $_ }
    } | Select-Object -First 1
    if (-not $shortcutField) { throw 'Could not identify the sandbox radial shortcut field.' }
    $shortcutField.SetFocus()
    $shortcutField.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('Ctrl+Alt+Shift+L')
    $saveCondition = [Windows.Automation.PropertyCondition]::new(
        [Windows.Automation.AutomationElement]::NameProperty, 'Save Settings')
    $save = $dashboard.FindFirst([Windows.Automation.TreeScope]::Descendants, $saveCondition)
    $save.SetFocus()
    $save.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    $null = Wait-For 'saved shortcut settings' {
        $savedCondition = [Windows.Automation.PropertyCondition]::new(
            [Windows.Automation.AutomationElement]::NameProperty, 'Settings saved.')
        $dashboard.FindFirst([Windows.Automation.TreeScope]::Descendants, $savedCondition)
    }
    Send-OwnedKeys $dashboard @(0x11, 0x12, 0x10, 0x4C)
    $radial = Wait-For 'newly configured radial hotkey without restart' { Find-Window 'Orbit Radial Menu' }
    Send-OwnedKeys $radial @(0x1B)
    $null = Wait-For 'rebound radial dismissal' { -not (Find-Window 'Orbit Radial Menu') }
    'PASS saved settings re-register the radial shortcut without restart'

    if ($VerifyCustomShortcut -and -not (Get-Process notepad -ErrorAction SilentlyContinue)) {
        function Find-ByName($container, [string]$name) {
            $filter = [Windows.Automation.PropertyCondition]::new(
                [Windows.Automation.AutomationElement]::NameProperty, $name)
            $container.FindFirst([Windows.Automation.TreeScope]::Descendants, $filter)
        }
        $shortcutNav = Wait-For 'Shortcuts navigation' { Find-ByName $dashboard 'Shortcuts' }
        Send-OwnedKeys $dashboard @(0x20) $shortcutNav
        $new = Wait-For 'New shortcut button' { Find-ByName $dashboard 'New shortcut' }
        $new.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
        $edits = $dashboard.FindAll([Windows.Automation.TreeScope]::Descendants, $editCondition)
        if ($edits.Count -ne 3) { throw 'Unexpected shortcut form field count.' }
        $edits[1].GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('Recovery fixture shortcut')
        $edits[2].GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('Ctrl+Alt+Shift+J')
        $combo = Wait-For 'shortcut destination selector' { Find-ByName $dashboard 'Shortcut target' }
        $expand = $combo.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern)
        $expand.Expand()
        $item = Wait-For 'Notepad shortcut destination' {
            $combo.FindAll([Windows.Automation.TreeScope]::Descendants,
                [Windows.Automation.Condition]::TrueCondition) | Where-Object { $_.Current.Name -match 'Action.*Notepad' } |
                Select-Object -First 1
        }
        $item.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
        $expand.Collapse()
        $submit = Wait-For 'Save shortcut button' { Find-ByName $dashboard 'Save shortcut' }
        $submit.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
        $null = Wait-For 'confirmed shortcut registration' { Find-ByName $dashboard 'Saved and registered.' }
        Send-OwnedKeys $dashboard @(0x11, 0x12, 0x10, 0x4A)
        $opened = Wait-For 'Notepad launched by saved shortcut' {
            Get-Process notepad -ErrorAction SilentlyContinue |
                Where-Object { $_.MainWindowHandle -ne [IntPtr]::Zero } | Select-Object -First 1
        }
        $fixtureWindow = [Windows.Automation.AutomationElement]::FromHandle($opened.MainWindowHandle)
        if ($fixtureWindow.Current.ProcessId -ne $opened.Id) { throw 'Unexpected Notepad window owner.' }
        'PASS shortcut editor saved a custom action and the native hotkey launched Notepad'
        $shortcutNav.SetFocus()
        Send-OwnedKeys $dashboard @(0x11, 0x12, 0x10, 0x7A)
        $switcher = Wait-For 'App Switcher with controlled Notepad' { Find-Window 'Orbit App Switcher' }
        $search = Wait-For 'switcher search box' { Find-Control $switcher 'SearchBox' }
        $search.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('notepad')
        Send-OwnedKeys $switcher @(0x0D) $search
        $null = Wait-For 'Notepad activated by App Switcher' {
            [OrbitSmokeNative]::GetForegroundWindow() -eq $opened.MainWindowHandle
        }
        $fixtureWindow.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern).Close()
        'PASS App Switcher activated the selected controlled Notepad window'
    } elseif ($VerifyCustomShortcut) {
        'NOT RUN custom shortcut launch: an existing Notepad process is present'
    }

    Navigate $dashboard 'Workflows' 'Orbit.Workflow.New'
    Invoke-Control $dashboard 'Orbit.Workflow.New'
    Invoke-Control $dashboard 'Orbit.Workflow.AddStep'
    Invoke-Control $dashboard 'Orbit.Workflow.Save'
    $null = Wait-For 'workflow saved' {
        $status = Find-Control $dashboard 'Orbit.Workflow.Status'
        $status -and $status.Current.Name -eq 'Workflow saved.'
    }
    Invoke-Control $dashboard 'Orbit.Workflow.Run'
    Wait-Workflow $dashboard
    Exit-Sandbox $dashboard

    $app = & $launch -BuildRoot $BuildRoot -SandboxId $fixture -PassThru -SoftwareRendering:$SoftwareRendering
    $dashboard = Wait-For 'restarted sandbox dashboard' { Find-Window 'Orbit Sandbox' }
    Navigate $dashboard 'Workflows' 'Orbit.Workflow.Run'
    Invoke-Control $dashboard 'Orbit.Workflow.Run'
    Wait-Workflow $dashboard
    Exit-Sandbox $dashboard
    'PASS published workflow run, restart persistence, and graceful exit'
} catch {
    Write-Error -ErrorAction Continue ("{0}`n{1}" -f $_, $_.ScriptStackTrace)
    if (-not $app.HasExited) {
        $owned = Get-CimInstance Win32_Process -Filter "ProcessId=$($app.Id)"
        if ($owned.CommandLine -like "*--sandbox-id=$($fixture.ToString('N'))*") {
            $app.Kill()
            $app.WaitForExit()
        }
    }
    exit 1
}
