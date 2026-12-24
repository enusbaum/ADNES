# ADNES - Another dotnet NES Emulator

[![NuGet](https://img.shields.io/nuget/v/ADNES)](https://www.nuget.org/packages/ADNES)
[![Downloads](https://img.shields.io/nuget/dt/ADNES)](https://www.nuget.org/packages/ADNES)
[![Build](https://github.com/enusbaum/ADNES/actions/workflows/dotnet.yml/badge.svg)](https://github.com/enusbaum/ADNES/actions/workflows/dotnet.yml)
[![License](https://img.shields.io/github/license/enusbaum/ADNES)](LICENSE)

ADNES is a Nintendo Entertainment System emulator written in C#, wrapped in a NuGet package for easy implementation in any of your projects. You give it a ROM, and it gives you 60 frames per second along with their sound. It has no user interface, no dependencies and nothing that ties it to an operating system, so the same library works in a desktop application, on a phone or in a web page.

The project started as my personal journey to learn more about the NES and its underlying hardware, and to provide a platform for others to learn from as well. The code is laid out like the console itself, and written to balance readability and performance.

# What Works

- **CPU**: every instruction, including the undocumented ones that some games rely on, with the right number of cycles
- **PPU** (graphics): background, sprites and scrolling, drawn one pixel at a time, so that effects in the middle of the screen work
- **APU** (sound): all five channels, including the one that plays recorded samples such as drums and voices
- **Cartridges**: the mappers below, which cover most of the games that were released
- **Controller**: the first player's

| Mapper | Name | Games that use it |
|---|---|---|
| 0 | NROM | Super Mario Bros., Donkey Kong, Balloon Fight |
| 1 | MMC1 | The Legend of Zelda, Metroid, Mega Man 2 |
| 2 | UxROM | Mega Man, Castlevania, Contra |
| 3 | CNROM | Gradius, Arkanoid |
| 4 | MMC3 | Super Mario Bros. 2 and 3, Mega Man 3 to 6, Kirby's Adventure |
| 5 | MMC5 | Castlevania III: Dracula's Curse |
| 7 | AxROM | Battletoads, Marble Madness, Wizards & Warriors |
| 9 | MMC2 | Punch-Out!! |
| 66 | GxROM | Super Mario Bros. / Duck Hunt |

What's still missing:

- Saved games: battery-backed memory works while a game is running, but isn't kept afterwards
- The Zapper and other accessories
- PAL consoles, as games run at the speed of the NTSC version

# Getting Started

Add the package to your project, which needs .NET 10 or later:

```
dotnet add package ADNES
```

This is a complete program. It runs a game for five seconds and saves what's on the screen at that point:

```csharp
using ADNES;
using ADNES.Helpers;

var rom = File.ReadAllBytes("game.nes");
var fiveSeconds = new TaskCompletionSource();
var frames = 0;

var emulator = new Emulator(rom, frame =>
{
    if (++frames != 300)
        return;

    File.WriteAllBytes("screenshot.bmp", BitmapHelper.From8bpp(frame));
    fiveSeconds.SetResult();
});

emulator.Start();
await fiveSeconds.Task;
emulator.Stop();
```

ROMs have to be in the iNES format (`.nes`). ADNES doesn't come with any games.

# Using the Emulator

```csharp
var emulator = new Emulator(rom, ProcessFrame, EmulatorSpeed.Normal, ProcessAudio);
```

The last two are optional. Leave out the audio delegate to run without sound.

## Video

```csharp
void ProcessFrame(byte[] frame)
```

This is called for every frame, which is 256x240 pixels (`Emulator.Width` and `Emulator.Height`). Each byte is one pixel, and its value is one of the 64 colors that the NES has. `ADNES.Helpers` converts frames to something that you can show:

- `ColorHelper.GetData(frame)` returns 32-bit pixels (BGRA), which is what most graphics libraries take
- `BitmapHelper.From8bpp(frame)` returns a complete 24-bit BMP file
- `ColorHelper.ColorPalette` has the colors themselves, to do the conversion on your own

### Tint

Some games tint the screen red, green or blue, or dim it while they're paused. You only need this if you want to show that as well, in which case you take a `ushort[]` instead:

```csharp
void ProcessFrame(ushort[] frame)
```

The lower 6 bits of a pixel are its color, and the next 3 tint it red, green and blue. `ColorHelper.GetData(frame)` takes these frames too. Instead of the other two, use `BitmapHelper.FromTintedFrame(frame)` and `ColorHelper.TintedColorPalette`. In a lambda, write the type of the frame: `(ushort[] frame) => ...`.

## Sound

```csharp
void ProcessAudio(short[] samples)
```

This is called right after each frame, with the sound that goes with it: about 800 samples, 16-bit mono, at 48 kHz (`Emulator.AudioSampleRate`). ADNES doesn't play them itself, because that works differently on every operating system. Pass them on to the audio library of your choice.

## Controllers

```csharp
emulator.Controller1.ButtonPress(Buttons.Start);
emulator.Controller1.ButtonRelease(Buttons.Start);
```

A button stays pressed until it's released, just like on a real controller. `Buttons` is in `ADNES.Controller.Enums`. The second player has `Controller2`, which works the same way.

## Speed

`EmulatorSpeed` (in `ADNES.Enums`) is one of:

- `Normal`: 60 frames per second
- `Half`: 30 frames per second, so games run at half their speed
- `Turbo`: as fast as possible, without sound

## Running

- `Start()` turns the console on. If it's already on, that resets it.
- `Stop()` turns it off
- `Pause()` and `Unpause()`
- `LoadRom(rom)` changes the cartridge, while the console is off

`State` and `IsRunning` tell what it's currently doing. `TotalFrames`, `TotalCPUCycles` and `TotalPPUCycles` count what has happened since it was started.

## Good to Know

- Both delegates are called on the thread of the emulator, which waits for them. Do anything that takes long somewhere else.
- The array with the frame is used again for the next one, and so are the buffers that the helpers return. Make a copy if you need them for longer.
- If a delegate throws an exception, the emulator stops without telling you, so handle exceptions inside of them.

# Demo

<img src="docs/demo.png" width="320" alt="The demo in a browser: a console, a television that asks for a ROM, and a controller">

`ADNES.Demo` is a web page that runs ADNES in the browser, with sound, using Blazor WebAssembly. It's also an example of how to use ADNES in an application: [App.razor.cs](ADNES.Demo/App.razor.cs) has everything that involves the emulator.

It has to be compiled ahead of time, because games run at a fraction of their speed otherwise. This needs an extra part of the .NET SDK, which you only have to install once:

```
dotnet workload install wasm-tools
```

Then start it with:

```
dotnet run --project ADNES.Demo -c Release
```

Compiling takes a minute or two, but only the first time. When it says `Now listening on: http://localhost:5230`, open that address and choose a ROM.

| NES | Player 1 | Player 2 |
|---|---|---|
| Control pad | Arrow keys | W, A, S and D |
| B and A | Z and X, or comma and period | F and G |
| Select | Shift | Q |
| Start | Enter | E |

Leaving out `-c Release` skips the compiling, which is fine for working on the page itself, but not for playing.

To put the page on a website, run `dotnet publish ADNES.Demo -c Release`. Any web server can host the files that end up in `ADNES.Demo/bin/Release/net11.0/publish/wwwroot`.

# How It Works

The folders of the library are the parts of the console, and so are the classes in them:

| Folder | Hardware |
|---|---|
| [CPU](ADNES/CPU) | The processor, a variation of the 6502, and its memory |
| [PPU](ADNES/PPU) | The Picture Processing Unit, which draws the background and sprites |
| [APU](ADNES/APU) | The Audio Processing Unit, with a class for each of its channels |
| [Cartridge](ADNES/Cartridge) | The game, and the mapper chips that allow for more memory than the console was made for |
| [Controller](ADNES/Controller) | The controller |

[Machine.cs](ADNES/Machine.cs) puts them together. It runs one CPU instruction at a time and then lets the PPU and APU catch up, at three pixels and one step of sound for each CPU cycle. [Emulator.cs](ADNES/Emulator.cs) is what your application uses: it runs a `Machine` at the right speed and passes on its frames and sound.

Comments explain what the hardware does and link to the page of the [NESdev Wiki](https://www.nesdev.org/wiki/NES_reference_guide) that it's based on. If you're new to this, `MapperBase.cs` and `NROM.cs` are a good place to start, followed by the CPU. [CLAUDE.md](CLAUDE.md) describes the design in more depth, and keeps a list of known defects.

# Development

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download).

```
dotnet build
dotnet test
```

There are more than 1,500 unit tests. The CPU is also compared against the log of [nestest](https://www.qmtpro.com/~nes/misc/nestest.txt) and the [65x02 tests of SingleStepTests](https://github.com/SingleStepTests/65x02), and the rest of the console against the [test ROMs of the NESdev community](https://github.com/christopherpow/nes-test-roms), which aren't part of this repository.

Issues and pull requests are welcome.

# License

ADNES is available under the [MIT License](LICENSE). Nintendo Entertainment System is a trademark of Nintendo, which has nothing to do with this project.
