# Pipeline A Prompt Templates (4-View Base Body & Separate Attachment Flat Sheets)

Use these prompt templates when generating 2D input sheets for **Station A1 → A2**.
Following these rules prevents fused limbs, baked shadow contamination, and shoulder/back-tank weight bleed.

---

## 1. Four-View Orthographic A-Pose Base-Body Sheet

```text
Technical 3D character turnaround reference sheet, strict orthographic projection, zero perspective distortion, flat uniform neutral mid-gray studio background (#808080), completely flat ambient lighting with ZERO cast shadows and ZERO rim light.

Layout: 4 evenly spaced full-body views side-by-side from left to right on a shared horizontal ground baseline and shared head-top guideline:
1. Front Orthographic (0°)
2. Right Side Profile Orthographic (90°)
3. Back Orthographic (180°)
4. Left Side Profile Orthographic (270°)

Pose requirements (CRITICAL for clean rigging):
- Standard 42-degree A-Pose: arms angled downward ~42 degrees from horizontal, palms facing slightly inward/downward, all 5 fingers clearly separated and slightly relaxed (never clenched into fists or touching thighs).
- Legs straight and separated shoulder-width apart with a clear daylight gap between inner thighs, knees, and boots.
- Feet flat on the ground baseline, toes pointing straight forward.

Character design (BASE BODY ONLY — NO bulky attachments):
- [INSERT CHARACTER ARCHETYPE / UNDERSUIT / ANATOMY DESCRIPTION HERE]
- Form-fitting tactical undersuit / padded inner armor ONLY.
- STRICTLY OMIT heavy pauldrons, backpacks, oxygen tanks, capes, waistcloths, helmets/visors if modular, holstered weapons, or hanging hoses/cables. Keep shoulders, armpits, elbows, waist, and groin silhouette completely unobstructed.

Clean matte PBR concept art, crisp silhouette edges, consistent scale across all 4 panels, no text, no watermarks, no ground shadow.
```

---

## 2. Separate Rigid / Semi-Rigid Attachment Flat Sheet (Helmet, Pauldron, Backpack)

Generate **one object per sheet** so Station A2 produces clean watertight meshes mounted onto `Socket_*` or `Helper_*`:

```text
Technical 3D prop / armor piece turnaround sheet, strict orthographic projection, zero perspective distortion, flat uniform neutral mid-gray studio background (#808080), flat shadowless studio lighting.

Layout: 3 aligned views of a SINGLE isolated equipment piece (Front 0°, Side 90°, Back 180°) centered cleanly with generous margin and a subtle 10 cm scale reference bar at the bottom corner.

Object: [INSERT SINGLE ATTACHMENT: e.g., "Heavy industrial bolted left shoulder pauldron with chamfered steel edge and olive-drab painted finish" / "Sealed cold-war respirator helmet with twin side canisters" / "Twin pressurized back-mounted steel tanks with manifold"].
- Self-contained watertight hard-surface design, NO loose floating wires or dangling hoses.
- Clearly show the inner mounting face / collar / pivot joint so it mounts cleanly onto the character socket.

Clean matte PBR concept art, crisp edges, no human body parts inside the frame, no text labels.
```
