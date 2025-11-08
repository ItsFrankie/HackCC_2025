using UnityEngine;

public class DamageTicker : MonoBehaviour
{
    [Header("Target")]
    public Health ally;         // Drag the Health component you want to damage (Tank)
    [Header("Settings")]
    public float dps = 5f;      // Damage per second
    public bool active = true;

    void Update()
    {
        if (!active || ally == null)
            return;

        // Fixed: IsDead is a property, not a method
        if (!ally.IsDead)
        {
            ally.Damage(dps * Time.deltaTime);
        }
    }
}
