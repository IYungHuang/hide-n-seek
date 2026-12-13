"""Google Drive Hunyuan3D_Queue automation using the `gdrive` CLI."""

import os
import re
import shutil
import subprocess
import time
from typing import Dict, Optional

DEFAULT_INBOX_ID = "1mLg5xFaecOtpD2wlp2h6Iru88V7Hecgp"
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
