using System.Collections;
using UnityEngine;
using Unity.Services.LevelPlay;
using Core;
using Core.Audio;

/// <summary>
/// Rewarded "revive" ads through Unity LevelPlay.
/// Fill in the app key and rewarded ad unit ID from the LevelPlay dashboard on the AdManager object.
/// </summary>
public class AdManager : MonoBehaviour
{
    public static AdManager Instance { get; private set; }

    [Header("LevelPlay (Android): values from the LevelPlay dashboard")]
    [SerializeField] private string appKey = "29eeb46ed";
    [SerializeField] private string rewardedAdUnitId = "cwziclsrfvph10pj";

    [Tooltip("Opens the LevelPlay integration test suite after init. Turn off for release builds.")]
    public bool isTestAd;

    [Tooltip("Seconds to wait before retrying a failed ad load.")]
    [SerializeField] private float retryLoadDelay = 15f;

    // OnAdRewarded and OnAdClosed arrive asynchronously, in either order.
    // After a close we wait this long for a late reward before treating the ad as skipped.
    private const float LateRewardGrace = 1.5f;

    private LevelPlayRewardedAd _rewardedAd;
    private bool _awaitingResult;

    public bool IsRewardedReady => _rewardedAd != null && _rewardedAd.IsAdReady();

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
            Destroy(this);
    }

    private void Start()
    {
        if (string.IsNullOrEmpty(appKey) || string.IsNullOrEmpty(rewardedAdUnitId))
        {
            Debug.LogWarning("[Ads] LevelPlay app key or rewarded ad unit ID is empty. Ads are disabled.");
            return;
        }

        if (isTestAd)
            LevelPlay.SetMetaData("is_test_suite", "enable");

        LevelPlay.OnInitSuccess += OnInitSuccess;
        LevelPlay.OnInitFailed += OnInitFailed;
        LevelPlay.Init(appKey);
    }

    private void OnDestroy()
    {
        if (Instance != this) return;

        LevelPlay.OnInitSuccess -= OnInitSuccess;
        LevelPlay.OnInitFailed -= OnInitFailed;
        UnsubscribeRewarded();
    }

    #region Init
    private void OnInitSuccess(LevelPlayConfiguration config)
    {
        Debug.Log("[Ads] LevelPlay initialized.");

        _rewardedAd = new LevelPlayRewardedAd(rewardedAdUnitId);
        _rewardedAd.OnAdLoaded += OnAdLoaded;
        _rewardedAd.OnAdLoadFailed += OnAdLoadFailed;
        _rewardedAd.OnAdDisplayed += OnAdDisplayed;
        _rewardedAd.OnAdDisplayFailed += OnAdDisplayFailed;
        _rewardedAd.OnAdRewarded += OnAdRewarded;
        _rewardedAd.OnAdClosed += OnAdClosed;
        _rewardedAd.LoadAd();

        if (isTestAd)
            LevelPlay.LaunchTestSuite();
    }

    private void OnInitFailed(LevelPlayInitError error)
    {
        Debug.LogWarning($"[Ads] LevelPlay init failed: {error}");
    }
    #endregion

    #region Public API
    /// <summary>
    /// Shows the revive ad. If no ad can be shown, the run restarts normally
    /// instead of leaving the game paused.
    /// </summary>
    public void PlayRewarded()
    {
        if (!IsRewardedReady)
        {
            Debug.Log("[Ads] Rewarded ad not ready.");
            GameManager.Instance.ReloadNormal();
            return;
        }

        _awaitingResult = true;
        _rewardedAd.ShowAd();
    }
    #endregion

    #region Rewarded callbacks
    private void OnAdLoaded(LevelPlayAdInfo info)
    {
        Debug.Log("[Ads] Rewarded ad loaded.");
    }

    private void OnAdLoadFailed(LevelPlayAdError error)
    {
        Debug.LogWarning($"[Ads] Rewarded ad failed to load: {error}");
        StartCoroutine(RetryLoad());
    }

    private void OnAdDisplayed(LevelPlayAdInfo info)
    {
        AudioManager.Instance.MuteForAd(true);
    }

    private void OnAdDisplayFailed(LevelPlayAdInfo info, LevelPlayAdError error)
    {
        Debug.LogWarning($"[Ads] Rewarded ad failed to show: {error}");
        AudioManager.Instance.MuteForAd(false);
        ResolveWithoutReward();
        _rewardedAd.LoadAd();
    }

    private void OnAdRewarded(LevelPlayAdInfo info, LevelPlayReward reward)
    {
        if (!_awaitingResult) return;
        _awaitingResult = false;
        GameManager.Instance.ReloadReward();
    }

    private void OnAdClosed(LevelPlayAdInfo info)
    {
        AudioManager.Instance.MuteForAd(false);
        _rewardedAd.LoadAd();
        StartCoroutine(WaitForLateReward());
    }
    #endregion

    private IEnumerator WaitForLateReward()
    {
        // Real time: the game is paused (timeScale 0) while the ad is up.
        yield return new WaitForSecondsRealtime(LateRewardGrace);
        ResolveWithoutReward();
    }

    private void ResolveWithoutReward()
    {
        if (!_awaitingResult) return;
        _awaitingResult = false;
        GameManager.Instance.ReloadNormal();
    }

    private IEnumerator RetryLoad()
    {
        yield return new WaitForSecondsRealtime(retryLoadDelay);
        _rewardedAd?.LoadAd();
    }

    private void UnsubscribeRewarded()
    {
        if (_rewardedAd == null) return;

        _rewardedAd.OnAdLoaded -= OnAdLoaded;
        _rewardedAd.OnAdLoadFailed -= OnAdLoadFailed;
        _rewardedAd.OnAdDisplayed -= OnAdDisplayed;
        _rewardedAd.OnAdDisplayFailed -= OnAdDisplayFailed;
        _rewardedAd.OnAdRewarded -= OnAdRewarded;
        _rewardedAd.OnAdClosed -= OnAdClosed;
    }
}
