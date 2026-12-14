# AGENTS.md

Guidance for coding agents (opencode, Codex and others) working in this repository.

The full project guide is `CLAUDE.md`: project summary, Unity commands (tests, scene build, Mac build) and architecture. Read it first; it applies to every agent, not only Claude. Unity agent skills live in `.opencode/skills/` (see `unity-graybox/SKILL.md` for gameplay contracts).

## Git LFS

Binary art and audio go through Git LFS (set up 2026-10-25). `.gitattributes` tracks `*.png *.jpg *.jpeg *.psd *.tga *.tif *.tiff *.exr *.hdr *.fbx *.obj *.blend *.wav *.mp3 *.ogg *.aif`; Unity `.meta`, scenes and `.asset` files stay plain text in git.

- New machine: `brew install git-lfs && git lfs install` before cloning, or files arrive as ~130-byte pointer text. Already cloned without it: `git lfs install && git lfs pull`.
- A new binary type: `git lfs track "*.ext"` and commit `.gitattributes` in the same commit as the first file of that type.
- If a working-tree file is a tiny pointer (`version https://git-lfs.github.com/spec/v1`), run `git lfs checkout`.
- Check what LFS holds: `git lfs ls-files`. GitHub free LFS quota is 1 GB storage and 1 GB/month bandwidth.
- Moving already-pushed files into LFS rewrites history (`git lfs migrate import`) and needs a force push; only do it with the user's go-ahead. Unpushed commits can be migrated with `--include-ref=refs/heads/<branch> --exclude-ref=refs/remotes/origin/main` and no force push.
- Source files that are not game assets (`.blend` working files, reference images) live outside `Assets/` (currently `~/Downloads/3d準備/`), or Unity tries to import them.

Keep this section and the one in `CLAUDE.md` the same.

## Character Art Final-Phase Polish (Head-Body Split)

Current 5 4K characters (`DarkPriest_v1`, `HeavyFemalePatient_v1`, `HeavyMalePatient_v1`, `MaleSurvivorBase_v1`, `TallNun_v1`) use `Hunyuan3D-2mv` (`octree=512`) meshes upgraded with Layer-1 HD portrait/pore PBR and Layer-2 independent 3D eyeballs + `EyeLookAtController`, which is sufficient for core gameplay development.

- **Deferred to final game polish phase**: Because watertight full-body `Hunyuan3D-2mv` meshes hit a ~3.5–4 mm facial voxel ceiling (no true eyelid/mouth edge loops), close-up facial geometry will be upgraded in the final polish phase using **Option 1: Head-Body Split (頭身分離)** — keeping `Hunyuan3D-2mv` for bodies/garments while swapping in a standard anatomical head topology fitted via 3DMM (`MICA`/`DECA`) from the 1K HD portraits, preserving `Canonical Humanoid v1` and all existing animations.
- Full roadmap & priority order: `docs/handoffs/2026-12-14-character-head-body-split-roadmap.md`.
