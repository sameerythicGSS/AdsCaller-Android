using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

// Only copied into a disposable validation project, never shipped with the plugin.
public sealed class CatalogRecoveryDeviceProbe : MonoBehaviour
{
    const string Host = "http://127.0.0.1:18759";
    IEnumerator Start()
    {
        Application.runInBackground = true;
        using (var control = UnityWebRequest.Get(Host + "/control?mode=disconnect")) yield return control.SendWebRequest();
        var go = new GameObject("Device Catalog Recovery");
        go.SetActive(false);
        var loader = go.AddComponent<CatalogLoader>();
        loader.localCatalog = ScriptableObject.CreateInstance<GameCatalog>();
        loader.localCatalog.gameEntries.Add(new GameAdEntry { gameName = "Local fallback", gamePackageName = "test.local" });
        loader.sheet1CrossPromoURL = Host + "/mapping?package=" + Application.identifier;
        loader.sheet2GameDataURL = Host + "/games?id=device_" + System.Guid.NewGuid().ToString("N");
        go.SetActive(true);
        yield return new WaitForSecondsRealtime(60);
        if (!loader.IsRemoteLoadComplete || loader.runtimeCatalog[0].gamePackageName != "test.local")
        { Debug.LogError("CATALOG_DEVICE_FAILED: local fallback during outage"); yield break; }
        Debug.Log("CATALOG_DEVICE_LOCAL_FALLBACK_PASSED");
        using (var control = UnityWebRequest.Get(Host + "/control?mode=success")) yield return control.SendWebRequest();
        // A server-side outage covers the case where Wi-Fi remains connected but the
        // internet/service is unavailable. Recovery must work without a reachability edge.
        float end = Time.realtimeSinceStartup + 45;
        while (Time.realtimeSinceStartup < end && loader.runtimeCatalog[0].gamePackageName != "test.remote") yield return null;
        if (loader.runtimeCatalog[0].gamePackageName != "test.remote" || loader.runtimeCatalog[0].gameBannerImages.Count != 1)
        { Debug.LogError("CATALOG_DEVICE_FAILED: remote recovery"); yield break; }
        Debug.Log("CATALOG_DEVICE_RECOVERY_PASSED");
    }
}
