#!/usr/bin/env python3
"""Validate VibeLauncher profile JSON files without changing them."""
from __future__ import annotations
import argparse
import json
import re
import sys
from pathlib import Path

VERSION = re.compile(r"^[A-Za-z0-9._-]{1,64}$")
NAME = re.compile(r"^[A-Za-z0-9_]{3,16}$")

def validate(path: Path) -> list[str]:
    errors: list[str] = []
    try:
        data = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError) as exc:
        return [f"Cannot read valid JSON: {exc}"]
    if not isinstance(data, dict):
        return ["Root value must be a JSON object."]
    if not isinstance(data.get("name"), str) or not NAME.fullmatch(data["name"]):
        errors.append("'name' must be 3-16 letters, digits, or underscores.")
    if not isinstance(data.get("version"), str) or not VERSION.fullmatch(data["version"]):
        errors.append("'version' must be a non-empty Minecraft version identifier.")
    if "loader" in data and data["loader"] not in ("vanilla", "fabric", "forge", "neoforge"):
        errors.append("'loader' must be vanilla, fabric, forge, or neoforge.")
    return errors

def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("profile", type=Path, help="Path to a profile JSON file")
    args = parser.parse_args()
    errors = validate(args.profile)
    if errors:
        print("\n".join(f"ERROR: {item}" for item in errors), file=sys.stderr)
        return 1
    print(f"Profile OK: {args.profile}")
    return 0

if __name__ == "__main__":
    raise SystemExit(main())
