using System.Collections;
using UnityEngine;
using TMPro;

public class PrivacyPolicy : MonoBehaviour
{
    [SerializeField] GameObject privacyBG;
    [SerializeField] GameObject privacyPopup;
    [SerializeField] TMP_Text privacyTxt;
    [SerializeField] string privacyURL;

    const string ConsentKey = "UserAgreedToTerms";

    IEnumerator Start()
    {
        if (PlayerPrefs.GetInt(ConsentKey, 0) == 0)
        {
            privacyTxt.text = $"To use {Application.productName} you must agree to our <u><b>Terms & Conditions</b></u> and affirm you have reviewed our <u><b>Privacy Policy</b></u>";

            yield return new WaitForSeconds(0.5f);

            privacyBG.SetActive(true);
            privacyPopup.transform.localScale = Vector3.zero;

            yield return StartCoroutine(AnimateScale(privacyPopup.transform, Vector3.one, 0.7f));

            Time.timeScale = 0f;
        }
    }

    public void OnClick_Privacy()
    {
        Application.OpenURL(privacyURL);
    }

    public void OnClick_Continue()
    {
        PlayerPrefs.SetInt(ConsentKey, 1);
        PlayerPrefs.Save();

        privacyBG.SetActive(false);
        Time.timeScale = 1f;
    }

    IEnumerator AnimateScale(Transform target, Vector3 to, float duration)
    {
        float elapsed = 0f;
        Vector3 from = Vector3.zero;

        while (elapsed < duration)
        {
            float t = elapsed / duration;
            float eased = EaseOutBack(t);
            target.localScale = Vector3.LerpUnclamped(from, to, eased);
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        target.localScale = to;
    }

    float EaseOutBack(float t)
    {
        float c1 = 1.7f;
        float c3 = c1 + 1f;
        return 1 + c3 * Mathf.Pow(t - 1, 3) + c1 * Mathf.Pow(t - 1, 2);
    }

}
