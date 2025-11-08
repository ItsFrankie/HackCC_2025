using UnityEngine;

public class HealerArena : MonoBehaviour
{
    [Header("References")]
    public HealerAgent healerAgent;
    public Health healerHealth;
    public Health tankHealth;
    public DamageTicker damageTicker;

    [Header("Spawn Settings")]
    public Transform healerSpawn;
    public Transform tankSpawn;

    void Start()
    {
        if (healerAgent != null)
            healerAgent.arena = this;

        ResetArena();
    }

    /// <summary>
    /// Resets the arena state — positions, health, and environment.
    /// </summary>
    public void ResetArena()
    {
        // Reset health for both
        if (healerHealth != null)
            healerHealth.ResetHP();

        if (tankHealth != null)
            tankHealth.ResetHP();

        // Reset positions if spawn points exist
        if (healerSpawn != null && healerAgent != null)
        {
            healerAgent.transform.position = healerSpawn.position;
            healerAgent.transform.rotation = healerSpawn.rotation;
        }

        if (tankSpawn != null && tankHealth != null)
        {
            tankHealth.transform.position = tankSpawn.position;
            tankHealth.transform.rotation = tankSpawn.rotation;
        }

        // Restart damage ticker
        if (damageTicker != null)
        {
            damageTicker.active = true;
        }
    }
}
