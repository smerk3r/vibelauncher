from pathlib import Path
from PIL import Image, ImageDraw

out = Path("VibeLauncher/Assets")
out.mkdir(parents=True, exist_ok=True)
size = 256
im = Image.new("RGBA", (size, size), (15, 23, 18, 0))
d = ImageDraw.Draw(im)
d.rounded_rectangle((8, 8, 248, 248), radius=54, fill=(24, 39, 29, 255), outline=(104, 221, 130, 255), width=8)
d.rounded_rectangle((28, 28, 228, 228), radius=38, fill=(42, 75, 49, 255))
# Pixel-inspired green V mark
d.polygon([(54, 65), (91, 65), (128, 159), (165, 65), (202, 65), (145, 207), (111, 207)], fill=(111, 232, 139, 255))
d.rectangle((48, 42, 82, 52), fill=(183, 255, 195, 255))
d.rectangle((174, 42, 208, 52), fill=(183, 255, 195, 255))
im.save(out / "VibeLauncher.ico", format="ICO", sizes=[(256,256),(128,128),(64,64),(48,48),(32,32),(16,16)])
