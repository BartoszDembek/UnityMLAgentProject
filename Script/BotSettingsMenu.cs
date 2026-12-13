using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class BotSettingsMenu : MonoBehaviour
{
    public ToggleGroup styleGroup;
    public Toggle enemyCanShootToggle;

    public void StartTraining()
    {
        // Znajdü aktywny toggle w grupie
        Toggle activeToggle = styleGroup.GetFirstActiveToggle();

        if (activeToggle != null)
        {
            if (activeToggle.name.Contains("Distance"))
                PlayerPrefs.SetInt("TargetStyle", 0);
            else if (activeToggle.name.Contains("Aggressive"))
                PlayerPrefs.SetInt("TargetStyle", 1);
            else if (activeToggle.name.Contains("Mixed"))
                PlayerPrefs.SetInt("TargetStyle", 2);
        }

        PlayerPrefs.SetInt("EnemyCanShoot", enemyCanShootToggle.isOn ? 1 : 0);
        PlayerPrefs.Save();

        SceneManager.LoadScene("TrainingArena");
    }
}