using UnityEngine;

public class TimeScaleController : MonoBehaviour
{
    void Awake()
    {
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
    }

    void Update()
    {
        // Na wszelki wypadek co klatkê
        if (Time.timeScale != 1f)
            Time.timeScale = 1f;
    }
}
