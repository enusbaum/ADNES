# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

ADNES ("Another dotnet NES Emulator") is a C# NES emulator shipped as a NuGet library. There is no executable or UI: a host application passes in an iNES ROM and a delegate, and receives 256x240 frames. The code aims to balance readability (it is meant to be learned from) with performance.

- `ADNES/`: the library, with no package dependencies
- `ADNES.Tests/`: MSTest project; folders mirror the library

## Commands

```bash
dotnet build
dotnet test
dotnet test --filter "FullyQualifiedName~ADC_Tests"      # one test class
dotnet test --filter "Name=BCC_CarryClear_PageBoundary"  # one test
```

Both projects target `net11.0`.

There is no lint step. Format only the lines you touch: `.editorconfig` asks for CRLF while files are committed as LF, so running `dotnet format` on macOS/Linux rewrites every line in the repo.

## Releasing

`.github/workflows/dotnet.yml` has a `deploy` job that pushes to NuGet.org and GitHub Packages after every successful build of a push to `main`. `--skip-duplicate` makes it a no-op until `<PackageVersion>` in `ADNES/ADNES.csproj` changes, so **changing `PackageVersion` is the release action**. Change it only when asked to release, in its own "Bump Version" commit.

NuGet.org access uses trusted publishing instead of a stored API key. The policy on nuget.org names this repository and the workflow file, so renaming `dotnet.yml` breaks publishing until the policy is updated.

The NuGet package page uses `ADNES/nuget.md`; `README.md` is the GitHub documentation for the public API.

## Architecture

### Emulation loop (`Emulator.cs`, `Machine.cs`)

`Emulator` is the host-facing API: it loads the ROM and runs the loop on a background task. `Machine` is the console: it owns the CPU and PPU and the timing between them. Each `Machine.Step()`:

1. Runs one whole CPU instruction (`_cpu.Tick()`), or burns one idle cycle if an OAM DMA is in progress
2. Ticks the PPU 3 times per CPU cycle returned
3. Moves a pending NMI from the PPU to the CPU
4. Returns `true` if a frame was completed. `Emulator` then invokes the host's delegate and sleeps to hold the `EmulatorSpeed` frame rate.

The CPU is instruction-stepped, not cycle-stepped, so the PPU catches up after each instruction. NMI is the only interrupt; there is no IRQ line, which mappers such as MMC3 would need.

Every `Start()` reloads the ROM and creates a new `Machine`. This is required: the PPU registers its handlers on the mapper with `Dictionary.Add`, so attaching a second PPU to the same mapper throws.

### The mapper is the shared bus

This is the key design idea. The CPU and the PPU hold the same `IMapper` and call the same `ReadByte`/`WriteByte(offset)`, although their address spaces overlap. It works because each side's `Memory` class resolves its own internal ranges first and forwards only the rest:

| Offset reaching the mapper | Comes from | Meaning |
|---|---|---|
| `< $2000` | PPU (`PPU/Memory.cs`) | CHR pattern tables. The CPU resolves this range to its own RAM. |
| `$2000-$2007`, `$4014` | CPU (`CPU/Memory.cs`) | PPU registers and OAM DMA. The PPU resolves `$2000+` to its own VRAM and palette. |
| `$4020+` | CPU | Cartridge PRG RAM/ROM and bank-select registers |

PPU registers are **interceptors**: the `PPU.Core` constructor registers a delegate per address, and the mapper dispatches to it. The CPU and PPU therefore never reference each other. OAM DMA follows the same route: a write to `$4014` reaches the PPU's interceptor, which calls `Machine.DMATransfer`, which copies from CPU memory and queues 513 or 514 idle CPU cycles.

`CPU/Memory.cs` handles `$4000-$4017` itself and forwards only `$4014`. `$4016` is controller 1; everything else in the range reads as 0 and ignores writes.

The mapper also owns `NametableMirroring`, which `PPU/Memory.cs` consults on every VRAM access because MMC1 changes it at runtime.

### CPU (`CPU/Core.cs`)

The constructor builds a 256-entry `InstructionMetadata` table indexed by opcode byte, holding the addressing mode, length, base cycles and handler method. To add an opcode, add a table entry and a handler. Rules that are easy to miss:

- `Tick()` adds `Length` to `PC` *after* the handler runs. Handlers that set an absolute `PC` (JMP, JSR, RTS, RTI, BRK) use `Length = 0`; branches keep `Length = 2` and rely on that addition.
- `ResolveAddress()` has a side effect: it adds the page-crossing cycle when `PageBoundaryCheck` is true. Call it once per instruction in that case.
- `Instruction` is a reference into the shared table, not a copy. Writing to its `Cycles` or `Length` changes that opcode permanently.
- The common undocumented opcodes are implemented. The 25 unmapped ones are `null` entries and throw `NullReferenceException`.

### PPU (`PPU/Core.cs`)

A dot-based renderer: each `Tick()` advances one dot, derives scanline and cycle state flags, renders a pixel and fetches tile data. `_registerPPUADDR` and `_registerPPUSCROLL` are the `v` and `t` registers of the NESdev scrolling documentation, `_X` is fine X, and `_writeOrderToggle` is `w`.

Frame pixels are palette indices (`$00-$3F`), not colors. `Helpers/ColorHelper` converts them to 32bpp BGRA and `Helpers/BitmapHelper` to a BMP file (24bpp, despite its comments).

### Cartridge and mappers (`Cartridge/`)

`NESCartridge.LoadROM` parses the iNES header and selects the mapper: 0 NROM, 1 MMC1, 2 UxROM, 3 CNROM. Battery saves, four-screen VRAM and the header's PRG RAM size are not acted on.

To add a mapper, extend `MapperBase`, implement `IMapper`, and add it to the switch in `LoadROM`. Each mapper repeats the full address decode, including interceptor dispatch for reads `<= $3FFF` and writes `<= $3FFF || == $4014`. Without that dispatch the PPU registers stop working. Addresses with nothing connected read as 0 and ignore writes; games do touch them, so throwing there ends emulation.

### APU (`APU/`): not connected

The channel classes only decode register bits. Nothing instantiates `APU.Core`, and no samples are generated or exposed. Connecting it requires all of:

- constructing it in `Machine`
- forwarding `$4000-$4013` (plus `$4015` and `$4017`) from `CPU/Memory.cs`
- extending the interceptor dispatch range in every mapper
- fixing `Pulse.Write`, which subtracts `$4000` even for pulse 2 at `$4004` and so indexes out of range

### Threading and buffers

- Each run has its own `Machine` and `CancellationToken`. `Start()` cancels the previous run without waiting for it, because it may be inside a host delegate that is waiting on the thread calling `Start()`. Keep per-run state in `Machine`, not in `Emulator`.
- The host's delegate runs synchronously on the emulation thread, so a slow delegate slows emulation.
- Every frame passes the same live `FrameBuffer` array. `ColorHelper` and `BitmapHelper` also return shared static buffers. Hosts must copy anything they keep.
- Exceptions in the loop, the delegate included, are swallowed by the unobserved task: frames stop while `IsRunning` stays `true`. When a ROM "hangs" or shows nothing, inspect `EmulatorTask.Exception` or drive `CPU.Core` directly to see the exception.

## Tests

One class per opcode in `ADNES.Tests/CPU/<OPCODE>_Tests.cs`, using internals through `InternalsVisibleTo`. The pattern:

```csharp
var mapper = new NROM([0x29, 0x0A], null);    // program bytes
var cpu = new Core(mapper) { A = 0x7F };      // starts at $C000
cpu.Tick();                                   // one instruction; Tick(n) runs n
Assert.AreEqual(2u, cpu.Cycles);              // then registers and flags
```

`NROM` mirrors a program of up to 16KB at `$8000` and `$C000`, and `Reset()` falls back to `PC = $C000` when the reset vector is 0. NROM also allows writes to PRG ROM, which tests use to set vectors such as `$FFFE`; keep both behaviors.

Stores, transfers, SBC, PLP, SEC/SED/SEI and all undocumented opcodes have no unit tests beyond their cycle counts (`OpcodeCycles_Tests`). Every bug fix gets tests that failed before the fix. No ROMs are in the repo. The CPU matches the `nestest` trace exactly, including cycles; compare against it after changing the CPU. In unit tests, build iNES images in code with `TestRom`. To test timing or CPU/PPU interaction, step a `Machine` directly as `Machine_Tests` does.

## Conventions

- `Core` exists in the `CPU`, `PPU` and `APU` namespaces, and `Memory` in `CPU` and `PPU`. In `Machine.cs`, bare `Core` is the CPU.
- Everything is `internal` except the host-facing API: `Emulator`, its enums, the controller types and `Helpers`.
- XML doc comments explain the hardware behavior and link the relevant NESdev wiki page.
- Opcode handlers are marked `AggressiveOptimization` and small per-dot PPU helpers `AggressiveInlining`. `GetWord` (CPU) and `GetSpritePatternPixel` (PPU) still allocate a small array per call, so look there first when profiling.
- `.cs` files start with a UTF-8 BOM.

## Known defects

The running list. Check here first when a game misbehaves, add any new defect you find, and delete each entry in the commit that fixes it. Names in parentheses are the test ROMs that show the defect, from https://github.com/christopherpow/nes-test-roms.

**Games fail to run**
- 13 undocumented opcodes are not implemented and throw: `$0B $2B $4B $6B $8B $93 $9B $9C $9E $9F $AB $BB $CB`. (`instr_test-v5` 03 and 07. The other 12 unmapped opcodes halt a real CPU too.)

**Timing**
- An NMI raised by enabling it during vblank is taken right after the instruction that enabled it. Hardware runs one more instruction first. (`ppu_vbl_nmi` 04)
- The PPU only catches up after each whole CPU instruction, so reading `$2002` or writing `$2000`/`$2001` within a few cycles of vblank starting or ending sees the wrong state. Fixing this means ticking the PPU on every CPU memory access. (`ppu_vbl_nmi` 02, 03, 05, 06, 08, probably 10, and `vbl_clear_time`)

**Rendering**
- Sprite 0 hit is reported at X = 255, where hardware never does. (`sprite_hit_tests` 06)

**Host API**
- `TotalFrames` keeps counting across `Start()` calls, while the README says it counts since the emulator was started, as the cycle counters do.
- `TotalCPUCycles` and `TotalPPUCycles` throw `NullReferenceException` before the first `Start()`.
- `EmulatorSpeed.Normal` runs at about 54 fps instead of 60 (measured on macOS). `Emulator.Run` waits for a rounded-up 17 ms, and restarting the stopwatch after each wait discards the time `Task.Delay` overshot instead of making it up on the next frame. `Half` uses the same method.
