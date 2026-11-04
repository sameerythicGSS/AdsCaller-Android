"""Compile, exercise real Unity image requests, and export both Cross Promo deliveries."""
from pathlib import Path
from http.server import ThreadingHTTPServer, BaseHTTPRequestHandler
from urllib.parse import urlparse, parse_qs
import datetime, hashlib, json, os, shutil, struct, subprocess, tarfile, threading, time, zlib

ROOT = Path(__file__).resolve().parents[1]
STAMP = datetime.datetime.now().strftime('%Y%m%d-%H%M%S')
OUT = ROOT / 'Validation/CatalogImageFailures' / STAMP
DEST = Path('F:/Sam_HDD/Resources/Packages/Ads/Tarballs') / ('CatalogTimeout-' + STAMP)
OUT.mkdir(parents=True)

def chunk(kind, data):
    return struct.pack('!I', len(data)) + kind + data + struct.pack('!I', zlib.crc32(kind + data))
PNG = b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('!2I5B', 1, 1, 8, 6, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(b'\x00\xff\x00\x00\xff')) + chunk(b'IEND', b'')

class Server(BaseHTTPRequestHandler):
    def log_message(self, *args): pass
    def do_GET(self):
        path = urlparse(self.path)
        code, mime, data = 200, 'image/png', PNG
        if path.path == '/stall.png': time.sleep(20)
        elif path.path == '/missing.png' or path.query == 'fail=1': code, data = 404, b'missing'
        elif path.path == '/invalid.png': mime, data = 'text/html', b'<html>Not an image</html>'
        elif path.path == '/mapping':
            mime = 'application/json'
            data = json.dumps([{parse_qs(path.query)['package'][0]: 'TEST-ASIN'}]).encode()
        elif path.path == '/games':
            mime = 'application/json'
            data = json.dumps([dict(gameName='CatalogImageRegression-' + STAMP, packageName='com.test.catalog', asin='TEST-ASIN',
                bannerImages='http://127.0.0.1:18749/missing.png,http://127.0.0.1:18749/ok.png', Screenorientation='portrait')]).encode()
        self.send_response(code)
        self.send_header('Content-Type', mime)
        self.send_header('Content-Length', str(len(data)))
        self.end_headers()
        try: self.wfile.write(data)
        except (BrokenPipeError, ConnectionResetError, ConnectionAbortedError): pass

server = ThreadingHTTPServer(('127.0.0.1', 18749), Server)
threading.Thread(target=server.serve_forever, daemon=True).start()
results = []
try:
    for index, source_name, version in [(2, 'AdsCaller-CrossPromo', '6000.0.79f1'), (3, 'SalonAds-CrossPromo-2022', '2022.3.62f3')]:
        source = Path('D:/Sam_Data/Projects_Amazon/_TestProjects') / source_name
        fixture = ROOT / 'Validation/UP' / ('s' + str(index))
        for rel in ('Assets/AdsCaller', 'Assets/MMPHandler', 'Assets/Editor/BuildAutomator'):
            shutil.copytree(source / rel, fixture / rel, dirs_exist_ok=True)
        shutil.copy2(ROOT / 'Tools/CatalogImageRegression.cs', fixture / 'Assets/Editor/CatalogImageRegression.cs')
        shutil.copy2(source / 'UserSettings/AdsCallerPackageExporter.json', fixture / 'UserSettings/AdsCallerPackageExporter.json')
        prefs = json.loads((source / 'UserSettings/AdsCallerPackageExporter.json').read_text(encoding='utf-8-sig'))
        package_version = prefs['packageVersion']
        if package_version.count('.') == 1: package_version += '.0'
        label = prefs['crossPromoPackageName'] + '-v' + package_version + '-UPM'
        log = OUT / (source_name + '.log')
        env = {**os.environ, 'ADS_DELIVERY_KIND': 'CrossPromo', 'ADS_DELIVERY_ROOT': str(OUT)}
        command = [str(Path('C:/Program Files/Unity/Hub/Editor') / version / 'Editor/Unity.exe'), '-batchmode', '-nographics',
            '-projectPath', str(fixture), '-logFile', str(log), '-executeMethod', 'CatalogImageRegression.Run']
        print('RUN ' + source_name, flush=True)
        process = subprocess.run(command, env=env, timeout=600, creationflags=subprocess.CREATE_NO_WINDOW)
        text = log.read_text(encoding='utf-8', errors='replace')
        assert process.returncode == 0 and 'CATALOG_IMAGE_REGRESSION_PASS' in text and 'error CS' not in text, text[-7000:]
        output = OUT / label
        archives = list(output.glob('*.tgz'))
        assert len(archives) == 2, output
        for archive_path in archives:
            with tarfile.open(archive_path) as archive:
                manifest = json.load(archive.extractfile('package/package.json'))
                assert manifest['version'] == package_version
                names = archive.getnames()
                assert len(names) == len(set(names))
                assert all(n.startswith('package/') and '..' not in Path(n).parts for n in names)
                for member in archive:
                    assert len(archive.extractfile(member).read()) == member.size
                    if not member.name.endswith('.meta'): assert member.name + '.meta' in names
                if manifest['name'].endswith('cross-promo'):
                    assert archive.extractfile('package/SalonAds/Scripts/Core/CatalogLoader.cs').read() == (source / 'Assets/AdsCaller/SalonAds/Scripts/Core/CatalogLoader.cs').read_bytes()
                for dependency, dep_version in manifest.get('dependencies', {}).items():
                    if dependency.startswith('com.adscaller.family.'): assert dep_version == package_version
        results.append(dict(source=str(source), output=str(output), label=label, log=str(log), checks=text.count('CATALOG_CHECK_PASS'),
            sha256={p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in archives}))
    DEST.mkdir(parents=True)
    for result in results:
        target = DEST / result['label']
        shutil.copytree(result['output'], target)
        result['delivered'] = str(target)
    (OUT / 'receipt.json').write_text(json.dumps(results, indent=2))
    print('CATALOG_IMAGE_DELIVERY_PASS ' + str(DEST), flush=True)
    print(json.dumps(results, indent=2), flush=True)
finally:
    server.shutdown()
