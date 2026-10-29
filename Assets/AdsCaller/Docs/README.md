# AdsCaller Android 2.0

> Ads Caller UPM release: use [Ads Caller installation and migration](../AdsCaller-UPM-Guide.md) for the current assembly layout, dependency versions, package installation, writable configuration, and compilation-error limitations. Any older unitypackage instructions below apply only to legacy distribution.


Use Ads Caller > Setup Wizard. Assign the AdsCallerConfig asset, configure enabled formats, sources, IDs, consent, retries and analytics through its inspector. AdsCaller shows that same inspector inline. Production IDs are retained when useGoogleTestAds is enabled. SDK settings synchronize from the selected config; conflicting configs in build scenes are rejected.

AdMob's application ID is synchronized into both Google Mobile Ads settings and MAX's AdMob mediation settings. Clearing a config value clears its SDK setting, preventing stale credentials from being reused. The Android build hook assigns a separate namespace to Google's generated metadata-only library so it can coexist with the Google Java AAR under AGP 9. It preserves application metadata and does not edit the SDK binary.

The bundled dependency resolver uses upstream-compatible version 2 PluginImporter metadata. This keeps its editor DLLs enabled when packages move between Unity 2022 and Unity 6. Use the matching CrossPromo package and Addressables version for your destination editor.

## Runtime

Use AdsMediator.Instance for game calls. Android direct calls also acquire the shared fullscreen lease. CrossPromo providers from this release do the same. Every rewarded request has one reward and one terminal outcome. Rewards come from the SDK reward event; close/failure alone never grants one. Callbacks reaching Unity run through the main-thread queue. Late object generations are discarded.

AdsCaller uses a session snapshot of the ScriptableObject. Runtime banner positioning never writes back to the asset. All saved network policy is in AdsCallerConfig; provider state and callbacks are runtime-only. Mediator routing/pacing remains on the shared component, matching Amazon.

InitializeAds is idempotent. UMP completes before selected SDK initialization. MAX reads UMP TCF/Additional Consent; CanRequestAds is never converted into SetHasUserConsent(true). For an external CMP, disable requestConsentOnInitialize, propagate the CMP's actual privacy flags to SDKs and call SetConsentReady(canRequestAds). Connect a settings button to ShowPrivacyOptions and show it when PrivacyOptionsRequired is true.

Retries have bounded backoff and jitter. AdMob stale loads can be invalidated and retried. MAX does not expose a native load request token/cancellation: a missing load callback retains the in-flight request rather than issuing duplicate loads. Native show-start and close watchdogs finish the timed-out request and release the shared fullscreen lease. The affected MAX format stays quarantined until a late close/failure reconciles it; other formats and configured network fallback remain available without risking reuse of the uncertain ad.

Show/Hide banner calls represent desired visibility. Fullscreen temporarily hides banners, and close restores only the desired banners. RemoveAds immediately hides all providers' banners; pending Android shows recheck eligibility. Startup and resume app-open decisions use unscaled time, foreground duration and fullscreen suppression. Mark AdsCaller.userEnteredGameplay when loading completes so late startup ads cannot interrupt gameplay.

Firebase and AppsFlyer adapters are optional and excluded SDKs are not bundled. The editor detects installed SDKs and enables ADSCALLER_FIREBASE / ADSCALLER_APPSFLYER for the selected build target. Legacy FirebaseManager, AdsManager and appsflyerController are retained in the source backup/source tree for reference, but are not included in new exports. Firebase remote-config/messaging business logic should be implemented in a dedicated app adapter; it is not a Core responsibility.

## Validation

See Validation/Migration for originals, validation logs and import matrix. Test device behavior with SDK test ads before a production release. Set real app IDs, mediation settings and privacy messages in the SDK dashboards. A compile/import check does not prove fill rate or native callback behavior on a device.
