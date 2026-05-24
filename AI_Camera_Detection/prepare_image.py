import cv2
import numpy as np


# ----------------------------
# FISHEYE CALIBRATION VALUES
# (matched to FishEyeGUI calibration tool)
# ----------------------------
FOCAL_SCALE = 1.2
K1 = -0.524
K2 =  0.206
K3 = -0.073
K4 =  0.018
BALANCE = 0.499

# Sensor/image dimensions (OV5642 @ 1600x1200)
IMAGE_W = 1600
IMAGE_H = 1200

# Focal length computed the same way as the GUI:
#   fx = width * focal_scale
_F = IMAGE_W * FOCAL_SCALE  # = 1920.0

# Camera intrinsic matrix
K_MAT = np.array([
    [_F,  0.0, IMAGE_W / 2.0],
    [0.0,  _F, IMAGE_H / 2.0],
    [0.0, 0.0,           1.0],
], dtype=np.float64)

# Fisheye distortion coefficients (k1-k4, OpenCV fisheye model)
D_MAT = np.array([
    [K1],
    [K2],
    [K3],
    [K4],
], dtype=np.float64)

# Pre-compute undistortion maps once at import time
_new_K = cv2.fisheye.estimateNewCameraMatrixForUndistortRectify(
    K_MAT, D_MAT,
    (IMAGE_W, IMAGE_H),
    np.eye(3),
    balance=BALANCE,
    new_size=(IMAGE_W, IMAGE_H),
)
_map1, _map2 = cv2.fisheye.initUndistortRectifyMap(
    K_MAT, D_MAT,
    np.eye(3),
    _new_K,
    (IMAGE_W, IMAGE_H),
    cv2.CV_16SC2,
)


def prepare_image(image: np.ndarray) -> np.ndarray:
    """
    Prepare image before detection:
      1. Undistort fisheye lens distortion
      2. Flip 180deg (camera is mounted upside down)
      3. Crop 10% from each side
    """
    # Step 1: Undistort
    undistorted = cv2.remap(
        image, _map1, _map2,
        interpolation=cv2.INTER_LINEAR,
        borderMode=cv2.BORDER_CONSTANT,
    )

    # Step 2: Flip 180deg
    flipped = cv2.flip(undistorted, -1)

    # Step 3: Crop 10% from each side
    h, w = flipped.shape[:2]
    top    = int(h * 0.07)
    bottom = int(h * 0.90)
    left   = int(w * 0.12)
    right  = int(w * 0.85)
    cropped = flipped[top:bottom, left:right]

    return cropped