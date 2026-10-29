using System;
using GoogleMobileAds.Ump.Api;

namespace AdsCallerAndroid
{
    public sealed class AdsConsentController : IAdsConsentController
    {
        private readonly AdsCallerConfig config;
        private readonly Action<Action> dispatch;
        private readonly Action<bool> completed;
        private bool pending, disposed;
        public bool PrivacyOptionsRequired => ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;
        public AdsConsentController(AdsCallerConfig config, Action<Action> dispatch, Action<bool> completed)
        { this.config = config; this.dispatch = dispatch; this.completed = completed; }
        public void Request()
        {
            if (pending || disposed) return;
            pending = true;
            ConsentInformation.Update(new ConsentRequestParameters { TagForUnderAgeOfConsent = config.tagForUnderAgeOfConsent }, error => dispatch(() =>
            {
                if (disposed) return;
                if (error != null) { Finish(error); return; }
                ConsentForm.LoadAndShowConsentFormIfRequired(formError => dispatch(() => Finish(formError)));
            }));
        }
        public void ShowPrivacyOptions()
        {
            if (pending || disposed || !PrivacyOptionsRequired || AdsFullscreenCoordinator.IsBusy) return;
            pending = true; completed(false);
            ConsentForm.ShowPrivacyOptionsForm(error => dispatch(() => Finish(error)));
        }
        private void Finish(FormError error)
        {
            if (disposed) return;
            pending = false;
            if (error != null) Logger.Warn("[AdsCaller/Consent] " + error.Message);
            // MAX reads UMP's TCF/Additional Consent values. Never equate CanRequestAds with personalized consent.
            completed(ConsentInformation.CanRequestAds());
        }
        public void Dispose() { disposed = true; }
    }
}
