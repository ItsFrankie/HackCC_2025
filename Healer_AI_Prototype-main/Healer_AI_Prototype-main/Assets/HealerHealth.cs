using UnityEngine;

/// <summary>
/// Healer-specific behavior layered on top of the generic Health component.
/// NOTE: We do NOT redeclare maxHP or hp here; they live in the base Health class.
/// </summary>
[AddComponentMenu("Healer Demo/Healer Health")]
public class HealerHealth : Health
{
    [Header("Healer Controls (Play Mode test)")]
    [SerializeField] private bool allowManualHeal = true;
    [SerializeField] private float healPerPress = 10f;

    // Optional: simple cooldown so you don't spam too fast when testing.
    [SerializeField] private float pressCooldownSec = 0.25f;
    private float _nextPressTime = 0f;

    private void Update()
    {
        if (!allowManualHeal) return;

        if (Input.GetKeyDown(KeyCode.H) && Time.time >= _nextPressTime)
        {
            _nextPressTime = Time.time + pressCooldownSec;
            Heal(healPerPress);
            Debug.Log($"[HealerHealth] H pressed -> healed {healPerPress}. Now {CurrentHP}/{MaxHP} on {name}");
        }
    }
}
