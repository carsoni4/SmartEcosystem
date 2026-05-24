import base64
import io
import tkinter as tk
from tkinter import ttk, messagebox, filedialog

import cv2
import requests
import numpy as np
from PIL import Image, ImageTk, ImageFile

ImageFile.LOAD_TRUNCATED_IMAGES = True

ASP_API_BASE = "https://fishtankisu.duckdns.org"
HTTP_TIMEOUT = 30.0
THUMB_SIZE = (140, 140)
PREVIEW_MAX_SIZE = (950, 700)
AUTH_VALUE = "AdenSecretPassword"


def auth_headers():
    return {"Authorization": AUTH_VALUE}


def decode_base64_to_pil(b64_string: str) -> Image.Image:
    if not b64_string:
        raise ValueError("Empty base64 string")

    if "," in b64_string and "base64" in b64_string[:60].lower():
        b64_string = b64_string.split(",", 1)[1]

    missing_padding = (-len(b64_string)) % 4
    if missing_padding:
        b64_string += "=" * missing_padding

    raw = base64.b64decode(b64_string)
    img = Image.open(io.BytesIO(raw))
    img.load()

    if img.mode not in ("RGB", "RGBA"):
        img = img.convert("RGB")

    return img


def pil_to_cv2(pil_img: Image.Image):
    rgb = pil_img.convert("RGB")
    return cv2.cvtColor(np.array(rgb), cv2.COLOR_RGB2BGR)


def fit_pil_image(image: Image.Image, max_size):
    img = image.copy()
    img.thumbnail(max_size, Image.LANCZOS)
    return img


def build_default_k(width: int, height: int, focal_scale: float):
    fx = width * focal_scale
    fy = width * focal_scale
    cx = width / 2.0
    cy = height / 2.0

    return np.array(
        [
            [fx, 0, cx],
            [0, fy, cy],
            [0, 0, 1],
        ],
        dtype=np.float64,
    )


def undo_fisheye(
    cv_img,
    focal_scale=0.55,
    k1=-0.25,
    k2=0.05,
    k3=0.0,
    k4=0.0,
    balance=0.0,
):
    h, w = cv_img.shape[:2]
    dim = (w, h)

    K = build_default_k(w, h, focal_scale=focal_scale)
    D = np.array([[k1], [k2], [k3], [k4]], dtype=np.float64)

    new_K = cv2.fisheye.estimateNewCameraMatrixForUndistortRectify(
        K, D, dim, np.eye(3), balance=balance, new_size=dim
    )

    map1, map2 = cv2.fisheye.initUndistortRectifyMap(
        K, D, np.eye(3), new_K, dim, cv2.CV_16SC2
    )

    undistorted = cv2.remap(
        cv_img,
        map1,
        map2,
        interpolation=cv2.INTER_LINEAR,
        borderMode=cv2.BORDER_CONSTANT,
    )

    return undistorted


class FishEyeGUI:
    def __init__(self, root):
        self.root = root
        self.root.title("Fish Eye Undo Tool")
        self.root.geometry("1450x860")

        self.images = []
        self.selected_index = None
        self.current_original_cv = None
        self.current_corrected_cv = None

        self.thumb_refs = []
        self.preview_ref = None

        self.build_ui()
        self.load_images()

    def build_ui(self):
        main = ttk.Panedwindow(self.root, orient=tk.HORIZONTAL)
        main.pack(fill=tk.BOTH, expand=True)

        left_frame = ttk.Frame(main, width=320)
        right_frame = ttk.Frame(main)

        main.add(left_frame, weight=1)
        main.add(right_frame, weight=4)

        ttk.Label(left_frame, text="Images", font=("Segoe UI", 12, "bold")).pack(
            anchor="w", padx=10, pady=(10, 5)
        )

        top_left = ttk.Frame(left_frame)
        top_left.pack(fill=tk.X, padx=10, pady=(0, 8))

        ttk.Button(top_left, text="Refresh Images", command=self.load_images).pack(
            side=tk.LEFT
        )

        self.status_var = tk.StringVar(value="Ready")
        ttk.Label(left_frame, textvariable=self.status_var, wraplength=280).pack(
            anchor="w", padx=10, pady=(0, 8)
        )

        self.thumb_canvas = tk.Canvas(left_frame, highlightthickness=0)
        self.thumb_scroll = ttk.Scrollbar(
            left_frame, orient="vertical", command=self.thumb_canvas.yview
        )
        self.thumb_container = ttk.Frame(self.thumb_canvas)

        self.thumb_container.bind(
            "<Configure>",
            lambda e: self.thumb_canvas.configure(
                scrollregion=self.thumb_canvas.bbox("all")
            ),
        )

        self.thumb_canvas.create_window((0, 0), window=self.thumb_container, anchor="nw")
        self.thumb_canvas.configure(yscrollcommand=self.thumb_scroll.set)

        self.thumb_canvas.pack(
            side=tk.LEFT, fill=tk.BOTH, expand=True, padx=(10, 0), pady=(0, 10)
        )
        self.thumb_scroll.pack(
            side=tk.RIGHT, fill=tk.Y, padx=(0, 10), pady=(0, 10)
        )

        controls = ttk.Frame(right_frame)
        controls.pack(fill=tk.X, padx=10, pady=10)

        ttk.Button(
            controls, text="Undo Fish Eye", command=self.apply_undo_fisheye
        ).grid(row=0, column=0, padx=5, pady=5)

        ttk.Button(
            controls, text="Flip Image (Upside Down)", command=self.flip_image
        ).grid(row=0, column=1, padx=5, pady=5)

        ttk.Button(
            controls, text="Reset Preview", command=self.reset_preview
        ).grid(row=0, column=2, padx=5, pady=5)

        ttk.Button(
            controls, text="Save Corrected Image", command=self.save_corrected
        ).grid(row=0, column=3, padx=5, pady=5)

        sliders = ttk.LabelFrame(right_frame, text="Correction Settings")
        sliders.pack(fill=tk.X, padx=10, pady=(0, 10))

        self.focal_scale_var = tk.DoubleVar(value=0.55)
        self.k1_var = tk.DoubleVar(value=-0.25)
        self.k2_var = tk.DoubleVar(value=0.05)
        self.k3_var = tk.DoubleVar(value=0.0)
        self.k4_var = tk.DoubleVar(value=0.0)
        self.balance_var = tk.DoubleVar(value=0.0)

        self.add_slider(sliders, "Focal Scale", self.focal_scale_var, 0.20, 1.20, 0)
        self.add_slider(sliders, "k1", self.k1_var, -1.00, 1.00, 1)
        self.add_slider(sliders, "k2", self.k2_var, -1.00, 1.00, 2)
        self.add_slider(sliders, "k3", self.k3_var, -1.00, 1.00, 3)
        self.add_slider(sliders, "k4", self.k4_var, -1.00, 1.00, 4)
        self.add_slider(sliders, "Balance", self.balance_var, 0.00, 1.00, 5)

        preview_frame = ttk.LabelFrame(right_frame, text="Preview")
        preview_frame.pack(fill=tk.BOTH, expand=True, padx=10, pady=(0, 10))

        self.preview_label = ttk.Label(preview_frame, anchor="center")
        self.preview_label.pack(fill=tk.BOTH, expand=True, padx=10, pady=10)

    def add_slider(self, parent, label, variable, frm, to, row):
        ttk.Label(parent, text=label).grid(row=row, column=0, sticky="w", padx=8, pady=4)

        scale = ttk.Scale(parent, variable=variable, from_=frm, to=to, orient="horizontal")
        scale.grid(row=row, column=1, sticky="ew", padx=8, pady=4)

        value_label = ttk.Label(parent, width=8)
        value_label.grid(row=row, column=2, sticky="e", padx=8, pady=4)

        parent.columnconfigure(1, weight=1)

        def update_label(*_):
            value_label.config(text=f"{variable.get():.3f}")

        variable.trace_add("write", update_label)
        update_label()

    def load_images(self):
        self.status_var.set("Loading images...")
        self.root.update_idletasks()

        try:
            url = f"{ASP_API_BASE}/api/image/getAllPlain"

            resp = requests.get(
                url,
                headers=auth_headers(),
                timeout=HTTP_TIMEOUT,
                verify=False,
            )
            resp.raise_for_status()
            payload = resp.json()

            if isinstance(payload, list):
                items = payload
            elif isinstance(payload, dict) and "$values" in payload:
                items = payload["$values"]
            elif isinstance(payload, dict) and "data" in payload and isinstance(payload["data"], list):
                items = payload["data"]
            else:
                raise RuntimeError("Unexpected response format from getAllPlain")

            self.images.clear()
            self.thumb_refs.clear()
            self.selected_index = None
            self.current_original_cv = None
            self.current_corrected_cv = None
            self.preview_label.configure(image="")
            self.preview_ref = None

            loaded = 0
            skipped = 0

            for idx, item in enumerate(items):
                try:
                    if not isinstance(item, dict):
                        skipped += 1
                        continue

                    image_id = item.get("id", item.get("Id", idx))
                    b64 = (
                        item.get("base64Image")
                        or item.get("Base64Image")
                        or item.get("imageBase64")
                        or item.get("ImageBase64")
                    )

                    if not b64:
                        skipped += 1
                        continue

                    pil_img = decode_base64_to_pil(b64)

                    thumb = pil_img.copy()
                    thumb.thumbnail(THUMB_SIZE, Image.LANCZOS)
                    thumb_tk = ImageTk.PhotoImage(thumb)

                    cv_img = pil_to_cv2(pil_img)

                    self.images.append(
                        {
                            "id": image_id,
                            "pil": pil_img,
                            "cv_img": cv_img,
                            "thumb_tk": thumb_tk,
                        }
                    )

                    self.thumb_refs.append(thumb_tk)
                    loaded += 1

                except Exception as item_error:
                    print(f"Skipping image at index {idx}: {item_error}")
                    skipped += 1

            self.render_thumbnails()
            self.status_var.set(f"Loaded {loaded} images. Skipped {skipped}.")

        except Exception as e:
            self.status_var.set("Failed to load images.")
            messagebox.showerror("Load Error", str(e))

    def render_thumbnails(self):
        for child in self.thumb_container.winfo_children():
            child.destroy()

        for idx, item in enumerate(self.images):
            frame = ttk.Frame(self.thumb_container, padding=6)
            frame.pack(fill=tk.X, padx=4, pady=4)

            btn = ttk.Button(
                frame,
                image=item["thumb_tk"],
                command=lambda i=idx: self.select_image(i),
            )
            btn.image = item["thumb_tk"]
            btn.pack()

            ttk.Label(frame, text=f"ID: {item['id']}").pack(pady=(4, 0))

    def select_image(self, index):
        self.selected_index = index
        self.current_original_cv = self.images[index]["cv_img"].copy()
        self.current_corrected_cv = None
        self.show_cv_preview(self.current_original_cv)
        self.status_var.set(f"Selected image ID {self.images[index]['id']}")

    def show_cv_preview(self, cv_img):
        rgb = cv2.cvtColor(cv_img, cv2.COLOR_BGR2RGB)
        pil_img = Image.fromarray(rgb)
        pil_img.thumbnail(PREVIEW_MAX_SIZE, Image.LANCZOS)
        self.preview_ref = ImageTk.PhotoImage(pil_img)
        self.preview_label.configure(image=self.preview_ref)
        self.preview_label.image = self.preview_ref

    def apply_undo_fisheye(self):
        if self.selected_index is None or self.current_original_cv is None:
            messagebox.showwarning("No Image Selected", "Please click an image first.")
            return

        try:
            source_img = (
                self.current_corrected_cv
                if self.current_corrected_cv is not None
                else self.current_original_cv
            )

            corrected = undo_fisheye(
                source_img,
                focal_scale=self.focal_scale_var.get(),
                k1=self.k1_var.get(),
                k2=self.k2_var.get(),
                k3=self.k3_var.get(),
                k4=self.k4_var.get(),
                balance=self.balance_var.get(),
            )

            self.current_corrected_cv = corrected
            self.show_cv_preview(corrected)

            image_id = self.images[self.selected_index]["id"]
            self.status_var.set(f"Undo fish eye applied to image ID {image_id}")

        except Exception as e:
            messagebox.showerror("Processing Error", str(e))

    def flip_image(self):
        if self.selected_index is None or self.current_original_cv is None:
            messagebox.showwarning("No Image Selected", "Please click an image first.")
            return

        try:
            if self.current_corrected_cv is not None:
                flipped = cv2.flip(self.current_corrected_cv, 0)
                self.current_corrected_cv = flipped
                self.show_cv_preview(self.current_corrected_cv)
            else:
                flipped = cv2.flip(self.current_original_cv, 0)
                self.current_original_cv = flipped
                self.show_cv_preview(self.current_original_cv)

            image_id = self.images[self.selected_index]["id"]
            self.status_var.set(f"Image ID {image_id} flipped upside down")

        except Exception as e:
            messagebox.showerror("Flip Error", str(e))

    def reset_preview(self):
        if self.current_original_cv is None:
            return

        self.current_corrected_cv = None
        self.show_cv_preview(self.current_original_cv)
        self.status_var.set("Preview reset to original image.")

    def save_corrected(self):
        image_to_save = self.current_corrected_cv or self.current_original_cv

        if image_to_save is None:
            messagebox.showwarning("Nothing to Save", "Please select and process an image first.")
            return

        image_id = (
            self.images[self.selected_index]["id"]
            if self.selected_index is not None
            else "unknown"
        )

        if self.current_corrected_cv is not None:
            default_name = f"image_{image_id}_undistorted.jpg"
        else:
            default_name = f"image_{image_id}_flipped.jpg"

        path = filedialog.asksaveasfilename(
            defaultextension=".jpg",
            initialfile=default_name,
            filetypes=[
                ("JPEG image", "*.jpg *.jpeg"),
                ("PNG image", "*.png"),
                ("All files", "*.*"),
            ],
        )

        if not path:
            return

        try:
            success = cv2.imwrite(path, image_to_save)
            if not success:
                raise RuntimeError("cv2.imwrite returned False")

            self.status_var.set(f"Saved image to {path}")
            messagebox.showinfo("Saved", f"Saved image to:\n{path}")

        except Exception as e:
            messagebox.showerror("Save Error", str(e))


if __name__ == "__main__":
    root = tk.Tk()
    app = FishEyeGUI(root)
    root.mainloop()