# Teamwork Roadmap: Dead Space Benchmark Iteration (`N-TAP-E` / `hide-n-seek`)

> **Resume Rule (Quota-Safe Checkpoint Protocol)**
> When starting or resuming via `/teamwork` (or `/goal`), read this file first, find the first unchecked (`[ ]`) item, and resume from there. After completing each sub-milestone and passing Red-Team verification, update this checklist and commit a clean checkpoint before moving to the next sub-milestone.

---

## 1. Core Worldview & Non-Negotiable Constraints

- **Project**: Unity `6000.3.10f1` (Built-in RP, Linear + Deferred + ACES, macOS standalone `Builds/macOS/Hide-n-Seek.app`).
- **4-Chapter Visual Progression**:
  - Ch1 (`1965` Archival Tape): **Must retain strong 1965 monochrome luminance-weighted silver-halide CRT grain & scanlines** (shadows stay clean, never flatten to modern clean look).
  - Ch2 (`1978` Cold War) -> Ch3 (`2019` Modern Containment, crisp) -> Ch4 (Infernal Abyss / high-contrast breakdown).
- **12-Floor Vertical Descent**: F1–3 Cold War industrial bureaucracy -> F4–8 Archive/Tape Vault & Cold Morgue/Specimen Bay -> F9–12 Wet decay & occult/infernal mutation.
- **Constant Anchor**: `SubterraneanChapel` exists across all 12 floors and deteriorates across 3 stages (F1–3 intact -> F4–8 damp/tilted -> F9–12 rubble/abyssal).
- **Core Mechanics Preserved**: Never break `B-029` room transformation/shifting mechanics; keep `GrayboxGame.RevealMapInPreview == false`; keep scene load time `<= 1.2s` (or add diegetic 1965 tape-swap transition).
- **Always-On Guardrails**: Follow `.agents/skills/environment-craft-guardrails/SKILL.md` and `AGENTS.md`. Log any AI image/3D generation costs in `docs/handoffs/2026-12-15-asset-generation-cost-log.md`.

### Canonical Reference Specs
- Traversal & 12-Floor 3-Faction Ecology: `docs/handoffs/2026-12-16-traversal-and-12floor-faction-ecology-spec.md`
- 12-Floor Environment, Architecture, PBR & Lighting: `docs/handoffs/2026-12-16-environment-12floor-architecture-spec.md`
- Audio & Foley Proposal: `docs/handoffs/2026-12-15-audio-resources-and-sfx-proposal.md`
- Final-Phase Character Head-Body Split: `docs/handoffs/2026-12-14-character-head-body-split-roadmap.md`

---

## 2. Six-Role Teamwork Roster

| Role | Workspace Mode | Ownership |
| :--- | :--- | :--- |
| **Coordinator / Game Director** | `inherit` | Milestone breakdown, worldview & `B-029` integrity, branch integration, load-time budget (`<= 1.2s`), updating this file |
| **Environment & Lighting Artist** | `share` | De-Hex 90° themed halls, 12-floor descent, 3-stage Chapel mutation, practical local lights, 5-tier PBR roughness |
| **Traversal & Feel Engineer** | `share` | Ladder climb, vent crawl (FOV/height/sway), first-person camera weight, unified prop collider & grounding rules |
| **Ecology & Tension AI Engineer** | `share` | `EntityEcologyProfile`, `FactionTargetResolver`, wiring 5 existing 4K characters, 3-way infighting, `<= 6` entities/floor & 4 Hz distant AI |
| **Audio & Diegetic UX Designer** | `share` | Real mixed `.ogg` Foley/ambience replacement, spatial reverb/distant horror cues, zero-clutter diegetic 1965 CRT UX |
| **Red-Team Critic (Dead Space Benchmark QA)** | `inherit` | **Read-only / verification only.** Runs PlayMode tests + `VisualAuditCaptureTests` GPU screenshots (`read_file` inspection) and grades all 6 axes below. Rejects any milestone that fails a gate. |

---

## 3. Dead Space 6-Axis Red-Team Exit Gates

Every milestone must pass **all 6 gates** before merging & advancing:
1. **Lighting & Silhouette**: Strong practical-light contrast, readable silhouettes, zero blown-out floor triangles, zero floating lamps/props.
2. **Material & Grounding**: 5-tier PBR roughness separation intact, zero floor Z-fighting (`L0–L5` respected), zero walkable-through solid props or pillar-table clipping.
3. **Physical Weight & Traversal**: Responsive mount/dismount, grounded footsteps/camera weight, zero stuck states in ladders/vents/doors.
4. **Acoustic Dread**: Gapless looping ambience + spatial cues; no harsh procedural placeholders on touched systems.
5. **Diegetic CRT UX**: Clean, restrained HUD; authentic era-matched CRT feel; zero text clipping or cheap floating overlays.
6. **Build & Performance**: Zero compile/runtime errors, `VisualAuditCaptureTests` + `TerminalHudLayoutPlayTests` + `LivePlaytestQaTests` green, load time `<= 1.2s`, macOS standalone `Builds/macOS/Hide-n-Seek.app` builds cleanly.

---

## 4. Phased Execution Checklist (`M0` -> `M5`)

### M0: Clean Baseline & Ambient Audio Lock
- [x] Mix & import seamless Vorbis `.ogg` ambient loops (`amb_chapel_organ.ogg`, `amb_facility_bed.ogg`) replacing legacy `.wav` files
- [x] Verify clean Unity import & macOS standalone build
- [x] Commit & push M0 baseline + this teamwork roadmap

### M1: Physical Weight, Traversal & Prop Collision Discipline
- [x] Wire existing animations (`LadderClimb`, `LadderClimbTop`, `ClimbUp`, `LowCrawl`, `CrawlFast`, `CrawlBack`) into `PlayerLadder.cs` & `PlayerVentCrawl.cs`
- [x] Implement smooth mount/dismount, constrained look-around, vent FOV/height/bob transitions, and contextual `GrayboxHUD` prompts
- [x] Audit & unify prop grounding + `BoxCollider` / step-up rules so players never walk through solid tables or clip pillars through props
- [x] Red-Team GPU screenshot & PlayMode verification + checkpoint commit (EditMode 49/49, PlayMode 12/12, 6/6 Gates APPROVED)

### M2: 12-Floor 3-Faction Ecology & Character Integration
- [x] Implement `EntityEcologyProfile.cs` and `FactionTargetResolver.cs` (`FacilityOni`, `DivineDegraded`, `DegradedPatient`)
- [x] Wire existing 5 4K characters (`MaleSurvivorBase_v1`, `TallNun_v1`, `DarkPriest_v1`, `HeavyMalePatient_v1`, `HeavyFemalePatient_v1`) into runtime with `<= 6` active/floor cap & 4 Hz distant AI
- [x] Implement floor-scaled behaviors: F1–3 flee/audio-warn -> F4–5 traces -> F6–8 passive territorial/sound retaliation -> F9–12 active 3-way infighting (`DivineDegraded` vs `FacilityOni`)
- [x] Prepare P0 `FacilityOni` reference sheets (`LeadSuitDriller_v1`, `ContainmentStalker_v1`) for user Colab `Hunyuan3D-2mv` batch
- [x] Red-Team verification + checkpoint commit (EditMode 25/25, PlayMode 17/17, 6/6 Gates APPROVED)

### M3: 12-Floor Architectural Descent & 3-Stage Chapel Mutation
- [x] Implement `FloorDescentPlanner` across F1–3 / F4–8 / F9–12 aesthetic & lighting tiers
- [x] Implement 3-stage `SubterraneanChapel` mutation (intact -> damp/tilted pews -> rubble collapse & abyssal contrast)
- [x] Increase themed-hall storytelling prop density (keeping Chapel & QuarantineWard isolated from random clutter) + micro-aliveness (flickering fault lamps, steam/pipe drips, distant triggered audio cues)
- [x] Red-Team GPU screenshot audit across representative floor tiers + checkpoint commit (EditMode 31/31, PlayMode 15/15, 4/4 fresh GPU shots, 6/6 Gates APPROVED)

### M4: Dead Space Acoustic Dread, CRT Era Polish & Load-Time Guard
- [x] Replace remaining procedural SFX with mixed real Foley `.ogg` (`amb_atrium_fan`, `amb_lavatory_drips`, `amb_observatory_tape`, `amb_substation_hum` -> seamless 48kHz stereo Vorbis `.ogg`, depth-scaled spatial reverb, dynamic `TensionDreadBed`, groan deduplication)
- [x] Fine-tune 4-chapter CRT presets (`Ch1 1965` -> `Ch4 Infernal`) and diegetic status cues (`ChapterVisualPreset.ForFloor`, Tab tape label)
- [x] Profile load time & frame stability across 12 floors (`F1->F5 ~209–235 ms`, `F5->F10 ~409–496 ms`); wire diegetic 1965 tape-swap / elevator-descent transition (`TapeSwapTransition` with `OptionalTransitionVideo` mount point)
- [x] Full Red-Team verification + macOS standalone playtest build + checkpoint commit (M1–M4 PlayMode 26/26, 4/4 fresh GPU shots, 6/6 Gates APPROVED)

### M5: Final Polish Phase (Deferred Until Core Loop Locked)
- [ ] Execute Head-Body Split facial topology upgrade per `docs/handoffs/2026-12-14-character-head-body-split-roadmap.md`
- [ ] Full 12-floor balance & horror pacing pass

---

## 5. Quick Resume Prompt (For Next Session)

> `/teamwork` 依照 `docs/handoffs/teamwork-deadspace-roadmap.md`，M0–M4 核心循環與工藝已全部通過紅隊 6/6 驗收；可選擇展開 M5（最終拋光階段：Head-Body Split 頭身分離與 12 層平衡）或匯入 Colab 生成的 P0 魔王（`LeadSuitDriller_v1` / `ContainmentStalker_v1`）。
