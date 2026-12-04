"""
Wrapper runner for create_kalvin_attack_12f.py:
- Runs headless Blender 5.x to build Kalvin_Attack_12f.blend and render 12 RGBA frames
- Builds:
  1) Smooth HD 12-frame horizontal strip: Kalvin_Attack_12f_hd_sheet.png
  2) Pixel-2D stylized 12-frame strip (matching Kalvin's 223x201 frame size + 1px outline): Kalvin_Attack_12f_pixel_sheet.png
  3) Numbered 4x3 contact sheet for fast frame-by-frame review: Kalvin_Attack_12f_contact.png
  4) Looping animated GIF preview (12 fps): Kalvin_Attack_12f_preview.gif
"""

import argparse
import glob
import json
import os
import subprocess
import time

from PIL import Image, ImageDraw

from blender_forge import apply_1px_outline, find_blender_executable, stylize_pixel_frame


SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
BLENDER_BUILDER = os.path.join(SCRIPT_DIR, "create_kalvin_attack_12f.py")


def build_contact_sheet(frames, cols=4, cell_pad=10):
    fw, fh = frames[0].size
    rows = (len(frames) + cols - 1) // cols
    sheet_w = cols * (fw + cell_pad) + cell_pad
    sheet_h = rows * (fh + 28 + cell_pad) + cell_pad
    canvas = Image.new("RGBA", (sheet_w, sheet_h), (24, 30, 42, 255))
    draw = ImageDraw.Draw(canvas)

    for idx, fr in enumerate(frames):
        r = idx // cols
        c = idx % cols
        x0 = cell_pad + c * (fw + cell_pad)
        y0 = cell_pad + r * (fh + 28 + cell_pad)
        draw.rectangle([x0, y0, x0 + fw - 1, y0 + fh + 22], fill=(38, 48, 66, 255), outline=(88, 112, 148, 255))
        canvas.paste(fr, (x0, y0 + 22), fr)
        draw.text((x0 + 8, y0 + 5), f"F{idx + 1:02d}", fill=(250, 210, 90, 255))

    return canvas


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--out-dir", default=r"ArtWorkspace\blender-kalvin")
    parser.add_argument("--frame-w", type=int, default=223)
    parser.add_argument("--frame-h", type=int, default=201)
    parser.add_argument("--samples", type=int, default=20)
    args = parser.parse_args()

    t0 = time.time()
    out_dir = os.path.abspath(args.out_dir)
    os.makedirs(out_dir, exist_ok=True)
    blender_exe = find_blender_executable()

    # Render at 2x resolution in Blender for clean supersampled edges, then stylize cleanly
    render_w = args.frame_w * 2
    render_h = args.frame_h * 2
    cmd = [
        blender_exe,
        "--background",
        "--factory-startup",
        "--python-exit-code", "1",
        "--python", BLENDER_BUILDER,
        "--",
        "--out-dir", out_dir,
        "--width", str(render_w),
        "--height", str(render_h),
        "--samples", str(args.samples),
    ]
    proc = subprocess.run(cmd, capture_output=True, text=True)
    if proc.returncode != 0:
        raise RuntimeError(f"Blender failed (code {proc.returncode}):\n{proc.stdout}\n{proc.stderr}")

    raw_paths = sorted(glob.glob(os.path.join(out_dir, "raw_frames", "frame_*.png")))
    if len(raw_paths) != 12:
        raise RuntimeError(f"Expected 12 raw frames, found {len(raw_paths)}")

    # 1. Smooth HD frames at target 223x201 (with crisp 1px dark rim)
    hd_frames = []
    px_frames = []
    for p in raw_paths:
        src = Image.open(p).convert("RGBA")
        hd_small = src.resize((args.frame_w, args.frame_h), Image.Resampling.LANCZOS)
        hd_frames.append(hd_small)

        # Pixel-2D finish (downscale x2 -> 40 colors -> 1px outline -> nearest back to 223x201)
        px = stylize_pixel_frame(hd_small, pixel_scale=2, max_colors=40, outline_dark=True)
        px_frames.append(px)

    # Save horizontal 12-frame sprite sheets (12 * 223 = 2676 x 201)
    hd_sheet = Image.new("RGBA", (args.frame_w * 12, args.frame_h), (0, 0, 0, 0))
    px_sheet = Image.new("RGBA", (args.frame_w * 12, args.frame_h), (0, 0, 0, 0))
    for i in range(12):
        hd_sheet.paste(hd_frames[i], (i * args.frame_w, 0))
        px_sheet.paste(px_frames[i], (i * args.frame_w, 0))

    hd_sheet_path = os.path.join(out_dir, "Kalvin_Attack_12f_hd_sheet.png")
    px_sheet_path = os.path.join(out_dir, "Kalvin_Attack_12f_pixel_sheet.png")
    hd_sheet.save(hd_sheet_path, "PNG")
    px_sheet.save(px_sheet_path, "PNG")

    # Save 4x3 labeled contact sheets (pixel & hd) for quick visual inspection
    contact_px = build_contact_sheet(px_frames, cols=4)
    contact_path = os.path.join(out_dir, "Kalvin_Attack_12f_contact.png")
    contact_px.save(contact_path, "PNG")

    # Save looping animated GIF (composited on clean dark slate bg for universal player support, 100ms/frame = ~10fps)
    gif_frames = []
    for fr in px_frames:
        bg = Image.new("RGBA", (args.frame_w * 2, args.frame_h * 2), (26, 34, 48, 255))
        fg = fr.resize((args.frame_w * 2, args.frame_h * 2), Image.Resampling.NEAREST)
        bg.paste(fg, (0, 0), fg)
        gif_frames.append(bg.convert("P", palette=Image.Palette.ADAPTIVE, colors=128))
    gif_path = os.path.join(out_dir, "Kalvin_Attack_12f_preview.gif")
    gif_frames[0].save(
        gif_path,
        save_all=True,
        append_images=gif_frames[1:],
        duration=95,
        loop=0,
    )

    print(json.dumps({
        "ok": True,
        "blend": os.path.join(out_dir, "Kalvin_Attack_12f.blend"),
        "pixel_sheet": px_sheet_path,
        "hd_sheet": hd_sheet_path,
        "contact": contact_path,
        "gif": gif_path,
        "frames": 12,
        "frame_size": [args.frame_w, args.frame_h],
        "sheet_size": [args.frame_w * 12, args.frame_h],
        "elapsed_s": round(time.time() - t0, 2),
    }))


if __name__ == "__main__":
    main()
