# NES Emulator for .NET

ADNES ("Another dotnet NES Emulator") is a Nintendo Entertainment System emulator that you can add to your own application. You give it a ROM, and it gives you 60 frames per second along with their sound.

It has no user interface, no dependencies and nothing that ties it to an operating system, so it works in desktop applications, on phones and in the browser (Blazor WebAssembly).

## Quick Start

```
dotnet add package ADNES
```

Your project needs .NET 10 or later.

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

## Picture, Sound and Controllers

```csharp
using ADNES;
using ADNES.Controller.Enums;
using ADNES.Enums;
using ADNES.Helpers;

var emulator = new Emulator(rom, ProcessFrame, EmulatorSpeed.Normal, ProcessAudio);
emulator.Start();

//Buttons stay pressed until they're released. The second player has Controller2.
emulator.Controller1.ButtonPress(Buttons.Start);
emulator.Controller1.ButtonRelease(Buttons.Start);

void ProcessFrame(byte[] frame)
{
    //256x240 pixels, 32-bit BGRA
    ReadOnlySpan<byte> pixels = ColorHelper.GetData(frame);
}

void ProcessAudio(short[] samples)
{
    //16-bit mono at 48 kHz, for the audio library of your choice
}
```

Both methods are called on the thread of the emulator, and the frame is only valid until they return. Leave out the last one to run without sound.

Some games tint or dim the screen. If you want to show that as well, take a `ushort[] frame` instead of a `byte[] frame`. You don't need it for anything else.

## Supported Games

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

Not supported yet: saved games and PAL games.

## Demo

[ADNES.Demo](https://github.com/enusbaum/ADNES#demo) is a web page that plays games in the browser, with sound. Its source code is a good example of how to use this package.

![The demo in a browser: a console, a television that asks for a ROM, and a controller](https://raw.githubusercontent.com/enusbaum/ADNES/main/docs/demo.png)

## More

- [Documentation](https://github.com/enusbaum/ADNES#readme)
- [Report a problem](https://github.com/enusbaum/ADNES/issues)

ADNES is open source under the [MIT License](https://github.com/enusbaum/ADNES/blob/main/LICENSE). Nintendo Entertainment System is a trademark of Nintendo, which has nothing to do with this project.
