using System;
using System.Linq;
using System.Reflection;

// Values match Google's serialized AdPosition values, preserving existing config assets.
public enum AdsBannerPosition { Top = 0, Bottom = 1, TopLeft = 2, TopRight = 3, BottomLeft = 4, BottomRight = 5, Center = 6 }

namespace AdsCallerAndroid
{
    public interface IAdsConsentController : IDisposable
    {
        bool PrivacyOptionsRequired { get; }
        void Request();
        void ShowPrivacyOptions();
    }

    /// <summary>The Android provider and its configuration remain available without vendor SDKs.</summary>
    public static class AdsAndroidSdk
    {
        public static Type FindType(string name) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType(name)).FirstOrDefault(t => t != null);

        public static AdsNetworkAdapter CreateNetwork(string sdk, AdsCallerConfig config, Action<Action> dispatch)
        {
            string name = sdk == "MAX" ? "MaxNetworkAdapter" : "AdMobNetworkAdapter";
            var type = Type.GetType("AdsCallerAndroid." + name + ", AdsCaller.Android." + sdk);
            return type == null ? null : (AdsNetworkAdapter)Activator.CreateInstance(type, config, dispatch);
        }

        public static IAdsConsentController CreateConsent(AdsCallerConfig config, Action<Action> dispatch, Action<bool> completed)
        {
            var type = Type.GetType("AdsCallerAndroid.AdsConsentController, AdsCaller.Android.AdMob");
            return type == null ? new MissingConsent(completed) :
                (IAdsConsentController)Activator.CreateInstance(type, config, dispatch, completed);
        }

        public static void ShowMaxDebugger()
        {
            var method = FindType("MaxSdk")?.GetMethod("ShowMediationDebugger", BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy);
            if (method == null) Logger.Warn("[AdsCaller/Android] AppLovin MAX SDK is absent.");
            else method.Invoke(null, null);
        }

        private sealed class MissingConsent : IAdsConsentController
        {
            private readonly Action<bool> completed;
            public MissingConsent(Action<bool> completed) { this.completed = completed; }
            public bool PrivacyOptionsRequired => false;
            public void Request()
            {
                #if UNITY_EDITOR
                Logger.Note("[AdsCaller/Consent] Online SDK adapters run in player builds. Use explicit test bypass for an Editor preview.");
#else
                Logger.Warn("[AdsCaller/Consent] Google Mobile Ads / UMP SDK is absent. Ads stay blocked. Install it, or supply an external consent flow and call SetConsentReady.");
#endif
                completed(false);
            }
            public void ShowPrivacyOptions() { }
            public void Dispose() { }
        }
    }
}
