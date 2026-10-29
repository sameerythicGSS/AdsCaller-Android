"""Archive only superseded, Unity-generated GSS project files after solution regeneration."""
from migrate_adscaller import PROJECTS, ROOT
import json, shutil

archived = []
for project in PROJECTS:
    for source in project.glob('GSS.AdsCaller.*.csproj'):
        target = source.with_name(source.name.removeprefix('GSS.'))
        if not target.exists():
            raise RuntimeError('Unity has not regenerated ' + str(target))
        snapshot = ROOT/'Validation/AdsCaller-Branding/obsolete-generated-projects'/project.name/source.name
        if snapshot.exists(): raise RuntimeError('Archive collision: ' + str(snapshot))
        assert source.resolve().parent == project.resolve()
        assert snapshot.resolve().is_relative_to((ROOT/'Validation/AdsCaller-Branding').resolve())
        snapshot.parent.mkdir(parents=True, exist_ok=True)
        shutil.move(source, snapshot)
        archived.append(str(source))
(ROOT/'Validation/AdsCaller-Branding/archived-generated-projects.json').write_text(json.dumps(archived, indent=2))
print('Archived', len(archived), 'obsolete generated project files; no source assets deleted.')
