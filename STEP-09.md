## Step 9 of 13 · Brushes, tools and color

Started 2B from stage-2a-done. Extended the shared document and painter for hardness, tilt-shaped Pencil with document-space grain, soft Airbrush with separate flow and optional held spray, and erasing with the chosen brush. Added the eyedropper and Alt picking, icon controls, command registry, promoted-control model, fixed HSV triangle and hue ring, RGB, hex, foreground/background and eight persistent favorites.

**Checks** — 63 Release cases, 21/21 Stage 2B window checks. T1 simulated 16 ms clock steps, T2 and V8 measured pencil aspect through rotation. K1–9 model coverage includes 5,832 round trips, hue retention, hex, ring orientation, triangle corners, damaged storage, swapping, exact composite picking without history and OKLab lightness. A clashing shortcut pair is rejected. Not yet verified by dragging every control with a pen. UI promotion editing follows in step 11.

**Time and guide feedback** — About 2.5 minutes building and 45 s verifying. Detailed tests took 6.3 s. The guide's four-corner description of hue direction and triangle barycentric weights made the picker testable. I stored favorites independently of the foreground and used separate settings per brush. The Windows 500 ms lost-release rule conflicts with spray held still, so intentional stationary spraying is exempt while the window remains active. Deactivation still cancels.

### Wintab: not in this run

All Wintab-only checks unrun. Real pen pending.
