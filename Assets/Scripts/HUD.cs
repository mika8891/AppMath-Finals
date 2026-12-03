using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class GameHUD : MonoBehaviour
{
    [Header("Timer & HP Settings")]
    public float levelTimeSeconds = 60f;
    public float ghostDrainSpeed = 0.8f;

    [Header("UI Assets ")]
    public Image hpFill;
    public Image hpGhostFill;
    public TMP_Text timerText;
    public Button pauseButton;
    public GameObject pausePanel;
    public GameObject endPanel;
    public TMP_Text endTitleText;

    private float timeRemaining;
    private float ghostFillAmount = 1f;
    private PlayerController player;
    private bool isPaused;

    public void Bind(PlayerController playerController, EnhancedMeshGenerator _)
    {
        player = playerController;
        timeRemaining = levelTimeSeconds;
        ghostFillAmount = 1f;
        isPaused = false;
        Time.timeScale = 1f;

        if (pauseButton != null)
        {
            pauseButton.onClick.RemoveAllListeners();
            pauseButton.onClick.AddListener(TogglePause);
        }
        if (pausePanel != null) pausePanel.SetActive(false);
        if (endPanel != null) endPanel.SetActive(false);
    }

    void Update()
    {
        if (player == null) return;

        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P)) TogglePause();
        if (Input.GetKeyDown(KeyCode.R)) { RestartLevel(); return; }
        if (isPaused) return;

        if (!player.IsDead && !player.HasWon)
        {
            timeRemaining -= Time.deltaTime;
            if (timeRemaining <= 0f) { timeRemaining = 0f; player.ForceKill(); }
        }

        // hpbar
        float targetHp = Mathf.Clamp01((float)player.CurrentHP / Mathf.Max(1, player.MaxHP));
        if (hpFill != null) hpFill.fillAmount = targetHp;

        if (ghostFillAmount < targetHp) ghostFillAmount = targetHp; // Snap up on Extra Life
        else ghostFillAmount = Mathf.MoveTowards(ghostFillAmount, targetHp, ghostDrainSpeed * Time.deltaTime);
        if (hpGhostFill != null) hpGhostFill.fillAmount = ghostFillAmount;

        // timer
        if (timerText != null)
        {
            int sec = Mathf.CeilToInt(timeRemaining);
            timerText.text = $"{sec / 60:00}:{sec % 60:00}";
        }

        // panel
        if ((player.IsDead || player.HasWon) && endPanel != null && !endPanel.activeSelf)
        {
            endPanel.SetActive(true);
            if (endTitleText != null) endTitleText.text = player.HasWon ? "LEVEL COMPLETE!" : "GAME OVER";
        }
    }

    public void TogglePause()
    {
        if (player == null || player.IsDead || player.HasWon) return;
        isPaused = !isPaused;
        Time.timeScale = isPaused ? 0f : 1f;
        if (pausePanel != null) pausePanel.SetActive(isPaused);
    }

    public void RestartLevel()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
