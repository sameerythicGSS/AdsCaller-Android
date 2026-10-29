using System;
using UnityEngine;
using UnityEngine.UI;

public class BypassedRewardedPanel : MonoBehaviour
{
    public Action onRewardGranted;
    public Action onCancelled;
    [SerializeField] private Button claimBtn;
    private bool completed;
    private void Start() { if (claimBtn != null) claimBtn.onClick.AddListener(Claim); }
    private void Claim()
    {
        if (completed) return;
        completed = true;
        if (claimBtn != null) claimBtn.interactable = false;
        AdsShowSession.InvokeSafely(onRewardGranted);
        Destroy(gameObject);
    }
    private void OnDestroy()
    {
        if (claimBtn != null) claimBtn.onClick.RemoveListener(Claim);
        if (!completed) { completed = true; AdsShowSession.InvokeSafely(onCancelled); }
    }
}
