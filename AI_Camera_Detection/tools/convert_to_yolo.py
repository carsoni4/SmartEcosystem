import json
import os
from urllib.parse import urlparse, unquote

JSON_PATH = "project_2.json"
OUTPUT_LABELS = "../fish_detection/labels/train"

os.makedirs(OUTPUT_LABELS, exist_ok=True)

with open(JSON_PATH, "r", encoding="utf-8") as f:
    data = json.load(f)

for item in data:
    image_url = item["data"]["image"]

    parsed = urlparse(image_url)
    raw_filename = os.path.basename(unquote(parsed.path))

    no_ext = os.path.splitext(raw_filename)[0] 

    # Remove random prefix before first dash
    if "-" in no_ext:
        clean_name = no_ext.split("-", 1)[1]
    else:
        clean_name = no_ext    

    label_file = os.path.join(OUTPUT_LABELS, clean_name + ".txt")

    with open(label_file, "w", encoding="utf-8") as f_out:
        wrote_box = False

        for ann in item.get("annotations", []):
            for result in ann.get("result", []):
                if result.get("type") != "rectanglelabels":
                    continue

                value = result["value"]

                x = value["x"] / 100.0
                y = value["y"] / 100.0
                w = value["width"] / 100.0
                h = value["height"] / 100.0

                x_center = x + w / 2.0
                y_center = y + h / 2.0

                # class 0 for now
                f_out.write(f"0 {x_center:.6f} {y_center:.6f} {w:.6f} {h:.6f}\n")
                wrote_box = True

    if wrote_box:
        print(f"Created: {clean_name}.txt")
    else:
        print(f"Created empty label: {clean_name}.txt")

print("DONE")