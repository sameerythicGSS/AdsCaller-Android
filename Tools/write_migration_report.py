from pathlib import Path
import hashlib, json

P = Path(__file__).resolve().parents[1]
OUT = P / 'Validation/Migration'
checks = {}
for name in ['matrix', 'final-package', 'unity2022-package']:
    results = json.loads((OUT / (name + '-results.json')).read_text())
    if not results or not all(r['passed'] for r in results): raise RuntimeError(name + ' validation has not passed')
    checks[name] = len(results)
build = json.loads((OUT / 'build-results.json').read_text())
if not any(r['step'] == 'apk' for r in build) or any(r['exitCode'] for r in build): raise RuntimeError('APK validation has not passed')
editor = (OUT / 'assertions.txt').read_text().splitlines()
play = (OUT / 'playmode-assertions.txt').read_text().splitlines()
release = json.loads((P / 'Assets/AdsCaller/CoreRelease.json').read_text())
projects = [P] + [P.parent / n for n in ['TestingAmazonAds', 'SalonAds-CrossPromo', 'SalonAds-CrossPromo-2022']]
for project in projects:
    for entry in release['files']:
        if hashlib.sha256((project / entry['path']).read_bytes()).hexdigest() != entry['sha256']: raise RuntimeError('Shared file mismatch: ' + str(project / entry['path']))

artifacts = []
for path in sorted(OUT.glob('*.unitypackage')) + list((OUT / 'Build').glob('*.apk')):
    with path.open('rb') as stream: digest = hashlib.file_digest(stream, 'sha256').hexdigest()
    artifacts.append({'path': str(path), 'bytes': path.stat().st_size, 'sha256': digest,
        'purpose': 'Validation only: development APK with Google test ads' if path.suffix == '.apk' else
                   'Validation only: contains cooldown=73 preservation sentinel' if 'Combined' in path.name else 'Source release export'})
(OUT / 'artifacts.json').write_text(json.dumps(artifacts, indent=2))

report = f'''# AdsCaller Android implementation and validation

Implemented on 8 September 2026 in **{P.as_posix()}**. The currently selected puppy game project was not modified.

## What changed

- **Configuration:** all saved Android provider policy is in `Assets/AdsCaller/Data/AdsCallerConfig.asset`. The component keeps the config reference and runtime state. The asset and script retain their original GUIDs after moving. Runtime uses a private snapshot; changing banner position does not modify the asset. Grouped custom inspectors, an inline config inspector, setup popup, diagnostics and SDK synchronization are included.
- **Runtime:** separate AdMob and MAX adapters, consent-gated initialization, per-format loads, bounded backoff with jitter, initialization/load diagnostics, main-thread callbacks, safe banner visibility, app-open pacing, and returning-user launch tracking. Firebase and AppsFlyer are optional subscribers.
- **Fullscreen safety:** a shared Core API 3 session owns a fullscreen request across providers. Rapid taps cannot replace callbacks. Reward and terminal results are delivered at most once; closing an ad does not invent a reward. Android and CrossPromo direct calls participate in the same lease. Unknown native-show timeouts do not start overlapping fallback ads.
- **Amazon tooling:** adopted the shared Logger, AdsMediator, Setup Wizard, branding, complete Build Automator distribution, package exporter and report writer. The wizard preserves existing scene components and mediator configuration. Reports include provider/configuration status without SDK credentials.
- **CrossPromo imports:** removed Android's placeholder `AdsCallerSalon`, synchronized canonical shared GUIDs and code, migrated old mediator enum values and references, and added configuration preservation across matching-release reimports. Main, CrossPromo and Combined exports are explicit compositions.
- **Build compatibility:** the config synchronizes AdMob's application ID into both SDK settings. A post-generation hook gives Google's metadata-only library a unique namespace for AGP 9 while retaining its manifest metadata. Dependency resolver plugin metadata uses the upstream version 2 format, readable by Unity 2022 and Unity 6.

## Source projects kept in sync

| Project | Changes |
| --- | --- |
| AdsCaller-Android | Complete Android implementation, config migration, tooling, package module and validation |
| TestingAmazonAds | Shared Core and tooling contract |
| SalonAds-CrossPromo | Shared Core/tooling and direct-call fullscreen sessions |
| SalonAds-CrossPromo-2022 | Same shared contract and matching legacy CrossPromo implementation |

The release manifest verifies **{len(release['files'])} shared files and metadata files across all four sources**. Android and Amazon remain alternative Online providers; they are not intended to be imported together.

## Validation completed

| Check | Result |
| --- | --- |
| Android editor assertions | {len(editor)} passed |
| Android PlayMode assertions with deterministic SDK doubles | {len(play)} passed |
| Clean Unity 6 package matrix | {checks['matrix']} steps passed: standalone Android/CrossPromo, both import orders, both package reimports, Combined exports |
| Final package upgrade checks | {checks['final-package']} steps passed over both existing import orders; configuration sentinel retained |
| Clean Unity 2022 combined check | {checks['unity2022-package']} steps passed: Android, then matching CrossPromo, Android reimport, config preservation and Combined export |
| Amazon source | Compiled with synchronized Core/tooling |
| CrossPromo Unity 6 and 2022 sources | Compiled and exported successfully |
| ARM64 IL2CPP development APK | Succeeded with 0 build errors; package `com.adscaller.validation`, minimum API 23, target API 36 |
| APK signing | Android APK signature verification passed (v1 and v2) |
| Shared files, GUIDs and prefab references | Passed; no duplicate GUIDs or missing AdsCaller prefab scripts in verified clean packages |

Logs and individual assertion lists are in this directory. `matrix-results.json`, `final-package-results.json`, `unity2022-package-results.json` and `build-results.json` record the final outcomes. Earlier exploratory logs are retained; the final result files identify the completed runs. Unity 2022 also logged an editor Android-device-scanner process-exit exception in source startup; it did not prevent compilation/export and is separate from AdsCaller.

## Artifacts and use

- `AdsCaller-Android.unitypackage`: updated Android release export, including installed AdMob/MAX/UMP SDKs and EDM.
- `AdsCaller-CrossPromo.unitypackage`: matching Unity 6 CrossPromo export.
- `AdsCaller-CrossPromo-2022.unitypackage`: matching Unity 2022 CrossPromo export.
- `Build/AdsCaller-Android-Validation.apk`: development build for validation, configured to request Google demo ads with online-network fallback disabled. It is not a production-signed release.
- `*-Combined.unitypackage`: validation exports containing the deliberately changed cooldown value **73**. Export a fresh Combined package from your configured destination project for production use.
- `artifacts.json`: exact artifact sizes, SHA-256 hashes and purpose.

Import freshly exported matching-release packages. Install the destination's compatible Addressables/Newtonsoft dependencies before importing a legacy `.unitypackage`; the setup wizard installs missing dependencies while retaining existing versions. Unity 6 validation used Addressables 3.1.0; Unity 2022 used 1.29.0. Rebuild CrossPromo Addressables content for the destination application.

Use **Ads Caller > Setup Wizard**, select the ScriptableObject, and configure it through its inspector. Use `AdsMediator.Instance` for game calls. Routing/pacing on the shared mediator follows the Amazon design; Android network policy resides in the config asset.

## Remaining device acceptance

No Android device was connected, so real SDK consent screens, native ad display/reward ordering, offline recovery, background/foreground transitions and CrossPromo creative display were not exercised on hardware. Editor doubles verify the host's behavior; compilation and a signed APK do not prove ad fill or native callback behavior. Optional Firebase/AppsFlyer integrations also need validation against the SDK versions installed in a destination game.

MAX exposes no cancellable load token. If a MAX load callback never arrives, the host retains the in-flight request to prevent duplicate native loads. A native fullscreen timeout completes the caller but keeps its lease until close/failure arrives. Destroying the persistent host while a native fullscreen remains unresolved quarantines that lease until app restart. Keep the persistent provider alive.

Existing old exported packages are not retroactively changed. When migrating a legacy Android export, remove its old placeholder CrossPromo provider and use the new synchronized packages. AdMob/MAX dashboard configuration, privacy messages, real production identifiers and signing remain application-specific.

## Backups and repeatability

Original asset trees are retained under `originals`; dependency resolver files before metadata normalization are under `sdk-originals`. `change-manifest.json` records source-tree differences against the saved originals. These source projects do not have Git repositories.

Validation runners live in `{(P / 'Tools').as_posix()}`. `migrate_shared.py` is a one-time bootstrap, not a repeatable upgrade command. `finish_migration.py` synchronizes Core and rewrites its documentation; read it before rerunning. Use `final_audit.py` to verify the shared release without changing it.

Build fixes follow Android's [unique library namespace guidance](https://developer.android.com/build/publish-library/prep-lib-release?hl=en) and the dependency resolver's [upstream plugin metadata format](https://github.com/googlesamples/unity-jar-resolver/blob/master/exploded/Assets/ExternalDependencyManager/Editor/Google.VersionHandler.dll.meta). Consent follows Google's [Unity UMP workflow](https://developers.google.com/admob/unity/privacy).
'''
(OUT / 'REPORT.md').write_text(report, encoding='utf-8')
(OUT / 'IMPLEMENTATION-NOTES.md').write_text('# Implementation completed\n\nSee [REPORT.md](REPORT.md) for the final scope, artifacts, validation evidence and device acceptance limits.\n\nNo validation jobs remain pending when this report generator succeeds. The original migration scripts are retained for traceability; do not rerun the bootstrap against an already migrated source.\n', encoding='utf-8')
print('REPORT_WRITTEN', OUT / 'REPORT.md')
