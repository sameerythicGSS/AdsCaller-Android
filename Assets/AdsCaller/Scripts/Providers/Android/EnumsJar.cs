using UnityEngine;

public class EnumsJar : MonoBehaviour
{
    public enum AdsMode
    {
        None, Online, CrossPromo
    }

    public enum AdNetworkSource
    {
        AdMob,
        MAX
    }

    public enum AdMobStrategy
    {
        Default,
        HighMediumLow
    }
}
