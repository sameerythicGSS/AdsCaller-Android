using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine.SceneManagement;

// Alters build copies only. Production scenes, prefabs and remote sheets stay intact.
public sealed class FoodStandCacheSceneProcessor : IProcessSceneWithReport
{
    public int callbackOrder => 1000;
    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (report == null || PlayerSettings.applicationIdentifier != "com.adscaller.foodstand.cachevalidation") return;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var loader in root.GetComponentsInChildren<CatalogLoader>(true))
            {
                loader.sheet1CrossPromoURL = "http://127.0.0.1:18779/mapping";
                loader.sheet2GameDataURL = "http://127.0.0.1:18779/games";
            }
    }
}
