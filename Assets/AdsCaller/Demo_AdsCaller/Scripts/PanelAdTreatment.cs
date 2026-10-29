using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PanelAdTreatment : MonoBehaviour
{
    public enum ToDo
    {
        None,
        Show,
        Hide
    }

    public ToDo treatBanner;
    public ToDo treatLargeBanner;

    [Space]
    public bool RevertBannerOnDisable;
    public bool RevertLargeBannerOnDisable;

    private void OnEnable()
    {
        switch (treatBanner)
        {
            case ToDo.Hide:
                AdsCaller.Instance.HideBanner();
                // AdsMediator.Instance.HideBanner();
                break;
            case ToDo.Show:
                AdsCaller.Instance.ShowBanner();
                // AdsMediator.Instance.ShowBanner();
                break;
        }

        switch (treatLargeBanner)
        {
            case ToDo.Hide:
                AdsCaller.Instance.HideLargeBanner();
                // AdsMediator.Instance.HideLargeBanner();
                break;
            case ToDo.Show:
                AdsCaller.Instance.ShowLargeBanner();
                // AdsMediator.Instance.ShowLargeBanner();
                break;
        }
    }
    private void OnDisable()
    {
        if (RevertBannerOnDisable)
        {
            switch (treatBanner)
            {
                case ToDo.Hide:
                    AdsCaller.Instance.ShowBanner();
                    // AdsMediator.Instance.ShowBanner();
                    break;
                case ToDo.Show:
                    AdsCaller.Instance.HideBanner();
                    // AdsMediator.Instance.HideBanner();
                    break;
            }


        }

        if (RevertLargeBannerOnDisable)
        {
            switch (treatLargeBanner)
            {
                case ToDo.Hide:
                    AdsCaller.Instance.ShowLargeBanner();
                    // AdsMediator.Instance.ShowLargeBanner();
                    break;
                case ToDo.Show:
                    AdsCaller.Instance.HideLargeBanner();
                    // AdsMediator.Instance.HideLargeBanner();
                    break;
            }
        }
    }
}
