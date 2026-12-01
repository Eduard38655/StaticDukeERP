"""Inspect accounting FRX/FRT metadata offline; never execute FoxPro or access SQL."""

import hashlib
import json
import re
import struct
from collections import Counter
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(r"C:\Sistema_SPS")
REPORTS = ROOT / "Reports" / "Contabilidad"
OUTPUT = Path(__file__).resolve().parent / "evidence" / "accounting-reports-2026-10-23.json"


def parse_report(path):
    blob = path.read_bytes()
    if len(blob) < 32:
        raise ValueError("Short DBF header")
    count, header, size = struct.unpack_from("<IHH", blob, 4)
    if header < 33 or header > len(blob) or size == 0 or header + count * size > len(blob):
        raise ValueError("Invalid DBF bounds")
    fields = []
    cursor = 32
    width = 1
    while cursor < header and blob[cursor] != 13:
        if cursor + 32 > header:
            raise ValueError("Truncated DBF field")
        slot = blob[cursor:cursor + 32]
        name = slot[:11].split(b"\0")[0].decode("ascii")
        field_size = slot[16]
        fields.append((name, chr(slot[11]), width, field_size))
        width += field_size
        cursor += 32
    if width != size:
        raise ValueError("DBF field widths differ from record width")
    memo_path = next((p for p in path.parent.iterdir()
                      if p.stem.lower() == path.stem.lower() and p.suffix.lower() == ".frt"), None)
    if memo_path is None:
        raise ValueError("Report memo not found")
    memo = memo_path.read_bytes()
    if len(memo) < 8:
        raise ValueError("Short FRT header")
    block_size = struct.unpack_from(">H", memo, 6)[0] or 512
    codec = {0: "latin1", 1: "cp437", 2: "cp850", 3: "cp1252"}.get(blob[29])
    if codec is None:
        raise ValueError("Unverified text code page")
    records = []
    environment_summary = []
    object_counts = Counter()
    for index in range(count):
        record = blob[header + index * size:header + (index + 1) * size]
        if record[0] == 42:
            continue
        values = {}
        for name, kind, offset, length in fields:
            raw = record[offset:offset + length]
            if kind == "M":
                # Do not dereference printer/environment/general-purpose memo fields.
                if name not in {"EXPR", "NAME", "SUPEXPR", "PICTURE"}:
                    continue
                pointer = struct.unpack("<I", raw)[0]
                if pointer == 0:
                    values[name] = ""
                    continue
                start = pointer * block_size
                if start + 8 > len(memo):
                    raise ValueError("Memo pointer outside FRT")
                memo_kind, memo_length = struct.unpack_from(">II", memo, start)
                if memo_length > 1_000_000 or start + 8 + memo_length > len(memo):
                    raise ValueError("Memo payload outside FRT")
                values[name] = memo[start + 8:start + 8 + memo_length].decode(codec).rstrip("\0")
            elif name in {"OBJTYPE", "OBJCODE", "TOTALTYPE", "RESETTOTAL", "RESETRPT", "SUPTYPE", "SUPREST"}:
                values[name] = int(raw.strip() or b"0")
        objtype = values.get("OBJTYPE", -1)
        object_counts[str(objtype)] += 1
        if objtype == 25:
            for field in ("NAME", "EXPR"):
                value = values.get(field, "")
                if value:
                    environment_summary.append({
                        "record": index + 1,
                        "field": field,
                        "characters": len(value),
                        "sha256Utf8": hashlib.sha256(value.encode("utf-8")).hexdigest(),
                        "candidateTokens": sorted(set(re.findall(
                            r"(?i)condbf[a-z_]*|pa_con_[a-z_]*|select|sqlconnect|sqlstringconnect|beforeopentables|procedure|dataenvironment",
                            value,
                        ))),
                    })
        # Labels, fields, report variables and groups only. No data environment scripts.
        if objtype not in {5, 8, 9, 18}:
            continue
        if any(values.get(k) for k in ("EXPR", "NAME", "SUPEXPR")):
            records.append({"record": index + 1, **values})
    return {
        "path": str(path),
        "sha256": hashlib.sha256(blob).hexdigest(),
        "memoPath": str(memo_path),
        "memoSha256": hashlib.sha256(memo).hexdigest(),
        "dbfVersion": blob[0],
        "codePageMark": blob[29],
        "textCodec": codec,
        "records": count,
        "recordBytes": size,
        "memoBlockBytes": block_size,
        "activeObjectTypes": dict(object_counts),
        "environmentSummary": environment_summary,
        "expressions": records,
    }


def main():
    reports = [parse_report(p) for p in sorted(REPORTS.iterdir())
               if p.suffix.lower() == ".frx"]
    sources = [str(p.relative_to(ROOT)) for p in ROOT.rglob("*")
               if p.is_file() and p.suffix.lower() in {".scx", ".sct", ".vcx", ".vct", ".pjx", ".pjt", ".mpr", ".mnx"}]
    evidence = {
        "checkedUtc": datetime.now(timezone.utc).isoformat(),
        "tool": "Python standard-library DBF/FPT bounded parser in inspect_accounting_reports.py",
        "scope": str(REPORTS),
        "authority": "shipped-artifact; static only",
        "limitations": [
            "Does not execute report expressions, scripts or the legacy executable.",
            "Expression presence does not prove runtime reachability, population query or capture rules.",
            "Numeric report metadata such as TOTALTYPE is preserved raw, not interpreted without a verified contract.",
            "Text decode uses declared code page; no replacement of undecodable bytes.",
            "Only nondeleted report labels/fields/groups/variables and allowlisted metadata are exported.",
            "No printer settings, environment scripts, configuration or business rows are exported.",
            "Search for source containers is bounded to C:\\Sistema_SPS.",
        ],
        "sourceContainers": sources,
        "reports": reports,
    }
    OUTPUT.write_text(json.dumps(evidence, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(json.dumps({"reports": len(reports), "sourceContainers": len(sources), "output": str(OUTPUT)}))
    for report in reports:
        expressions = [r.get("EXPR", "").strip() for r in report["expressions"]]
        print(Path(report["path"]).name + ": " + " | ".join(dict.fromkeys(x for x in expressions if x)))


if __name__ == "__main__":
    main()
