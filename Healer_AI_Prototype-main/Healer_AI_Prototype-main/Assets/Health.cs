using UnityEngine;

public class Health : MonoBehaviour
{
    [Header("Health")]
    [SerializeField] protected float maxHP = 100f;
    [SerializeField] protected float hp = 100f;

    // Read-only accessors used elsewhere in your project
    public float MaxHP => maxHP;
    public float CurrentHP => hp;
    public bool IsDead => hp <= 0f;

    // --- Mutators -----------------------------------------------------------

    /// <summary>
    /// Reset current HP to existing MaxHP (keeps MaxHP as-is).
    /// Backward-compatible overload for older calls: ResetHP().
    /// </summary>
    public void ResetHP()
    {
        hp = Mathf.Clamp(maxHP, 1f, Mathf.Infinity);
    }

    /// <summary>
    /// Set a new MaxHP and reset current HP to that max.
    /// </summary>
    public void ResetHP(float newMax)
    {
        maxHP = Mathf.Max(1f, newMax);
        hp = maxHP;
    }

    /// <summary>
    /// Increase HP by a positive amount (alias kept for old code that calls Heal).
    /// </summary>
    public void Heal(float amount)
    {
        Add(Mathf.Abs(amount));
    }

    /// <summary>
    /// Decrease HP by a positive amount (alias kept for old code that calls Damage).
    /// </summary>
    public void Damage(float amount)
    {
        Add(-Mathf.Abs(amount));
    }

    /// <summary>
    /// Core clamped add; positive heals, negative damages.
    /// </summary>
    public void Add(float amount)
    {
        hp = Mathf.Clamp(hp + amount, 0f, maxHP);
    }
}
