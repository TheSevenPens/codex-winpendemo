# Release measurements

2026-12-14 · Windows x64 · RTX 3060 · 225% · 59 Hz reported by Win32_VideoController · Avalonia Pointer

| Layer | Work measured | Result | Frame observations |
| --- | --- | --- | --- |
| 1 | PF1, 100 warmed round / elliptical stamps | 0.0125 / 0.0213 ms each | CPU only |
| 3 | PF3, 64 × 64 update | 0.3053 ms average, 262144 bytes | 0.059 ms last Render, no idle callbacks |
| 3 simulated | PF3, 1× and 3× | 0.2981 / 0.3255 ms | Offscreen, same machine |
| 4–6 | Replay, WM_POINTER | 2071 packets in 718 frames | 11.502 s source duration, exact pixels |
