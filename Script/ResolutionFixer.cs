using UnityEngine;
using UnityEngine.SceneManagement;

public class ResolutionFixer : MonoBehaviour
{
    public int width = 1280;
    public int height = 720;

    void Awake()
    {
        DontDestroyOnLoad(gameObject);
        SetResolution();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        SetResolution();
    }

    void SetResolution()
    {
        Screen.SetResolution(width, height, false);
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }
}