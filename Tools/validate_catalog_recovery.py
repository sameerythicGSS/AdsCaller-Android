"""Run catalog recovery through real HTTP requests in isolated Unity fixtures."""
from pathlib import Path
import collections
import os
import json
import shutil
import subprocess
import sys
import threading
import time
import struct
import zlib
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import urlparse, parse_qs

ROOT = Path(__file__).resolve().parents[1]
old = '--2022' in sys.argv
gated = '--threaded-flow' in sys.argv
nested_only = '--nested-only' in sys.argv
source = Path('D:/Sam_Data/Projects_Amazon/_TestProjects') / ('SalonAds-CrossPromo-2022' if old else 'AdsCaller-CrossPromo')
fixture = ROOT / 'Validation/RF' / ('c22' if old else 'c')
out = ROOT / 'Validation/CatalogRecovery' / ('2022' if old else '6000')
if gated:
    out = ROOT / 'Validation/CatalogCacheThreading' / ('2022' if old else '6000') / 'recovery-flow'
if nested_only: out = out.parent / 'nested-fault'
out.mkdir(parents=True, exist_ok=True)
state = dict(mode='fail', counts=collections.Counter(), active=0, peak=0)
lock = threading.Lock()
def chunk(kind, data):
    return struct.pack('!I', len(data)) + kind + data + struct.pack('!I', zlib.crc32(kind + data) & 0xffffffff)
png = b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('!2I5B', 2, 2, 8, 6, 0, 0, 0))
png += chunk(b'IDAT', zlib.compress((b'\0' + b'\xff\0\0\xff' * 2) * 2)) + chunk(b'IEND', b'')

class Handler(BaseHTTPRequestHandler):
    def log_message(self, *_): pass
    def do_GET(self):
        path = urlparse(self.path)
        q = parse_qs(path.query)
        if path.path == '/control':
            with lock:
                if 'mode' in q: state['mode'] = q['mode'][0]
                body = json.dumps(dict(mode=state['mode'], counts=state['counts'], peak=state['peak'])).encode()
            self.reply(200, body)
            return
        with lock:
            mode = state['mode']
            state['counts'][path.path] += 1
            state['active'] += 1
            state['peak'] = max(state['peak'], state['active'])
        try:
            if mode == 'disconnect':
                self.close_connection = True
                return
            if mode == 'timeout' and path.path == '/mapping': time.sleep(33)
            if mode == 'slow': time.sleep(1)
            if mode == 'slowimages' and path.path.endswith('.png'): time.sleep(1)
            if mode == 'fail': self.reply(503, b'offline'); return
            if path.path == '/mapping':
                body = [{}] if mode == 'unmapped' else [{q['package'][0]: 'test-asin'}]
            elif path.path == '/games':
                if mode == 'null': self.reply(200, b'null'); return
                if mode == 'malformed': self.reply(200, b'not json'); return
                body = [dict(gameName='Recovery_' + q.get('id', ['test'])[0], packageName='test.remote',
                             asin='test-asin', Screenorientation='portrait',
                             bannerImages='http://127.0.0.1:18759/missing.png,http://127.0.0.1:18759/ok.png')]
            elif path.path == '/ok.png': self.reply(200, png, 'image/png'); return
            else: self.reply(404, b'missing'); return
            self.reply(200, json.dumps(body).encode())
        finally:
            with lock: state['active'] -= 1
    def reply(self, code, body, kind='application/json'):
        try:
            self.send_response(code)
            self.send_header('Content-Type', kind)
            self.send_header('Content-Length', str(len(body)))
            self.end_headers()
            self.wfile.write(body)
        except (BrokenPipeError, ConnectionResetError, ConnectionAbortedError): pass

server = ThreadingHTTPServer(('127.0.0.1', 18759), Handler)
threading.Thread(target=server.serve_forever, daemon=True).start()
if '--serve' in sys.argv:
    print('Catalog recovery HTTP server ready on 18759', flush=True)
    try:
        while True: time.sleep(1)
    finally: server.shutdown()
for rel in ('Assets/AdsCaller/SalonAds/Scripts', 'Assets/AdsCaller/SalonAds/Prefabs', 'Assets/AdsCaller/Scripts'):
    shutil.copytree(source / rel, fixture / rel, dirs_exist_ok=True)
if gated:
    # Test-only gate in the disposable copy, never in production/package sources.
    loader_path = fixture / 'Assets/AdsCaller/SalonAds/Scripts/Core/CatalogLoader.cs'
    text = loader_path.read_text()
    anchor = '    private static void CleanupCachedMedia('
    text = text.replace(anchor, '''    public static readonly System.Threading.ManualResetEventSlim ValidationCleanupEntered = new System.Threading.ManualResetEventSlim();
    public static readonly System.Threading.ManualResetEventSlim ValidationCleanupRelease = new System.Threading.ManualResetEventSlim(true);
    public static readonly System.Threading.ManualResetEventSlim ValidationWriteEntered = new System.Threading.ManualResetEventSlim();
    public static readonly System.Threading.ManualResetEventSlim ValidationWriteRelease = new System.Threading.ManualResetEventSlim(true);
    public static int ValidationCleanupFailure;
    public static int ValidationNestedFailure;

''' + anchor)
    anchor = '        string adCachePath = Path.Combine(root, "AdCache");'
    assert text.count(anchor) == 1
    text = text.replace(anchor, '''        ValidationCleanupEntered.Set();
        ValidationCleanupRelease.Wait(token);
        if (System.Threading.Interlocked.Exchange(ref ValidationCleanupFailure, 0) != 0)
            throw new System.IO.IOException("Expected cleanup failure in disposable fixture");
''' + anchor)
    anchor = '    private static void WriteImageCache(byte[] data, string filePath)\n    {\n'
    assert text.count(anchor) == 1
    text = text.replace(anchor, anchor + '''        ValidationWriteEntered.Set();
        ValidationWriteRelease.Wait();
''')
    loader_path.write_text(text)
    if old:
        text = loader_path.read_text()
        anchor = '    private IEnumerator CleanupOrphanedMedia()\n    {\n'
        assert text.count(anchor) == 1
        text = text.replace(anchor, anchor + '''        if (System.Threading.Interlocked.Exchange(ref ValidationNestedFailure, 0) != 0)
            throw new System.InvalidOperationException("Expected nested coroutine failure");
''')
        loader_path.write_text(text)
editor = fixture / 'Assets/BannerValidation/Editor'
editor.mkdir(parents=True, exist_ok=True)
shutil.copy2(ROOT / 'Tools/SalonCatalogRecoveryRegression.cs', editor / 'SalonCatalogRecoveryRegression.cs')
result_file = fixture / 'Validation/CatalogRecovery/results.txt'
if result_file.exists(): result_file.unlink()
version = '2022.3.62f3' if old else '6000.0.79f1'
unity = Path('C:/Program Files/Unity/Hub/Editor') / version / 'Editor/Unity.exe'
try:
    result = subprocess.run([str(unity), '-batchmode', '-projectPath', str(fixture), '-logFile', str(out/'editor.log'),
        '-executeMethod', 'SalonCatalogRecoveryRegression.Run'], timeout=360, creationflags=subprocess.CREATE_NO_WINDOW,
        env={**os.environ, 'CATALOG_CLEANUP_GATE': '1' if gated else '0', 'CATALOG_NESTED_ONLY': '1' if nested_only else '0'})
finally:
    server.shutdown()
if result_file.exists(): shutil.copy2(result_file, out/'results.txt')
log = (out/'editor.log').read_text(encoding='utf-8', errors='replace')
errors = [x for x in log.splitlines() if any(s in x for s in ('error CS', 'Exception:', 'MissingReferenceException', 'NullReferenceException'))]
report = dict(exit=result.returncode, passed=result.returncode == 0 and 'CATALOG_RECOVERY_REGRESSION_PASSED' in log and not errors,
              errors=errors, requests=state['counts'], peak=state['peak'])
(out/'report.json').write_text(json.dumps(report, indent=2))
print(json.dumps(report), flush=True)
raise SystemExit(0 if report['passed'] else 1)
