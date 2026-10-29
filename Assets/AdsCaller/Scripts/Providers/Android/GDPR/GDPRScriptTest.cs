using UnityEngine;

/// <summary>Legacy scene compatibility shim. Consent is owned by AdsCaller and its configuration.</summary>
public class GDPRScriptTest : MonoBehaviour
{
    private void Start() { ShowConsentForm(); }
    public void ShowConsentForm() { if (AdsCaller.Instance != null) AdsCaller.Instance.InitializeAds(); }
}
