# Combat & Delayed Attack ("慢刀 / 延遲刀") Animation Guide

Reference playbook for authoring heavy weapon strikes and deceptive delayed attacks in 3D, combining Soulslike Boss biomechanics (e.g., *Margit, the Fell Omen* 0:00–0:04.3 tracking overhead slam in `Lk8ccr7Lib4`) with non-linear animation curve design and rig-clearance verification.

---

## 1. Reference Boss Biomechanics (What Sells a Real Delayed Attack)

A convincing delayed attack is **never** a stretched slow-motion clip or a frozen statue waiting for a timer. It feels like the character is **actively holding back coiled lethal energy while hunting the player**:

1. **Stalking Moving Hold (步態進逼＋持續轉向鎖定)**
   - **Elevated, Looming CoG**: Keep the center of gravity noticeably tall/looming during the delay, disguising the exact moment the drop begins.
   - **Stalking Gait / Lock-on Shuffle ("墊步")**: Instead of freezing both feet in place, take slow, heavy, wide-based stalking steps or a subtle front-foot lock-on shuffle (`3–5 cm` lift, `5–8 cm` advance) while continuously pivoting the root toward the target.
   - **Weight Transfer**: Shift weight heavily from foot to foot in a slow trudging rhythm—creating organic life in the lower body while the upper-body weapon silhouette stays locked high.

2. **Spiral Torso Coil & Opposing Shoulder Diagonal (螺旋蓄力與斜肩剪力)**
   - Keep hips 30–45° off-center while twisting the thoracic spine open toward the weapon side, building visible oblique/core tension.
   - **Opposing Shoulder Diagonal**: When one-handed, hike the weapon shoulder high and back while dropping the free shoulder low and forward (creating a readable diagonal across the shoulders).
   - **Off-Hand Counterweight Whip**: On one-handed strikes, the free arm pulls sharply back past the hip during the downswing to whip the striking shoulder forward. When two-handed, both arms share the high centered overhead silhouette.

3. **Locked Head & Gaze Tracking (頭部反扭轉與視線死鎖)**
   - As the chest/shoulders coil open toward the weapon, **counter-rotate the neck/head** and pitch it down toward the target so the Boss's gaze never leaves the player throughout the hold.

4. **Mechanical Brake Foot Plant & Micro-Anticipation ("The Tell")**
   - Players who panic-roll during the windup get roll-caught; players who read the body deserve a fair, razor-sharp release cue:
   - **Mechanical Brake**: Right before release, the stalking rhythm abruptly stops as the lead foot **slams/plants flat** to transfer forward momentum into downward torque.
   - **Micro-Anticipation Recoil (3–5 frames)**: A tiny, taut pullback of the weapon/elbows (`+6–10°` deeper cock) accompanied by a slight CoG dip and ribcage/shoulder drop.
   - **5-Step Kinetic Chain (Downswing Order)**:
     1. **Lead Foot Plant & Pelvis Drop** (braking locomotion, lowering CoG).
     2. **Hip & Core Uncoil** (pelvis + spine snap forward-down **1–2 frames before** arms release).
     3. **Shoulder / Off-Arm Whip** (shoulders violently invert their tilt as the striking shoulder plunges).
     4. **Elbow Extension & Wrist Snap** (whipping the heavy weapon head at peak angular velocity).
     5. **Full-Body Impact Crunch & Overlapping Settle** (deep spine flexion over bent lead knee, then slow weight-shift stand-up).

5. **Secondary & Overlapping Motion (防卡頓次級動態)**
   - **Cloak, Straps, Tail, Helmet**: Lag smoothly behind torso pivots, **billow forward** on the sudden torso drop, and settle with inertia.
   - **Breathing & Muscular Tremor**: Subtle inhale ribcage expansion, heavy weapon sag/rebound (`±2°`), and high-frequency wrist/shoulder tremor (`±1°`) sell physical weight without breaking the readable silhouette.

---

## 2. Four-Stage Non-Linear Timing & Curve Spec (30 FPS Baseline)

Never use uniform smoothstep/S-curves across a delayed attack. Build a **"steep rise → shallow creep slope → sharp dip → vertical drop"** graph:

| Stage | Frame Budget (30fps) | Curve Shape | Biomechanical & Gameplay Purpose |
| :--- | :--- | :--- | :--- |
| **1. Explosive Windup (極速起手)** | **f0 – f8** (+2–3f inertia settle) | `ease_out` (`1 - (1 - t)^3.2`) | Snaps weapon overhead fast to bait early panic-rolls; add 2–3 frames of heavy weapon inertia sag/rebound at apex. |
| **2. Moving Hold (欺騙性停頓)** | **f9 – f44** (40–55% of clip) | Shallow `linear` creep (NEVER flat!) | Core silhouette stays high while hips/chest creep `1–3 cm` forward, chest breathes, weapon sags slightly, and feet stalk/shuffle. |
| **3. Micro-Anticipation & Lead (微幅二次蓄力)** | **f45 – f50** (4–6f) | `ease_in` (`t^2.2`) | Fair visual tell: lead foot plants hard, weapon recoils slightly (`f45–48`), then Pelvis & Spine snap forward **1–2 frames ahead of arms** (`f48–50`). |
| **4. Explosive Strike & Recovery (爆發下揮與硬直)** | **f51 – f60+** (3–4f active arc) | `strike` (`t^1.6`, ZERO ease-out) | Pure accelerating smash into ground impact over **3–4 frames**, 3-frame hitstop/micro-bounce, readable punish window, then heavy stand-up recovery. |

---

## 3. Rig & Geometry Verification Gates for Heavy Weapon Attacks

Before delivering any heavy-weapon slam or sweep FBX/video:

1. **Weapon Striking-Face Directionality**:
   - Inspect weapon geometry via PCA (`author_miner_slam.py` pattern): align the wide striking-face axis (or blade edge) **along the swing plane** (`Y-Z` for overhead slams, `X-Y` for horizontal sweeps) so the flat striking face—not the narrow cheek—impacts the target.
2. **Overhead Arm-to-Head/Helmet Clearance**:
   - Never pull one arm outward behind the ear on a two-handed overhead raise (which forces the opposite arm straight through the head/helmet).
   - Route both arms up either side of the head so hands meet cleanly **high above and slightly in front of the helmet**, verifying `min_arm_head_dist_m >= 0.14 m` and `min_arm_helm_dist_m >= 0.11 m` across all windup, hold, and kinetic-lead frames.
3. **Ground Contact & Impact Height**:
   - Keep stance boots level on `Z = 0` (`min_body_z_m >= -0.015 m`) and check evaluated weapon lowest-Z on the exact impact frame so the striking face lands squarely on the floor rather than floating `> 5 cm` or burying `> 10 cm` underground.
4. **Rest-Pose Bone-to-Mesh Offset Guard**:
   - If an imported/auto-rigged character has a rest-pose offset between arm/finger bones and sculpted hand vertices (check via rest vertex weight centroids), drive arms cleanly via `UpperArm`/`LowerArm` world-space FK/CCD and keep `Hand`/`Twist`/finger bones at identity so wrists never pinch.
