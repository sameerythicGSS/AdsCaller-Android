using System;
using System.Linq;
using UnityEngine;
public class appsflyerController : MonoBehaviour
{
    public bool debugRevenue;
    private void Start()
    {
        var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("AppsFlyerSDK.AppsFlyerAdRevenue")).FirstOrDefault(t => t != null);
        if (type == null) return;
        type.GetMethod("start", Type.EmptyTypes)?.Invoke(null, null);
        type.GetMethod("setIsDebug")?.Invoke(null, new object[] { debugRevenue });
        DontDestroyOnLoad(gameObject);
    }
}
