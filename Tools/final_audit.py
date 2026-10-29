from pathlib import Path
import json,hashlib,re
from migrate_shared import ANDROID as P, PEERS, BACKUP

release=json.loads((P/'Assets/AdsCaller/CoreRelease.json').read_text())
errors=[]
for project in [P]+PEERS:
    for entry in release['files']:
        p=project/entry['path']
        if not p.exists() or hashlib.sha256(p.read_bytes()).hexdigest()!=entry['sha256']:
            errors.append(project.name+': '+entry['path'])
    if (project/'Assets/AdsCaller/CoreRelease.json').read_bytes()!=(P/'Assets/AdsCaller/CoreRelease.json').read_bytes():errors.append(project.name+': release manifest')

changes={}
for project in [P]+PEERS:
    changes[project.name]={'modified':[],'added':[],'removed':[]}
    for folder in ['Assets/AdsCaller','Assets/Editor','Assets/MMPHandler']:
        current={p.relative_to(project).as_posix():p for p in (project/folder).rglob('*') if p.is_file()}
        original={p.relative_to(BACKUP/project.name).as_posix():p for p in (BACKUP/project.name/folder).rglob('*') if p.is_file()}
        for rel,p in current.items():
            if rel not in original:changes[project.name]['added'].append(rel)
            elif p.read_bytes()!=original[rel].read_bytes():changes[project.name]['modified'].append(rel)
        changes[project.name]['removed'].extend(sorted(set(original)-set(current)))
(P/'Validation/Migration/change-manifest.json').write_text(json.dumps(changes,indent=2))

guidmap={}
for meta in (P/'Assets').rglob('*.meta'):
    m=re.search(r'^guid: (\w+)',meta.read_text(errors='replace'),re.M)
    if m:guidmap[m[1]]=meta
for script in ['AdsManager','appsflyerController']:
    matches=[(g,p) for g,p in guidmap.items() if p.name==script+'.cs.meta']
    for guid,p in matches:
        references=[str(a.relative_to(P)) for a in (P/'Assets/AdsCaller').rglob('*') if a.suffix in ['.prefab','.unity'] and guid in a.read_text(errors='replace')]
        print('Legacy scene references',script,references)

print('Shared files verified:',len(release['files']),'in',len(PEERS)+1,'projects')
print('Differences:',{p:{k:len(v) for k,v in counts.items()} for p,counts in changes.items()})
print('Core mismatches:',errors)
if errors:raise SystemExit(1)
