"""Extract a sky-free mountain card from the supplied menu reference.

Usage: uv run --with pillow --with numpy --with opencv-python python
       ArtSource/BuildAnnapurnaBillboard.py <reference.png>
Only the new texture is written; no existing scene artwork is modified.
"""

import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image


ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / "Assets/UI/MainMenu/Annapurna"


def build(source):
    rgb = np.asarray(Image.open(source).convert("RGB")).copy()
    # Trace only the mountain band. Original foreground, sky and menu are
    # excluded, not painted over or carried into the transparent billboard.
    x0, y0, x1, y1 = 550, 130, 1681, 350
    crop = rgb[y0:y1, x0:x1].copy()
    h, w = crop.shape[:2]
    yy, xx = np.mgrid[:h, :w]
    world_x = xx + x0
    world_y = yy + y0

    # Remove the reference's utility pole, crossbar and cables before masking.
    repair = np.zeros((h, w), np.uint8)
    for a, b, width in [
        ((748, 203), (751, 350), 18),
        ((713, 230), (783, 236), 15),
        ((752, 211), (1007, 300), 4),
        ((752, 220), (998, 310), 4),
        ((751, 232), (1002, 320), 4),
        ((751, 243), (1004, 328), 4),
        ((620, 240), (747, 211), 4),
        ((550, 265), (747, 220), 4),
        ((621, 279), (748, 242), 4),
    ]:
        cv2.line(repair, (a[0] - x0, a[1] - y0), (b[0] - x0, b[1] - y0), 255, width)
    cv2.rectangle(repair, (727 - x0, 203 - y0), (773 - x0, h - 1), 255, -1)
    cv2.rectangle(repair, (708 - x0, 221 - y0), (791 - x0, 247 - y0), 255, -1)
    cables = ((crop[:, :, 1] < 115) & (crop[:, :, 2] < 135) &
              (world_x < 1005) & (world_y > 202)).astype(np.uint8) * 255
    repair |= cv2.dilate(cables, np.ones((5, 5), np.uint8))
    crop = cv2.inpaint(crop, repair, 6, cv2.INPAINT_NS)

    # Upper contour anchors follow the actual snowy skyline, not a broad
    # rectangle or a chroma key that would eat the shaded snow faces.
    skyline = np.array([
        (550, 226), (561, 218), (575, 213), (584, 204), (598, 198),
        (610, 182), (621, 182), (631, 174), (644, 174), (658, 166),
        (672, 165), (684, 158), (696, 157), (708, 161), (721, 164),
        (735, 176), (748, 179), (760, 183), (775, 183), (785, 181),
        (798, 187), (815, 203), (827, 212), (840, 203), (850, 205),
        (866, 219), (879, 213), (895, 198), (907, 207), (920, 212),
        (933, 224), (942, 227), (950, 221), (959, 227), (969, 239),
        (983, 244), (1005, 234), (1022, 226), (1044, 216), (1063, 204),
        (1081, 189), (1098, 173), (1110, 159), (1122, 150), (1131, 140),
        (1141, 154), (1153, 168), (1162, 162), (1172, 180), (1181, 194),
        (1197, 198), (1212, 210), (1228, 215), (1244, 206), (1264, 197),
        (1280, 196), (1299, 189), (1310, 200), (1326, 204), (1345, 213),
        (1357, 191), (1370, 201), (1385, 205), (1397, 198), (1414, 192),
        (1434, 184), (1453, 178), (1472, 166), (1486, 173), (1500, 178),
        (1518, 179), (1530, 183), (1544, 181), (1554, 193), (1569, 203),
        (1581, 218), (1596, 209), (1610, 201), (1623, 209), (1637, 216),
        (1653, 205), (1665, 215), (1680, 219),
    ], dtype=float)
    top = np.interp(np.arange(w) + x0, skyline[:, 0], skyline[:, 1])

    # The lower contour stays above every tree and green hill in the source.
    # This hidden skirt feathers into the existing 3D hills, not a baked
    # duplicate foreground. It also excludes the pole's banner completely.
    bottom = np.array([
        (550, 260), (620, 276), (700, 300), (716, 313),
        (735, 313), (780, 282), (811, 292), (865, 325),
        (940, 331), (985, 298), (1020, 278), (1047, 275),
        (1084, 281), (1121, 300), (1168, 319), (1206, 324),
        (1250, 315), (1295, 304), (1350, 310), (1381, 321),
        (1420, 316), (1466, 304), (1516, 312), (1562, 296),
        (1613, 279), (1645, 268), (1680, 263),
    ], dtype=float)
    foot = np.interp(np.arange(w) + x0, bottom[:, 0], bottom[:, 1])
    for x in range(w):
        green = np.flatnonzero(
            (rgb[y0:y1, x + x0, 1].astype(float) >
             rgb[y0:y1, x + x0, 2].astype(float) * .95) &
            (rgb[y0:y1, x + x0, 1].astype(float) >
             rgb[y0:y1, x + x0, 0].astype(float) * 1.05) &
            (np.arange(h) + y0 > 260)
        )
        if len(green):
            foot[x] = min(foot[x], y0 + green[0] - 3)
    alpha = np.clip(world_y - top[None, :] + 0.5, 0, 1)
    alpha *= np.clip((foot[None, :] - world_y) / 12, 0, 1)
    # The reference's left tree overlaps the cropped mountain edge. Fade this
    # short hidden end rather than include a green/black seam on the skyline.
    alpha *= np.clip((world_x - x0) / 38, 0, 1)
    alpha *= np.clip((x1 - 1 - world_x) / 16, 0, 1)

    # Dilate RGB underneath transparent pixels so trilinear filtering and
    # mipmaps never interpolate a blue-sky or dark matte halo into the ridge.
    valid = (alpha > 0.05).astype(np.uint8)
    _, indices = cv2.distanceTransformWithLabels(
        1 - valid, cv2.DIST_L2, 5, labelType=cv2.DIST_LABEL_PIXEL
    )
    palette = crop[valid > 0]
    if len(palette):
        crop[valid == 0] = palette[np.maximum(0, indices[valid == 0] - 1)]
    rgba = np.dstack((crop, np.rint(alpha * 255).astype(np.uint8)))
    OUTPUT.mkdir(parents=True, exist_ok=True)
    # Keep the source detail, without pretending that an upscale adds detail.
    Image.fromarray(rgba).save(OUTPUT / "Annapurna skyline.png")
    print(f"Saved transparent mountain cutout: {w} x {h}")


if __name__ == "__main__":
    build(sys.argv[1])
