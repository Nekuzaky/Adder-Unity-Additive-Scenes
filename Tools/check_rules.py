"""Checks the code conventions of the Stackr package and the demo.

    python Tools/check_rules.py

- #region blocks in the order Public, Private and Protected, Unity API, Main API, Tools and Utilities;
- two blank lines between regions, one after #region and before #endregion;
- public instance fields start with m_, private fields with _ (constants and readonly statics excepted);
- no empty Start, Update, Awake... methods.
"""
import os
import re
import sys

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
FOLDERS = ["Packages/com.nekuzaky.stackr/Runtime", "Packages/com.nekuzaky.stackr/Editor", "Assets/Demo/Scripts", "Packages/com.nekuzaky.stackr/Samples~/ScriptExamples", "Packages/com.nekuzaky.stackr/Samples~/OpenWorld/Scripts"]
ORDER = ["Public", "Private and Protected", "Unity API", "Main API", "Tools and Utilities"]
PUBLIC_FIELD = re.compile(r"^\s*public\s+(?!const|static|readonly static|static readonly|override|event|enum|sealed|abstract|interface|class|struct|delegate|bool\s+\w+\s*=>)([\w<>\[\],\s.?()]+?)\s+(\w+)\s*(=[^>].*)?;\s*$")
PRIVATE_FIELD = re.compile(r"^\s*(?:\[[^\]]*\]\s*)*private\s+(?!const|static readonly|readonly static|static)(?:readonly\s+)?[\w<>\[\],\s.?()]+?\s+(\w+)\s*(=.*)?;\s*$")
EMPTY_UNITY = re.compile(r"void\s+(Start|Update|Awake|LateUpdate|FixedUpdate|OnEnable|OnDisable)\s*\(\)\s*\{\s*\}")


def check(path):
    problems = []
    text = open(path, encoding="utf-8").read()
    lines = text.splitlines()
    # Region order is checked per type: a file may hold several small types.
    for block in re.split(r"\n\s*(?:\[[^\]]*\]\s*)*(?:public|internal|private)?\s*(?:sealed\s+|static\s+|readonly\s+)*(?:class|struct|interface)\s+\w+", text):
        regions = [m.group(1).strip() for m in re.finditer(r"#region (.+)", block)]
        known = [r for r in regions if r in ORDER]
        if known != sorted(known, key=ORDER.index):
            problems.append(f"regions out of order: {regions}")
    for i, line in enumerate(lines):
        if line.strip().startswith("#region") and i + 1 < len(lines) and lines[i + 1].strip():
            problems.append(f"{i + 2}: blank line expected after #region")
        if line.strip() == "#endregion" and lines[i - 1].strip():
            problems.append(f"{i + 1}: blank line expected before #endregion")
        if line.strip() == "#endregion" and i + 3 < len(lines) and lines[i + 3].strip().startswith("#region"):
            if lines[i + 1].strip() or lines[i + 2].strip():
                problems.append(f"{i + 1}: two blank lines expected between regions")
        if line.strip() == "#endregion" and i + 2 < len(lines) and lines[i + 2].strip().startswith("#region"):
            problems.append(f"{i + 1}: two blank lines expected between regions")
        m = PUBLIC_FIELD.match(line)
        if m and "(" not in m.group(1) and "=>" not in line and not m.group(2).startswith("m_"):
            problems.append(f"{i + 1}: public field {m.group(2)} should start with m_")
        m = PRIVATE_FIELD.match(line)
        if m and "=>" not in line and "(" not in line.split("=")[0] and not m.group(1).startswith("_"):
            problems.append(f"{i + 1}: private field {m.group(1)} should start with _")
    if EMPTY_UNITY.search(text):
        problems.append("empty Unity method")
    return problems


def main():
    failed = 0
    for folder in FOLDERS:
        for root, _, files in os.walk(os.path.join(ROOT, folder)):
            for name in files:
                if not name.endswith(".cs"):
                    continue
                path = os.path.join(root, name)
                for problem in check(path):
                    print(f"{os.path.relpath(path, ROOT)}: {problem}")
                    failed += 1
    print("OK" if failed == 0 else f"{failed} problem(s)")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
