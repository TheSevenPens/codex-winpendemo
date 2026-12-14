## Step 10 of 13 · Layers and PNG files

Added top-first layer rows, reorder grips, locks, alpha lock, visibility, opacity, rename, duplicate, clear, history, per-layer thumbnail invalidation and a context menu. PNG/JPEG imports are centered and reduced if necessary. Both flattened PNG exports write a sibling temp file before replacement.

**Verification** — 70 Release cases passed, including six sizes of a duplicate/reorder/erase history sequence and an independently decoded sketch-to-ink test. Checked a 64-level transparent red ramp on import, locked no-ops, alpha-preserving recolor, partly transparent ink, blank space, opaque white and paper. The real window passed 24/24 including equal picks and byte-identical 4000 × 3000 transparent exports across themes. Timed paths including theme switch and comparison were 574 / 150 / 150 ms at 225%. Native file dialogs and pen long-press still need hands-on coverage.

**Time and guide** — About 3 min building, 1 min checking. I used stable layer objects for history and versioned 84 × 64 thumbnails sampled after commit. Fine lines can fall between samples. The Windows page could distinguish external image decoding (GDI+ to premultiplied BGRA here) from writing our own straight RGBA PNG. A one-channel ramp catches both red/blue swaps and double premultiplication.

### Wintab: not in this run

Wintab checks unrun. Real pen pending.
