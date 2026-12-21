#!/usr/bin/env python3
"""Builds the README GIF from the frames `npm run docs:media` captures. Needs Pillow."""
import sys
from pathlib import Path

from PIL import Image

WIDTH = 960
FRAME_MS = 1400
LAST_FRAME_MS = 3000


def main(frames_dir: str, output: str) -> None:
    paths = sorted(Path(frames_dir).glob("*.png"))
    if not paths:
        sys.exit(f"No frames in {frames_dir}")

    frames = []
    for path in paths:
        image = Image.open(path).convert("RGB")
        height = round(image.height * WIDTH / image.width)
        frames.append(image.resize((WIDTH, height), Image.LANCZOS).quantize(colors=128, dither=Image.Dither.NONE))

    durations = [FRAME_MS] * (len(frames) - 1) + [LAST_FRAME_MS]
    frames[0].save(output, save_all=True, append_images=frames[1:], duration=durations, loop=0, optimize=True)
    print(f"{output}: {len(frames)} frames, {Path(output).stat().st_size // 1024} KB")


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit("usage: make-readme-gif.py <frames-dir> <output.gif>")
    main(sys.argv[1], sys.argv[2])
