import base64
from typing import Dict

import httpx
from fastapi import FastAPI, HTTPException
from fastapi.responses import Response

from detect_fish_tf1 import detect_and_annotate_bytes

app = FastAPI(title="Fish Detection API")

ASP_API_BASE = "http://127.0.0.1:5001"

HTTP_TIMEOUT = 15.0
JPEG_QUALITY = 90
DEFAULT_THRESHOLD = 0.5


def asp_headers() -> Dict[str, str]:
    return {"User-Agent": "fish-detect-worker/1.0"}


@app.post("/detect-image/{id}")
async def detect_image(id: int, threshold: float = DEFAULT_THRESHOLD):
    get_url = f"{ASP_API_BASE}/api/image/getById/{id}"
    put_url = f"{ASP_API_BASE}/api/image/{id}"

    async with httpx.AsyncClient(timeout=HTTP_TIMEOUT, verify=False) as client:
        resp = await client.get(get_url, headers=asp_headers())

    if resp.status_code != 200:
        raise HTTPException(
            status_code=502,
            detail=f"Failed to fetch image {id}: {resp.status_code}"
        )

    data = resp.json()

    if not data or "base64Image" not in data:
        raise HTTPException(
            status_code=404,
            detail=f"Image {id} missing base64Image"
        )

    try:
        image_bytes = base64.b64decode(data["base64Image"])
    except Exception as e:
        raise HTTPException(
            status_code=500,
            detail=f"Base64 decode failed: {e}"
        )

    try:
        annotated_jpeg, meta = detect_and_annotate_bytes(
            image_bytes,
            threshold=threshold,
            jpeg_quality=JPEG_QUALITY,
        )
    except Exception as e:
        raise HTTPException(
            status_code=500,
            detail=f"Detection failed: {e}"
        )

    detections = int(meta.get("detections", 0))

    async with httpx.AsyncClient(timeout=HTTP_TIMEOUT, verify=False) as client:
        put_resp = await client.put(
            put_url,
            headers={
                **asp_headers(),
                "Content-Type": "image/jpeg"
            },
            content=annotated_jpeg,
        )

    if put_resp.status_code != 200:
        raise HTTPException(
            status_code=502,
            detail=f"Failed to update image {id}: {put_resp.status_code}"
        )

    return Response(
        content=annotated_jpeg,
        media_type="image/jpeg",
        headers={
            "X-Detections": str(detections)
        }
    )


@app.get("/detect-for-tool/{id}")
async def detect_image_base64(id: int, threshold: float = DEFAULT_THRESHOLD):
    get_url = f"{ASP_API_BASE}/api/image/getPlainById/{id}"

    async with httpx.AsyncClient(timeout=HTTP_TIMEOUT, verify=False) as client:
        resp = await client.get(get_url, headers=asp_headers())

    if resp.status_code != 200:
        raise HTTPException(
            status_code=502,
            detail=f"Failed to fetch image {id}: {resp.status_code}"
        )

    data = resp.json()

    if not data or "base64Image" not in data:
        raise HTTPException(
            status_code=404,
            detail=f"Image {id} missing base64Image"
        )

    try:
        image_bytes = base64.b64decode(data["base64Image"])
    except Exception as e:
        raise HTTPException(
            status_code=500,
            detail=f"Base64 decode failed: {e}"
        )

    try:
        annotated_jpeg, meta = detect_and_annotate_bytes(
            image_bytes,
            threshold=threshold,
            jpeg_quality=JPEG_QUALITY,
        )
    except Exception as e:
        raise HTTPException(
            status_code=500,
            detail=f"Detection failed: {e}"
        )

    detections = int(meta.get("detections", 0))
    annotated_base64 = base64.b64encode(annotated_jpeg).decode("utf-8")

    return {
        "imageBase64": annotated_base64,
        "detections": detections
    }
[opc@instance-20251027-1822 AI]$ nano api.py
[opc@instance-20251027-1822 AI]$ sudo systemctl restart uvicorn-api.service
[opc@instance-20251027-1822 AI]$ cat api.py
import base64
from typing import Dict

import httpx
from fastapi import FastAPI, HTTPException
from fastapi.responses import Response

from detect_fish_tf1 import detect_and_annotate_bytes

app = FastAPI(title="Fish Detection API")

ASP_API_BASE = "http://127.0.0.1:5001"

HTTP_TIMEOUT = 15.0
JPEG_QUALITY = 90
DEFAULT_THRESHOLD = 0.5


def asp_headers() -> Dict[str, str]:
    return {"User-Agent": "fish-detect-worker/1.0"}


@app.post("/detect-image/{id}")
async def detect_image(id: int, threshold: float = DEFAULT_THRESHOLD):
    get_url = f"{ASP_API_BASE}/api/image/getById/{id}"
    put_url = f"{ASP_API_BASE}/api/image/{id}"

    async with httpx.AsyncClient(timeout=HTTP_TIMEOUT, verify=False) as client:
        resp = await client.get(get_url, headers=asp_headers())

    if resp.status_code != 200:
        raise HTTPException(
            status_code=502,
            detail=f"Failed to fetch image {id}: {resp.status_code}"
        )

    data = resp.json()

    if not data or "base64Image" not in data:
        raise HTTPException(
            status_code=404,
            detail=f"Image {id} missing base64Image"
        )

    try:
        image_bytes = base64.b64decode(data["base64Image"])
    except Exception as e:
        raise HTTPException(
            status_code=500,
            detail=f"Base64 decode failed: {e}"
        )

    try:
        annotated_jpeg, meta = detect_and_annotate_bytes(
            image_bytes,
            threshold=threshold,
            jpeg_quality=JPEG_QUALITY,
        )
    except Exception as e:
        raise HTTPException(
            status_code=500,
            detail=f"Detection failed: {e}"
        )

    detections = int(meta.get("detections", 0))

    async with httpx.AsyncClient(timeout=HTTP_TIMEOUT, verify=False) as client:
        put_resp = await client.put(
            put_url,
            headers={
                **asp_headers(),
                "Content-Type": "image/jpeg",
                "X-Detections": str(detections)
            },
            content=annotated_jpeg,
        )

    if put_resp.status_code != 200:
        raise HTTPException(
            status_code=502,
            detail=f"Failed to update image {id}: {put_resp.status_code}, {put_resp.text}"
        )

    return Response(
        content=annotated_jpeg,
        media_type="image/jpeg",
        headers={
            "X-Detections": str(detections)
        }
    )


@app.get("/detect-for-tool/{id}")
async def detect_image_base64(id: int, threshold: float = DEFAULT_THRESHOLD):
    get_url = f"{ASP_API_BASE}/api/image/getPlainById/{id}"

    async with httpx.AsyncClient(timeout=HTTP_TIMEOUT, verify=False) as client:
        resp = await client.get(get_url, headers=asp_headers())

    if resp.status_code != 200:
        raise HTTPException(
            status_code=502,
            detail=f"Failed to fetch image {id}: {resp.status_code}"
        )

    data = resp.json()

    if not data or "base64Image" not in data:
        raise HTTPException(
            status_code=404,
            detail=f"Image {id} missing base64Image"
        )

    try:
        image_bytes = base64.b64decode(data["base64Image"])
    except Exception as e:
        raise HTTPException(
            status_code=500,
            detail=f"Base64 decode failed: {e}"
        )

    try:
        annotated_jpeg, meta = detect_and_annotate_bytes(
            image_bytes,
            threshold=threshold,
            jpeg_quality=JPEG_QUALITY,
        )
    except Exception as e:
        raise HTTPException(
            status_code=500,
            detail=f"Detection failed: {e}"
        )

    detections = int(meta.get("detections", 0))
    annotated_base64 = base64.b64encode(annotated_jpeg).decode("utf-8")

    return {
        "imageBase64": annotated_base64,
        "detections": detections
    }