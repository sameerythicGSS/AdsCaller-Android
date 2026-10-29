"""Deploy only the shared exporter fix; never synchronize user-edited prefabs/configuration."""
from pathlib import Path
import hashlib, json, shutil
from migrate_adscaller import ROOT, PROJECTS, write

EXPORTER='Assets/AdsCaller/Scripts/Editor/AdsCallerPackageExporter.cs'
GUIDE='Assets/AdsCaller/AdsCaller-UPM-Guide.md'
OUTPUT=ROOT/'Validation/ExporterFix'

def main():
    # Keep the two exception-guarded blocks formatted without changing their logic.
    source_text=(ROOT/EXPORTER).read_text(encoding='utf-8')
    for start_marker,end_marker in [
        ('        CollectMissing(CoreAssets, missing);','        }\n        catch (Exception exception) { missing.Add'),
        ('        foreach (KeyValuePair<string, string> expected in ExpectedCoreGuids)','        }\n        catch (Exception exception) { errors.Add')]:
        # Only normalize the original eight-space indentation once.
        if '\n'+start_marker in source_text:
            start=source_text.index('\n'+start_marker)+1
            end=source_text.index(end_marker,start)
            source_text=source_text[:start]+''.join('    '+line if line.strip() else line for line in source_text[start:end].splitlines(keepends=True))+source_text[end:]
    write(ROOT/EXPORTER,source_text)
    fixed=(ROOT/EXPORTER).read_bytes()
    original=(PROJECTS[1]/EXPORTER).read_bytes()
    for project in PROJECTS:
        for rel in (EXPORTER, GUIDE, 'Assets/AdsCaller/CoreRelease.json'):
            backup=OUTPUT/'originals'/project.name/rel
            if not backup.exists():
                write(backup, original if rel==EXPORTER and project==ROOT else (project/rel).read_bytes())
        write(project/EXPORTER, fixed)
        write(project/GUIDE,(ROOT/GUIDE).read_bytes())
        guide=(project/GUIDE).read_text(encoding='utf-8')
        if '## Package exporter availability' not in guide:
            guide+='''
## Package exporter availability

Open **Ads Caller > Package Exporter**. Main is available when its Online provider is installed; CrossPromo is available when its own provider is installed. Combined and Export All require both providers. Optional demo folders are included when available and never block an otherwise complete export. The network-SDK checkbox applies only to Main/Combined; turn it off only when intentionally distributing without bundled SDKs.

The window lists the exact blockers for each export. Missing required assets, changed canonical GUIDs, incompatible Core APIs, and invalid release manifests remain blocking errors. Local content changes (including edited prefab values) are warnings, not permanent button locks. Interactive export asks you to review those changes before exporting their current contents. It never resets the prefab or silently rewrites the release baseline.

Preflight refreshes when project assets or options change and when the window regains focus. **Refresh preflight** also forces a rescan. The window stays quiet in the Console during redraw; export reruns validation immediately before writing. Exit Play Mode and wait for compilation/import to finish before exporting.
'''
            write(project/GUIDE,guide)
        manifest_path=project/'Assets/AdsCaller/CoreRelease.json'
        manifest=json.loads(manifest_path.read_text(encoding='utf-8'))
        for entry in manifest['files']:
            if entry['path'] in (EXPORTER,GUIDE):
                entry['sha256']=hashlib.sha256((project/entry['path']).read_bytes()).hexdigest()
        write(manifest_path,json.dumps(manifest,indent=2)+'\n')
    # The exporter is maintained source, not regenerated from an obsolete backup.
    sync=ROOT/'Tools/sync_adscaller.py'
    code=sync.read_text(encoding='utf-8')
    start=code.index('    exporter=')
    end=code.index('    for p in PROJECTS:',start)
    additions=next(line for line in code[start:end].splitlines() if line.startswith('    additions='))
    code=code[:start]+"    exporter=(ROOT/f'{scripts}/Editor/AdsCallerPackageExporter.cs').read_text(encoding='utf-8')\n"+additions+'\n'+code[end:]
    write(sync,code)
    print('EXPORTER_FIX_DEPLOYED_FOUR_PROJECTS')

if __name__=='__main__': main()
