"""Generate independent optional adapters from the backed-up Android analytics integration."""
from migrate_adscaller import *

def main():
    root=ROOT/'Assets/AdsCaller/Scripts/Providers/Android'
    source=(BACKUP/'AdsCaller-Android/Assets/AdsCaller/Scripts/Network/AdsAndroidAnalytics.cs').read_text()
    for label,symbol,other,refs in [('Firebase','ADSCALLER_FIREBASE','ADSCALLER_APPSFLYER',[]),('AppsFlyer','ADSCALLER_APPSFLYER','ADSCALLER_FIREBASE',['AppsFlyer'])]:
        s=re.sub(r'#if '+other+r'\n.*?#endif\n','',source,flags=re.S)
        s=s.replace('#if '+symbol+'\n','').replace('#endif\n','')
        name='AdsCaller'+label+'Adapter'
        s=s.replace('AdsAndroidAnalytics',name)
        s=s.replace('if (!config.enableFirebase && !config.enableAppsFlyer) return;', 'if (!config.enable'+label+') return;')
        folder=root/'Optional'/label
        write(folder/(name+'.cs'),s); meta(folder/(name+'.cs'))
        asm(folder/('AdsCaller.'+label+'.asmdef'),'AdsCaller.'+label,['AdsCaller.Core','AdsCaller.Android']+refs,defineConstraints=[symbol])
    dispatcher='''using System;
using System.Reflection;
using UnityEngine;

/// <summary>SDK-free bridge. Optional assemblies are never dependencies of the Android provider.</summary>
public sealed class AdsAndroidAnalytics : MonoBehaviour
{
    public static void Install(GameObject owner, AdsCallerConfig config)
    {
        if (config.enableFirebase) InstallAdapter("AdsCallerFirebaseAdapter, AdsCaller.Firebase", owner, config);
        if (config.enableAppsFlyer) InstallAdapter("AdsCallerAppsFlyerAdapter, AdsCaller.AppsFlyer", owner, config);
    }
    private static void InstallAdapter(string name, GameObject owner, AdsCallerConfig config)
    {
        var type = Type.GetType(name);
        if (type == null) { Debug.LogWarning("[Ads Caller] Optional analytics adapter is unavailable: " + name); return; }
        type.GetMethod("Install", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, new object[] { owner, config });
    }
}
'''
    write(root/'Network/AdsAndroidAnalytics.cs',dispatcher)
    print('ADSCALLER_OPTIONAL_ANALYTICS_SPLIT')

if __name__=='__main__': main()
