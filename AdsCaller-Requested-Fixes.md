# Ads Caller requested fixes — 2026-09-30

Completed in **AdsCaller-Android**, **TestingAmazonAds**, **SalonAds-CrossPromo**, and **SalonAds-CrossPromo-2022**.

## Behavior

- Rewarded requests ignore RemoveAds in the shared mediator, Android initialization/loading/cache/show gates, both CrossPromo availability checks, and Android's legacy AdsManager rewarded entry point. Non-rewarded ads continue to honor RemoveAds. Consent, explicit format disablement, and fullscreen locking continue to apply.
- Main `AdsCallerConfig` and CrossPromo `AdsConfiguration` expose `showAdNotAvailablePopup` and an optional `adNotAvailablePopup` prefab override. The existing configuration assets reference the new shared prefab at `Assets/AdsCaller/Resources/AdsCallerUI/AdNotAvailable.prefab`. Enable **Show Ad Not Available Popup** in the Inspector; it defaults off.
- The popup closes after two real-time seconds, including during pause. Repeated requests reuse one popup and restart its lifetime. It uses its own overlay Canvas and does not intercept input or require an EventSystem.
- Direct provider calls and mediated requests support feedback. Mediated feedback waits until provider fallback finishes, uses the initial provider's configuration, and does not appear after successful fallback or an ordinary rewarded close without a reward. CrossPromo now distinguishes a missing creative from an opened ad's normal close.
- CrossPromo setup requires Addressables and Newtonsoft JSON. Its runtime assembly and setup checks no longer require Input System, and generated UPM manifests omit that dependency. The shared shortcut helper supports legacy input and optional Input System keyboard/gamepad controls; `link.xml` preserves its optional reflected controls in player builds.
- Build Automator finds its complete distribution folder independently of the concrete dashboard MonoScript. Dashboard and Full Controls use the same standalone export method, which checks that a nonempty package was written. Folder relocation and embedded UPM layouts are supported. Export includes only the tool folder.

Shared source files, new metadata, GUID indexes, package composition, and changed CoreRelease hashes were synchronized. Existing SDK identifiers, prefab GUIDs, and unrelated prefab edits were preserved. Source package manifests and ProjectSettings were not changed.

## Validation

Real Unity runs used disposable copies, with Unity 6000.0.79f1 for the three Unity 6 projects and Unity 2022.3.62f3 for the compatibility project.

| Source | Editor checks | Runtime checks | Additional checks | Result |
|---|---:|---:|---|---|
| AdsCaller-Android | 10 | 20 | 24 Android adapter regressions | Pass |
| TestingAmazonAds | 10 | 20 | Standalone and Main archive inspection | Pass |
| SalonAds-CrossPromo | 14 | 25 | 14 editor + 21 runtime checks with Input System removed | Pass |
| SalonAds-CrossPromo-2022 | 14 | 25 | 14 editor + 21 runtime checks with Input System removed | Pass |

**232 editor/runtime assertions passed.** Checks cover reward eligibility with RemoveAds, continued non-rewarded suppression, missing creatives, failure callback/reward behavior, fallback success/failure, paused two-second expiry, repeated popup requests, and injected keyboard/gamepad input. Both no-Input-System fixtures compiled and executed CrossPromo Addressables setup.

All four standalone Build Automator packages and the Main/CrossPromo Ads Caller compositions were actually exported. Archive inspection confirmed all required standalone scripts/assembly definitions and the popup, feedback component, optional input helper, and linker file in Ads Caller packages.

The exact standalone archive contents also compiled and re-exported in clean Unity 6 and Unity 2022 fixtures after folder relocation, and in a clean Unity 6 embedded UPM package fixture. The standalone package contains no Ads Caller/game code or machine-state assets.

The final UPM release passed 12 content/dependency checks: new Core assets and metadata match the validated sources, and both CrossPromo compatibility lines omit mandatory Input System references.

Unity 2022 intermittently logged a native Android device-scanner exception before project code ran. Its stack and classification are retained in the logs. The final four-project matrix had no such errors; one no-Input-System runtime run recorded this environment issue while all its assertions and exports passed. Initial validation-harness issues were corrected and rerun. An overly long draft UPM output path hit Windows path limits; the final release uses the shorter path below.

No live ad-network request, Android player build, physical device test, or device UI screenshot was performed. The existing connected Unity Editor belongs to another project and was left untouched.

## Outputs

- [Final UPM release guide](PackageExports/AdsCaller-UPM/R20260930/README.md)
- [Standalone Build Automator package](Validation/RequestedAdsFixes/Packages/AdsCaller-Android-BuildAutomator.unitypackage)
- Exported Ads Caller and per-project standalone packages: `Validation/RequestedAdsFixes/Packages`
- [Four-project results](Validation/RequestedAdsFixes/results-all.json)
- [CrossPromo without Input System](Validation/RequestedAdsFixes/results-SalonAds-CrossPromo-without-input.json)
- [Unity 2022 CrossPromo without Input System](Validation/RequestedAdsFixes/results-SalonAds-CrossPromo-2022-without-input.json)
- [Final source change receipt](Validation/RequestedAdsFixes/final-changes.json)

Original files, focused diffs, logs, and draft evidence are retained in `Validation/RequestedAdsFixes`. Disposable validation projects are under `Validation/RF`. Maintained validation entry points are `Tools/validate_requested_ads_fixes.py` and `Tools/validate_build_automator_standalone.py`.
