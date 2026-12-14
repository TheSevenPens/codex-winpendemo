## Step 6 of 13 · Layers and tile undo

Added a 4000 × 3000 document, three premultiplied RGBA8 layers, sparse float stroke coverage, destination-out erasing, middle layer selected, top-first visibility and selection, opacity, add/delete and undo/redo. A single 64 × 64 tile snapshot swaps with the layer on undo and redo. Layer buffers retained by structural edits are charged conservatively.

**Verification** — 51 Release tests passed, including L1–L7. Repeated four sets of the same 50 distinct Stroke Corpus strokes (TheSevenPens, CC BY 4.0), distributing them across the picture and stretching four per set into long diagonals. Three opacity changes gave 203 edits. Undo 50 and redo 50 matched every layer byte and property at the checkpoints. 512 MiB peak 52,828,120 bytes, kept 203, dropped 0. 24 MiB peak 25,151,224 bytes, kept 100, dropped 103. The separate 300 KiB dropping test passed too. The real window passed 20/20, including view marks rendered through the new stack. No new injection in this step.

**Timing and feedback** — About 2 min building and 1 min verification. The detailed test command took 9.2 s including build. PF6–8 follow in step 8. The guide says 200 edits and also asks for four sets of 50 plus property changes. I counted the three changes separately. Recommend stating that explicitly and distinguishing history payload from total managed heap.

### Wintab: not in this run

Driver-only checks unrun. Real pen pending.
