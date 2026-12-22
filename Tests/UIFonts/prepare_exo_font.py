"""Install the OFL Exo 2 italic font as a static ExtraBold (800) Unity face.

Run with: uv run --no-project --with fonttools python Tests/UIFonts/prepare_exo_font.py
"""
from pathlib import Path
from urllib.request import urlopen
import tempfile

from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont

ROOT = Path(__file__).resolve().parents[2]
DESTINATION = ROOT / "Assets/UI/MainMenu/Fonts/Exo2"
BASE = "https://raw.githubusercontent.com/google/fonts/main/ofl/exo2/"
DESTINATION.mkdir(parents=True, exist_ok=True)
variable = Path(tempfile.gettempdir()) / "opencode/Exo2-Italic-variable.ttf"
variable.write_bytes(urlopen(BASE + "Exo2-Italic%5Bwght%5D.ttf", timeout=60).read())
font = instantiateVariableFont(TTFont(variable), {"wght": 800}, inplace=True, updateFontNames=True)
assert "fvar" not in font and font["OS/2"].usWeightClass == 800
assert font["OS/2"].fsSelection & 1, "Use the real italic outlines."
font.save(DESTINATION / "Exo2-ExtraBoldItalic.ttf")
(DESTINATION / "OFL.txt").write_bytes(urlopen(BASE + "OFL.txt", timeout=60).read())
print("Installed:", font["name"].getDebugName(1), font["name"].getDebugName(2))
print("Static weight:", font["OS/2"].usWeightClass, "; italic angle:", font["post"].italicAngle)
