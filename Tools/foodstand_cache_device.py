"""Exercise the separate full Food Stand app without touching production saves."""
from pathlib import Path
import subprocess, sys, time, json, shlex

ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'Validation/CatalogCacheThreading/device'
ADB='C:/Program Files/Unity/Hub/Editor/6000.0.79f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe'
SERIAL='192.168.0.134:32801'
PACKAGE='com.adscaller.foodstand.cachevalidation'
variant=sys.argv[1];mode=sys.argv[2]
assert variant in ('baseline','threaded') and mode in ('cold','warm')
label=variant+'-'+mode
def adb(*args,check=True,timeout=180):
    r=subprocess.run([ADB,'-s',SERIAL,*args],capture_output=True,timeout=timeout)
    if check and r.returncode:raise RuntimeError(r.stderr.decode(errors='replace')+r.stdout.decode(errors='replace'))
    return r.stdout
assert adb('shell','getprop','ro.product.model').strip()==b'KFTUWI'
if mode=='cold':
    apk=OUT/('foodstand-'+variant+'.apk');assert apk.exists()
    print(adb('install','-r',str(apk)).decode(),flush=True)
adb('reverse','tcp:18779','tcp:18779')
adb('shell','am','force-stop',PACKAGE)
if mode=='cold':
    cache_root='/sdcard/Android/data/'+PACKAGE+'/files'
    backup=cache_root+'/AdCache.before-'+label+'-'+str(int(time.time()))
    assert cache_root=='/sdcard/Android/data/com.adscaller.foodstand.cachevalidation/files' and backup.startswith(cache_root+'/AdCache.before-')
    fixture=OUT/'orphan-fixture.bin';fixture.write_bytes(b'fixture\0'*1024)
    adb('push',str(fixture),'/data/local/tmp/foodstand-cache-fixture.bin')
    command=f'mkdir -p {cache_root}; if [ -d {cache_root}/AdCache ]; then mv {cache_root}/AdCache {backup}; fi; mkdir -p {cache_root}/AdCache/ThreadingValidationOrphan; '
    command+='for i in '+' '.join(map(str,range(100)))+f'; do cp /data/local/tmp/foodstand-cache-fixture.bin {cache_root}/AdCache/ThreadingValidationOrphan/$i.bin; done'
    adb('shell','run-as',PACKAGE,'sh','-c',shlex.quote(command))
log_path=OUT/(label+'.log')
with log_path.open('wb') as log:
    capture=subprocess.Popen([ADB,'-s',SERIAL,'logcat','-v','threadtime','-T','1','Unity:I','AndroidRuntime:E','*:S'],stdout=log,stderr=subprocess.STDOUT)
    try:
        print(adb('shell','monkey','-p',PACKAGE,'-c','android.intent.category.LAUNCHER','1').decode(),flush=True)
        start=time.monotonic()
        while time.monotonic()-start<175:
            time.sleep(1)
            if 'FOOD_CACHE_RESULT' in log_path.read_text(errors='replace'):break
        (OUT/(label+'.png')).write_bytes(adb('exec-out','screencap','-p'))
    finally:
        capture.terminate();capture.wait(timeout=10)
text=log_path.read_text(errors='replace')
markers=[line for line in text.splitlines() if 'FOOD_CACHE_' in line]
passed=any('FOOD_CACHE_RESULT applied=True' in line and 'initialized=True' in line for line in markers)
if variant=='threaded':passed=passed and any('FOOD_CACHE_WORKER' in line and 'passed=True' in line for line in markers)
report={'variant':variant,'mode':mode,'passed':passed,'markers':markers,
        'orphanRemaining':adb('shell','run-as',PACKAGE,'ls','/sdcard/Android/data/'+PACKAGE+'/files/AdCache/ThreadingValidationOrphan',check=False).decode(errors='replace')}
(OUT/(label+'.json')).write_text(json.dumps(report,indent=2))
print(json.dumps(report,indent=2),flush=True)
raise SystemExit(0 if passed else 1)
