"""Import an actual standalone export, relocate it, and exercise export from clean Unity projects."""
from pathlib import Path
import argparse, json, shutil, tarfile
from validate_requested_ads_fixes import ROOT, OUT, FIXTURES, run

DRIVER = '''using System;
using System.IO;
using UnityEditor;
using UnityEngine;
public static class StandaloneBuildExportValidation
{
    public static void Run()
    {
        string output = Environment.GetEnvironmentVariable("ADS_FIX_STANDALONE_OUTPUT");
        OutBuild.BuildDashboardWindow.ExportStandalonePackage(output);
        if (!File.Exists(output) || new FileInfo(output).Length == 0) throw new Exception("Standalone re-export missing");
        foreach (var type in new[] { typeof(OutBuild.BuildDashboard), typeof(OutBuild.BuildFullControlsDashboard) })
        {
            var window = ScriptableObject.CreateInstance(type);
            try
            {
                var guide = typeof(OutBuild.BuildDashboardWindow).GetMethod("OpenGuide", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                // Resolve the folder through the same method used by guide and export actions.
                var folder = typeof(OutBuild.BuildDashboardWindow).GetMethod("ToolFolder", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                if (string.IsNullOrEmpty((string)folder.Invoke(null, null))) throw new Exception(type.Name + " folder missing");
            }
            finally { UnityEngine.Object.DestroyImmediate(window); }
        }
        Debug.Log("ADS_FIX_STANDALONE_IMPORT_PASS");
    }
}
'''

def validate(version, embedded):
    fixture = FIXTURES / ('standalone-' + ('22' if version.startswith('2022') else '6') + ('-upm' if embedded else ''))
    package = OUT / 'Packages/AdsCaller-Android-BuildAutomator.unitypackage'
    target_root = 'Packages/com.out.build-automator' if embedded else 'Assets/Tools/RelocatedBuildAutomator'
    with tarfile.open(package, 'r:gz') as archive:
        members = {m.name: m for m in archive.getmembers()}
        for member in archive.getmembers():
            if not member.name.endswith('/pathname'): continue
            path = archive.extractfile(member).read().decode('utf-8')
            target = fixture / path.replace('Assets/Editor/BuildAutomator', target_root, 1)
            prefix = member.name.removesuffix('/pathname')
            content = members.get(prefix + '/asset')
            if content is not None:
                target.parent.mkdir(parents=True, exist_ok=True)
                target.write_bytes(archive.extractfile(content).read())
            metadata = members.get(prefix + '/asset.meta')
            if metadata is not None:
                meta = Path(str(target) + '.meta'); meta.parent.mkdir(parents=True, exist_ok=True)
                meta.write_bytes(archive.extractfile(metadata).read())
    (fixture / 'Assets/Editor').mkdir(parents=True, exist_ok=True)
    (fixture / 'Assets/Editor/StandaloneBuildExportValidation.cs').write_text(DRIVER)
    (fixture / 'Packages').mkdir(parents=True, exist_ok=True)
    (fixture / 'Packages/manifest.json').write_text(json.dumps({'dependencies': {}}))
    (fixture / 'ProjectSettings').mkdir(parents=True, exist_ok=True)
    (fixture / 'ProjectSettings/ProjectVersion.txt').write_text('m_EditorVersion: ' + version + '\n')
    output = OUT / 'Packages' / (fixture.name + '-reexport.unitypackage')
    result = run(fixture, version, 'StandaloneBuildExportValidation.Run', fixture.name, ADS_FIX_STANDALONE_OUTPUT=str(output))
    result.update(version=version, embeddedPackage=embedded, output=str(output))
    result['passed'] = result['exit'] == 0 and not result['errors'] and 'ADS_FIX_STANDALONE_IMPORT_PASS' in result['markers']
    if output.exists():
        with tarfile.open(output, 'r:gz') as archive:
            paths = [archive.extractfile(m).read().decode('utf-8') for m in archive.getmembers() if m.name.endswith('/pathname')]
        result['isolated'] = bool(paths) and all(p.startswith(target_root + '/') or p == target_root for p in paths)
        result['passed'] &= result['isolated']
    print(json.dumps(result), flush=True)
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / (fixture.name + '-results.json')).write_text(json.dumps(result, indent=2))
    return result['passed']

if __name__ == '__main__':
    parser = argparse.ArgumentParser(); parser.add_argument('--version', default='6000.0.79f1'); parser.add_argument('--embedded', action='store_true'); args = parser.parse_args()
    raise SystemExit(0 if validate(args.version, args.embedded) else 1)
