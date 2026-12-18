using UnityEngine;
using UnityEngine.SceneManagement;
using UngrownCastle.Wave;

public class GameManager : MonoBehaviour
{
    public static GameManager _i;
    [Header("GameObject - Panel")]
    public GameObject PauseGamePanel;
    public GameObject NotificationPanel;
    public GameObject PlayerSkillsPanel;
    public GameObject TreasurePanel;
    public GameObject InventoryPanel;
    public GameObject CalendarPanel;
    public GameObject[] CheckinImage;
    public GameObject x2_Button;
    [Header("Check_bool_variables")]
    public bool isPause;
    private bool returningHome;
    public bool isPlay;
    public bool isPlayerSkillsActive;
    public bool isTreasureActive;
    public bool isInventoryActive;
    public bool isRound1;
    public bool isRound2;
    public bool isRound3;
    public bool isCalendarActive;
    public bool isCheckin;
    public bool isX2 = true;
    private float beforePause_Speed;

    private int selectedIndex = -1;


    public void X2_Speed_Active()
    {
        if(isX2)
        {
            Time.timeScale  = 2f;
            isX2 = false;
        }
        else
        {
            Time.timeScale = 1f;
            isX2 = true;
        }
    }

    public void Awake()
    {
        _i = this;
        SetBattleSpeedControl(false);
        // Transparent HUD backgrounds can intercept clicks before the world-space Hero Slots.
        if (NotificationPanel != null)
        {
            AllowClicksThroughBackground(NotificationPanel.transform);
            AllowClicksThroughBackground(NotificationPanel.transform.parent);
        }
    }

    private static void AllowClicksThroughBackground(Transform container)
    {
        if (container && container.TryGetComponent<UnityEngine.UI.Image>(out var image)
            && image.color.a == 0f && !container.GetComponent<UnityEngine.UI.Button>())
            image.raycastTarget = false;
    }

    public void PauseGame()
    {
        isPause = true;
        beforePause_Speed = Time.timeScale;
        Time.timeScale = 0f;
    }

    public void ResumeGame()
    {
        isPause = false;
        Time.timeScale = beforePause_Speed;
    }

    public void BackHome()
    {
        if (returningHome) return;
        var spawners = FindObjectsByType<WaveSpawner>(FindObjectsSortMode.None);
        int sceneIndex = gameObject.scene.buildIndex;
        if (sceneIndex >= 0 && System.Array.Exists(spawners, spawner => spawner.IsWaveRunning))
        {
            // Keep the old scene paused until the new GameManager.Awake restores normal speed.
            // Reloading removes projectiles, summons and delayed volleys owned by different scripts.
            returningHome = true;
            isPause = true;
            Time.timeScale = 0f;
            foreach (var spawner in spawners) spawner.ExitCombat();
            SceneManager.LoadScene(sceneIndex, LoadSceneMode.Single);
            return;
        }

        isPlay = false;
        isPause = false;
        isPlayerSkillsActive = false;
        isInventoryActive = false;
        isCalendarActive = false;
        isTreasureActive = false;

        if (PauseGamePanel != null) PauseGamePanel.SetActive(false);
        if (PlayerSkillsPanel != null) PlayerSkillsPanel.SetActive(false);
        if (InventoryPanel != null) InventoryPanel.SetActive(false);
        if (CalendarPanel != null) CalendarPanel.SetActive(false);
        if (TreasurePanel != null) TreasurePanel.SetActive(false);

        SkillFreezeController.CancelAllFreezes();
        if (Round1Settings.Instance == null || !Round1Settings.Instance.IsOpen)
        {
            Time.timeScale = 1f;
        }

        foreach (WaveSpawner spawner in spawners)
        {
            if (spawner != null)
            {
                spawner.ExitCombat();
            }
        }

        CastleLobby lobby = FindFirstObjectByType<CastleLobby>();
        if (lobby != null)
        {
            lobby.CloseModal();
        }

        if (NotificationPanel != null)
        {
            NotificationPanel.SetActive(true);
        }
    }

    public void Play()
    {
        isPlay = true;
    }

    public void SetBattleSpeedControl(bool inBattle)
    {
        if (x2_Button) x2_Button.SetActive(inBattle);
        if (inBattle) return;

        isX2 = true;
        if (isPause) beforePause_Speed = 1f;
        else Time.timeScale = 1f;
    }

    public void PlayerSkillsActive()
    {
        isPlayerSkillsActive = true;
    }

    public void PlayerSkillsOff()
    {
        isPlayerSkillsActive = false;
    }

    public void TreasurePanelActive()
    {
        // Treasure button removed from HUD; keep panel disabled.
        isTreasureActive = false;
    }

    public void TreasurePanelOff()
    {
        isTreasureActive = false;
    }

    public void InventoryPanelActive()
    {
        isInventoryActive = true;
    }

    public void InventoryPanelOff()
    {
        isInventoryActive = false;
    }

    public void CalendarPanelActive()
    {
        isCalendarActive = true;
    }

    public void CalendarPanelOff()
    {
        isCalendarActive = false;
    }

    public void CheckinActive(int dayIndex)
    {
        if (dayIndex < 0 || dayIndex >= CheckinImage.Length)
            return;
        isCheckin = true;
        selectedIndex = dayIndex;
    }



    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {


    }

    // Update is called once per frame
    void Update()
    {
        if (isPause) PauseGamePanel.SetActive(true);
        else PauseGamePanel.SetActive(false);

        if(isPlay)
        {
            NotificationPanel.SetActive(false);
            isPlay = false;
        }

        if (isPlayerSkillsActive) PlayerSkillsPanel.SetActive(true);
        else PlayerSkillsPanel.SetActive(false);

        if (TreasurePanel) TreasurePanel.SetActive(isTreasureActive);

        if (isInventoryActive) InventoryPanel.SetActive(true);
        else InventoryPanel.SetActive(false);

        if (isCalendarActive) CalendarPanel.SetActive(true);
        else CalendarPanel.SetActive(false);

        if (isCheckin)
        {
            CheckinImage[selectedIndex].SetActive(true);
            isCheckin = false;
        }

    }
}
