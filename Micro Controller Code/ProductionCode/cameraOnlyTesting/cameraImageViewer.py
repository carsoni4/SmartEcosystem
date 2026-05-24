"""
ArduCAM Serial JPEG Viewer
--------------------------
Receives framed JPEG images from the Arduino sketch over Serial
and displays them live in a window using OpenCV.

Requirements:
    pip install pyserial opencv-python

Usage:
    python viewer.py                        # auto-detect port
    python viewer.py --port COM3            # Windows
    python viewer.py --port /dev/ttyUSB0   # Linux/Mac
    python viewer.py --port COM3 --baud 921600

Controls (while viewer window is focused):q
    S  — save current frame as PNG
    Q  — quit
    +  — increase brightness (for focusing in dim conditions)
    -  — decrease brightness
"""

import serial
import serial.tools.list_ports
import cv2
import numpy as np
import argparse
import struct
import sys
import time
from datetime import datetime

# Framing markers — must match Arduino sketch exactly
START_MARKER = bytes([0xFF, 0xAA, 0xBB, 0xCC])
END_MARKER   = bytes([0xFF, 0xFF, 0xDD, 0xEE])
HEADER_LEN   = 4 + 4  # start marker + 4-byte length

def find_arduino_port():
    """Try to auto-detect the Arduino serial port."""
    ports = serial.tools.list_ports.comports()
    for p in ports:
        desc = (p.description or "").lower()
        if any(k in desc for k in ["arduino", "ch340", "cp210", "ftdi", "uno"]):
            print(f"Auto-detected port: {p.device} ({p.description})")
            return p.device
    # Fall back to first available port
    if ports:
        print(f"No Arduino detected, using first port: {ports[0].device}")
        return ports[0].device
    return None

def read_exactly(ser, n, timeout=5.0):
    """Read exactly n bytes from serial, with timeout."""
    data = bytearray()
    deadline = time.time() + timeout
    while len(data) < n:
        if time.time() > deadline:
            raise TimeoutError(f"Timeout reading {n} bytes (got {len(data)})")
        chunk = ser.read(n - len(data))
        if chunk:
            data.extend(chunk)
    return bytes(data)

def sync_to_start_marker(ser):
    """Scan byte-by-byte until the 4-byte start marker is found."""
    buf = bytearray(4)
    # Seed the buffer
    try:
        initial = read_exactly(ser, 4, timeout=10)
        buf[:] = initial
    except TimeoutError:
        return False

    while True:
        if bytes(buf) == START_MARKER:
            return True
        # Shift left, read one new byte
        try:
            new_byte = read_exactly(ser, 1, timeout=5)
        except TimeoutError:
            return False
        buf[0:3] = buf[1:4]
        buf[3] = new_byte[0]

def receive_frame(ser):
    """
    Wait for and receive one complete JPEG frame.
    Returns raw JPEG bytes, or None on error.
    """
    # Sync to start marker
    if not sync_to_start_marker(ser):
        return None

    # Read 4-byte big-endian length
    try:
        len_bytes = read_exactly(ser, 4)
    except TimeoutError:
        return None
    img_len = struct.unpack(">I", len_bytes)[0]

    if img_len == 0 or img_len > 2_000_000:
        print(f"[warn] Suspicious frame length: {img_len}, re-syncing...")
        return None

    # Read JPEG data
    try:
        jpeg_data = read_exactly(ser, img_len, timeout=10)
    except TimeoutError:
        print("[warn] Timeout reading JPEG data")
        return None

    # Read and verify end marker
    try:
        end = read_exactly(ser, 4)
    except TimeoutError:
        print("[warn] Timeout reading end marker")
        return None

    if end != END_MARKER:
        print(f"[warn] Bad end marker: {end.hex()}, re-syncing...")
        return None

    return jpeg_data

def decode_jpeg(data):
    """Decode JPEG bytes to an OpenCV BGR image."""
    arr = np.frombuffer(data, dtype=np.uint8)
    img = cv2.imdecode(arr, cv2.IMREAD_COLOR)
    return img

def main():
    parser = argparse.ArgumentParser(description="ArduCAM Serial Viewer")
    parser.add_argument("--port", help="Serial port (e.g. COM3 or /dev/ttyUSB0)")
    parser.add_argument("--baud", type=int, default=921600)
    args = parser.parse_args()

    port = args.port or find_arduino_port()
    if port is None:
        print("ERROR: No serial port found. Plug in your Arduino and try again,")
        print("       or specify --port manually.")
        sys.exit(1)

    print(f"Opening {port} at {args.baud} baud...")
    try:
        ser = serial.Serial(port, args.baud, timeout=1)
    except serial.SerialException as e:
        print(f"ERROR: Could not open port: {e}")
        sys.exit(1)

    time.sleep(2)  # Let Arduino reset after serial connect
    ser.reset_input_buffer()

    # Wait for ready signal (optional, non-blocking)
    print("Waiting for camera ready...")
    deadline = time.time() + 10
    while time.time() < deadline:
        line = ser.readline().decode(errors="ignore").strip()
        if line:
            print(f"Arduino: {line}")
        if "CAM_READY" in line:
            break

    print("Starting live view. Press Q to quit, S to save frame.")
    cv2.namedWindow("ArduCAM Live", cv2.WINDOW_NORMAL)
    cv2.resizeWindow("ArduCAM Live", 800, 600)

    frame_count = 0
    fps_start = time.time()
    brightness = 0  # OpenCV addWeighted beta offset (-100 to +100)
    last_img = None

    while True:
        jpeg = receive_frame(ser)
        if jpeg is None:
            # Drain any garbage and retry
            ser.reset_input_buffer()
            continue

        img = decode_jpeg(jpeg)
        if img is None:
            print("[warn] Failed to decode JPEG frame")
            continue

        last_img = img.copy()
        frame_count += 1

        # FPS overlay
        elapsed = time.time() - fps_start
        fps = frame_count / elapsed if elapsed > 0 else 0

        # Apply brightness adjustment
        display = img.copy()
        if brightness != 0:
            display = cv2.convertScaleAbs(display, alpha=1.0, beta=brightness)

        # Draw overlay text
        h, w = display.shape[:2]
        cv2.putText(display, f"FPS: {fps:.1f}  Frames: {frame_count}",
                    (10, 20), cv2.FONT_HERSHEY_SIMPLEX, 0.5, (0, 255, 0), 1)
        cv2.putText(display, f"Size: {w}x{h}  JPEG: {len(jpeg)/1024:.1f}KB",
                    (10, 40), cv2.FONT_HERSHEY_SIMPLEX, 0.5, (0, 255, 0), 1)
        cv2.putText(display, f"Brightness: {brightness:+d}  [+/-] adjust  [S] save  [Q] quit",
                    (10, h - 10), cv2.FONT_HERSHEY_SIMPLEX, 0.45, (0, 200, 255), 1)

        cv2.imshow("ArduCAM Live", display)

        key = cv2.waitKey(1) & 0xFF
        if key == ord('q') or key == ord('Q'):
            print("Quitting.")
            break
        elif key == ord('s') or key == ord('S'):
            if last_img is not None:
                fname = f"frame_{datetime.now().strftime('%Y%m%d_%H%M%S')}.png"
                cv2.imwrite(fname, last_img)
                print(f"Saved: {fname}")
        elif key == ord('+') or key == ord('='):
            brightness = min(brightness + 10, 100)
        elif key == ord('-') or key == ord('_'):
            brightness = max(brightness - 10, -100)

    ser.close()
    cv2.destroyAllWindows()

if __name__ == "__main__":
    main()