from pathlib import Path
from datetime import datetime, timezone
import hashlib
import json
import sys

root = Path(__file__).resolve().parents[1]
version, repo = sys.argv[1:3]
archive = root / 'artifacts' / f'PosterRatings_{version}.zip'
path = root / 'manifest.json'
manifest = json.loads(path.read_text()) if path.exists() else [{
    'guid': 'c2729f4b-20ec-49ce-8726-13405598275a',
    'name': 'Poster Ratings',
    'overview': 'Dynamic community-rating badges on movie and series posters.',
    'description': 'Shows Jellyfin community ratings in the bottom corner of posters. Original JPG/PNG files are never changed. No API keys required. For Jellyfin 10.11.x.',
    'owner': repo.split('/')[0],
    'category': 'General',
    'versions': [],
}]
release = {
    'version': version,
    'changelog': 'Jellyfin 12.4 / .NET 10 / SkiaSharp 3.119.4 build. Adds path-based browsing-poster routes and physical-file response regression tests. Hard-refresh browsing pages after updating.',
    'targetAbi': '12.4.0.0',
    'sourceUrl': f'https://github.com/{repo}/releases/download/v{version}/{archive.name}',
    'checksum': hashlib.md5(archive.read_bytes()).hexdigest(),
    'timestamp': datetime.now(timezone.utc).isoformat(timespec='seconds').replace('+00:00', 'Z'),
}
manifest[0]['versions'] = [release] + [v for v in manifest[0]['versions'] if v['version'] != version]
manifest[0]['description'] = 'Dynamic rating badges on home-screen, movie-library and series posters. Original image files are never changed. Version 2 targets Jellyfin 12.4; version 1 targets Jellyfin 10.11.'
path.write_text(json.dumps(manifest, indent=2) + '\n', encoding='utf-8')
print('Updated manifest:', release['sourceUrl'], release['checksum'])
