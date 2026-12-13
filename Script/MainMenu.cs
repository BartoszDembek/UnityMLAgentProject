using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{
    public void PlayVsEnemy()
    {
        // Scena z graczem
        SceneManager.LoadScene("PlayerArena");
    }

    public void BotVsEnemy()
    {
        // Scena treningowa (z Target-botem)
        SceneManager.LoadScene("BotSettingsMenu");
    }

    public void QuitGame()
    {
        Application.Quit();
    }
}