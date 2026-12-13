"""HTTP client for remote Colab Hunyuan3D-2.1 FastAPI endpoint (`POST /generate`)."""

import mimetypes
import os
import urllib.error
import urllib.request
import uuid
from typing import Optional


def _encode_multipart(field_name: str, filename: str, data: bytes, content_type: str) -> tuple[bytes, str]:
    boundary = uuid.uuid4().hex
    lines = [
        f"--{boundary}".encode("ascii"),
        f'Content-Disposition: form-data; name="{field_name}"; filename="{filename}"'.encode("utf-8"),
        f"Content-Type: {content_type}".encode("ascii"),
        b"",
        data,
        f"--{boundary}--".encode("ascii"),
        b"",
    ]
    body = b"\r\n".join(lines)
    return body, f"multipart/form-data; boundary={boundary}"


def generate_from_image(
    image_path: str,
    out_dir: str,
    api_url: Optional[str] = None,
    timeout: int = 300,
) -> str:
    """Upload `image_path` to the remote Hunyuan3D `/generate` endpoint and save the returned mesh."""
    url = api_url or os.environ.get("HUNYUAN3D_URL")
    if not url:
        raise ValueError("Hunyuan3D API URL not provided. Pass --api-url or set HUNYUAN3D_URL.")
    if not url.rstrip("/").endswith("/generate"):
        url = url.rstrip("/") + "/generate"

    if not os.path.isfile(image_path):
        raise FileNotFoundError(f"Input image not found: {image_path}")

    os.makedirs(out_dir, exist_ok=True)
    with open(image_path, "rb") as f:
        img_bytes = f.read()

    ctype, _ = mimetypes.guess_type(image_path)
    ctype = ctype or "application/octet-stream"
    body, content_type_hdr = _encode_multipart("file", os.path.basename(image_path), img_bytes, ctype)

    req = urllib.request.Request(
        url,
        data=body,
        headers={
            "Content-Type": content_type_hdr,
            "Content-Length": str(len(body)),
            "User-Agent": "prop-forge/0.1",
        },
        method="POST",
    )

    try:
        with urllib.request.urlopen(req, timeout=timeout) as resp:
            payload = resp.read()
            resp_ctype = (resp.headers.get("Content-Type") or "").lower()
            disp = (resp.headers.get("Content-Disposition") or "").lower()
    except urllib.error.HTTPError as exc:
        err_body = exc.read(512).decode("utf-8", errors="replace")
        raise RuntimeError(f"Hunyuan3D API returned HTTP {exc.code}: {err_body}") from exc
    except urllib.error.URLError as exc:
        raise RuntimeError(f"Failed to connect to Hunyuan3D API at {url}: {exc.reason}") from exc

    if payload[:4] == b"glTF" or ".glb" in disp or "gltf-binary" in resp_ctype:
        out_path = os.path.join(out_dir, "hunyuan_raw.glb")
    elif ".obj" in disp or payload.lstrip()[:2] in (b"v ", b"# ", b"mt"):
        out_path = os.path.join(out_dir, "hunyuan_raw.obj")
    else:
        preview = payload[:256].decode("utf-8", errors="replace")
        raise RuntimeError(
            f"Unexpected response from Hunyuan3D API (Content-Type={resp_ctype}, len={len(payload)}): {preview}"
        )

    with open(out_path, "wb") as f:
        f.write(payload)
    return out_path
