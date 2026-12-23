// What .NET can't do in a browser by itself. Browser.cs describes these functions.

export function drawFrame(pixels) {
    const canvas = document.getElementById("screen");
    const image = new ImageData(new Uint8ClampedArray(pixels.slice().buffer), canvas.width);
    canvas.getContext("2d").putImageData(image, 0, 0);
}

// Seconds between making sound and hearing it. Without a delay there'd be a gap whenever a frame is late.
const delay = 0.06;
const longestDelay = 0.2;

let audio;
let nextStart = 0;

export function playSamples(bytes, sampleRate) {
    audio ??= new AudioContext({ sampleRate });
    if (audio.state !== "running") return;

    // Start over if we've run out of sound, and skip some if there's so much that it's falling behind the picture
    if (nextStart < audio.currentTime) nextStart = audio.currentTime + delay;
    if (nextStart > audio.currentTime + longestDelay) return;

    const samples = new Int16Array(bytes.slice().buffer);
    const buffer = audio.createBuffer(1, samples.length, sampleRate);
    buffer.getChannelData(0).set(Float32Array.from(samples, sample => sample / 32768));

    const source = audio.createBufferSource();
    source.buffer = buffer;
    source.connect(audio.destination);
    source.start(nextStart);
    nextStart += buffer.duration;
}

// Browsers only allow sound once someone has used the page
for (const type of ["pointerdown", "keydown"])
    document.addEventListener(type, () => audio?.resume());

export function listenToKeys(onKey) {
    const pressedKeys = new Set();

    document.addEventListener("keydown", event => {
        // Leave shortcuts such as Ctrl+R to the browser
        if (event.ctrlKey || event.metaKey || event.altKey) return;

        // A key that's held down repeats, which a game doesn't need to know
        const isHandled = pressedKeys.has(event.code) || onKey(event.code, true);
        if (!isHandled) return;

        pressedKeys.add(event.code);
        event.preventDefault();
    });

    document.addEventListener("keyup", event => {
        if (pressedKeys.delete(event.code)) onKey(event.code, false);
    });

    // We aren't told about keys that are released while another window is active
    window.addEventListener("blur", () => {
        for (const code of pressedKeys) onKey(code, false);
        pressedKeys.clear();
    });
}

// A file that's dropped just outside of the television would replace the page
for (const type of ["dragover", "drop"])
    document.addEventListener(type, event => {
        if (!event.target.matches("input")) event.preventDefault();
    });
