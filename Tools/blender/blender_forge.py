"""
Token-efficient CLI wrapper for integrating local Blender 5.x into The Crownless Warband.
Generates 4-frame horizontal sprite strips (UnitSpriteAnimationSet.cs) or single props/stills
directly from .blend / .glb / .fbx / .obj scenes via headless Blender + fast PIL pixel polish.
"""

import argparse
import glob
import json
import os
import shutil
import subprocess
import time

from PIL import Image


SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
RENDER_SCRIPT = os.path.join(SCRIPT_DIR, "render_crownless_sprite.py")


def find_blender_executable(explicit_path=None):
    if explicit_path and os.path.isfile(explicit_path):
        return explicit_path

    env_path = os.environ.get("BLENDER_EXE")
    if env_path and os.path.isfile(env_path):
        return env_path

    on_path = shutil.which("blender")
    if on_path:
        return on_path

    patterns = [
        r"C:\Program Files\Blender Foundation\Blender *\blender.exe",
        r"C:\Program Files (x86)\Blender Foundation\Blender *\blender.exe",
        r"D:\Program Files\Blender Foundation\Blender *\blender.exe",
        os.path.join(os.environ.get("LOCALAPPDATA", ""), "Programs", "Blender Foundation", "Blender *", "blender.exe"),
    ]
    matches = []
    for pat in patterns:
        matches.extend(glob.glob(pat))
    matches.sort(reverse=True)
    if matches:
        return matches[0]
    raise FileNotFoundError("blender.exe not found. Set BLENDER_EXE or pass --blender <path>.")


def stylize_pixel_frame(img, pixel_scale, max_colors, outline_dark):
    img = img.convert("RGBA")
    w, h = img.size

    if pixel_scale > 1:
        small_w = max(8, w // pixel_scale)
        small_h = max(8, h // pixel_scale)
        small = img.resize((small_w, small_h), Image.Resampling.BILINEAR)

        # Crisp alpha cutoff before optional quantization
        r, g, b, a = small.split()
        a_bin = a.point(lambda p: 255 if p >= 96 else 0)
        small_rgb = Image.merge("RGB", (r, g, b))
        if max_colors > 0:
            small_rgb = small_rgb.quantize(colors=max_colors, method=Image.Quantize.MEDIANCUT).convert("RGB")
        sr, sg, sb = small_rgb.split()
        small = Image.merge("RGBA", (sr, sg, sb, a_bin))

        if outline_dark:
            small = apply_1px_outline(small)

        return small.resize((w, h), Image.Resampling.NEAREST)

    if outline_dark:
        return apply_1px_outline(img)
    return img


def apply_1px_outline(img):
    w, h = img.size
    src = img.load()
    out = img.copy()
    dst = out.load()
    outline_col = (20, 18, 28, 255)

    for y in range(h):
        for x in range(w):
            if src[x, y][3] >= 128:
                continue
            has_opaque_neighbor = False
            for dx, dy in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                nx, ny = x + dx, y + dy
                if 0 <= nx < w and 0 <= ny < h and src[nx, ny][3] >= 128:
                    has_opaque_neighbor = True
                    break
            if has_opaque_neighbor:
                dst[x, y] = outline_col
    return out


def main():
    parser = argparse.ArgumentParser(description="Render Blender assets into Crownless Warband PNG formats")
    parser.add_argument("--blender", default=None, help="Explicit path to blender.exe")
    parser.add_argument("--blend", default=None, help="Path to input .blend file")
    parser.add_argument("--import-mesh", default=None, help="Path to .glb/.gltf/.fbx/.obj file")
    parser.add_argument("--demo", choices=["none", "unit", "prop"], default="none")
    parser.add_argument("--mode", choices=["unit_strip", "prop"], default="unit_strip")
    parser.add_argument("--output", required=True, help="Final output PNG path (4*W x H for unit_strip, W x H for prop)")
    parser.add_argument("--width", type=int, default=224, help="Single frame width (default 224)")
    parser.add_argument("--height", type=int, default=214, help="Single frame height (default 214)")
    parser.add_argument("--frames", type=int, default=4, help="Number of frames for unit_strip (default 4)")
    parser.add_argument("--frame-start", type=int, default=None)
    parser.add_argument("--frame-end", type=int, default=None)
    parser.add_argument("--facing", choices=["right", "left", "front", "isometric"], default="right")
    parser.add_argument("--auto-camera", action="store_true")
    parser.add_argument("--auto-light", action="store_true")
    parser.add_argument("--freestyle", action="store_true")
    parser.add_argument("--samples", type=int, default=16)
    parser.add_argument("--pixel-scale", type=int, default=2, help="Downscale factor for pixel art crispness (1=smooth HD)")
    parser.add_argument("--colors", type=int, default=32, help="Palette size when pixel-scale > 1 (0=no quantization)")
    parser.add_argument("--no-outline", action="store_true", help="Disable 1px pixel silhouette outline")
    parser.add_argument("--keep-frames", action="store_true", help="Keep raw intermediate rendered frames")
    args = parser.parse_args()

    t0 = time.time()
    blender_exe = find_blender_executable(args.blender)

    out_abs = os.path.abspath(args.output)
    out_dir = os.path.dirname(out_abs)
    os.makedirs(out_dir, exist_ok=True)
    raw_dir = os.path.join(out_dir, f"_tmp_{os.path.splitext(os.path.basename(out_abs))[0]}")
    if os.path.exists(raw_dir):
        shutil.rmtree(raw_dir)
    os.makedirs(raw_dir, exist_ok=True)

    cmd = [blender_exe, "--background"]
    if args.blend:
        cmd.append(os.path.abspath(args.blend))
    else:
        cmd.append("--factory-startup")

    cmd.extend([
        "--python-exit-code", "1",
        "--python", RENDER_SCRIPT,
        "--",
        "--output-dir", raw_dir,
        "--mode", args.mode,
        "--width", str(args.width),
        "--height", str(args.height),
        "--frames", str(args.frames),
        "--facing", args.facing,
        "--samples", str(args.samples),
        "--demo", args.demo,
    ])
    if args.import_mesh:
        cmd.extend(["--import-mesh", os.path.abspath(args.import_mesh)])
    if args.frame_start is not None:
        cmd.extend(["--frame-start", str(args.frame_start)])
    if args.frame_end is not None:
        cmd.extend(["--frame-end", str(args.frame_end)])
    if args.auto_camera:
        cmd.append("--auto-camera")
    if args.auto_light:
        cmd.append("--auto-light")
    if args.freestyle:
        cmd.append("--freestyle")

    proc = subprocess.run(cmd, capture_output=True, text=True)
    if proc.returncode != 0:
        raise RuntimeError(f"Blender failed (code {proc.returncode}):\n{proc.stdout}\n{proc.stderr}")

    frame_paths = sorted(glob.glob(os.path.join(raw_dir, "frame_*.png")))
    if not frame_paths:
        raise RuntimeError(f"No frames produced in {raw_dir}")

    processed = [
        stylize_pixel_frame(Image.open(p), args.pixel_scale, args.colors, not args.no_outline)
        for p in frame_paths
    ]

    if args.mode == "unit_strip":
        sheet = Image.new("RGBA", (args.width * len(processed), args.height), (0, 0, 0, 0))
        for i, fr in enumerate(processed):
            sheet.paste(fr, (i * args.width, 0))
        sheet.save(out_abs, "PNG")
        sheet_size = list(sheet.size)
    else:
        processed[0].save(out_abs, "PNG")
        sheet_size = list(processed[0].size)

    if not args.keep_frames:
        shutil.rmtree(raw_dir, ignore_errors=True)

    result = {
        "ok": True,
        "blender": blender_exe,
        "mode": args.mode,
        "output": out_abs,
        "frames": len(processed),
        "frame_size": [args.width, args.height],
        "sheet_size": sheet_size,
        "elapsed_s": round(time.time() - t0, 2),
    }
    print(json.dumps(result))


if __name__ == "__main__":
    main()
