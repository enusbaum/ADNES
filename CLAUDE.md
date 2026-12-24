# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

ADNES ("Another dotnet NES Emulator") is a C# NES emulator shipped as a NuGet library. The library has no UI: a host application passes in an iNES ROM and delegates, and receives 256x240 frames and, if it wants, sound. The code aims to balance readability (it is meant to be learned from) with performance.

- `ADNES/`: the library, with no package dependencies
- `ADNES.Tests/`: MSTest project; folders mirror the library
- `ADNES.Demo/`: Blazor WebAssembly page that runs the library in a browser

## Commands

```bash
dotnet build
dotnet test
dotnet test --filter "FullyQualifiedName~ADC_Tests"      # one test class
dotnet test --filter "Name=BCC_CarryClear_PageBoundary"  # one test
```

The library and its tests target `net10.0` and `net11.0`, so `dotnet test` runs every test twice; add `-f net11.0` to run them once. Without the .NET 10 runtime, both runs are on .NET 11, and only CI tests the real thing. Building needs the .NET 11 SDK, and the demo only targets `net11.0`. `dotnet run --project ADNES.Demo -c Release` hosts it at http://localhost:5230.

There is no lint step. Format only the lines you touch: `.editorconfig` asks for CRLF while files are committed as LF, so running `dotnet format` on macOS/Linux rewrites every line in the repo.

## Releasing

`.github/workflows/dotnet.yml` has a `deploy` job that pushes to NuGet.org and GitHub Packages after every successful build of a push to `main`. `--skip-duplicate` makes it a no-op until `<PackageVersion>` in `ADNES/ADNES.csproj` changes, so **changing `PackageVersion` is the release action**. Change it only when asked to release, in its own "Bump Version" commit.

NuGet.org access uses trusted publishing instead of a stored API key. The policy on nuget.org names this repository and the workflow file, so renaming `dotnet.yml` breaks publishing until the policy is updated.

The NuGet package page uses `ADNES/nuget.md`, and only changes with a new version. It has to use absolute links and no HTML. `README.md` is the GitHub documentation for the public API. Both list the supported mappers and what's missing.

## Architecture

### Emulation loop (`Emulator.cs`, `Machine.cs`)

`Emulator` is the host-facing API: it loads the ROM and runs the loop on a background task. `Machine` is the console: it owns the CPU, APU and PPU and the timing between them. Each `Machine.Step()`:

1. Runs one whole CPU instruction (`_cpu.Tick()`), or burns one idle cycle if an OAM DMA is in progress
2. Runs the APU and PPU until they have caught up, at 1 tick and 3 dots per CPU cycle
3. Passes on an NMI to the CPU if the PPU's NMI signal turned on before the instruction's last cycle. If it turned on later, the next instruction runs first, as on hardware. The same goes for the APU's IRQ.
4. Returns `true` if a frame was completed. `Emulator` then invokes the host's delegate and waits for as long as `FrameLimiter` says to hold the `EmulatorSpeed` frame rate.

The CPU is instruction-stepped, not cycle-stepped. What keeps them in sync within an instruction is `CPU.Memory.Synchronize`, which `CPU/Memory.cs` invokes before it accesses an APU or PPU register or OAM DMA, writes to the cartridge, or reads its registers at `$4020-$5FFF`. `Machine` then runs the APU and PPU up to the instruction's last cycle, which is when instructions access memory. Anything new that lets the CPU affect either has to invoke it too. Moving the access by even one dot breaks the `ppu_vbl_nmi` test ROMs, and by one cycle those of `apu_test`. All of them pass.

`CPU.Core.IRQ` is the IRQ line, which stays set until the cause is acknowledged. The APU and the cartridge are connected to it.

Every `Start()` reloads the ROM and creates a new `Machine`. This is required: the PPU registers its handlers on the mapper with `Dictionary.Add`, so attaching a second PPU to the same mapper throws.

### The mapper is the shared bus

This is the key design idea. The CPU and the PPU hold the same `IMapper` and call the same `ReadByte`/`WriteByte(offset)`, although their address spaces overlap. It works because each side's `Memory` class resolves its own internal ranges first and forwards only the rest:

| Offset reaching the mapper | Comes from | Meaning |
|---|---|---|
| `< $2000` | PPU (`PPU/Memory.cs`) | CHR pattern tables. The CPU resolves this range to its own RAM. |
| `$2000-$2007`, `$4014` | CPU (`CPU/Memory.cs`) | PPU registers and OAM DMA. The PPU resolves `$2000+` to its own VRAM and palette. |
| `$4020+` | CPU | Cartridge PRG RAM/ROM and bank-select registers |

PPU registers are **interceptors**: the `PPU.Core` constructor registers a delegate per address, and the mapper dispatches to it. The CPU and PPU therefore never reference each other. OAM DMA follows the same route: a write to `$4014` reaches the PPU's interceptor, which calls `Machine.DMATransfer`, which copies from CPU memory and queues 513 or 514 idle CPU cycles.

`CPU/Memory.cs` handles `$4000-$4017` itself and forwards only `$4014`. Reading `$4016` and `$4017` returns the next button of controller 1 and 2 (`$40` or `$41`, as their upper bits aren't connected). Writes to `$4016` go to both controllers, but those to `$4017` go to the APU. The rest are the registers of the APU, which is on the same chip as the CPU and so isn't connected through the mapper. Only `$4015` can be read, the others return open bus (`$40`).

The mapper also decides which nametable is where, as the cartridge does on hardware. `PPU/Memory.cs` owns the VRAM but passes it to `ReadNametable` and `WriteNametable` of the mapper, which use `NametableMirroring` unless a mapper overrides them.

### CPU (`CPU/Core.cs`)

The constructor builds a 256-entry `InstructionMetadata` table indexed by opcode byte, holding the addressing mode, length, base cycles and handler method. To add an opcode, add a table entry and a handler. Rules that are easy to miss:

- `Tick()` adds `Length` to `PC` *after* the handler runs. Handlers that set an absolute `PC` (JMP, JSR, RTS, RTI, BRK) use `Length = 0`; branches keep `Length = 2` and rely on that addition.
- `ResolveAddress()` has side effects: it adds the page-crossing cycle when `PageBoundaryCheck` is true, and does the dummy read of indexed addressing, which PPU registers react to. Call it once per instruction. `ReadOperand()` does so for instructions that only read.
- Read-modify-write instructions go through `ModifyMemory()`, which writes the original value back before the new one, as the CPU does. The new one goes through `WriteConsecutiveByte`, because MMC1 ignores a write in the cycle right after another.
- All memory accesses of an instruction, dummy ones included, happen in its last cycle as far as the PPU is concerned.
- `Instruction` is a reference into the shared table, not a copy. Writing to its `Cycles` or `Length` changes that opcode permanently.
- Every opcode is implemented, documented or not, except the 12 that halt a real CPU. Those are `null` entries and throw `NullReferenceException`.

### PPU (`PPU/Core.cs`)

A dot-based renderer: each `Tick()` advances one dot, derives scanline and cycle state flags, renders a pixel and fetches tile data. `_registerPPUADDR` and `_registerPPUSCROLL` are the `v` and `t` registers of the NESdev scrolling documentation, `_X` is fine X, and `_writeOrderToggle` is `w`.

- `SpriteEvaluation` finds the sprites of the next scanline while the current one is drawn, sprite overflow bug included. `LoadSprites` then fetches their patterns into `Sprite`s, always 8 of them.
- Some mappers work out what the PPU is doing from the addresses that it reads, so the order and timing of its reads matter, including those it has no use for. `ReadVRAM` reports each one to `IMapper.WatchPPUAddress`. Outside of rendering the address is `PPUADDR`, and `isRead` is `false`.
- `OpenBus` is the data bus behind the registers, where unconnected bits keep their last value until it fades. Every register access has to go through `WriteBus` or `ReadBus`.
- Frame pixels have 9 bits: a palette index (`$00-$3F`) with the color emphasis bits of `PPUMASK` above it. `Helpers/ColorHelper` converts them to 32bpp BGRA and `Helpers/BitmapHelper` to a 24bpp BMP file. How much emphasis darkens a color is an approximation of the video signal. The public API calls it a tint. Hosts can also take frames as `byte[]` without it, as they had to until 1.2.0, and those constructors have to keep their `OverloadResolutionPriority`.

### Cartridge and mappers (`Cartridge/`)

`NESCartridge.LoadROM` parses the iNES header and selects the mapper: 0 NROM, 1 MMC1, 2 UxROM, 3 CNROM, 4 MMC3, 5 MMC5, 7 AxROM, 9 MMC2, 66 GxROM. Battery saves and the header's PRG RAM size are not acted on: every cartridge gets the 8KB of PRG RAM in `MapperBase`, except for the MMC5, which has 64KB of its own.

`MapperBase` decodes the addresses, passes accesses of the PPU registers on to the interceptors, and keeps track of which bank is connected to each window of the address space. To add a mapper, extend it, override `WriteRegister`, and connect the banks that are selected with `SwitchPRG` and `SwitchCHR`. Then add it to the switch in `LoadROM`, its number to `TestRom.Mappers`, which runs the tests of what mappers have in common, and its games to `README.md` and `ADNES/nuget.md`. Mappers that interrupt the CPU override `IRQ`.

MMC3 has revisions that contradict each other. Ours is the most common one, so these test ROMs fail: `5.MMC3_rev_A`, `6-MMC3_alt` and `6-MMC6`.

MMC5 changes what the PPU reads while it draws. `MMC5ScanlineDetector` counts the 170 reads of each scanline to know which tile is next and whether it's a sprite, so a PPU that reads more, fewer or in another order breaks everything but the banks of PRG ROM. Its sound channels are left out on purpose: only the Famicom plays the sound of cartridges.

Addresses with nothing connected return `ReadOpenBus(offset)` and ignore writes; games do touch them, so throwing there ends emulation.

### APU (`APU/Core.cs`)

`Core` decodes the registers and ticks once per CPU cycle, at the start of the cycle. `Channels/` has a class for each channel, which are built from the parts in `Units/`. `FrameCounter` is the clock that drives those parts.

The DMC plays recorded samples, and is the only channel that reads memory. `Machine.ReadSampleByte` does that for it, during which the CPU is halted for 3 or 4 cycles, or fewer if an OAM DMA is in progress. That can be in the middle of an instruction, but not right before a write, which is what `CPU.Memory.IsWriting` is for. The `sprdma_and_dmc_dma` test ROMs notice if any of this is off by one cycle.

On hardware, a CPU that's halted while it reads a controller or `$2007` reads it more than once, which games have to work around. That's left out on purpose, so `dma_4016_read` and `dma_2007_read` of the `dmc_dma_during_read4` test ROMs fail.

Every cycle, `Mixer` combines the outputs of the channels and `Output/AudioOutput` averages them into samples (48 kHz, 16-bit, mono). `Emulator` passes those on to the host right after each frame. ADNES never plays them itself, because that takes a different library on every operating system. Without an audio delegate, or in `Turbo`, there is no `AudioOutput` and the APU only does what games can notice.

### Threading and buffers

- Each run has its own `Machine` and `CancellationToken`. `Start()` cancels the previous run without waiting for it, because it may be inside a host delegate that is waiting on the thread calling `Start()`. Keep per-run state in `Machine`, not in `Emulator`.
- `Emulator.Run` never blocks and yields after every frame, because a browser has a single thread that it shares with the page.
- The host's delegate runs synchronously on the emulation thread, so a slow delegate slows emulation.
- Every tinted frame passes the same live `FrameBuffer` array. `ColorHelper` and `BitmapHelper` also return shared static buffers. Hosts must copy anything they keep. The audio samples are a new array each time.
- Exceptions in the loop, the delegate included, are swallowed by the unobserved task: frames stop while `IsRunning` stays `true`. When a ROM "hangs" or shows nothing, inspect `EmulatorTask.Exception` or drive `CPU.Core` directly to see the exception.

## Demo

`App.razor.cs` connects the public API of `Emulator` to the page, and `browser.js` does what .NET can't: drawing, playing sound and listening to the keyboard. It's the quickest way to try a real game.

- Only Release is compiled ahead of time, and runs at hundreds of frames per second. The interpreter that Debug uses manages 12 to 20, so never judge speed or sound by it. Release needs the `wasm-tools` workload; CI builds Debug and does without.
- .NET only compiles ahead of time when publishing, so two targets in `ADNES.Demo.csproj` make a Release build publish as well, and `dotnet run` host the published files. That takes over a minute after every change, also when building the whole solution in Release. Publishing with `NoBuild` would be shorter, but leaves out `index.html`.
- The browser has one thread, so anything that blocks throws or freezes the page. This goes for the library as well.
- Sound is scheduled 60 ms ahead, and only plays once the user has clicked or pressed a key.
- There are no automated tests. After changing it, load a ROM and try the buttons, pause, power and reset.

## Tests

One class per opcode in `ADNES.Tests/CPU/<OPCODE>_Tests.cs`, using internals through `InternalsVisibleTo`. The pattern:

```csharp
var mapper = new NROM([0x29, 0x0A], null);    // program bytes
var cpu = new Core(mapper) { A = 0x7F };      // starts at $C000
cpu.Tick();                                   // one instruction; Tick(n) runs n
Assert.AreEqual(2u, cpu.Cycles);              // then registers and flags
```

`NROM` mirrors a program of up to 16KB at `$8000` and `$C000`, and `Reset()` falls back to `PC = $C000` when the reset vector is 0. ROM ignores writes, so a test that has to write to `$8000-$FFFF`, for example to set a vector such as `$FFFE`, uses `RAMCartridge` instead of `NROM`.

`UndocumentedOpcodes_Tests` covers the undocumented opcodes without a class of their own, `OpcodeCycles_Tests` the cycles of all of them and `BusAccess_Tests` the dummy reads and writes. Every bug fix gets tests that failed before the fix.

- PPU tests use `TestScreen`, which draws frames without a CPU. Each palette entry's color is its own offset, so a pixel tells which entry drew it.
- To test timing or CPU/PPU interaction, step a `Machine` directly as `Machine_Tests` does.
- No ROMs are in the repo. Build iNES images in code with `TestRom`.

After changing the CPU, compare it against two outside references. Both match, cycles included:

- the `nestest` trace
- `nes6502/v1` of https://github.com/SingleStepTests/65x02, except for the 12 opcodes that halt the CPU, `$8B` and `$AB` (which vary between consoles), and dummy reads of program code

## Conventions

- `Core` exists in the `CPU`, `PPU` and `APU` namespaces, and `Memory` in `CPU` and `PPU`. In `Machine.cs`, bare `Core` is the CPU.
- Everything is `internal` except the host-facing API: `Emulator`, its enums, the controller types and `Helpers`.
- XML doc comments explain the hardware behavior and link the relevant NESdev wiki page. Those of the public API are part of the package, and the build warns about members without one.
- Opcode handlers are marked `AggressiveOptimization` and small per-dot PPU helpers `AggressiveInlining`. `GetWord` and `PopWord` (CPU) allocate a small array per call, so look there first when profiling.
- `.cs` files start with a UTF-8 BOM.

## Known defects

The running list. Check here first when a game misbehaves, add any new defect you find, and delete each entry in the commit that fixes it. Names in parentheses are the test ROMs that show the defect, from https://github.com/christopherpow/nes-test-roms.

- A write to a length counter in the very cycle that it ticks should be applied after the tick, and ignored if it reloads a counter that's still running (`10.len_halt_timing` and `11.len_reload_timing` of `blargg_apu_2005.07.30`). One note in thousands could be off by 8 milliseconds.
- An NMI during the 7 cycles of an IRQ or BRK should take over that interrupt, instead of waiting for the first instruction of its handler. A taken branch that stays on its page should check for interrupts a cycle earlier (`cpu_interrupts_v2`, parts 2, 3 and 5).
- Instructions of one byte don't do their dummy read of the next byte, so code that runs inside the PPU registers misbehaves (`test_cpu_exec_space_ppuio`). No game is known to do this.
