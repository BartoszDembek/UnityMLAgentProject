using UnityEngine;

public class TargetMover : MonoBehaviour
{
    public Transform enemy;
    public float moveSpeed = 3f;
    public float stopDistance = 5f;

    void Update()
    {
        if (enemy == null) return;

        float distance = Vector3.Distance(transform.position, enemy.position);

        if (distance > stopDistance)
        {
            Vector3 direction = (enemy.position - transform.position).normalized;
            transform.position += direction * moveSpeed * Time.deltaTime;
            transform.LookAt(new Vector3(enemy.position.x, transform.position.y, enemy.position.z));
        }
    }
}