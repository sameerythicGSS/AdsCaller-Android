using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
// Disposable device fixture: real consumer splash loader + production provider.
public class CatalogStartupProbe : MonoBehaviour {
IEnumerator Start() {
 DontDestroyOnLoad(gameObject);
 var cat=ScriptableObject.CreateInstance<GameCatalog>();
 cat.gameEntries.Add(new GameAdEntry { gameName="Startup local", gamePackageName="test.local" });
 var loaderGo=new GameObject("Local Catalog"); loaderGo.SetActive(false);
 var loader=loaderGo.AddComponent<CatalogLoader>(); loader.localCatalog=cat; loaderGo.SetActive(true);
 var go=new GameObject("Provider"); go.SetActive(false);
 var p=go.AddComponent<AdsCallerSalon>(); p.config=ScriptableObject.CreateInstance<AdsConfiguration>();
 p.config.canInitialize=true; p.config.showBannerOnStart=false; p.config.startPopAdCycleOnStart=false;
 float start=Time.realtimeSinceStartup; Debug.Log("STARTUP_PROBE_BEGIN"); go.SetActive(true);
 var screen=new GameObject("Loading UI", typeof(RectTransform), typeof(Canvas));
 var fill=new GameObject("Progress", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); fill.transform.SetParent(screen.transform);
#if STARTUP_PUNCH
 var splash=new GameObject("Consumer splash").AddComponent<LoadingManager>();
 splash.sceneToLoad="StartupTarget"; splash.loadingDuration=6f;
#else
 var splash=new GameObject("Consumer splash").AddComponent<SceneLoaderWithFill>();
 splash.loadingScreen=screen; splash.fillImage=fill;
 typeof(SceneLoaderWithFill).GetField("gameplayScene",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(splash,"StartupTarget");
#endif
 while(!p.ArePrefabsLoaded && Time.realtimeSinceStartup-start<25) yield return null;
 Debug.Log("STARTUP_PROBE_RESULT seconds="+(Time.realtimeSinceStartup-start)+" prefabs="+p.ArePrefabsLoaded+" initialized="+p.IsInitialized+" local="+loader.IsCatalogReady);
 while(SceneManager.GetActiveScene().name!="StartupTarget" && Time.realtimeSinceStartup-start<30) yield return null;
 Debug.Log("STARTUP_SCENE_RESULT seconds="+(Time.realtimeSinceStartup-start)+" scene="+SceneManager.GetActiveScene().name);
}
}