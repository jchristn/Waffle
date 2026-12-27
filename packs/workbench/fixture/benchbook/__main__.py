"""Starts the command line: python3 -B -m benchbook."""

import sys

from benchbook.cli import main

if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
