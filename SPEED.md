# Release measurements

2026-12-14 · Windows x64 · RTX 3060 · 225% · 59 Hz reported by Win32_VideoController · Avalonia Pointer

| Layer | Work measured | Result | Frame observations |
| --- | --- | --- | --- |
| 1 | PF1, 100 warmed round / elliptical stamps | 0.0125 / 0.0213 ms each | CPU only |
| 3 | PF3, 64 × 64 update | 0.3053 ms average, 262144 bytes | 0.059 ms last Render, no idle callbacks |
| 3 simulated | PF3, 1× and 3× | 0.2981 / 0.3255 ms | Offscreen, same machine |
| 4–6 | Replay, WM_POINTER | 2071 packets in 718 frames | 11.502 s source duration, exact pixels |
| 2 | PF2 commit | 0.279 ms | 2048 × 1536, no invalidation |
| Hover | PF4 | median 0.036 / p95 0.064 ms | 0 drops |
| Width | PF5 | 0.552 / 2.033 ms | up 0.518, 0 drops |
| Opacity | PF5 | 0.605 / 1.386 ms | up 4.700, 0 drops |
| Tilt direction | PF5 | 0.654 / 1.832 ms | up 0.744, 0 drops |
| Tilt amount | PF5 | 0.659 / 1.181 ms | up 0.687, 0 drops |
| Rotation | PF5 | 0.775 / 2.606 ms | up 0.673, 0 drops |
| Hardware 11.5 s | WA3 timing | 0.489 / 0.911 / 1.948 ms median / p95 / p99 | max 4.066, up 0.632, 0 drops |

Stage 1 times start at packet processing and end after presentation requests. No queue wait or photon latency included. Earlier runs saw intermittent 33 ms callback gaps.
| 2A view | 6 scale cases | 14 interaction tests in 118 ms | V9 and sampling screen checks passed |
| 2A document | 200 strokes plus 3 changes | peak 52,828,120 / 25,151,224 bytes | 512 / 24 MiB budgets |
| 2A pressure | Q1–6 and T5 | interaction suite 173 ms | 32, 200 and 300 px tapers |
