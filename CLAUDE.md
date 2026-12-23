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

Both projects target `net9.0`. If only a newer runtime is installed, the build succeeds but `dotnet test` aborts with "You must install or update .NET"; run it as `DOTNET_ROLL_FORWARD=Major dotnet test`.

There is no lint step. Format only the lines you touch: `.editorconfig` asks for CRLF while files are committed as LF, so running `dotnet format` on macOS/Linux rewrites every line in the repo.

## Releasing

`.github/workflows/dotnet.yml` has a `deploy` job that pushes to NuGet.org and GitHub Packages after every successful build, on pushes to `main` **and on pull requests targeting it**. `--skip-duplicate` makes it a no-op until `<PackageVersion>` in `ADNES/ADNES.csproj` changes, so **changing `PackageVersion` is the release action**, possibly before the PR is merged. Change it only when asked to release, in its own "Bump Version" commit.

The NuGet package page uses `ADNES/nuget.md`; `README.md` is the GitHub documentation for the public API.

## Architecture

### Emulation loop (`Emulator.cs`)

`Emulator` owns the components and the timing. Each iteration of `Run()`:

1. Runs one whole CPU instruction (`_cpu.Tick()`), or burns one idle cycle if an OAM DMA is in progress
2. Ticks the PPU 3 times per CPU cycle returned
3. Moves a pending NMI from `_ppu.NMI` to `_cpu.NMI`
4. If `_ppu.FrameReady`, invokes the host's delegate, then sleeps to hold the `EmulatorSpeed` frame rate

The CPU is instruction-stepped, not cycle-stepped, so the PPU catches up after each instruction. NMI is the only interrupt; there is no IRQ line, which mappers such as MMC3 would need.

`Start()` calls `LoadROM` again so that every run gets a new mapper. This is required: the PPU registers its handlers on the mapper with `Dictionary.Add`, so attaching a second PPU to the same mapper throws.

### The mapper is the shared bus

This is the key design idea. The CPU and the PPU hold the same `IMapper` and call the same `ReadByte`/`WriteByte(offset)`, although their address spaces overlap. It works because each side's `Memory` class resolves its own internal ranges first and forwards only the rest:

| Offset reaching the mapper | Comes from | Meaning |
|---|---|---|
| `< $2000` | PPU (`PPU/Memory.cs`) | CHR pattern tables. The CPU resolves this range to its own RAM. |
| `$2000-$2007`, `$4014` | CPU (`CPU/Memory.cs`) | PPU registers and OAM DMA. The PPU resolves `$2000+` to its own VRAM and palette. |
| `$4020+` | CPU | Cartridge PRG RAM/ROM and bank-select registers |

PPU registers are **interceptors**: the `PPU.Core` constructor registers a delegate per address, and the mapper dispatches to it. The CPU and PPU therefore never reference each other. OAM DMA follows the same route: a write to `$4014` reaches the PPU's interceptor, which calls `Emulator.DMATransfer`, which copies from CPU memory and queues 513 or 514 idle CPU cycles.

`CPU/Memory.cs` handles `$4000-$4017` itself and forwards only `$4014`. `$4016` is controller 1; everything else in the range reads as 0 and ignores writes.

The mapper also owns `NametableMirroring`, which `PPU/Memory.cs` consults on every VRAM access because MMC1 changes it at runtime.

### CPU (`CPU/Core.cs`)

The constructor builds a 256-entry `InstructionMetadata` table indexed by opcode byte, holding the addressing mode, length, base cycles and handler method. To add an opcode, add a table entry and a handler. Rules that are easy to miss:

- `Tick()` adds `Length` to `PC` *after* the handler runs. Handlers that set an absolute `PC` (JMP, JSR, RTS, RTI) use `Length = 0`; branches keep `Length = 2` and rely on that addition.
- `ResolveAddress()` has a side effect: it adds the page-crossing cycle when `PageBoundaryCheck` is true. Call it once per instruction in that case.
- `Instruction` is a reference into the shared table, not a copy. Writing to its `Cycles` or `Length` changes that opcode permanently.
- The common undocumented opcodes are implemented. The 25 unmapped ones are `null` entries and throw `NullReferenceException`.

### PPU (`PPU/Core.cs`)

A dot-based renderer: each `Tick()` advances one dot, derives scanline and cycle state flags, renders a pixel and fetches tile data. `_registerPPUADDR` and `_registerPPUSCROLL` are the `v` and `t` registers of the NESdev scrolling documentation, `_X` is fine X, and `_writeOrderToggle` is `w`.

Frame pixels are palette indices (`$00-$3F`), not colors. `Helpers/ColorHelper` converts them to 32bpp BGRA and `Helpers/BitmapHelper` to a BMP file (24bpp, despite its comments).

### Cartridge and mappers (`Cartridge/`)

`NESCartridge.LoadROM` parses the iNES header and selects the mapper: 0 NROM, 1 MMC1, 2 UxROM, 3 CNROM. Battery saves, four-screen VRAM and the header's PRG RAM size are not acted on.

To add a mapper, extend `MapperBase`, implement `IMapper`, and add it to the switch in `LoadROM`. Each mapper repeats the full address decode, including interceptor dispatch for reads `<= $3FFF` and writes `<= $3FFF || == $4014`. Without that dispatch the PPU registers stop working.

### APU (`APU/`): not connected

The channel classes only decode register bits. Nothing instantiates `APU.Core`, and no samples are generated or exposed. Connecting it requires all of:

- constructing it in `Emulator.Start()`
- forwarding `$4000-$4013` (plus `$4015` and `$4017`) from `CPU/Memory.cs`
- extending the interceptor dispatch range in every mapper
- fixing `Pulse.Write`, which subtracts `$4000` even for pulse 2 at `$4004` and so indexes out of range

### Threading and buffers

- The host's delegate runs synchronously on the emulation thread, so a slow delegate slows emulation.
- Every frame passes the same live `FrameBuffer` array. `ColorHelper` and `BitmapHelper` also return shared static buffers. Hosts must copy anything they keep.
- Exceptions in the loop, the delegate included, are swallowed by the unobserved task: frames stop while `IsRunning` stays `true`. When a ROM "hangs" or shows nothing, inspect `_emulatorTask` or drive `CPU.Core` directly to see the exception.

## Tests

One class per opcode in `ADNES.Tests/CPU/<OPCODE>_Tests.cs`, using internals through `InternalsVisibleTo`. The pattern:

```csharp
var mapper = new NROM([0x29, 0x0A], null);    // program bytes
var cpu = new Core(mapper) { A = 0x7F };      // starts at $C000
cpu.Tick();                                   // one instruction; Tick(n) runs n
Assert.AreEqual(2u, cpu.Cycles);              // then registers and flags
```

`NROM` mirrors a program of up to 16KB at `$8000` and `$C000`, and `Reset()` falls back to `PC = $C000` when the reset vector is 0. NROM also allows writes to PRG ROM, which tests use to set vectors such as `$FFFE`; keep both behaviors.

Stores, transfers, SBC, PLP, RTI, SEC/SED/SEI and all undocumented opcodes are untested. Every bug fix gets tests that failed before the fix. No ROMs are in the repo; build iNES images in code as `NESCartridge_Tests` does.

## Conventions

- `Core` exists in the `CPU`, `PPU` and `APU` namespaces, and `Memory` in `CPU` and `PPU`. In `Emulator.cs`, bare `Core` is the CPU.
- Everything is `internal` except the host-facing API: `Emulator`, its enums, the controller types and `Helpers`.
- XML doc comments explain the hardware behavior and link the relevant NESdev wiki page.
- Opcode handlers are marked `AggressiveOptimization` and small per-dot PPU helpers `AggressiveInlining`. `GetWord` (CPU) and `GetSpritePatternPixel` (PPU) still allocate a small array per call, so look there first when profiling.
- `.cs` files start with a UTF-8 BOM.

## Known defects

The running list. Check here first when a game misbehaves, add any new defect you find, and delete each entry in the commit that fixes it.

**Games fail to run**
- Bank numbers are not wrapped to the size of the ROM or CHR RAM in UxROM, CNROM and MMC1, so a bank number with extra high bits indexes past the end of the array. Hardware ignores the unused bits.
- UxROM accepts bank selects only at `$C000-$FFFF` and throws for `$8000-$BFFF`; hardware accepts both.
- MMC1 32KB PRG mode and 8KB CHR mode compute half the correct bank offset.
- Mappers throw on unmapped or disabled addresses, where hardware returns open bus and ignores writes: `$4020-$5FFF` on every mapper, `$6000-$7FFF` on NROM and CNROM, and `$6000-$7FFF` on MMC1 until the game enables PRG RAM.

**Timing**
- `Emulator.Run` sets `_cpu.Instruction.Cycles = 1` while idling for DMA. This corrupts the shared table: after the first DMA, the opcode that triggered it (normally `$8D`, STA absolute) costs 1 cycle instead of 4 for the rest of the run.
- Taken-branch and page-crossing cycles are added to `Cycles` but not to `Tick()`'s return value, so the PPU never receives them. NMI entry costs 0 cycles instead of 7.
- Scanlines are 342 dots instead of 341 because `_currentCycle` wraps to -1.

**Rendering**
- `PPU/Memory.cs` single-screen upper mirroring uses `% 400` where `% 0x400` is meant.
- Horizontal mirroring maps `$2800` to the first nametable (`> 0x800` should be `>=`).
- Palette writes are not masked to 6 bits, so `ColorHelper` throws `OverflowException` on values above `$3F`.

**CPU and lifecycle**
- BRK has `Length = 1`, so it lands one byte past its vector, and it pushes `PC` instead of `PC + 2`. `BRK_Tests` asserts the wrong landing address, so fix both together.
- `Stop()` while paused leaves the loop blocked on `_pauseEvent` forever, and `Stop()` never sets `State` to `Stopped`.
