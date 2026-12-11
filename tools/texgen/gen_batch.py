#!/usr/bin/env python3
"""Batch driver for Aethelgard textures using the local Bilta Gilata1 generator.

Run with the system Python (CUDA torch):
  set PYTHONPATH=C:\\Users\\Dodik\\Desktop\\grafic\\src
  python tools/texgen/gen_batch.py tools/texgen/jobs_monsters.json

The job file is a JSON list of objects:
  {"output": "assets/sprites/monsters/rat.png",
   "prompt": "...", "mode": "character", "size": 64,
   "palette": "db32", "seed": 1001,
   "background": "transparent", "seamless": false}

Existing outputs are skipped so a batch is resumable.
"""
import json
import os
import sys
import time
from pathlib import Path

from bilta_gilata1 import generate

ROOT = Path(__file__).resolve().parents[2]


def main(jobs_file: str) -> None:
    jobs = json.loads(Path(jobs_file).read_text(encoding="utf-8"))
    ok = skipped = failed = 0
    t0 = time.time()
    for i, job in enumerate(jobs, 1):
        out = ROOT / job["output"]
        if out.exists() and out.stat().st_size > 0:
            skipped += 1
            print(f"[{i}/{len(jobs)}] skip {job['output']}", flush=True)
            continue
        try:
            r = generate(
                job["prompt"],
                output=out,
                palette=job.get("palette", "db32"),
                size=int(job.get("size", 64)),
                mode=job.get("mode", "character"),
                background=job.get("background", "transparent"),
                seed=job.get("seed"),
                quantize=job.get("quantize", "4bit"),
                seamless=bool(job.get("seamless", False)),
                cleanup=True,
                quality=True,
                quality_retries=1,
                on_progress=None,
            )
            ok += 1
            q = r.quality
            print(
                f"[{i}/{len(jobs)}] ok {job['output']} seed={r.seed} "
                f"colors={q.unique_colors if q else '?'} "
                f"edge={q.edge_ratio if q else '?'}",
                flush=True,
            )
        except Exception as exc:  # noqa: BLE001
            failed += 1
            print(f"[{i}/{len(jobs)}] FAIL {job['output']}: {exc}", flush=True)
    print(
        f"DONE ok={ok} skipped={skipped} failed={failed} "
        f"in {time.time() - t0:.0f}s",
        flush=True,
    )


if __name__ == "__main__":
    if len(sys.argv) != 2:
        print("usage: gen_batch.py <jobs.json>", file=sys.stderr)
        raise SystemExit(2)
    main(sys.argv[1])
