## Step 2 of 13 · Surface and display

Implemented premultiplied RGBA float surfaces for the tester, rectangle coverage, round-ended lines and round/elliptical stamps, 256 px BGRA tiles, dirty uploads and an idle-aware frame loop. The 8-bit document stack belongs to 2A.

**Checks** — 21 xUnit cases passed, including S1–S4, C1 and sizing/coordinate arithmetic at all six scales. 19/19 real-window checks passed on all three launches. WS1–WS5 at 225% gave PerMonitorV2, client inside the work area, 1440 × 1404 device pixels, origin (0,126), probe separation (360,351) exactly. V9 had zero differences across a 300 × 200 red/blue checker and its border. No scale settings changed. Other-monitor transitions and physical pen landing remain unverified.

**Release, RTX 3060, 59 Hz reported, Avalonia Pointer** — First launch PF1 averaged 0.0125 ms round / 0.0213 ms ellipse. PF3 averaged 0.3053 ms for a 64 × 64 change, 0.2981 / 0.3255 ms on simulated 1× / 3× tile grids. One tile (262,144 bytes) copied, zero on unchanged upload, zero idle callbacks in 1.02 s. These are CPU copy costs. GPU transfer size and live stroke timing remain unmeasured. About 2 min building and 1.5 min testing and correcting.

**Guide feedback** — The suggested 96 × RenderScaling DPI with natural bitmap size failed on Avalonia 12.1.2. WS3/4 and layout 1:1 passed, yet neither marker was found and V9 showed 30,749 mismatches. Using 96 DPI and explicit destination sizes of tile pixels divided by RenderScaling fixed both, as Scribble.Avalonia's comment suggests. Please show this exact DrawImage path and retain the screen checks. The Stage 1 checks are in reference/src/selftest.js, not test.mjs.

### Wintab: not in this run

No Wintab session or mapping test. Real pen pending.
