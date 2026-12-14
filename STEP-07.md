## Step 7 of 13 · Pressure and brush keys

Added separate Round and Eraser settings with slider and number controls. Raw pressure EMA, dead zone/cap/bend, independent position smoothing, straight catch-up to last contact, minimum width, start taper and end-only tile redraw with inserted dabs. B returns to Round. E uses 250 ms or drawing as the hold threshold. Brackets multiply/divide by 1.12 with a one-pixel minimum increment.

**Checks** — 18 interaction cases in 173 ms, 21/21 real-window checks. Q1–6, T5 include 0/16/32 measured pixel widths at 5/45/80% pressure, no gaps at 32/200/300 px, selective versus full redraw with a crossing, jitter reduction and independent settings. Tested key handlers in the real window with constructed key events. No new injection. About 1.5 min building and 45 s verifying. Full speed results in step 8.

**Guide feedback** — The 2A check asking for ten increases from 300 contradicts the 300 px maximum. From 3, the 1 px minimum also prevents equal proportional growth. I kept the bounds and minimum increment and tested the cap. At diameter 300 with taper length 150, neighbouring large dabs reach back into the tip. I tested thinner ends relative to the body, not a fixed width at the endpoint.

### Wintab: not in this run

No driver checks. Real pen pending.
