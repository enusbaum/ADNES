using System.Runtime.InteropServices;
using ADNES.Controller.Enums;
using ADNES.Enums;
using ADNES.Helpers;
using Microsoft.AspNetCore.Components.Forms;

namespace ADNES.Demo
{
    /// <summary>
    ///     The page, which connects an Emulator to the television, console and controller
    /// </summary>
    public partial class App
    {
        /// <summary>
        ///     The largest NES games are 1MB
        /// </summary>
        private const int MaxROMSize = 4 * 1024 * 1024;

        /// <summary>
        ///     Keys of player 1 by their position, so these are in the same place on every keyboard layout
        /// </summary>
        private static readonly Dictionary<string, Buttons> Player1Keys = new()
        {
            ["ArrowUp"] = Buttons.Up,
            ["ArrowDown"] = Buttons.Down,
            ["ArrowLeft"] = Buttons.Left,
            ["ArrowRight"] = Buttons.Right,
            ["KeyZ"] = Buttons.B, ["Comma"] = Buttons.B,
            ["KeyX"] = Buttons.A, ["Period"] = Buttons.A,
            ["ShiftLeft"] = Buttons.Select, ["ShiftRight"] = Buttons.Select,
            ["Enter"] = Buttons.Start
        };

        /// <summary>
        ///     Keys of player 2, who sits on the left side of the keyboard
        /// </summary>
        private static readonly Dictionary<string, Buttons> Player2Keys = new()
        {
            ["KeyW"] = Buttons.Up,
            ["KeyS"] = Buttons.Down,
            ["KeyA"] = Buttons.Left,
            ["KeyD"] = Buttons.Right,
            ["KeyF"] = Buttons.B,
            ["KeyG"] = Buttons.A,
            ["KeyQ"] = Buttons.Select,
            ["KeyE"] = Buttons.Start
        };

        /// <summary>
        ///     Where the buttons are on the picture of the controller
        /// </summary>
        private static readonly (Buttons Button, string Area)[] ControllerAreas =
        [
            (Buttons.Up, "--left: 92; --top: 80; --right: 154; --bottom: 125"),
            (Buttons.Down, "--left: 92; --top: 180; --right: 154; --bottom: 226"),
            (Buttons.Left, "--left: 49; --top: 121; --right: 96; --bottom: 184"),
            (Buttons.Right, "--left: 150; --top: 121; --right: 196; --bottom: 184"),
            (Buttons.Select, "--left: 250; --top: 168; --right: 321; --bottom: 210"),
            (Buttons.Start, "--left: 340; --top: 168; --right: 411; --bottom: 210"),
            (Buttons.B, "--left: 467; --top: 149; --right: 549; --bottom: 230"),
            (Buttons.A, "--left: 561; --top: 149; --right: 643; --bottom: 230")
        ];

        /// <summary>
        ///     The colors of the NES with and without emphasis, in the format that a canvas uses
        /// </summary>
        private static readonly uint[] Palette =
            [.. ColorHelper.ColorPalette.Select(color => 0xFF000000 | (uint)color.B << 16 | (uint)color.G << 8 | color.R)];

        private readonly uint[] _pixels = new uint[Emulator.Width * Emulator.Height];

        /// <summary>
        ///     Emulator with the ROM that was chosen, or null if there hasn't been one yet
        /// </summary>
        private Emulator? _emulator;

        private string _romName = "";
        private string _status = "";

        /// <summary>
        ///     Something that went wrong, which is shown instead of the status until the console is turned on or reset
        /// </summary>
        private string? _problem;

        /// <summary>
        ///     Buttons to light up on the picture of the controller, which is the one of player 1
        /// </summary>
        private Buttons _pressedButtons;

        private bool IsOn => _emulator is { IsRunning: true };
        private bool IsPaused => _emulator is { State: EmulatorState.Paused };

        protected override void OnInitialized()
        {
#if DEBUG
            _problem = "This isn't compiled ahead of time, so games will be too slow to play. See the README for how to do that.";
#endif
            Browser.ListenToKeys(OnKey);
            _ = ReportSpeed();
        }

        /// <summary>
        ///     Turns on the console with the ROM that was chosen
        /// </summary>
        private async Task InsertCartridge(InputFileChangeEventArgs e)
        {
            try
            {
                using var rom = new MemoryStream();
                await e.File.OpenReadStream(MaxROMSize).CopyToAsync(rom);

                //This throws if ADNES doesn't support the ROM, in which case the previous game continues
                var emulator = new Emulator(rom.ToArray(), DrawFrame, EmulatorSpeed.Normal, PlaySamples);

                _emulator?.Stop();
                _emulator = emulator;
                _romName = Path.GetFileNameWithoutExtension(e.File.Name);
                Start();
            }
            catch (Exception exception)
            {
                _problem = $"{e.File.Name} can't be played. {exception.Message}.";
            }
        }

        private void Start()
        {
            _emulator!.Start();
            _problem = null;
            _status = _romName;
        }

        private void TogglePower()
        {
            if (!IsOn)
            {
                Start();
                return;
            }

            _emulator!.Stop();
            _status = "";
        }

        /// <summary>
        ///     Starting a running Emulator restarts it
        /// </summary>
        private void Reset() => Start();

        private void TogglePause()
        {
            if (IsPaused)
                _emulator!.Unpause();
            else
                _emulator!.Pause();
        }

        /// <summary>
        ///     Receives every frame from the Emulator
        /// </summary>
        private void DrawFrame(ushort[] frame)
        {
            for (var i = 0; i < _pixels.Length; i++)
                _pixels[i] = Palette[frame[i]];

            Browser.DrawFrame(MemoryMarshal.AsBytes(_pixels.AsSpan()));
        }

        /// <summary>
        ///     Receives the sound of every frame from the Emulator
        /// </summary>
        private static void PlaySamples(short[] samples) =>
            Browser.PlaySamples(MemoryMarshal.AsBytes(samples.AsSpan()), Emulator.AudioSampleRate);

        private bool OnKey(string key, bool isPressed)
        {
            if (!IsOn) return false;

            if (Player1Keys.TryGetValue(key, out var button))
            {
                if (isPressed)
                    Press(button);
                else
                    Release(button);

                //Shows the button on the controller, since this wasn't called by the page itself
                StateHasChanged();
                return true;
            }

            if (Player2Keys.TryGetValue(key, out button))
            {
                if (isPressed)
                    _emulator!.Controller2.ButtonPress(button);
                else
                    _emulator!.Controller2.ButtonRelease(button);

                return true;
            }

            return false;
        }

        private void Press(Buttons button)
        {
            _pressedButtons |= button;
            _emulator?.Controller1.ButtonPress(button);
        }

        private void Release(Buttons button)
        {
            _pressedButtons &= ~button;
            _emulator?.Controller1.ButtonRelease(button);
        }

        /// <summary>
        ///     Shows how many frames were drawn in the last second
        /// </summary>
        private async Task ReportSpeed()
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
            var previousFrames = 0L;

            while (await timer.WaitForNextTickAsync())
            {
                var frames = _emulator?.TotalFrames ?? 0;
                var framesPerSecond = frames - previousFrames;
                previousFrames = frames;

                //It's negative right after starting over
                if (!IsOn || IsPaused || framesPerSecond < 0) continue;

                _status = framesPerSecond > 0
                    ? $"{_romName}, {framesPerSecond} frames per second"
                    : $"{_romName} has stopped because of an error. Reset to start over.";
                StateHasChanged();
            }
        }
    }
}
