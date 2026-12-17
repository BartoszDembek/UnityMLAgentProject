using UnityEngine;

public static class Ballistics
{
    /// <summary>Punkt, w który trzeba strzelić, żeby trafić cel poruszający się ze stałą prędkością.</summary>
    public static Vector3 InterceptPoint(Vector3 origin, Vector3 targetPos, Vector3 targetVelocity, float projectileSpeed)
    {
        Vector3 d = targetPos - origin;
        float a = Vector3.Dot(targetVelocity, targetVelocity) - projectileSpeed * projectileSpeed;
        float b = 2f * Vector3.Dot(d, targetVelocity);
        float c = Vector3.Dot(d, d);
        if (a >= -0.001f) return targetPos; // cel co najmniej tak szybki jak pocisk

        float t = (-b - Mathf.Sqrt(b * b - 4f * a * c)) / (2f * a);
        return targetPos + targetVelocity * t;
    }

    public static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}
