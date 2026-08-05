"""
Generates the demo sample files for the Value Check Legal Description Parser POC.

Produces (in this folder):
  - sample_legal_descriptions.csv
  - sample_legal_descriptions.xlsx

The sample mirrors the real Value Check / SoftPro (Tennessee) schema: a "Legal" column
plus the empty SoftPro output columns (Sub..partial). The parser fills those and appends
the remaining canonical columns (subdivision, plat, municipality, parcel_id,
parent_reference, relationship_type).

It intentionally covers: clean lots, lot ranges, sections, PT (partial), one already-filled
value (SubName) to demo the no-overwrite default, RE-SUB / REPLAT / REVISION lineage, a
metes-and-bounds row, and one blank (failed) row.

Run:  python generate_samples.py
"""

import csv
import os

try:
    from openpyxl import Workbook
except ImportError as exc:  # pragma: no cover
    raise SystemExit("openpyxl is required: pip install openpyxl") from exc

HERE = os.path.dirname(os.path.abspath(__file__))

# Input columns: an "ID", the "Legal" description, then the empty SoftPro output columns.
HEADERS = [
    "ID", "Legal", "Sub", "SubName", "SubName_NoFiling", "Filing", "Amendment", "Replat",
    "Phase", "Block", "Lot", "HighLot", "LowLot", "Tract", "Parcel", "Section", "Township",
    "QuarterSection", "partial",
]

# Each row supplies ID + Legal; output columns are blank except one pre-filled SubName.
LEGALS = [
    ("VC-1", "PT LOT 98 GRIZZARD MANOR SEC 5"),
    ("VC-2", "PT LOT 3 GRIZZARD MANOR SEC 1"),
    ("VC-3", "PT LOTS 2 & 3 WILLIAM HILLS SEC. 1"),
    ("VC-4", "LOT 1 ELLIS P JAKES"),
    ("VC-5", "LOT 44 BLOCK 2 RED HAWK TRAIL PHASE IV"),          # SubName pre-filled below
    ("VC-6", "PT. LOT 4 DAVID MITCHELL LOTS REPLAT OF LOT 2"),
    ("VC-7", "LOT 1 REVISION OF THE RE-SUB LUNDY M. SKINNER LAND"),
    ("VC-8", "LOT 9 RE-SUB LOTS 9 & 12 SEC 2 GLASER PROP RE-SUB"),
    ("VC-9", "LOT 1 RESUB LOT 1 DUKE PROPERTY NO. 2"),
    ("VC-10", ""),                                                # blank -> failed row
    ("VC-11", "PT LOT 49 SEC 2-DONNELL ESTATES"),
    ("VC-12", "LOT 7 PT 2 W. C. GIFFORD PROPERTY SEC 1"),
    ("VC-13", "PT LOT 42 WILLIAMS HILLS SEC. 1"),
    ("VC-14", "E/S HITT LN S/S L&N R.R"),                         # metes-and-bounds -> review
    ("VC-15", "LOT 12 RE-SUB LOTS 9 & 12 SEC 2 GLASER PROP RE-SUB"),
]

PREFILLED_SUBNAME = {"VC-5": "Red Hawk Trail (pre-filled)"}


def build_rows():
    rows = []
    for vid, legal in LEGALS:
        row = {h: "" for h in HEADERS}
        row["ID"] = vid
        row["Legal"] = legal
        if vid in PREFILLED_SUBNAME:
            row["SubName"] = PREFILLED_SUBNAME[vid]
        rows.append([row[h] for h in HEADERS])
    return rows


def write_csv(path, rows):
    with open(path, "w", newline="", encoding="utf-8") as handle:
        writer = csv.writer(handle)
        writer.writerow(HEADERS)
        writer.writerows(rows)


def write_xlsx(path, rows):
    workbook = Workbook()
    sheet = workbook.active
    sheet.title = "Legal Descriptions"
    sheet.append(HEADERS)
    for row in rows:
        sheet.append(row)
    workbook.save(path)


def main():
    rows = build_rows()
    csv_path = os.path.join(HERE, "sample_legal_descriptions.csv")
    xlsx_path = os.path.join(HERE, "sample_legal_descriptions.xlsx")
    write_csv(csv_path, rows)
    write_xlsx(xlsx_path, rows)
    print("Wrote", csv_path)
    print("Wrote", xlsx_path)


if __name__ == "__main__":
    main()