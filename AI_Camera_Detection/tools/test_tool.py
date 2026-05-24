import base64
import io
import sys
from pathlib import Path

import cv2
import numpy as np
import requests
import customtkinter as ctk
from PIL import Image
from ultralytics import YOLO

# -----------------------------
# IMPORT prepare_image.py FROM ONE DIRECTORY BACK
# -----------------------------
BASE_DIR = Path(__file__).resolve().parent
PROJECT_ROOT = BASE_DIR.parent

if str(PROJECT_ROOT) not in sys.path:
    sys.path.insert(0, str(PROJECT_ROOT))

from prepare_image import prepare_image


# -----------------------------
# API CONFIG
# -----------------------------
API_BASE = "https://fishtankisu.duckdns.org"

GET_URL = f"{API_BASE}/api/image/getAllPlain"
DELETE_URL_TEMPLATE = f"{API_BASE}/api/image/plainImage/{{id}}"

AUTH_VALUE = "AdenSecretPassword"

# -----------------------------
# LOCAL MODEL CONFIG
# -----------------------------
MODEL_PATH = PROJECT_ROOT / "fish_detection_model" / "fish_detection.pt"
SCORE_THRESHOLD = 0.5
BOX_THICKNESS = 3

_model = None


def get_model():
    global _model
    if _model is None:
        if not MODEL_PATH.exists():
            raise FileNotFoundError(f"YOLO model not found: {MODEL_PATH}")
        _model = YOLO(str(MODEL_PATH))
    return _model


# -----------------------------
# MODELS + HELPERS
# -----------------------------
class ImageRecord:
    def __init__(self, id, base64Image, timestamp, userId):
        self.id = id
        self.base64Image = base64Image
        self.timestamp = timestamp
        self.userId = userId

    def __repr__(self):
        return f"ImageRecord(id={self.id}, userId={self.userId}, timestamp={self.timestamp})"


def auth_headers():
    return {"Authorization": AUTH_VALUE}


def fetch_images():
    resp = requests.get(GET_URL, headers=auth_headers(), timeout=30)
    resp.raise_for_status()
    data = resp.json()

    return [
        ImageRecord(
            id=obj["id"],
            base64Image=obj.get("base64Image", ""),
            timestamp=obj.get("timestamp", ""),
            userId=obj.get("userId", ""),
        )
        for obj in data
    ]


def delete_image(image_id: int):
    url = DELETE_URL_TEMPLATE.format(id=image_id)
    resp = requests.delete(url, headers=auth_headers(), timeout=30)
    if not (200 <= resp.status_code < 300):
        raise RuntimeError(f"Delete failed for id={image_id}: {resp.status_code} {resp.text}")


def decode_base64_to_bytes(b64_string: str) -> bytes:
    if not b64_string:
        raise ValueError("Empty base64 string")

    if "," in b64_string and "base64" in b64_string[:60].lower():
        b64_string = b64_string.split(",", 1)[1]

    missing_padding = (-len(b64_string)) % 4
    if missing_padding:
        b64_string += "=" * missing_padding

    return base64.b64decode(b64_string)


def decode_base64_to_pil(b64_string: str) -> Image.Image:
    raw = decode_base64_to_bytes(b64_string)
    return Image.open(io.BytesIO(raw)).convert("RGBA")


def jpeg_bytes_to_pil(image_bytes: bytes) -> Image.Image:
    return Image.open(io.BytesIO(image_bytes)).convert("RGBA")


def normalize_prepared_image(prepared) -> np.ndarray:
    """
    Converts the output of prepare_image(...) into a BGR OpenCV image
    that YOLO can use and OpenCV can annotate.
    """
    if prepared is None:
        raise ValueError("prepare_image returned None")

    if isinstance(prepared, (bytes, bytearray)):
        img = cv2.imdecode(np.frombuffer(prepared, np.uint8), cv2.IMREAD_COLOR)
        if img is None:
            raise ValueError("prepare_image returned bytes that could not be decoded")
        return img

    if isinstance(prepared, Image.Image):
        arr = np.array(prepared)
        if arr.ndim == 2:
            return cv2.cvtColor(arr, cv2.COLOR_GRAY2BGR)
        if arr.shape[2] == 4:
            return cv2.cvtColor(arr, cv2.COLOR_RGBA2BGR)
        return cv2.cvtColor(arr, cv2.COLOR_RGB2BGR)

    if isinstance(prepared, np.ndarray):
        if prepared.ndim == 2:
            return cv2.cvtColor(prepared, cv2.COLOR_GRAY2BGR)

        if prepared.ndim == 3:
            if prepared.shape[2] == 3:
                return prepared
            if prepared.shape[2] == 4:
                return cv2.cvtColor(prepared, cv2.COLOR_BGRA2BGR)

        raise ValueError(f"Unsupported numpy image shape from prepare_image: {prepared.shape}")

    raise TypeError(f"Unsupported return type from prepare_image: {type(prepared)}")


def detect_image_locally(record: ImageRecord) -> Image.Image:
    model = get_model()

    raw_bytes = decode_base64_to_bytes(record.base64Image)
    image = cv2.imdecode(np.frombuffer(raw_bytes, np.uint8), cv2.IMREAD_COLOR)
    if image is None:
        raise ValueError("Invalid image bytes")

    # -----------------------------
    # PREPARE IMAGE BEFORE DETECTION
    # -----------------------------
    prepared_image = prepare_image(image)
    prepared_image = normalize_prepared_image(prepared_image)

    results = model.predict(
        source=prepared_image,
        conf=SCORE_THRESHOLD,
        verbose=False,
    )
    result = results[0]

    annotated = prepared_image.copy()

    if result.boxes is not None and len(result.boxes) > 0:
        boxes_xyxy = result.boxes.xyxy.cpu().numpy()
        scores = result.boxes.conf.cpu().numpy()

        for box, score in zip(boxes_xyxy, scores):
            x1, y1, x2, y2 = map(int, box)

            cv2.rectangle(
                annotated,
                (x1, y1),
                (x2, y2),
                (0, 255, 0),
                BOX_THICKNESS,
            )

            label = f"orange_fish {score:.2f}"
            cv2.putText(
                annotated,
                label,
                (x1, max(y1 - 10, 20)),
                cv2.FONT_HERSHEY_SIMPLEX,
                0.6,
                (0, 255, 0),
                2,
                cv2.LINE_AA,
            )

    ok, buf = cv2.imencode(".jpg", annotated)
    if not ok:
        raise RuntimeError("Failed to encode detected image")

    return jpeg_bytes_to_pil(buf.tobytes())


# -----------------------------
# APP UI
# -----------------------------
class App(ctk.CTk):
    def __init__(self):
        super().__init__()
        self.title("FishTank Detection Tool")
        self.geometry("1200x780")
        self.minsize(1100, 650)

        self._thumb_images = []
        self._detected_ctk_image = None

        self.selected_id = None
        self._id_to_row = {}
        self._records_by_id = {}

        self.grid_rowconfigure(1, weight=1)
        self.grid_columnconfigure(0, weight=0)
        self.grid_columnconfigure(1, weight=1)

        # ---------------- Top bar ----------------
        top = ctk.CTkFrame(self)
        top.grid(row=0, column=0, columnspan=2, sticky="ew", padx=12, pady=(12, 8))
        top.grid_columnconfigure(0, weight=1)

        self.status_var = ctk.StringVar(value="Ready")
        ctk.CTkLabel(top, textvariable=self.status_var).grid(row=0, column=0, sticky="w", padx=10, pady=10)

        self.refresh_btn = ctk.CTkButton(top, text="Refresh List", command=self.load_images, width=130)
        self.refresh_btn.grid(row=0, column=1, padx=(8, 10), pady=10)

        self.delete_btn = ctk.CTkButton(top, text="Delete Selected", command=self.delete_selected, fg_color="#b3261e")
        self.delete_btn.grid(row=0, column=2, padx=(0, 10), pady=10)

        self.download_all_btn = ctk.CTkButton(top, text="Download All", command=self.download_all_images, width=140)
        self.download_all_btn.grid(row=0, column=3, padx=(0, 10), pady=10)

        # ---------------- Left pane ----------------
        left = ctk.CTkFrame(self, corner_radius=14)
        left.grid(row=1, column=0, sticky="nsew", padx=(12, 8), pady=(0, 12))
        left.grid_rowconfigure(1, weight=1)
        left.grid_columnconfigure(0, weight=1)

        ctk.CTkLabel(left, text="Undetected Images", font=ctk.CTkFont(size=16, weight="bold")).grid(
            row=0, column=0, sticky="w", padx=12, pady=(12, 6)
        )

        self.left_scroll = ctk.CTkScrollableFrame(left, corner_radius=12)
        self.left_scroll.grid(row=1, column=0, sticky="nsew", padx=10, pady=(0, 10))

        # ---------------- Right pane ----------------
        right = ctk.CTkFrame(self, corner_radius=14)
        right.grid(row=1, column=1, sticky="nsew", padx=(8, 12), pady=(0, 12))
        right.grid_rowconfigure(1, weight=1)
        right.grid_columnconfigure(0, weight=1)

        header = ctk.CTkFrame(right, corner_radius=12)
        header.grid(row=0, column=0, sticky="ew", padx=10, pady=(10, 8))
        header.grid_columnconfigure(0, weight=1)

        self.selected_label_var = ctk.StringVar(value="Selected: (none)")
        ctk.CTkLabel(header, textvariable=self.selected_label_var).grid(row=0, column=0, sticky="w", padx=10, pady=10)

        self.detect_btn = ctk.CTkButton(header, text="Detect Fish", command=self.detect_selected, width=140)
        self.detect_btn.grid(row=0, column=1, padx=10, pady=10)

        self.display_frame = ctk.CTkFrame(right, corner_radius=12)
        self.display_frame.grid(row=1, column=0, sticky="nsew", padx=10, pady=(0, 10))
        self.display_frame.grid_rowconfigure(0, weight=1)
        self.display_frame.grid_columnconfigure(0, weight=1)

        self.detected_img_label = ctk.CTkLabel(self.display_frame, text="")
        self.detected_img_label.grid(row=0, column=0, sticky="nsew", padx=12, pady=12)

        self.after(150, self.load_images)

    # ---------------- UI helpers ----------------
    def _set_busy(self, busy: bool, msg: str | None = None):
        state = "disabled" if busy else "normal"
        self.refresh_btn.configure(state=state)
        self.delete_btn.configure(state=state)
        self.download_all_btn.configure(state=state)
        self.detect_btn.configure(state=state)
        if msg is not None:
            self.status_var.set(msg)

    def _clear_left_list(self):
        for child in self.left_scroll.winfo_children():
            child.destroy()
        self._thumb_images.clear()
        self._id_to_row.clear()
        self._records_by_id.clear()

    def _apply_row_selected_style(self, row: ctk.CTkFrame, selected: bool):
        if selected:
            row.configure(border_width=3, border_color="#22c55e")
        else:
            row.configure(border_width=0)

    def _select_id(self, image_id: int):
        if self.selected_id is not None and self.selected_id in self._id_to_row:
            self._apply_row_selected_style(self._id_to_row[self.selected_id], selected=False)

        self.selected_id = image_id

        if image_id in self._id_to_row:
            self._apply_row_selected_style(self._id_to_row[image_id], selected=True)

        self.selected_label_var.set(f"Selected: {image_id}")
        self.status_var.set("Ready")

    # ---------------- Load images ----------------
    def load_images(self):
        self._set_busy(True, "Loading images from API...")

        try:
            records = fetch_images()
        except Exception as e:
            self._set_busy(False, f"API error: {e}")
            return

        self._clear_left_list()

        if not records:
            self.selected_id = None
            self.selected_label_var.set("Selected: (none)")
            self._set_busy(False, "No images returned.")
            return

        thumb_max = (120, 90)

        for rec in records:
            row = ctk.CTkFrame(self.left_scroll, corner_radius=12)
            row.pack(fill="x", padx=8, pady=6)
            row.grid_columnconfigure(1, weight=1)

            ctk_img = None
            try:
                pil_img = decode_base64_to_pil(rec.base64Image)
                pil_img.thumbnail(thumb_max)
                ctk_img = ctk.CTkImage(light_image=pil_img, dark_image=pil_img, size=pil_img.size)
                self._thumb_images.append(ctk_img)
            except Exception:
                ctk_img = None

            thumb = ctk.CTkLabel(row, text="" if ctk_img else "(no preview)", image=ctk_img)
            thumb.grid(row=0, column=0, rowspan=2, padx=10, pady=10)

            info = ctk.CTkLabel(
                row,
                text=f"ID: {rec.id}\nUser: {rec.userId}\n{rec.timestamp}",
                justify="left",
                anchor="w",
            )
            info.grid(row=0, column=1, sticky="w", padx=(0, 10), pady=(10, 0))

            hint = ctk.CTkLabel(row, text="Click to select", text_color="#6b7280")
            hint.grid(row=1, column=1, sticky="w", padx=(0, 10), pady=(0, 10))

            def bind_click(widget, _id=rec.id):
                widget.bind("<Button-1>", lambda e: self._select_id(_id))

            bind_click(row)
            bind_click(thumb)
            bind_click(info)
            bind_click(hint)

            self._id_to_row[rec.id] = row
            self._records_by_id[rec.id] = rec
            self._apply_row_selected_style(row, selected=(rec.id == self.selected_id))

        if self.selected_id is not None and self.selected_id not in self._id_to_row:
            self.selected_id = None
            self.selected_label_var.set("Selected: (none)")

        self._set_busy(False, f"Loaded {len(records)} image(s).")

    # ---------------- Download all ----------------
    def download_all_images(self):
        self._set_busy(True, "Downloading all images as PNG...")

        try:
            records = fetch_images()

            if not records:
                self._set_busy(False, "No images to download.")
                return

            downloads_dir = Path.home() / "Downloads"
            downloads_dir.mkdir(parents=True, exist_ok=True)

            saved_count = 0

            for rec in records:
                try:
                    # Decode base64 -> bytes
                    raw_bytes = decode_base64_to_bytes(rec.base64Image)

                    # Load original image as OpenCV BGR image
                    image = cv2.imdecode(np.frombuffer(raw_bytes, np.uint8), cv2.IMREAD_COLOR)
                    if image is None:
                        raise ValueError("Invalid image bytes")

                    # Prepare image
                    prepared = prepare_image(image)

                    # Normalize prepared output into OpenCV BGR format
                    prepared_bgr = normalize_prepared_image(prepared)

                    # Convert OpenCV BGR -> PIL RGB
                    prepared_rgb = cv2.cvtColor(prepared_bgr, cv2.COLOR_BGR2RGB)
                    pil_img = Image.fromarray(prepared_rgb)

                    # Save as PNG
                    file_path = downloads_dir / f"fishtank_{rec.id}.png"
                    pil_img.save(file_path, "PNG")

                    saved_count += 1

                except Exception as e:
                    print(f"Failed to save image {rec.id}: {e}")

            self._set_busy(False, f"Downloaded {saved_count} PNG image(s) to {downloads_dir}")

        except Exception as e:
            self._set_busy(False, f"Download failed: {e}")

    # ---------------- Detect locally ----------------
    def detect_selected(self):
        if self.selected_id is None:
            self.status_var.set("Select an image on the left first.")
            return

        record = self._records_by_id.get(self.selected_id)
        if record is None:
            self.status_var.set("Selected image record not found.")
            return

        self._set_busy(True, f"Preparing and detecting fish for ID {record.id}...")

        try:
            pil_detected = detect_image_locally(record)

            max_w, max_h = 900, 650
            pil_detected.thumbnail((max_w, max_h))

            self._detected_ctk_image = ctk.CTkImage(
                light_image=pil_detected,
                dark_image=pil_detected,
                size=pil_detected.size,
            )

            self.detected_img_label.configure(text="", image=self._detected_ctk_image)
            self._set_busy(False, f"Detection complete for ID {record.id}.")
        except Exception as e:
            self._set_busy(False, f"Detection failed for ID {record.id}: {e}")

    # ---------------- Delete selected ----------------
    def delete_selected(self):
        if self.selected_id is None:
            self.status_var.set("Nothing selected to delete.")
            return

        image_id = self.selected_id
        self._set_busy(True, f"Deleting ID {image_id}...")

        try:
            delete_image(image_id)
        except Exception as e:
            self._set_busy(False, f"Delete failed: {e}")
            return

        self.selected_id = None
        self.selected_label_var.set("Selected: (none)")
        self.after(150, self.load_images)
        self._set_busy(False, f"Deleted ID {image_id}.")


# -----------------------------
# RUN
# -----------------------------
if __name__ == "__main__":
    ctk.set_appearance_mode("System")
    ctk.set_default_color_theme("blue")
    App().mainloop()