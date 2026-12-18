using System;
using System.Globalization;
using BigInteger = System.Numerics.BigInteger;
using UnityEngine;

[Serializable]
public class WaveRecord
{
    public int wave, gold, diamonds, experience;
    public bool won;
    public string loot;
}

internal static class SaveManager
{
    // Keep existing keys so test purchases stay separate from release profiles.
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private const string SaveKey = "UngrownCastle.Player.Test.v1";
#else
    private const string SaveKey = "UngrownCastle.Player.v1";
#endif

#if UNITY_EDITOR
    private const string ResetMenu = "Tools/UngrownCastle/Reset Test Profile";

    // A reset requested outside the Editor must also invalidate Unity's cached PlayerPrefs.
    // Only accept a one-shot request matching the exact profile already backed up.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ApplyPendingTestReset()
    {
        const string request = "Library/UngrownCastle.reset-test-profile";
        if (!System.IO.File.Exists(request)) return;
        string expected = System.IO.File.ReadAllText(request).TrimEnd('\0');
        System.IO.File.Delete(request);
        if (!PlayerPrefs.HasKey(SaveKey)) return;
        if (PlayerPrefs.GetString(SaveKey) != expected)
        {
            Debug.LogWarning("[Save] Test profile changed since backup. Skipping the pending reset.");
            return;
        }
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();
        Debug.Log("[Save] Cleared the cached test profile.");
    }

    [UnityEditor.MenuItem(ResetMenu, true)]
    private static bool CanResetTestProfile() => !UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode;

    [UnityEditor.MenuItem(ResetMenu)]
    private static void ResetTestProfile()
    {
        if (!UnityEditor.EditorUtility.DisplayDialog("Reset Test Profile",
            "Back up the current test profile and start at the welcome screen on the next Play?",
            "Reset", "Cancel")) return;

        if (PlayerPrefs.HasKey(SaveKey))
        {
            var directory = System.IO.Directory.CreateDirectory(".utmp/player-backups");
            string path = System.IO.Path.Combine(directory.FullName, $"editor-{DateTime.Now:yyyyMMdd-HHmmss-fff}.json");
            System.IO.File.WriteAllText(path, PlayerPrefs.GetString(SaveKey));
            Debug.Log($"[Save] Test profile backed up to {path}");
        }
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();
        Debug.Log("[Save] Test profile reset. Press Play to choose Beginner or Veteran.");
    }
#endif

    public static bool TryLoad(out PlayerSaveData data)
    {
        data = new PlayerSaveData();
        if (PlayerPrefs.HasKey(SaveKey))
        {
            try
            {
                string json = PlayerPrefs.GetString(SaveKey);

                if (string.IsNullOrWhiteSpace(json)) throw new FormatException("Empty player save");
                JsonUtility.FromJsonOverwrite(json, data);
                if (!string.IsNullOrEmpty(data.coinDigits))
                {
                    BigInteger oldBalance = BigInteger.Parse(data.coinDigits, NumberStyles.None, CultureInfo.InvariantCulture);
                    data.coin = (int)BigInteger.Min(Player.MaxCurrencyBalance, oldBalance);
                    data.coinDigits = null;
                }
            }
            catch (Exception exception)
            {
                Debug.LogError($"Cannot load {SaveKey}: {exception.Message}");
                return false;
            }
        }
        else
        {
            data.welcome = WelcomeState.Choose;
        }
        return true;
    }

    public static void Save(PlayerSaveData data)
    {
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
    }
}
