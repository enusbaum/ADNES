using System.Runtime.InteropServices.JavaScript;

namespace ADNES.Demo
{
    /// <summary>
    ///     What .NET can't do in a browser by itself, which is in browser.js
    ///
    ///     https://learn.microsoft.com/en-us/aspnet/core/client-side/dotnet-interop
    /// </summary>
    internal static partial class Browser
    {
        private const string Module = "browser";

        /// <summary>
        ///     Loads browser.js, which has to be done before calling any of the others
        /// </summary>
        public static Task Load() => JSHost.ImportAsync(Module, "../browser.js");

        /// <summary>
        ///     Draws a frame on the television
        /// </summary>
        /// <param name="pixels">Red, green, blue and alpha for each pixel</param>
        [JSImport("drawFrame", Module)]
        public static partial void DrawFrame([JSMarshalAs<JSType.MemoryView>] Span<byte> pixels);

        /// <summary>
        ///     Plays sound, right after the sound that was passed before it
        /// </summary>
        /// <param name="samples">16-bit mono samples</param>
        /// <param name="sampleRate">Samples per second</param>
        [JSImport("playSamples", Module)]
        public static partial void PlaySamples([JSMarshalAs<JSType.MemoryView>] Span<byte> samples, int sampleRate);

        /// <summary>
        ///     Calls back for every key that's pressed or released anywhere on the page
        /// </summary>
        /// <param name="onKey">
        ///     Receives the position of the key on the keyboard and whether it's pressed. Returns TRUE if it did something, so the
        ///     browser doesn't use the key as well (to scroll, for example).
        /// </param>
        [JSImport("listenToKeys", Module)]
        public static partial void ListenToKeys(
            [JSMarshalAs<JSType.Function<JSType.String, JSType.Boolean, JSType.Boolean>>] Func<string, bool, bool> onKey);
    }
}
