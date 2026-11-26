using UnityEngine;
using Core;
using UnityEngine.UI;

public class WatchAdButtonActive : MonoBehaviour
{
    public void OnEnable()
    {
        // One revive per run, and only when an ad is actually loaded.
        bool adReady = AdManager.Instance != null && AdManager.Instance.IsRewardedReady;
        GetComponent<Button>().interactable = adReady && !GameManager.Instance.revivedWithAd;
    }
}
