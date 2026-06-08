# HUD Redesign Plan: Make Gameplay UI Closer to Dota 2

**Date**: 2026-05 (current session)
**Goal**: Refactor the in-game desktop HUD in `GameHUD.cs` so the layout, proportions, information density, and visual rhythm during gameplay feel much closer to Dota 2 (7.3x+ era bottom bar).

## Current State Analysis

- **File**: `scripts/ui/GameHUD.cs` (~1930 LOC, fully procedural UI, no .tscn or Theme resource).
- Existing claim in code: "Desktop-first MOBA HUD inspired by Dota 2".
- **Main problems preventing "Dota feel"**:
  1. **Excessive height**: Bottom panel is hardcoded `360px` tall. Real Dota bottom bar is ~120-145px.
  2. **Wrong information hierarchy & layout**:
     - Huge "Center Wing" with full hero name + long title + big LEVEL text + STR/AGI/INT chips + KDA + full vitals text + XP bar.
     - This pushes abilities and everything down and eats vertical space.
  3. **Portrait is too big and "featured"** (176x176 framed + full stats panel next to it). Dota portrait is compact (~74-90px square) with only thin HP + MP bars directly under it.
  4. **Minimap wing + inventory wing** are decent in spirit but spacing/padding makes the whole bar feel like a "panel" rather than the iconic Dota strip.
  5. Ability frames are good (radial + hotkeys + learn +) but names under them + tall container add bulk.
  6. Top bar is functional but thicker than Dota's minimal top strip.
  7. Status effects row floats above the bar (creative) but not in the classic Dota location (small row right above portrait/abilities).

**Strengths to preserve**:
- RadialCooldownOverlay (already very Dota-like).
- Hotkey badges on abilities + items.
- 6-slot inventory + special TP/Neutral/Backpack styling.
- Live 3D portrait (unique selling point, keep but shrink).
- Shop button + B key.
- Minimap interaction (LMB/RMB/ping).

## Design Targets (Dota 2 Reference)

**Bottom HUD target height**: 148-158 px total (including outer margins).

**Canonical left-to-right order** (matching Dota):
1. **Minimap** (bottom-left, ~190-210px square framed area).
2. **Hero Portrait block** (compact, ~92-100px wide):
   - Square framed portrait (live or texture) ~82x82.
   - Gold level circle badge bottom-right.
   - Thin green HP bar directly underneath (full width).
   - Thin blue MP bar underneath HP.
   - Small gold amount + icon below or to side.
3. **Abilities** (center, expands):
   - 6 slots in a row (Q W E R D F), ~62-68px each.
   - Ult (R = index 3) gets distinct gold border/accent.
   - Hotkey: small dark square/pill top-left with white letter.
   - Small "+" top-right (only visible when points available).
   - "1/4" level bottom-right.
   - Big centered cooldown number + radial darken (already good).
   - No long ability names under icons (Dota shows only on tooltip/hover).
4. **Inventory** (far right, ~230-255px):
   - 2×3 grid main items (slots 1-6), ~48-52px slots.
   - Thin backpack row (B1-B3) or integrated.
   - TP + Neutral as visually distinct slots (keep current special colors).
   - Small "Shop" icon/button optional.

**Top bar**: Reduce to ~30-34px, keep time in center, Radiant/Dire score, DAY/NIGHT. Add subtle "TAB: Scoreboard" hint (even if not implemented yet).

**Buffs/Debuffs**: Compact icon strip (22-28px icons) placed in the narrow gap between portrait and abilities (or floating just above the ability row, left-aligned to portrait).

**Removed from persistent view** (to reduce clutter):
- Hero full name + long title (can appear in a details popup).
- STR / AGI / INT chips (move to details).
- K/D/A numbers (move to details or keep tiny near gold).
- Verbose "VITALS" header and big text HP/MP labels (bars + small numbers are enough; Dota shows "1425/1850" only on hover or specific modes).

**Details on demand**:
- Left-click portrait → open a small temporary "Hero Status" popup (or reuse/expand the existing `ObserveEntity` behavior).
- This popup can show full stats, KDA, attributes, etc. (Dota does similar via right-click hero or Alt).

**Color & style direction**:
- Darker base: `#0B0C0F` / `#121318` backgrounds (less brown, more cold dark).
- Gold accent for ultimate and important frames: `#C9A24A` / `#E8C36B`.
- Keep the existing bevel/gold border language but reduce corner radii (Dota uses tighter 4-8px).
- Ability frames: slightly colored per school but very dark (current already decent).
- Hotkey badges: near-black with subtle gold edge.

**Mobile**: Leave the existing compact mobile layout mostly untouched for this iteration (or only apply minor padding tweaks). User request focuses on "gameplay" feel, assumed desktop/M&K.

## Implementation Strategy

### Phase 1: Layout Restructure (main work in GameHUD.cs)

1. **Introduce constants** at top of class for new dimensions:
   - `const int BottomHudHeight = 155;`
   - `const int MinimapSize = 192;`
   - `const int PortraitSize = 82;`
   - `const int AbilityTile = 64;`
   - etc.

2. **Rewrite `BuildDesktopBottomPanel`**:
   - Reduce `OffsetTop = -BottomHudHeight`.
   - Use a single outer dark panel + inner HBox with 4 children:
     - `BuildMinimapWingCompact(...)`
     - `BuildCompactPortraitWing(...)`
     - `BuildAbilitiesWing(...)` (new name, no more "CenterWing + HeroStatsPanel")
     - `BuildInventoryWingCompact(...)`

3. **New/rewritten portrait block** (`BuildCompactPortrait`):
   - Portrait frame (PanelContainer + Margin + Control clip).
   - Embed existing live viewport logic but target smaller effective size (can reuse most of `BuildLivePortraitViewport` and `EnsureLivePortrait`).
   - Level badge repositioned (smaller).
   - Two ProgressBars directly under (HP green thick, MP blue thinner).
   - Small gold label row + tiny KDA if space allows.
   - Connect portrait area to a new signal or handler for "details requested".

4. **Remove or deprecate**:
   - `BuildHeroStatsPanel` (the verbose one) — delete or keep as `BuildHeroDetailsPopup` for later.
   - Large name/title labels from main bar.
   - The "VITALS" section and stat chips from the persistent bottom bar.
   - The overlay status row that currently floats above (repurpose space).

5. **Rewrite `BuildAbilityStrip`** (or new `BuildDotaAbilityRow`):
   - Tighter tile size.
   - Move name labels to tooltip only (or remove `_abilityNameLabels` usage under icons).
   - Improve hotkey badge visuals: small `Panel` + `Label` with dark StyleBox in TopLeft.
   - Ensure D and F slots remain visible but disabled/placeholder for now.
   - Keep all existing `RadialCooldownOverlay` + numeric overlay + learn buttons.

6. **Compact inventory**:
   - Reduce slot sizes (88px → ~50px main, backpack even smaller).
   - Possibly switch backpack to a single thin row of 3.
   - Keep all tier coloring logic.

7. **Status effects strip**:
   - New small HBox placed in the narrow vertical space above abilities or to the right of portrait.
   - Use smaller 24px icons (reuse `CreateOverlayStatusIcon` logic).

8. **Top bar polish**:
   - Reduce height from 42 → 30-32.
   - Slightly tighter fonts/separation.
   - Optional: add a right-side label "TAB — Scoreboard" (gray, small).

### Phase 2: Polish & Behavior

- Add portrait click handler → emit new signal `HeroPortraitPressed` or directly open a lightweight popup panel (VBox with attributes, KDA, etc.). Implement a simple `BuildHeroDetailsPopup` that reuses existing label/stat code.
- Update `_Process` and update methods if any label references change (many labels will be removed or moved).
- Tweak `MakePanelStyle` calls for new radii/borders.
- Ensure minimap host size updates correctly (currently 214x214 inside 226 frame).
- Verify edge-pan blocking in GameCamera still works (minimap rect changes slightly).
- Add subtle hover states on ability/item frames (lighten border or glow) — Dota has nice hover feedback.
- Keep all existing signals (`ShopRequested`, `ItemSlotRequested`).

### Phase 3: Optional Nice-to-haves (if time)

- Small courier icon placeholder (non-functional) next to backpack.
- Mana cost text on abilities when not on cooldown (small blue number bottom-left, common in Dota).
- Death / gray-out state on portrait when hero is dead.
- Better "unlearned" visual on abilities (stronger darken + lock icon).

## Files to Modify

| File | Change Type | Notes |
|------|-------------|-------|
| `scripts/ui/GameHUD.cs` | Major refactor | ~60-70% of the bottom panel build methods will be rewritten or heavily edited. Keep all data update logic (`Update*`, cooldowns, inventory view). |
| `scripts/core/GameScene.cs` | Minor | Wire new portrait signal if we add one. No breaking changes expected. |
| `scripts/camera/GameCamera.cs` | Review only | Confirm minimap rect blocking still functions after size change. |
| `docs/hud-dota2-redesign-plan.md` | New | This document. |
| (future) | `AbilityButton.cs` / `ItemSlotUI.cs` | Out of scope for this pass — would be nice later extraction. |

## Risks & Mitigations

- **Live 3D portrait in 82px frame**: May look too small or expensive. Mitigation: keep the SubViewport at 256x256 or 384x384 instead of 512, or add a simple boolean `UseStaticPortraitInHud` (default true for now, fall back to texture if present).
- **Breaking existing player muscle memory**: The current tall layout has been seen in dev. Mitigation: make the change, test locally, note in commit that "HUD layout updated for Dota authenticity".
- **Mobile regression**: Do not touch `BuildMobileBottomPanel` / `BuildMobileControls` except for tiny shared style constants if needed.
- **Code size**: GameHUD will stay large. We accept it for this iteration.
- **No new art**: All icons remain procedural via `HudIconFactory`. Real Dota art would be the next 10x leap.

## Testing & Verification Steps

1. Build & run on desktop (1920x1080 or 2560x1440).
2. Spawn hero → observe bottom bar during pre-game and gameplay.
3. Verify:
   - All 4 (or more) abilities show with hotkeys, levels, learn buttons, cooldowns (use a hero with active abilities).
   - Inventory slots update on purchase/use, hotkeys work (1-6, T, N).
   - Portrait live model spins/animates correctly at new size.
   - HP/MP bars track correctly, gold updates.
   - Minimap clicks still issue move commands.
   - Shop opens with B and button.
   - Clicking portrait opens details (if implemented).
   - Status effects appear compactly.
   - No overlap or clipping at common resolutions.
4. Quick check that mobile path still compiles/runs (even if layout is old).
5. (Stretch) Alt-tab / window resize test.

## Out of Scope for This Task (Future Work)

- Full talent tree UI (Dota levels 10/15/20/25).
- Drag & drop inventory + sell.
- Scoreboard (Tab).
- Rich ability tooltips with scaling numbers.
- Item recipes / shop categories.
- Neutral item slot dedicated row (current "NEUTRAL" slot is close).
- Voice line / ping wheel integration.
- Proper `.tres` Theme + exported UI scenes (big architecture win later).

## Success Criteria

After changes, a new viewer (or the requester) should say:
> "This finally feels like I'm looking at a Dota-style game when I play."

Not "a generic Godot MOBA demo with a big panel at the bottom".

---

**Next action after approval**: Implement the layout rewrite in `GameHUD.cs` following the constants + new wing methods above. Keep a clean git commit or branch.