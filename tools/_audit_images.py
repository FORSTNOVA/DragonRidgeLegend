#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""tools/_audit_images.py — 图片资源体积审计（一次性工具，2026-12-14 优化审查产物）

用途：逐张解码 StreamingAssets/assets/images 下的 PNG，统计尺寸/色彩模式/体积，
      并预估转 WebP、转 512px WebP、转 512px 渐进 JPEG 后各自的体积，用于判断
      "这些图是不是被过采样了、压到多少合适"。

用法：
    python tools/_audit_images.py                      # 默认审 images/，只打印
    python tools/_audit_images.py --root <目录>         # 指定目录
    python tools/_audit_images.py --json out.json       # 额外把逐张明细写成 JSON

依赖：Pillow（pip install pillow）
"""
import argparse
import io
import json
import os
import sys
from collections import Counter, defaultdict

try:
    from PIL import Image
except ImportError:
    sys.exit("需要 Pillow：pip install pillow")

HERE = os.path.dirname(os.path.abspath(__file__))
DEFAULT_ROOT = os.path.join(
    HERE, "..", "DragonRidgeLegend_Data", "StreamingAssets", "assets", "images"
)


def mb(n):
    return n / 1048576.0


def audit(root, out_json=None):
    root = os.path.abspath(root)
    if not os.path.isdir(root):
        sys.exit("目录不存在: %s" % root)

    rows = []
    for dirpath, _dirnames, filenames in os.walk(root):
        for fn in filenames:
            if not fn.lower().endswith(".png"):
                continue
            p = os.path.join(dirpath, fn)
            rel = os.path.relpath(p, root)
            size = os.path.getsize(p)
            try:
                im = Image.open(p)
                w, h = im.size
                mode = im.mode
                im.load()
            except Exception as exc:  # noqa: BLE001
                rows.append({"rel": rel, "err": str(exc), "bytes": size})
                continue

            webp_full = webp512 = jpg512 = None
            try:
                rgb = im.convert("RGB")
                buf = io.BytesIO()
                rgb.save(buf, "WEBP", quality=85, method=4)
                webp_full = buf.tell()

                small = rgb.copy()
                small.thumbnail((512, 512), Image.LANCZOS)
                buf = io.BytesIO()
                small.save(buf, "WEBP", quality=82, method=4)
                webp512 = buf.tell()
                buf = io.BytesIO()
                small.save(buf, "JPEG", quality=82, optimize=True, progressive=True)
                jpg512 = buf.tell()
            except Exception:  # noqa: BLE001
                pass

            rows.append({
                "rel": rel, "bytes": size, "w": w, "h": h, "mode": mode,
                "webp_full": webp_full, "webp512": webp512, "jpg512": jpg512,
            })

    if not rows:
        print("没有找到 PNG")
        return rows

    total = sum(r["bytes"] for r in rows)
    print("files: %d  total: %s (%.2f MB)" % (len(rows), total, mb(total)))
    print("modes:", Counter(r.get("mode") for r in rows))
    print("dims :", Counter((r.get("w"), r.get("h")) for r in rows).most_common(10))

    def s(key):
        return sum(r.get(key) or 0 for r in rows)

    print("webp full-res total: %8.2f MB (%5.1f%%)" % (mb(s("webp_full")), 100.0 * s("webp_full") / total))
    print("webp 512  total:     %8.2f MB (%5.1f%%)" % (mb(s("webp512")), 100.0 * s("webp512") / total))
    print("jpg  512  total:     %8.2f MB (%5.1f%%)" % (mb(s("jpg512")), 100.0 * s("jpg512") / total))

    per_dir = defaultdict(lambda: [0, 0, 0])
    for r in rows:
        k = os.path.dirname(r["rel"]) or "."
        per_dir[k][0] += r["bytes"]
        per_dir[k][1] += r.get("webp512") or 0
        per_dir[k][2] += 1
    print("\nper-dir: current MB -> webp512 MB (count)")
    for k, v in sorted(per_dir.items(), key=lambda x: -x[1][0]):
        print("  %-14s %8.2f  ->  %6.2f  (%d)" % (k, mb(v[0]), mb(v[1]), v[2]))

    rows.sort(key=lambda r: -r["bytes"])
    print("\nTop 10 individual:")
    for r in rows[:10]:
        print("  %-40s %6.2fMB %sx%s %s -> webp512 %.2fMB" % (
            r["rel"], mb(r["bytes"]), r.get("w"), r.get("h"), r.get("mode"),
            mb(r.get("webp512") or 0)))

    if out_json:
        with open(out_json, "w", encoding="utf-8") as fh:
            json.dump(rows, fh, ensure_ascii=False, indent=1)
        print("\nwrote %s" % out_json)
    return rows


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--root", default=DEFAULT_ROOT, help="要审计的图片目录")
    ap.add_argument("--json", default=None, help="逐张明细输出路径")
    args = ap.parse_args()
    audit(args.root, args.json)


if __name__ == "__main__":
    main()
