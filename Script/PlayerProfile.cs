using System;

/// <summary>Zmierzony styl gry gracza. Na jego podstawie gra ghost.</summary>
[Serializable]
public class PlayerProfile
{
    public float shotDistance = 8f;     // średni dystans do enemy w chwili strzału
    public float shotsPerSecond = 1f;
    public float leadFactor = 0.3f;     // 0 = strzela w aktualną pozycję, 1 = idealne wyprzedzenie
    public float aimError = 3f;         // rozrzut celowania w stopniach
    public float moveSpeed = 3f;        // średnia prędkość, gdy gracz się rusza
    public float strafeSpeed = 2f;      // średnia prędkość ruchu w bok względem enemy
    public float strafeInterval = 1.5f; // co ile sekund gracz zmienia kierunek ruchu w bok

    public int shots;
    public int rounds;
}
