"""Verify source GUID/configuration preservation and the shared Ads Caller assembly boundary."""
from migrate_adscaller import *

def main():
    results=[]
    for project in PROJECTS:
        moves=json.loads((project/'Tools/adscaller-moves.json').read_text())
        original=BACKUP/project.name
        count=0
        for rel in ('Assets/AdsCaller','Assets/MMPHandler'):
            for before in (original/rel).rglob('*.meta'):
                old=before.relative_to(original).as_posix()[:-5]
                after=project/(moves.get(old,old)+'.meta')
                if not after.exists(): raise AssertionError('Missing original metadata: '+str(after))
                a=re.search(r'^guid: (\w+)',before.read_text(),re.M)
                b=re.search(r'^guid: (\w+)',after.read_text(),re.M)
                if a and (not b or a[1]!=b[1]): raise AssertionError('GUID changed: '+str(after))
                count+=1
        configs=[]
        for before in (original/'Assets/AdsCaller').rglob('*.asset'):
            # Project configuration and catalog assets must remain byte-for-byte intact.
            rel=before.relative_to(original).as_posix()
            if '/Data/' not in rel and '/Database/' not in rel and not rel.endswith('/AdsConfiguration.asset'): continue
            after=project/moves.get(rel,rel)
            if before.read_bytes()!=after.read_bytes(): raise AssertionError('Configuration changed: '+str(after))
            configs.append(rel)
        manifest=json.loads((project/'Assets/AdsCaller/CoreRelease.json').read_text())
        for entry in manifest['files']:
            if hashlib.sha256((project/entry['path']).read_bytes()).hexdigest()!=entry['sha256']: raise AssertionError('Shared hash mismatch: '+entry['path'])
        bootstrap=json.loads((project/'Assets/AdsCaller/Scripts/Editor/AdsCaller.Editor.asmdef').read_text())
        assert bootstrap['references']==[] and bootstrap['precompiledReferences']==[] and bootstrap['overrideReferences']
        results.append(dict(project=project.name,passed=True,preservedGuids=count,unchangedConfigurationAssets=len(configs),sharedFiles=len(manifest['files'])))
    write(ROOT/'Validation/AdsCaller-Branding/source-audit.json',json.dumps(results,indent=2)+'\n')
    print(json.dumps(results,indent=2)); print('ADSCALLER_SOURCE_AUDIT_PASS')

if __name__=='__main__': main()
