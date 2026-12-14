## Step 3 of 13 · Pressure brushes and contact

Built the five brushes, ellipse outline, red eraser, fixed-width mouse path, touch exclusion and cancellable stroke preview. Live pen packets come through one window-wide IPenSession. Added timed --replay, PNGs, and opt-in --inject with per-packet foreground, window-under-point and position checks.

**Recorded** — 13/13 checks passed. All five recordings matched direct core pixels. The Stroke Corpus loop (TheSevenPens, CC BY 4.0) took 121 frames. The 11.502 s hardware CSV took 718 frames for 2,070 points plus a terminal lift. WI1/WI2 maximum position error 2.29e-13 px, mean turn delta at most 6.16e-15 radians. v1 loop treated as one run, with a terminal lift. Arrival time preferred when available.

**Window and constructed packets** — 23 xUnit cases, 26/26 self-tests on each launch. WI3 move (37,23), WI4 dock crossing and dock start, WI6 gesture queries at both positions passed. Checked cancellation, reset, barrel-held contact, zero-pressure lift, mid-stroke Clear and red eraser.

**Injected** — 28/28 including I1 and I2. On an arbitrary integer path all 110 arrived but HIMETRIC conversion displaced positions by hundredths of a pixel and the release kept the last contact position. That run failed I1. A separate hover sweep located representable X and Y axes. A new 110-packet zigzag on those integer targets, lifting in place, passed with maximum error 0.00935 px, and exactly matched direct rendering. This does not establish 0.01 px accuracy for arbitrary integer targets. No live coordinates rounded or corrected. Real pen pending.

**Speed and feedback** — Release 225%, 59 Hz, RTX 3060. PF1 round 0.0139 ms, ellipse 0.0226 ms. PF3 0.3059 ms. About 4 minutes building, 2 verifying. RequestAnimationFrame repeatedly ran before a new packet was due (297,171 callbacks in an early hardware replay). Waiting until the next packet is due before requesting a frame reduced this to 718. The guide should distinguish injection quantisation from app conversion error and specify the lift position. The foreground guard should also check WindowFromPoint and that the canvas has not moved.

### Wintab: not in this run

WI5 switching APIs, activation recovery, mapping, three buttons, full driver pressure and proximity not run. Reset logic tested separately.
