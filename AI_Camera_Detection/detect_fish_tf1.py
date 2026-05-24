import os
import threading
from pathlib import Path
from typing import Tuple, Dict, Any

import cv2
import numpy as np
from ultralytics import YOLO

from prepare_image import prepare_image

# ----------------------------
# MODEL CONFIG
# ----------------------------
BASE = Path(__file__).resolve().parent

MODEL_PATH = Path(
    os.getenv(
        "MODEL_PATH",
        BASE / "fish_detection" / "fish_detection.pt"
    )
)

SCORE_THRESHOLD = float(os.getenv("SCORE_THRESHOLD", "0.3"))
BOX_THICKNESS = int(os.getenv("BOX_THICKNESS", "3"))

_model_lock = threading.Lock()
_model_instance = None


class YoloObjectDetector:
    def __init__(self, model_path: Path):
        if not model_path.exists():
            raise FileNotFoundError(f"Model not found: {model_path}")

        self.model = YOLO(str(model_path))
        self.lock = threading.Lock()

    def infer(self, image: np.ndarray, threshold: float):
        with self.lock:
            results = self.model.predict(
                source=image,
                conf=threshold,
                verbose=False
            )
        return results[0]


def get_detector() -> YoloObjectDetector:
    global _model_instance
    with _model_lock:
        if _model_instance is None:
            _model_instance = YoloObjectDetector(MODEL_PATH)
        return _model_instance


def detect_and_annotate_bytes(
    image_bytes: bytes,
    threshold: float = SCORE_THRESHOLD,
    jpeg_quality: int = 90,
) -> Tuple[bytes, Dict[str, Any]]:
    detector = get_detector()

    image = cv2.imdecode(np.frombuffer(image_bytes, np.uint8), cv2.IMREAD_COLOR)
    if image is None:
        raise ValueError("Invalid image bytes")

    image = prepare_image(image)

    result = detector.infer(image, threshold)

    annotated = image.copy()
    detections = 0
    max_score = 0.0

    if result.boxes is not None and len(result.boxes) > 0:
        boxes_xyxy = result.boxes.xyxy.cpu().numpy()
        scores = result.boxes.conf.cpu().numpy()
        classes = result.boxes.cls.cpu().numpy()

        for box, score, cls_id in zip(boxes_xyxy, scores, classes):
            x1, y1, x2, y2 = map(int, box)

            detections += 1
            max_score = max(max_score, float(score))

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

    ok, buf = cv2.imencode(".jpg", annotated, [cv2.IMWRITE_JPEG_QUALITY, jpeg_quality])
    if not ok:
        raise RuntimeError("Failed to encode JPEG")

    meta = {
        "detections": detections,
        "threshold": threshold,
        "max_score": max_score if detections > 0 else None,
        "model_path": str(MODEL_PATH),
    }

    return buf.tobytes(), meta