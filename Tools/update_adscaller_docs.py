"""Update integration documentation across all four release sources."""
from migrate_adscaller import *
import os

def main():
    for project in PROJECTS:
        guide=project/'Assets/AdsCaller/AdsCaller-UPM-Guide.md'
        write(guide,(ROOT/'Assets/AdsCaller/AdsCaller-UPM-Guide.md').read_bytes()); meta(guide)
        moves=json.loads((project/'Tools/adscaller-moves.json').read_text())
        # Each project has its own entry point to the common release tool in this workspace.
        write(project/'Tools/Build-AdsCaller-UPM.ps1','''param([string]$Output)
$ErrorActionPreference = 'Stop'
$workspace = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$builder = Join-Path $workspace 'AdsCaller-Android/Tools/adscaller_upm.py'
if (!(Test-Path -LiteralPath $builder)) { throw 'Keep the four release source projects together to build the full release set.' }
if ($Output) { python $builder build --output $Output } else { python $builder build }
if ($LASTEXITCODE -ne 0) { throw 'Ads Caller UPM export failed.' }
''')
        for doc in (project/'Assets/AdsCaller').rglob('*.md'):
            if doc.name=='AdsCaller-UPM-Guide.md': continue
            s=doc.read_text(encoding='utf-8-sig')
            s=re.sub(r'(?<!GSS )Ads Caller >','Ads Caller >',s)
            s=re.sub(r'(?<!GSS )Ads Caller/','Ads Caller/',s)
            s=s.replace('The wizard installs missing dependencies and preserves existing package versions and scene components.',
                'UPM resolves mandatory dependencies before compilation. The independent Ads Caller setup wizard preserves existing scene components and prepares writable project configuration.')
            for a,b in moves.items(): s=s.replace(a,b)
            link=os.path.relpath(guide,doc.parent).replace('\\','/')
            notice='> Ads Caller UPM release: use [Ads Caller installation and migration]('+link+') for the current assembly layout, dependency versions, package installation, writable configuration, and compilation-error limitations. Any older unitypackage instructions below apply only to legacy distribution.\n\n'
            if '> Ads Caller UPM release:' not in s:
                lines=s.splitlines(keepends=True); at=1 if lines and lines[0].startswith('#') else 0
                lines.insert(at,'\n'+notice); s=''.join(lines)
            write(doc,s)
        write(project/'AdsCaller-README.md',f'''# Ads Caller — {project.name}

Start with [installation and migration](Assets/AdsCaller/AdsCaller-UPM-Guide.md).

This is an editable release source project. Its current Assets layout and metadata are preserved for legacy exports; the distribution builder generates UPM packages with separate Core, provider, and editor assemblies.

Open **Ads Caller > Setup Wizard** after compilation. UPM resolves required packages before this window loads. The wizard verifies scene components and creates writable configuration assets for UPM users.

Source changes and new tooling are documented in the shared guide. Original assets for this migration are retained in the Android source under `Validation/GSS-Migration/originals/{project.name}`. Test reports are under the Android source's `Validation/GSS-Migration` directory.

From the Android source workspace, run `python Tools/adscaller_upm.py build` to produce a release containing all four modules and both CrossPromo compatibility lines. No registry publication is performed. The generated installer works without Unity compilation.
''')
    print('ADSCALLER_DOCUMENTATION_UPDATED_FOUR_PROJECTS')

if __name__=='__main__': main()
