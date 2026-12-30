# DualSense Wheel

**Two thumbsticks, one sentence.** A liquid-glass overlay for Windows, driven by a DualSense controller. The left stick picks *what to do*, the right stick picks *what to do it to*: `Summarise → Frame pacing`.

It is a way to steer **any program, and even the operating system itself**, with two thumbs. The ChatGPT desktop app is only the first example.

![Two glass wheels being used to build a sentence](docs/demo.webp)

[繁體中文說明](README.zh-TW.md)

> **This is a preview and a template, not a finished product.** The controls, the look and the decision logic work. Every item in the wheels is sample content, and confirming a pair only shows "(preview only)": nothing is opened, changed or sent anywhere. It is published to share the idea and to find people who want to build on it.

## The idea

A keyboard shortcut does one fixed thing. Two six-way wheels give 36 choices with two small thumb movements, and four D-pad directions bring that to 144, minus the few pairs that make no sense. Because every choice reads as a sentence, you can see what you are about to do before you do it.

- **Point both sticks and click either one** to confirm the pair.
- **Or go one half at a time:** click a stick to lock its half, let go, then choose the other.
- **Items never move**, so your thumbs can learn them. Items that don't fit your first choice fade out.
- **It stays out of the way:** no keyboard focus is taken, the mouse passes through, and nothing is drawn while the wheels are closed.

### Where it could go

The same sentence works almost anywhere. These are ideas, **not built yet**:

| Where | Left thumb | Right thumb |
|---|---|---|
| AI assistants (the sample content here) | Summarise, Compare, Continue | A chat, a report, a plan |
| Windows itself | Open, Snap, Mute, Switch to | A window, a folder, a device, a desktop |
| Creative tools | Soften, Duplicate, Align | A brush, a layer, a clip |
| Code editors | Run, Explain, Rename | A test, a file, a function |
| Sofa and accessibility use | Play, Dim, Call | A film, a lamp, a person |

## Try it

You need Windows 11 and the [.NET 11 SDK](https://dotnet.microsoft.com/download). The first start builds the program.

| File | What it does |
|---|---|
| `Start Simulator.bat` | Try it **without a controller or ChatGPT**, using the mouse and a sample window |
| `Start Wheel.bat` | Use a DualSense connected by USB, with ChatGPT in front (or any program you choose, see below) |
| `Exit Wheel.bat` | Quit (or right-click the icon by the clock) |

| Control | Action |
|---|---|
| D-pad | Open the wheels or switch context: ↑ Sessions, → Actions, ↓ Artifacts, ← Pages |
| Left / right stick | Point at an item |
| L3 / R3 | Lock one half, or confirm the pair |
| Circle | Release a locked half; press again to close |
| Mute button | Mute or unmute every microphone in Windows |

**To use it over other programs**, edit `targetProcesses` in `settings.json`: list process names such as `["ChatGPT", "Code"]`, or use `["*"]` for every program and the Windows desktop. With `"*"`, the D-pad opens the wheels over games too.

The look and feel can be changed in the same file while the program runs.

## Build on it

| To change | Look at |
|---|---|
| Items, icons and pairs that don't fit | `src/Contexts.cs` |
| What a confirmed pair does | `pair.Decided` in `src/App.cs` |
| How two halves become a decision | `src/Pair.cs` |
| Which programs the wheels appear over | `targetProcesses` in `settings.json` |
| Glass, water and glow | `src/Shaders.hlsl`, `src/Water.cs` |
| Controller input | `src/Pad.cs`, `src/Input.cs` |

It is C# with Direct3D 11 through [Vortice.Windows](https://github.com/amerkoleci/Vortice.Windows). Run the tests with `dotnet run --project tests -c Release`.

**Good places to start**
- Make one pair real, such as opening a chat or snapping a window
- Different items for each program
- Load items from a file instead of code
- Bluetooth, or other controllers
- Dictation from a button
- macOS or Linux

Issues, forks and wild ideas are all welcome.

## Good to know

- **Privacy:** to bend what is behind the glass, the program reads a live picture of the window behind the wheels while they are open. It stays in graphics memory and is never saved or sent. The program makes no network connections and does not record sound.
- **The Mute button affects all of Windows**, including calls and games.
- USB only. Games and Steam can still read the controller at the same time.
- It has been tested on one Windows 11 PC so far, mostly with ChatGPT and the simulator. A few windows give no picture; the glass is then simply tinted.

## Credit and license

Idea and design by [garic0726](https://github.com/garic0726), first shared in December 2026. Built with Claude Code.

[MIT](LICENSE). You can use, change and share it, as long as the copyright notice stays with it.

An independent project, not affiliated with or endorsed by Sony or OpenAI. DualSense is a trademark of Sony Interactive Entertainment, and ChatGPT is a trademark of OpenAI.
