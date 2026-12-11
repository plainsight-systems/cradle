#!/usr/bin/env python3
"""Download Cradle's pinned Qwen3 tokenizer files. Python 3.11+, no packages required."""

import argparse
import hashlib
from pathlib import Path
import sys
import tempfile
from urllib.error import URLError
from urllib.request import urlopen

ROOT = Path(__file__).resolve().parents[1]
MODEL = "Qwen/Qwen3-0.6B"
REVISION = "c1899de289a04d12100db370d81485cdf75e47ca"
FILES = {
    "tokenizer.json": "aeb13307a71acd8fe81861d94ad54ab689df773318809eed3cbe794b4492dae4",
    "tokenizer_config.json": "d5d09f07b48c3086c508b30d1c9114bd1189145b74e982a265350c923acd8101",
    "LICENSE": "832dd9e00a68dd83b3c3fb9f5588dad7dcf337a0db50f7d9483f310cd292e92e",
}


def download(name, expected_hash, destination):
    target = destination / name
    if target.is_symlink():
        raise ValueError(f"Refusing to write through a symlink: {target}")
    if target.exists():
        with target.open("rb") as existing:
            actual_hash = hashlib.file_digest(existing, "sha256").hexdigest()
        if actual_hash != expected_hash:
            raise ValueError(f"Checksum mismatch: {target}. Move it aside and rerun to download a fresh copy.")
        print(f"Verified existing {name}", flush=True)
        return

    url = f"https://huggingface.co/{MODEL}/resolve/{REVISION}/{name}"
    print(f"Downloading {name}", flush=True)
    temporary = None
    try:
        digest = hashlib.sha256()
        with urlopen(url, timeout=60) as response:
            with tempfile.NamedTemporaryFile(dir=destination, prefix=f".{name}.", delete=False) as output:
                temporary = Path(output.name)
                while chunk := response.read(1024 * 1024):
                    digest.update(chunk)
                    output.write(chunk)
        if digest.hexdigest() != expected_hash:
            raise ValueError(f"Downloaded checksum mismatch for {name}; file was not installed.")
        temporary.replace(target)
        print(f"Verified {name}", flush=True)
    finally:
        if temporary is not None:
            temporary.unlink(missing_ok=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output-dir", type=Path, default=ROOT / "models/qwen3-0.6b",
                        help="Destination (default: models/qwen3-0.6b under the repository)")
    args = parser.parse_args()
    args.output_dir.mkdir(parents=True, exist_ok=True)
    print(f"Tokenizer: {MODEL}\nRevision: {REVISION}", flush=True)
    for name, expected_hash in FILES.items():
        download(name, expected_hash, args.output_dir)
    print(f"Tokenizer files ready: {args.output_dir.resolve()}")


if __name__ == "__main__":
    try:
        main()
    except (OSError, URLError, ValueError) as exc:
        sys.exit(f"download_tokenizer: {exc}")
