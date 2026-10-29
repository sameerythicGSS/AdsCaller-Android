from pathlib import Path
import json,re,sys
P=Path(__file__).resolve().parents[1]
p=Path(sys.argv[1]) if len(sys.argv)>1 else sorted((P/'Validation/Migration/CleanProjects').glob('20*/android-first'))[-1]
s=(p/'Assets/AdsCaller/Scripts/Editor/AdsCallerPackageExporter.cs').read_text()
m=json.loads((p/'Assets/AdsCaller/AndroidNetworkModule.json').read_text())
roots=m['assets']+m['sdks']
for name in ['CoreAssets','CrossPromoAssets','CrossPromoSampleAssets','NetworkSampleAssets']:
    roots+=re.findall(r'"(Assets/[^"]+)"',s.split('private static readonly string[] '+name+' =')[1].split('};')[0])
print(p)
print('Missing paths:',[r for r in roots if not (p/r).exists()])
for r in roots:
    if (p/r).is_dir() and not (p/(r+'.meta')).exists():print('Missing folder meta:',r)
