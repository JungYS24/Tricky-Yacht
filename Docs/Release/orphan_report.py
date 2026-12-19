"""OrphanAssetReport(Unity)가 만든 Logs/orphan_assets_raw.tsv에 마지막 커밋일을 붙여
Docs/Release/Orphan_Assets_Release.csv(엑셀용 UTF-8 BOM)로 만든다.

사용: python -I Docs/Release/orphan_report.py   (저장소 루트에서)
"""
import csv
import subprocess
import sys
from pathlib import Path

RAW = Path("Logs/orphan_assets_raw.tsv")
OUT = Path("Docs/Release/Orphan_Assets_Release.csv")


def last_commit_dates(paths):
    """경로별 마지막 커밋일. git log 한 번으로 최신 커밋부터 훑는다."""
    wanted = set(paths)
    dates = {}
    proc = subprocess.run(
        ["git", "-c", "core.quotepath=off", "log", "--format=@@%ad", "--date=short", "--name-only", "--", "Assets"],
        capture_output=True, text=True, encoding="utf-8", check=True,
    )
    current = None
    for line in proc.stdout.splitlines():
        if line.startswith("@@"):
            current = line[2:]
        elif line and line in wanted and line not in dates:
            dates[line] = current
            if len(dates) == len(wanted):
                break
    return dates


def main():
    if not RAW.exists():
        sys.exit(f"{RAW}가 없습니다. Unity에서 OrphanAssetReport.Run을 먼저 실행하세요.")
    rows = list(csv.DictReader(RAW.open(encoding="utf-8"), delimiter="\t"))
    dates = last_commit_dates([r["path"] for r in rows])

    order = {"삭제 권장": 0, "확인 필요": 1, "보류": 2}
    rows.sort(key=lambda r: (order.get(r["class"], 9), r["path"]))

    with OUT.open("w", encoding="utf-8-sig", newline="") as f:
        w = csv.writer(f)
        w.writerow(["경로", "크기(KB)", "종류", "마지막 커밋일", "분류", "삭제 권장/보류 사유", "참조하는 미사용 에셋 수"])
        for r in rows:
            w.writerow([
                r["path"], f"{int(r['bytes']) / 1024:.1f}", r["type"], dates.get(r["path"], "(커밋 없음)"),
                r["class"], r["reason"], r["referenced_by_orphans"],
            ])
    print(f"{OUT}: {len(rows)}행")


if __name__ == "__main__":
    main()
