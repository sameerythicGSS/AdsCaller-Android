import json
from migrate_shared import ANDROID as P
release=json.loads((P/'Assets/AdsCaller/CoreRelease.json').read_text())
count=0
for entry in release['files']:
    p=P/entry['path']
    if not p.name.endswith('.cs.meta'):continue
    s=p.read_text()
    if 'MonoImporter:' not in s:
        s=s.rstrip()+'\nMonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
        p.write_text(s,encoding='utf-8');count+=1
print('Normalized',count,'shared script metadata files for Unity 2022/6.')
