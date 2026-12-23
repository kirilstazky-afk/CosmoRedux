from PIL import Image
import os

# Берём логотип, который уже лежит в корне репозитория
SRC = "file_00000000802482468db58ebf3a78cf59.png"
LOGO_OUT = "logo.png"
ICO_OUT = "app.ico"

if not os.path.exists(SRC):
    raise SystemExit(f"Source logo not found: {SRC}")

img = Image.open(SRC).convert("RGBA")

# logo.png (например, 512x512)
img.resize((512, 512), Image.LANCZOS).save(LOGO_OUT)

# app.ico (мульти-размер)
sizes = [(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)]
img.save(ICO_OUT, format="ICO", sizes=sizes)

print("Generated:", LOGO_OUT, ICO_OUT)
