using System;
using System.Globalization;
using BigInteger = System.Numerics.BigInteger;
using UnityEngine;

[Serializable]
public class WaveRecord
{
    public int wave, gold, experience;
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
