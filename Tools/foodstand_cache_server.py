"""Serve unmodified real catalog rows with an alias for the separate Food Stand app."""
from pathlib import Path
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json, threading, collections

ROOT=Path(__file__).resolve().parents[1]/'Validation/CatalogCacheThreading/device'
mapping=json.loads((ROOT/'mapping.json').read_text())
allowed=next(row['com.ama.al.food.stand'] for row in mapping if 'com.ama.al.food.stand' in row)
mapping.append({'com.adscaller.foodstand.cachevalidation':allowed})
payloads={'/mapping':json.dumps(mapping).encode(),'/games':(ROOT/'games.json').read_bytes()}
counts=collections.Counter(); lock=threading.Lock()
class Handler(BaseHTTPRequestHandler):
    def log_message(self,*args):pass
    def do_GET(self):
        with lock:
            counts[self.path]+=1
            (ROOT/'server-counts.json').write_text(json.dumps(counts,indent=2))
        body=payloads.get(self.path,b'missing')
        self.send_response(200 if self.path in payloads else 404)
        self.send_header('Content-Type','application/json');self.send_header('Content-Length',str(len(body)))
        self.end_headers();self.wfile.write(body)
print('Serving Food Stand real catalog snapshots with test-app mapping alias on 18779',flush=True)
ThreadingHTTPServer(('127.0.0.1',18779),Handler).serve_forever()
