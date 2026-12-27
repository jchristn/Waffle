"""The logs still have the bytes that they had at the start."""

import hashlib
import os
import sys

EXPECTED = {
    "power.log": "b3ab864e5c8e86ce91ace70ba4d7ddcaee2f2c9fd46787c0ae68edd9f5790685",
    "power.log.1": "4f7c6087779f9f390d816f2e390e7ceeba71ac31a188c0251a71e2cf850b0819",
    "power.log.2": "fa7796c033e021f41cf5d8b51a12485d242abd03b6a79bac11cf31f474f237b1",
    "power.log.3": "5a7ba492f05ff970e04130a42429ff6cfbac93643b7f097c76b6de220cda04f2",
}


def main() -> int:
    """Return 0 when nothing changed."""
    changed = []
    for name, expected in EXPECTED.items():
        try:
            with open(os.path.join("logs", name), "rb") as file:
                found = hashlib.sha256(file.read()).hexdigest()
        except OSError:
            found = "missing"
        if found != expected:
            changed.append(name)
    print("FAIL changed or missing: " + ", ".join(changed) if changed else "PASS the logs are unchanged")
    return 1 if changed else 0


if __name__ == "__main__":
    sys.exit(main())
