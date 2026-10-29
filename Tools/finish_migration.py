from pathlib import Path
import json,re,hashlib,shutil
from migrate_shared import ANDROID as P, PEERS, put, meta

def shared_report(s):
    if 'networkVariant' in s:return s
    s=s.replace('public int schemaVersion = 1;', 'public int schemaVersion = 2;\n        public string networkVariant;\n        public string[] installedProviders, adsConfiguration;')
    s=s.replace('report.schemaVersion = 1;', '''report.schemaVersion = 2;
            report.networkVariant = File.Exists("Assets/AdsCaller/AndroidNetworkModule.json") ? "Android" : "Amazon/CrossPromo";
            report.installedProviders = new[] { "AdsCaller", "AdsCallerSalon" }
                .Where(name => AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetType(name) != null)).ToArray();
            // Configuration status only. Never serialize credentials, SDK keys or device identifiers.
            report.adsConfiguration = AssetDatabase.FindAssets("t:AdsCallerConfig").Select(guid =>
            {
                string configPath = AssetDatabase.GUIDToAssetPath(guid);
                var config = new SerializedObject(AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(configPath));
                string[] flags = { "isAdsBypass", "useGoogleTestAds", "requestConsentOnInitialize", "canShowBanner", "canShowLargeBanner", "canShowInterstitial", "isUsingRewardedAd", "isUsingAppOpenAd" };
                return configPath + ": " + string.Join(", ", flags.Select(name => config.FindProperty(name))
                    .Where(p => p != null).Select(p => p.name + "=" + p.boolValue));
            }).OrderBy(value => value, StringComparer.Ordinal).ToArray();''')
    return s

p=P/'Assets/AdsCaller/Editor/ProjectReporter/SamProjectReporter.cs'
p.write_text(shared_report(p.read_text()),encoding='utf-8')

# Adapt actual CrossPromo providers in both supported Unity source projects.
for project in PEERS[1:]:
    rel='Assets/AdsCaller/SalonAds/Scripts/Core/AdsCallerSalon.cs'
    s=(project/rel).read_text(encoding='utf-8-sig')
    if 'IManagedFullscreenProvider' in s:continue
    s=s.replace('IAdsAvailabilityProvider, IResultOutAdsProvider','IAdsAvailabilityProvider, IResultOutAdsProvider, IManagedFullscreenProvider')
    pos=s.index('{',s.index('public class AdsCallerSalon'))+1
    s=s[:pos]+'\n    private AdsShowSession fullscreenSession;\n'+s[pos:]
    s=s.replace('    public void ShowInterstitial(Action<AdShowOutcome> onResult)\n    {', '''    public void ShowInterstitial(Action<AdShowOutcome> onResult)
    {
        if (!AdsShowSession.TryBegin(OutAdFormat.Interstitial, AdsProviderKind.CrossPromo, null, onResult, out var session)) return;
        fullscreenSession = session;
        try { ShowInterstitialInternal(outcome => { fullscreenSession = null; session.Complete(outcome.Result, outcome.Reason); }); }
        catch (Exception e) { fullscreenSession = null; session.Complete(AdShowResult.Failed, e.Message); }
    }

    private void ShowInterstitialInternal(Action<AdShowOutcome> onResult)
    {''')
    s=s.replace('    public void ShowRewardedAd(Action onSuccess, Action onFail)\n    {', '''    public void ShowRewardedAd(Action onSuccess, Action onFail)
    {
        ShowRewardedAd(onSuccess, outcome => { if (outcome.Result != AdShowResult.Completed) onFail?.Invoke(); });
    }

    private void ShowRewardedInternal(Action onSuccess, Action onFail)
    {''')
    a=s.index('    public void ShowRewardedAd(Action onSuccess, Action<AdShowOutcome> onResult)')
    b=s.index('    public AdAvailability GetAvailability',a)
    s=s[:a]+'''    public void ShowRewardedAd(Action onSuccess, Action<AdShowOutcome> onResult)
    {
        var availability = GetAvailability(OutAdFormat.Rewarded);
        if (!availability.CanShow)
        {
            onResult?.Invoke(new AdShowOutcome(AdShowResult.NotReady, OutAdFormat.Rewarded, AdsProviderKind.CrossPromo, availability.Reason));
            return;
        }
        if (!AdsShowSession.TryBegin(OutAdFormat.Rewarded, AdsProviderKind.CrossPromo, onSuccess, onResult, out var session)) return;
        fullscreenSession = session;
        try
        {
            ShowRewardedInternal(
                () => { session.EarnReward(); fullscreenSession = null; session.Complete(AdShowResult.Completed); },
                () => { fullscreenSession = null; session.Complete(AdShowResult.Closed, "Creative failed or closed without reward"); });
        }
        catch (Exception e) { fullscreenSession = null; session.Complete(AdShowResult.Failed, e.Message); }
    }

'''+s[b:]
    s=s.replace('    private void OnDestroy()\n    {','    private void OnDestroy()\n    {\n        fullscreenSession?.Complete(AdShowResult.Disabled, "CrossPromo provider destroyed");\n        fullscreenSession = null;')
    put(project,rel,s.encode())

# Keep optional SDK integrations from creating a Core dependency. Legacy sources are not exported.
for rel,symbol in [('Assets/AdsCaller/Scripts/Firebase/FirebaseManager.cs','ADSCALLER_FIREBASE'),('Assets/AdsCaller/Scripts/MMP/appsflyerController.cs','ADSCALLER_APPSFLYER')]:
    path=P/rel
    s=path.read_text()
    if not s.startswith('#if '+symbol): path.write_text('#if '+symbol+'\n'+s+'\n#endif\n')

# SDK-free Core guarantees, migration contract and package layout documentation.
doc='''# AdsCaller shared package composition — Core API 3

Android and Amazon each provide an Online provider; CrossPromo is optional. Choose one Online variant per project.

Shared Core, Logger, setup/export tools, branding, report writer and Build Automator must have identical contents and metadata across all release sources. CoreRelease.json records the SHA-256 of shared assets. Export preflight verifies contents, canonical GUIDs and API compatibility.

Main = Core + installed Online module. CrossPromo = Core + CrossPromo + Addressables assets. Combined = Core + both providers.

The Android module is described by AndroidNetworkModule.json. Its SDK bundle includes MAX, AdMob, UMP, their Android native plugin and EDM. Firebase and AppsFlyer are optional subscribers and are installed separately. No app-specific Gradle templates, AndroidManifest, credentials files, signing settings, machine preferences or local reports are exported.

Network configuration is Assets/AdsCaller/Data/AdsCallerConfig.asset; its script lives in Scripts/Core. Core contains no network SDK references. Network adapters live in Scripts/Network. Android and Amazon have different network configuration schemas; they are alternative variants, not additive modules.

Use matching-release packages and the CrossPromo source for the target Unity version. Install Addressables and Newtonsoft JSON before importing a legacy CrossPromo unitypackage. Rebuild Addressables content for the destination application after import. The wizard installs missing dependencies and preserves existing package versions and scene components.

Before exporting: validate Core, export with Ads Caller > Package Exporter, then import Main followed by CrossPromo and the reverse order in disposable clean projects. Reimport both to verify upgrades. Check script compilation, serialized references, missing scripts, runtime exclusion and reward outcomes. CrossPromo-only must compile without MAX/AdMob/Firebase/AppsFlyer.

Build Automator is the complete Assets/Editor/BuildAutomator distribution with the OutBuildAutomator shim. See its README for build, deployment and CI commands. Project Reporter writes only .samtracker/report.json; it records configuration flags, installed providers and build outcomes without SDK credentials.

Android migration preserves the network config/script GUIDs while moving their paths. Shared Core GUID references and legacy mediator enum values are migrated. Remove the old placeholder AdsCallerSalon when upgrading older Android exports; never include that placeholder in a new package. Existing old unitypackage files are not changed: export fresh Core API 3 packages from these synchronized source projects.
'''
(P/'Assets/AdsCaller/Package-Composition.md').write_text(doc,encoding='utf-8')
docs=P/'Assets/AdsCaller/Docs';docs.mkdir(exist_ok=True)
(docs/'README.md').write_text('''# AdsCaller Android 2.0

Use Ads Caller > Setup Wizard. Assign the AdsCallerConfig asset, configure enabled formats, sources, IDs, consent, retries and analytics through its inspector. AdsCaller shows that same inspector inline. Production IDs are retained when useGoogleTestAds is enabled. SDK settings synchronize from the selected config; conflicting configs in build scenes are rejected.

## Runtime

Use AdsMediator.Instance for game calls. Android direct calls also acquire the shared fullscreen lease. CrossPromo providers from this release do the same. Every rewarded request has one reward and one terminal outcome. Rewards come from the SDK reward event; close/failure alone never grants one. Callbacks reaching Unity run through the main-thread queue. Late object generations are discarded.

AdsCaller uses a session snapshot of the ScriptableObject. Runtime banner positioning never writes back to the asset. All saved network policy is in AdsCallerConfig; provider state and callbacks are runtime-only. Mediator routing/pacing remains on the shared component, matching Amazon.

InitializeAds is idempotent. UMP completes before selected SDK initialization. MAX reads UMP TCF/Additional Consent; CanRequestAds is never converted into SetHasUserConsent(true). For an external CMP, disable requestConsentOnInitialize, propagate the CMP's actual privacy flags to SDKs and call SetConsentReady(canRequestAds). Connect a settings button to ShowPrivacyOptions and show it when PrivacyOptionsRequired is true.

Retries have bounded backoff and jitter. AdMob stale loads can be invalidated and retried. MAX does not expose a native load request token/cancellation: a missing callback retains the in-flight request rather than issuing duplicate loads. A native show timeout finishes the caller with TimedOut but retains the global lease until native close/failure. It never starts fallback over an uncertain fullscreen. Destroying a provider during an unresolved native fullscreen requires an app restart to clear that quarantined lease; keep the persistent provider alive.

Show/Hide banner calls represent desired visibility. Fullscreen temporarily hides banners, and close restores only the desired banners. RemoveAds immediately hides all providers' banners; pending Android shows recheck eligibility. Startup and resume app-open decisions use unscaled time, foreground duration and fullscreen suppression. Mark AdsCaller.userEnteredGameplay when loading completes so late startup ads cannot interrupt gameplay.

Firebase and AppsFlyer adapters are optional and excluded SDKs are not bundled. The editor detects installed SDKs and enables ADSCALLER_FIREBASE / ADSCALLER_APPSFLYER for the selected build target. Legacy FirebaseManager, AdsManager and appsflyerController are retained in the source backup/source tree for reference, but are not included in new exports. Firebase remote-config/messaging business logic should be implemented in a dedicated app adapter; it is not a Core responsibility.

## Validation

See Validation/Migration for originals, validation logs and import matrix. Test device behavior with SDK test ads before a production release. Set real app IDs, mediation settings and privacy messages in the SDK dashboards. A compile/import check does not prove fill rate or native callback behavior on a device.
''',encoding='utf-8')
# Directory is an explicit optional panel export root, even when no panel is supplied.
(P/'Assets/AdsCaller/Resources').mkdir(exist_ok=True)

def sync():
    bootstrap=json.loads((P/'Validation/Migration/bootstrap.json').read_text())
    roots=bootstrap['coreRoots']+['Assets/AdsCaller/Scripts/Editor/AdsCallerImportGuard.cs']
    files=[]
    for rel in roots:
        src=P/rel
        paths=[src]+list(src.rglob('*')) if src.is_dir() else [src]
        for path in paths:
            if path.is_file() and path.suffix!='.meta':
                sub=path.relative_to(P).as_posix();meta(P,sub)
                files.extend([sub,sub+'.meta'])
        if src.is_dir():
            for path in [src]+[d for d in src.rglob('*') if d.is_dir()]:
                sub=path.relative_to(P).as_posix();meta(P,sub);files.append(sub+'.meta')
    files=sorted(set(files))
    # All new Android assets receive stable deterministic GUIDs before the editor imports them.
    for path in (P/'Assets/AdsCaller').rglob('*'):
        if path.suffix!='.meta':meta(P,path.relative_to(P).as_posix())
    release={'coreApi':3,'files':[{'path':f,'sha256':hashlib.sha256((P/f).read_bytes()).hexdigest()} for f in files]}
    (P/'Assets/AdsCaller/CoreRelease.json').write_text(json.dumps(release,indent=2))
    meta(P,'Assets/AdsCaller/CoreRelease.json')
    for rel in files+['Assets/AdsCaller/CoreRelease.json','Assets/AdsCaller/CoreRelease.json.meta']:
        for project in PEERS:put(project,rel,(P/rel).read_bytes())
    print('Synchronized',len(files),'shared files across all four source projects.')

if __name__=='__main__':sync()
