"""Measure actual catalog image loading in isolated Unity 6/2022 Editors."""
from pathlib import Path
import os, sys, shutil, subprocess, threading, struct, zlib, random
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

ROOT = Path(__file__).resolve().parents[1]
old = '--2022' in sys.argv
fixed = '--fixed' in sys.argv
threaded = '--threaded' in sys.argv
source = Path('D:/Sam_Data/Projects_Amazon/_TestProjects') / ('SalonAds-CrossPromo-2022' if old else 'AdsCaller-CrossPromo')
fixture = ROOT / 'Validation/RF' / ('c22' if old else 'c')
out = ROOT / 'Validation/CatalogCachePerformance' / ('2022' if old else '6000') / ('fixed' if fixed else 'baseline')
if threaded:
    out = ROOT / 'Validation/CatalogCacheThreading' / ('2022' if old else '6000')
out.mkdir(parents=True, exist_ok=True)
def chunk(kind, data):
    return struct.pack('!I', len(data)) + kind + data + struct.pack('!I', zlib.crc32(kind + data) & 0xffffffff)
rng = random.Random(123)
rows = b''.join(b'\0' + rng.randbytes(1024 * 3) for _ in range(1024))
png = b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('!2I5B', 1024, 1024, 8, 2, 0, 0, 0))
png += chunk(b'IDAT', zlib.compress(rows, 1)) + chunk(b'IEND', b'')
image = out / 'image.png'
image.write_bytes(png)
class Handler(BaseHTTPRequestHandler):
    def log_message(self, *_): pass
    def do_GET(self):
        body = image.with_suffix('.jpg').read_bytes() if self.path in ('/image.jpg', '/extensionless') else png
        self.send_response(200); self.send_header('Content-Length', str(len(body))); self.end_headers(); self.wfile.write(body)
server = ThreadingHTTPServer(('127.0.0.1', 18769), Handler)
threading.Thread(target=server.serve_forever, daemon=True).start()
for rel in ('Assets/AdsCaller/SalonAds/Scripts', 'Assets/AdsCaller/Scripts'):
    shutil.copytree(source / rel, fixture / rel, dirs_exist_ok=True)
if not fixed:
    original = ROOT / 'Validation/CatalogCachePerformance/originals' / source.name / 'CatalogLoader.cs'
    if original.exists():
        shutil.copy2(original, fixture / 'Assets/AdsCaller/SalonAds/Scripts/Core/CatalogLoader.cs')
editor = fixture / 'Assets/BannerValidation/Editor'
shutil.copy2(ROOT / 'Tools/CatalogCachePerformance.cs', editor / 'CatalogCachePerformance.cs')
version = '2022.3.62f3' if old else '6000.0.79f1'
try:
    result = subprocess.run([f'C:/Program Files/Unity/Hub/Editor/{version}/Editor/Unity.exe', '-batchmode', '-projectPath', str(fixture),
        '-executeMethod', 'CatalogCachePerformance.Run', '-logFile', str(out / 'editor.log')],
        env={**os.environ, 'CACHE_PERF_RESULT': str(out / 'results.txt'), 'CACHE_PERF_IMAGE': str(image), 'CACHE_PERF_FIXED': '1' if fixed else '0', 'CACHE_PERF_THREADED': '1' if threaded else '0'},
        timeout=240, creationflags=subprocess.CREATE_NO_WINDOW)
finally:
    server.shutdown()
print((out / 'results.txt').read_text() if (out / 'results.txt').exists() else 'Missing results', flush=True)
raise SystemExit(result.returncode)
