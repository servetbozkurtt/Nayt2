# Nayt1 - Documentation

## Program Overview

Nayt1 is a Windows Forms application designed for automating gameplay in RuneScape (or similar Java-based MMORPG). The program captures screen content, recognizes UI elements (level, experience, items), and performs automated actions like key presses, mouse clicks, and drag operations.

**Core functionality:**
- **Game window detection** - Finds and tracks the game process window
- **Screen capture** - Captures game window content as bitmaps
- **HUD reading** - Reads level and experience from the game's Heads-Up Display
- **Template matching** - Finds UI elements using image template matching with scale compensation
- **Input simulation** - Sends keyboard and mouse input to the game using Windows SendInput
- **Automation tasks** - Store management, item transfer, and other gameplay actions

## Key Components

### 1. `Game.cs` - Game interaction layer
- Finds game window by process name
- Captures screen regions as bitmaps
- Sends keyboard input via virtual key codes
- Performs mouse clicks and drag operations
- Uses Windows API `SendInput` for low-level input simulation

### 2. `Hud.cs` - HUD element recognition
- **`Level(Bitmap)`** - Reads player level from "LvXX" pattern in Verdana 11px
- **`Exp(Bitmap)`** - Reads experience percentage (e.g., "50.74%")
- **`IsTargeted(Bitmap, string)`** - Checks if a specific NPC/monster is targeted (has green selection triangle)
- **`Glyphs(Bitmap, Rectangle)`** - Extracts individual character regions from text bands
- **`Shape(Bitmap, Rectangle)`** - Extracts feature vector (ink density) for a glyph
- **`Recognize(Bitmap, Rectangle, Bitmap)`** - Matches a glyph against digit templates (0-9)

### 3. `Finder.cs` - Template matching and image search
- **`Scales(Size)`** - Computes scale factors based on screen resolution (default 1920x1080)
- **`Template(string, double)`** - Loads and scales template images from embedded resources
- **`Window(Bitmap, string, double[], Point?, Rectangle?)`** - Finds a template within a frame using pixel difference
- **`Shape(Bitmap, string, double, Rectangle, bool)`** - Normalized correlation matching (supports redness mode)
- **`Indicator`** - Cached indicator class for recurring UI elements (bag, durability)

### 4. `Form1.cs` - Main UI and automation logic
- Tray icon with context menu
- Profile save/load system (JSON)
- Timer-based monitoring (200ms interval)
- Button controls for: Start, Stop, Scan, Transfer, Calculate
- Profile parameters: DryRun, Hammer, HammerKey, HammerPage

### 5. `StoreTask.cs` - Task automation
- Scans screen for items
- Runs transfer operations
- Handles dry-run mode and hammer configuration

### 6. Supporting files
- `Profile.cs` - Profile data model
- `Vision.cs` - Vision processing
- `DeathTask.cs` - Death handling
- `Finder.cs` - Image finding utilities
- `ResolutionContext.cs` - Resolution scaling context

## Points Agents Should Pay Attention To

### 1. **DPI Awareness**
- `Program.cs` calls `SetProcessDPIAware()` to prevent coordinate scaling issues
- All screen coordinates assume the game runs at native resolution (1920x1080 or similar)
- **Critical**: The game must be run in windowed or borderless windowed mode, not fullscreen exclusive

### 2. **Resolution Dependency**
- Template matching uses hardcoded scales (1920x1080 baseline)
- `Finder.Scales()` computes scales from actual screen resolution
- `ResolutionContext` tracks the current scale
- **Warning**: If the game resolution differs significantly from 1920x1080, accuracy decreases

### 3. **Timing and Coordination**
- The monitor timer fires every 200ms
- Actions have built-in delays (e.g., 60ms between key press down/up)
- Drag operations have waypoint interpolation (5 steps by default)
- **Important**: `UserInputWatcher` in `Game.cs` hooks global keyboard/mouse; using other apps while the bot runs may trigger unexpected stops

### 4. **Profile System**
- Profiles are JSON files stored as `profile.json` in the application directory
- Contains: `DryRun`, `Hammer`, `HammerKey`, `HammerPage`, and other settings
- **Critical**: Always backup profiles before editing manually
- Profile loading assigns to the `profile` field in `Form1` - see rules below

### 5. **Input Injection**
- Uses Windows `SendInput` API
- Requires **admin privileges** for some games (especially Vista+)
- Key sends use scan codes (not virtual key codes), making them more reliable across layouts
- Mouse moves use absolute coordinate transformation based on virtual screen

## Items That Can Be Improved

### 1. **Resolution Independence**
- Template scales are computed from 1920x1080 baseline
- Add dynamic scale recalibration when game window is resized
- Support multiple fixed resolution profiles (720p, 1080p, 1440p, 4K)

### 2. **Template Caching**
- `Finder.Template()` creates new Bitmap every call (from resources)
- Consider caching templates, especially for frequently used elements
- Resource names are embedded - ensure they don't change

### 3. **Error Handling and Logging**
- Current logging goes to console/debug output
- Add proper UI logging with log file support
- Error messages are in Turkish - consider i18n framework

### 4. **Configuration UI**
- Profile parameters are hardcoded in `Form1.cs` constructor
- Add a proper settings form with save/load
- Hammer key/page selection could use a more UI-friendly approach

### 5. **Screenshot Analysis Performance**
- Full screen capture and template matching is CPU-intensive
- Consider region-of-interest capture
- Add multi-threading for scan operations
- Current `UserInputWatcher` blocks input globally during operation

### 6. **Image Template Quality**
- Template images in `Templates/` folder are fixed resolution
- Consider adding template generation or auto-scaling
- Template naming convention: `death.png`, `exp.png`, `digits.png`, `bag.png`, etc.

### 7. **Configuration Persistence**
- `App.config` exists but isn't utilized for application settings
- Consider moving profile paths and options to `App.config`
- Current `profilePath` is derived from `Application.StartupPath`

## Areas That Should Not Be Touched (Critical)

### 1. **DPI Awareness Code** (`Program.cs` line 14-15)
```csharp
[System.Runtime.InteropServices.DllImport("user32.dll")]
static extern bool SetProcessDPIAware();
```
- Do not remove or comment out - causes coordinate mismatch at non-standard DPI

### 2. **Game Window Handle** (`Game.cs` Find methods)
- Do not change the process name matching logic without testing
- `Process.GetProcessesByName()` is case-sensitive for some Windows versions

### 3. **Input Timing Constants** (`Game.cs` lines 60-78, 81-88)
- `Thread.Sleep(60)` between key down/up
- `Thread.Sleep(50)` before mouse action
- These are carefully chosen for game responsiveness
- Do not reduce below 30ms without causing missed inputs

### 4. **Template Resource Names** (`Finder.cs` line 34)
```csharp
GetManifestResourceStream("Nayt1.Templates." + name + ".png")
```
- Template file names in `Properties/Resources.resx` must match
- Do not rename template files without updating all references

### 5. **`UserInputWatcher` Hook** (`Game.cs` lines 178-218)
- Global hook that stops automation on user activity
- Do not disable or modify the hook without understanding consequences
- `onUserInput()` callback triggers `fullBag.Reset()` and `handled = false` in Form1

### 6. **Profile Field Assignment** (`Form1.cs` line 354)
```csharp
profile = imported;
```
- The `profile` field was changed from `readonly` to normal (see Build Fixes)
- Do not revert to `readonly` without fixing the assignment point
- Profile loading must happen in constructor AND import method

### 7. **Color Comparison Thresholds** (`Hud.cs` various)
- `IsInk(Color)`: `R + G + B > 390` (approximately white/yellow pixels)
- `HasMarker()`: `g > 160 && g * 10 > r * 12 && g * 10 > b * 13` (green detection)
- `Recognize()`: `bestScore < 0.22` (template matching threshold)
- These are empirically determined - do not change without testing

### 8. **Resolution Context** (`ResolutionContext.cs`)
- Single global instance tracking current scale
- Do not create multiple instances or modify global state unexpectedly

## Rules Determined

### 1. **C# Language Version**
- Project uses `<LangVersion>8.0</LangVersion>` in `.csproj`
- Enables `using var` declarations (C# 8.0 feature)
- Must not drop below 8.0 without rewriting using declarations

### 2. **Profile Location**
- Profile always at `<exe_path>\profile.json`
- Loaded on startup: `Profile.Load(profilePath)`
- Never change profile path without updating both `Form1.cs` and `Profile.cs`

### 3. **Admin Requirement**
- Program requires administrator privileges for SendInput to work
- This should be noted in setup/Installer (currently no manifest)

### 4. **Game Process Name**
- The program searches for the game by process name
- Currently configured for RuneScape-like processes
- Do not change the process name search without updating all references

### 5. **Template Image Resources**
- 11 template images embedded in the assembly
- Must remain in `Templates/` folder with matching names
- Scale-aware: templates are scaled at match time

### 6. **Form1 Handle Creation**
- `Form1` must be created before profile loading
- Constructor order: `InitializeComponent()` → `InitializeTray()` → `Profile.Load()`
- Do not reorder constructor statements

### 7. **Tray Icon Functionality**
- Double-click shows main window and restores it
- Exit option in context menu should properly dispose hooks
- Do not modify tray menu without updating `InitializeTray()`

### 8. **Monitor Timer Interval** (`Form1.cs` line 21)
```csharp
readonly System.Windows.Forms.Timer monitor = new System.Windows.Forms.Timer { Interval = 200 };
```
- 200ms interval is carefully chosen
- Do not change without understanding the monitoring loop implications

### 9. **Boolean Flag Pattern** (`Form1.cs` lines 26, 28)
```csharp
bool watching, hammered;
CancellationTokenSource running;
bool handled;
```
- These flags coordinate state across timer ticks and button clicks
- Do not remove or rename without updating all references

### 10. **Keyboard Input Scan Codes** (`Game.cs` lines 72-78)
- Uses Windows scan codes, not virtual key codes
- More reliable across keyboard layouts
- Do not change to `Keys enum` without also changing the SendInput construction

## For Programmer-Agents: Understanding Guidelines

### 1. **This is a Windows Forms + GDI+ project**
- No WPF, no MVVM, no Entity Framework
- All UI on `Form1`, painting is minimal (template rendering)
- System.Drawing is heavily used for bitmaps and image processing

### 2. **P/Invoke is everywhere**
- `user32.dll`: `SendInput`, `SetForegroundWindow`, `GetForegroundWindow`, etc.
- `kernel32.dll`: `GetModuleHandle`
- Expect `[DllImport]` attributes throughout
- Always check `SetLastError` and use `Marshal.GetLastWin32Error()`

### 3. **Resolution-aware but 1920x1080-biased**
- Most constants are scaled based on 1920x1080
- `ResolutionContext.Update(screen)` must be called when screen changes
- `Finder.Scales()` returns `[1, scaleX, scaleY]` or just `[1]` or `[scaleX, scaleY]`

### 4. **Template matching is the bottleneck**
- Double nested loops over screen pixels
- `Window()` and `Shape()` are O(n*m) where n=m screen size, w=template width, h=template height
- Performance degrades quickly with higher resolutions
- Consider adding a "fast mode" with reduced search area

### 5. **Global hook state management**
- `UserInputWatcher` is `sealed` and implements `IDisposable`
- Must be explicitly disposed (usually in Form1.FormClosed)
- The hook proc checks for injected inputs to avoid acting on own movements
- `onUserInput()` resets bag detection and hammer state

### 6. **Bitmap disposal patterns**
- Many `using (var bmp = ...)` patterns throughout
- Some methods return bitmaps that the caller must dispose
- `Hud.Read()` returns a new Bitmap - caller owns it
- `Game.Capture()` returns a new Bitmap - caller owns it
- `Finder.Template()` uses `using` so it's disposed automatically

### 7. **Error handling is minimal**
- Many `try/catch` blocks show `MessageBox`
- Some exceptions are thrown (e.g., "Oyun penceresi bulunamıyor")
- Consider adding a central error handling mechanism

### 8. **Configuration is minimal**
- Profile JSON is the primary persistence mechanism
- No app.config appsettings usage (despite file existing)
- All button actions directly manipulate `profile` object and call `Save()`

### 9. **The program is automation, not a bot framework**
- Single-purpose: RuneScape skill/stone management
- No state machine, no behavior tree
- Linear execution: Start → Monitor → Act → Stop

### 10. **Build requirements**
- .NET Framework 4.8 (as per `.csproj TargetFrameworkVersion`)
- Visual Studio 2017+ or dotnet CLI
- Must have `LangVersion=8.0` or higher for `using var` to work
- Project builds with 0 errors, 0 warnings currently