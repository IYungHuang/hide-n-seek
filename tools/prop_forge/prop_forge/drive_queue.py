"""Google Drive Hunyuan3D_Queue automation using the `gdrive` CLI."""

import os
import re
import shutil
import subprocess
import time
from typing import Dict, Optional

DEFAULT_INBOX_ID = "1mLg5xFaecOtpD2wlp2h6Iru88V7Hecgp"
DEFAULT_INBOX_MV_ID = "1AoronmcTskhJemKJr75qb1pFEBYuuYIt"
DEFAULT_OUTBOX_ID = "19OYCL9ZCG-lQNfscatXfDHFTvFqVZImK"

_ROW_RE = re.compile(r"^([A-Za-z0-9_-]{15,})\s+(.+?)\s{2,}")


def _list_folder(folder_id: str) -> Dict[str, str]:
    """Return `{filename: file_id}` for a Google Drive folder."""
    res = subprocess.run(
        ["gdrive", "readonly", "ls", folder_id],
        capture_output=True,
        text=True,
    )
    if res.returncode != 0:
        raise RuntimeError(f"gdrive readonly ls failed: {res.stderr.strip()}")
    items: Dict[str, str] = {}
    for line in res.stdout.splitlines():
        line = line.strip()
        if not line or line.startswith("ID ") or line.startswith("--"):
            continue
        m = _ROW_RE.match(line)
        if m:
            items[m.group(2).strip()] = m.group(1).strip()
    return items


def upload_and_wait_glb(
    image_path: str,
    name: str,
    out_dir: str,
    inbox_id: Optional[str] = None,
    outbox_id: Optional[str] = None,
    poll_interval: int = 25,
    timeout: int = 600,
) -> str:
    """Upload `<name><ext>` to Drive `inbox`, wait for `<name>.glb` in `outbox`, and download it."""
    inbox = inbox_id or os.environ.get("PROP_FORGE_DRIVE_INBOX") or DEFAULT_INBOX_ID
    outbox = outbox_id or os.environ.get("PROP_FORGE_DRIVE_OUTBOX") or DEFAULT_OUTBOX_ID

    if not os.path.isfile(image_path):
        raise FileNotFoundError(f"Input image not found: {image_path}")

    os.makedirs(out_dir, exist_ok=True)
    ext = os.path.splitext(image_path)[1].lower() or ".png"
    staged_img = os.path.join(out_dir, f"{name}{ext}")
    if os.path.abspath(image_path) != os.path.abspath(staged_img):
        shutil.copy2(image_path, staged_img)

    # Snapshot existing outbox items to avoid grabbing a stale file of the same name
    try:
        prev_outbox = _list_folder(outbox)
    except RuntimeError:
        prev_outbox = {}
    target_glb = f"{name}.glb"
    prev_id = prev_outbox.get(target_glb)

    up = subprocess.run(
        ["gdrive", "mutate", "upload", staged_img, "--parent", inbox],
        capture_output=True,
        text=True,
    )
    if up.returncode != 0:
        raise RuntimeError(f"gdrive mutate upload failed: {up.stderr.strip() or up.stdout.strip()}")
    print(f"Uploaded {name}{ext} to Drive inbox ({inbox}). Waiting for {target_glb} in outbox...")

    deadline = time.monotonic() + timeout
    found_id: Optional[str] = None
    while time.monotonic() < deadline:
        time.sleep(max(10, poll_interval))
        try:
            current = _list_folder(outbox)
        except RuntimeError as exc:
            print(f"Drive poll transient warning (retrying): {exc}")
            continue

        fid = current.get(target_glb)
        if fid and (prev_id is None or fid != prev_id):
            found_id = fid
            break

    if not found_id:
        if prev_id:
            found_id = prev_id
        else:
            raise TimeoutError(f"Timed out after {timeout}s waiting for {target_glb} in Drive outbox.")

    # Brief settle window in case Drive is still finalizing the upload
    time.sleep(3)
    local_glb = os.path.join(out_dir, target_glb)
    dl = subprocess.run(
        ["gdrive", "readonly", "download", found_id, "--out", local_glb],
        capture_output=True,
        text=True,
    )
    if dl.returncode != 0:
        raise RuntimeError(f"gdrive readonly download failed: {dl.stderr.strip() or dl.stdout.strip()}")

    return local_glb


def _poll_and_download_glb(
    name: str,
    out_dir: str,
    outbox: str,
    prev_id: Optional[str],
    poll_interval: int,
    timeout: int,
) -> str:
    target_glb = f"{name}.glb"
    deadline = time.monotonic() + timeout
    found_id: Optional[str] = None
    while time.monotonic() < deadline:
        time.sleep(max(10, poll_interval))
        try:
            current = _list_folder(outbox)
        except RuntimeError as exc:
            print(f"Drive poll transient warning (retrying): {exc}")
            continue

        fid = current.get(target_glb)
        if fid and (prev_id is None or fid != prev_id):
            found_id = fid
            break

    if not found_id:
        if prev_id:
            found_id = prev_id
        else:
            raise TimeoutError(f"Timed out after {timeout}s waiting for {target_glb} in Drive outbox.")

    time.sleep(3)
    local_glb = os.path.join(out_dir, target_glb)
    dl = subprocess.run(
        ["gdrive", "readonly", "download", found_id, "--out", local_glb],
        capture_output=True,
        text=True,
    )
    if dl.returncode != 0:
        raise RuntimeError(f"gdrive readonly download failed: {dl.stderr.strip() or dl.stdout.strip()}")

    return local_glb


def upload_multiview_and_wait_glb(
    views: Dict[str, str],
    name: str,
    out_dir: str,
    inbox_mv_id: Optional[str] = None,
    outbox_id: Optional[str] = None,
    poll_interval: int = 25,
    timeout: int = 600,
) -> str:
    """Upload `<view><ext>` images into `inbox_mv/<name>/`, wait for `<name>.glb` in `outbox`, and download it."""
    if "front" not in views:
        raise ValueError("Multi-view upload requires at least 'front' view image.")

    inbox_mv = inbox_mv_id or os.environ.get("PROP_FORGE_DRIVE_INBOX_MV") or DEFAULT_INBOX_MV_ID
    outbox = outbox_id or os.environ.get("PROP_FORGE_DRIVE_OUTBOX") or DEFAULT_OUTBOX_ID

    os.makedirs(out_dir, exist_ok=True)
    stage_dir = os.path.join(out_dir, f"{name}_views")
    os.makedirs(stage_dir, exist_ok=True)

    for vname, vpath in views.items():
        if not os.path.isfile(vpath):
            raise FileNotFoundError(f"View '{vname}' image not found: {vpath}")

    try:
        prev_outbox = _list_folder(outbox)
    except RuntimeError:
        prev_outbox = {}
    prev_id = prev_outbox.get(f"{name}.glb")

    mk = subprocess.run(
        ["gdrive", "mutate", "mkdir", name, "--parent", inbox_mv],
        capture_output=True,
        text=True,
    )
    if mk.returncode != 0:
        raise RuntimeError(f"gdrive mutate mkdir failed: {mk.stderr.strip() or mk.stdout.strip()}")
    m = re.search(r"\(ID:\s*([A-Za-z0-9_-]+)\)", mk.stdout)
    if not m:
        raise RuntimeError(f"Could not parse created folder ID from: {mk.stdout.strip()}")
    job_folder_id = m.group(1)

    for vname, vpath in views.items():
        ext = os.path.splitext(vpath)[1].lower() or ".png"
        staged = os.path.join(stage_dir, f"{vname}{ext}")
        if os.path.abspath(vpath) != os.path.abspath(staged):
            shutil.copy2(vpath, staged)
        up = subprocess.run(
            ["gdrive", "mutate", "upload", staged, "--parent", job_folder_id],
            capture_output=True,
            text=True,
        )
        if up.returncode != 0:
            raise RuntimeError(f"gdrive mutate upload ({vname}) failed: {up.stderr.strip() or up.stdout.strip()}")

    ready_file = os.path.join(stage_dir, "_ready")
    with open(ready_file, "w", encoding="utf-8") as f:
        f.write("ready\n")
    subprocess.run(
        ["gdrive", "mutate", "upload", ready_file, "--parent", job_folder_id],
        capture_output=True,
        text=True,
        check=True,
    )
    print(f"Uploaded {len(views)} views to Drive inbox_mv/{name} ({job_folder_id}). Waiting for {name}.glb in outbox...")

    return _poll_and_download_glb(
        name=name,
        out_dir=out_dir,
        outbox=outbox,
        prev_id=prev_id,
        poll_interval=poll_interval,
        timeout=timeout,
    )
