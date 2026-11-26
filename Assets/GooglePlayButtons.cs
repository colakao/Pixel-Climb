using System;
using UnityEngine;
using GooglePlayGames;
using GooglePlayGames.BasicApi;
using Core;

public class GooglePlayButtons : MonoBehaviour
{
    public void OnAchievements()
    {
        WithSignIn(Social.ShowAchievementsUI);
    }

    public void OnLeaderboards()
    {
        WithSignIn(Social.ShowLeaderboardUI);
    }

    // Play Games v2 signs in silently at launch. If that failed, the player
    // tapping one of these buttons is the moment to ask them to sign in.
    private static void WithSignIn(Action action)
    {
        if (PlayGamesPlatform.Instance.IsAuthenticated())
        {
            action();
            return;
        }

        PlayGamesPlatform.Instance.ManuallyAuthenticate(status =>
        {
            bool success = status == SignInStatus.Success;
            GameManager.Instance.isConnectedToGooglePlayServices = success;
            if (success) action();
        });
    }
}
