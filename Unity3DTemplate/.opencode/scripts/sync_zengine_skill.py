#!/usr/bin/env python3
"""Regenerate the zengine-dev skill references from the maintained API document."""

import argparse
import json
from pathlib import Path
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))

from workflow_lib import zengine
from workflow_lib.core import Context, WorkflowError


def parser():
    root = argparse.ArgumentParser(description=__doc__)
    root.add_argument("--project", type=Path, help="Explicit Unity project root; defaults to this script's project.")
    root.add_argument("--check", action="store_true", help="Verify references without writing; exit 1 on drift.")
    return root


def main(argv=None):
    args = parser().parse_args(argv)
    if sys.version_info < (3, 11):
        print("Python 3.11 or newer is required.", file=sys.stderr)
        return 2
    try:
        context = Context(args.project)
        result = zengine.check(context) if args.check else zengine.sync(context)
    except WorkflowError as exc:
        print(str(exc), file=sys.stderr)
        return 1
    print(json.dumps(result, ensure_ascii=False, indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
