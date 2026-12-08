"""Package only our plugin and license notices; Jellyfin supplies its own runtime DLLs."""
from pathlib import Path
import sys
import zipfile

root = Path(__file__).resolve().parents[1]
version = sys.argv[1]
output = root / 'artifacts' / f'PosterRatings_{version}.zip'
output.parent.mkdir(exist_ok=True)
files = {
    'Jellyfin.Plugin.PosterRatings.dll': root / 'artifacts/build/Jellyfin.Plugin.PosterRatings.dll',
    'LICENSE': root / 'LICENSE',
    'OFL.txt': root / 'src/PosterRatings/Fonts/OFL.txt',
}
with zipfile.ZipFile(output, 'w', compression=zipfile.ZIP_DEFLATED) as archive:
    for name, path in files.items():
        info = zipfile.ZipInfo(name, date_time=(2026, 1, 1, 0, 0, 0))
        info.compress_type = zipfile.ZIP_DEFLATED
        archive.writestr(info, path.read_bytes())
print(output)
