"""Build an isolated Fire-tablet reproduction using the actual consumer splash loader.

Run with --baseline to reproduce Ragdoll's old activation gate, or --punch to
check Punch's preserved six-second splash. Install the resulting APK on the
test device and collect STARTUP_PROBE_RESULT / STARTUP_SCENE_RESULT in logcat.
The production games and their saved data are never installed or modified here.
"""
from pathlib import Path
import argparse
import os
import re
import shutil
import subprocess

ROOT = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser()
parser.add_argument('--baseline', action='store_true')
parser.add_argument('--punch', action='store_true')
args = parser.parse_args()
assert not (args.baseline and args.punch), 'Choose one reproduction variant'
fixture = ROOT / 'Validation/RF/c'
source = Path('D:/Sam_Data/Projects_Amazon/_TestProjects/AdsCaller-CrossPromo')
games = Path('D:/Sam_Data/Projects_Amazon/Khoj')
out = ROOT / 'Validation/CatalogStartup/device'
out.mkdir(parents=True, exist_ok=True)
variant = 'queue-baseline' if args.baseline else 'punch-fixed' if args.punch else 'queue-fixed'
for rel in ('Assets/AdsCaller/SalonAds/Scripts', 'Assets/AdsCaller/SalonAds/Prefabs', 'Assets/AdsCaller/Scripts'):
    shutil.copytree(source / rel, fixture / rel, dirs_exist_ok=True)
loader = (ROOT / 'Validation/CatalogStartup/originals/consumers/ragdoll/SceneLoaderWithFill.cs'
          if args.baseline else games / 'com.ama.khoj.ragdollkiller/Assets/SceneLoaderWithFill.cs')
shutil.copy2(loader, fixture / 'Assets/SceneLoaderWithFill.cs')
shutil.copy2(games / 'com.ama.khoj.punchsmash/Assets/Scripts/Managers/LoadingManager.cs', fixture / 'Assets/LoadingManager.cs')
shutil.copy2(ROOT / 'Tools/CatalogStartupProbe.cs', fixture / 'Assets/CatalogStartupProbe.cs')
shutil.copy2(ROOT / 'Tools/CatalogStartupBuild.cs', fixture / 'Assets/BannerValidation/Editor/CatalogStartupBuild.cs')
settings = fixture / 'ProjectSettings/ProjectSettings.asset'
text = settings.read_text()
match = re.search(r'(  scriptingDefineSymbols:\n    Android: )([^\n]*)', text)
assert match, 'Expected Android defines in the disposable fixture'
defines = [s for s in match[2].split(';') if s and s != 'STARTUP_PUNCH']
if args.punch:
    defines.append('STARTUP_PUNCH')
settings.write_text(text[:match.start(2)] + ';'.join(defines) + text[match.end(2):])
apk = out / (variant + '.apk')
result = subprocess.run([
    'C:/Program Files/Unity/Hub/Editor/6000.0.79f1/Editor/Unity.exe',
    '-batchmode', '-nographics', '-quit', '-projectPath', str(fixture),
    '-buildTarget', 'Android', '-executeMethod', 'CatalogStartupBuild.Run',
    '-logFile', str(out / ('build-' + variant + '.log')),
], env={**os.environ, 'ADS_STARTUP_APK': str(apk)}, timeout=600,
    creationflags=subprocess.CREATE_NO_WINDOW)
assert result.returncode == 0 and apk.exists(), 'Startup device fixture build failed'
assert apk.with_suffix('.apk.result.txt').read_text().startswith('Succeeded')
print('CATALOG_STARTUP_BUILD_PASS ' + str(apk), flush=True)
