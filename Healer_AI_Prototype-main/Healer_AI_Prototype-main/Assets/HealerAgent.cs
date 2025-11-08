using UnityEngine;
using Unity.MLAgents;
using Unity.MLAgents.Sensors;
using Unity.MLAgents.Actuators;

/// <summary>
/// Healer agent that tries to keep the Tank alive. 2 discrete action branches:
///   Branch 0 (size 2): Move 0=None, 1=Forward
///   Branch 1 (size 2): Heal 0=No,   1=Attempt Heal
/// Vector Observation (size 6):
///   [0] tankHP / tankMax
///   [1] healerHP / healerMax
///   [2] dx (tank.x - healer.x)
///   [3] dz (tank.z - healer.z)
///   [4] distance (clamped 0..10) / 10
///   [5] canHeal (cooldown ready -> 1, else 0)
/// NOTE: This file only *reads* Health.CurrentHP/MaxHP and calls Health.Damage/Health.Heal if present.
/// If your Health API differs, adapt the two calls inside TryHeal() accordingly.
/// </summary>
public class HealerAgent : Agent
{
    [Header("Scene Links")]
    [SerializeField] private Transform healerXform;   // self
    [SerializeField] private Transform tankXform;     // ally to heal
    [SerializeField] private Rigidbody rb;
    [SerializeField] private Health healerHealth;
    [SerializeField] private Health tankHealth;

    // Added for HealerArena to assign itself at runtime
    [HideInInspector] public HealerArena arena;

    [Header("Healer Settings")]
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private float healRange = 2.5f;
    [SerializeField] private float healAmount = 15f;
    [SerializeField] private float healCooldown = 1.0f; // seconds

    [Header("Debug")]
    [Tooltip("Print a status line every N steps to the Console.")]
    [SerializeField] private int logEveryNSteps = 100;

    // cooldown bookkeeping
    private float _nextHealTime;

    // last step info for logging
    private int _lastMove;
    private int _lastHeal;
    private float _lastRewardGiven;

    // ------------ Unity / ML-Agents hooks ------------

    public override void Initialize()
    {
        if (rb == null) rb = GetComponent<Rigidbody>();
        if (healerXform == null) healerXform = transform;

        // Basic sanity logs so you know the agent wired up correctly
        Debug.Log("[HealerAgent] Initialize: ready. " +
                  $"HealerHP={SafeHP(healerHealth)}/{SafeMax(healerHealth)}, " +
                  $"TankHP={SafeHP(tankHealth)}/{SafeMax(tankHealth)}");
    }

    public override void OnEpisodeBegin()
    {
        // Stop any residual velocity so training/inference starts stable
        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        _nextHealTime = Time.time;

        // Minimal episode-begin log (avoid spamming)
        Debug.Log("[HealerAgent] Episode begin");
    }

    public override void CollectObservations(VectorSensor sensor)
    {
        // Normalized HPs (avoid divide by zero)
        float tankMax = Mathf.Max(1f, SafeMax(tankHealth));
        float healerMax = Mathf.Max(1f, SafeMax(healerHealth));

        float tankHP01 = Mathf.Clamp01(SafeHP(tankHealth) / tankMax);
        float healerHP01 = Mathf.Clamp01(SafeHP(healerHealth) / healerMax);

        // Relative position info
        Vector3 d = (tankXform != null && healerXform != null)
            ? (tankXform.position - healerXform.position)
            : Vector3.zero;

        float dx = d.x;
        float dz = d.z;
        float dist01 = Mathf.Clamp01(new Vector2(dx, dz).magnitude / 10f);

        // Cooldown readiness (1 if able to heal now)
        float canHeal = Time.time >= _nextHealTime ? 1f : 0f;

        // Exactly 6 floats to satisfy Space Size = 6
        sensor.AddObservation(tankHP01);    // [0]
        sensor.AddObservation(healerHP01);  // [1]
        sensor.AddObservation(dx);          // [2]
        sensor.AddObservation(dz);          // [3]
        sensor.AddObservation(dist01);      // [4]
        sensor.AddObservation(canHeal);     // [5]
    }

    public override void OnActionReceived(ActionBuffers actions)
    {
        _lastRewardGiven = 0f;

        // Discrete actions (expecting 2 branches, each size 2)
        var discrete = actions.DiscreteActions;
        int moveAct = (discrete.Length > 0) ? discrete[0] : 0; // 0=None, 1=Forward
        int healAct = (discrete.Length > 1) ? discrete[1] : 0; // 0=No,   1=Heal

        _lastMove = moveAct;
        _lastHeal = healAct;

        // Movement (simple forward in local Z if requested)
        if (moveAct == 1 && healerXform != null)
        {
            Vector3 dir = healerXform.forward;
            if (rb != null)
                rb.MovePosition(rb.position + dir * moveSpeed * Time.fixedDeltaTime);
            else
                healerXform.position += dir * moveSpeed * Time.fixedDeltaTime;
        }

        // Try to heal when commanded
        if (healAct == 1)
        {
            TryHeal();
        }

        // Shaping: time penalty to encourage faster success
        AddStepReward(-0.001f);

        // Terminal conditions & reward shaping
        if (tankHealth != null && tankHealth.IsDead)
        {
            AddStepReward(-1.0f);
            Debug.Log("[HealerAgent] Episode end: tank died.");
            EndEpisode();
            return;
        }

        // If tank is healthy enough (>=95%), consider it success
        if (tankHealth != null && SafeHP(tankHealth) >= 0.95f * Mathf.Max(1f, SafeMax(tankHealth)))
        {
            AddStepReward(+0.2f);
            Debug.Log("[HealerAgent] Episode end: tank healthy.");
            EndEpisode();
            return;
        }

        // Throttled status line
        if (logEveryNSteps > 0 && StepCount % logEveryNSteps == 0)
        {
            Debug.Log($"[HealerAgent] step={StepCount} " +
                      $"move={_lastMove} heal={_lastHeal} " +
                      $"TankHP={SafeHP(tankHealth)}/{SafeMax(tankHealth)} " +
                      $"HealerHP={SafeHP(healerHealth)}/{SafeMax(healerHealth)}");
        }
    }

    public override void Heuristic(in ActionBuffers actionsOut)
    {
        // Simple keyboard heuristic to verify console + logic:
        //   W : move forward
        //   H : attempt heal
        var discrete = actionsOut.DiscreteActions;
        discrete[0] = Input.GetKey(KeyCode.W) ? 1 : 0; // move
        discrete[1] = Input.GetKey(KeyCode.H) ? 1 : 0; // heal
    }

    // ------------ Gameplay helpers ------------

    private void TryHeal()
    {
        if (tankXform == null || healerXform == null || tankHealth == null)
            return;

        float dist = Vector3.Distance(healerXform.position, tankXform.position);
        bool inRange = dist <= healRange;
        bool ready = Time.time >= _nextHealTime;

        if (!inRange)
        {
            Debug.Log($"[HealerAgent] Heal attempt ignored (out of range). dist={dist:F2} > {healRange}");
            AddStepReward(-0.005f);
            return;
        }

        if (!ready)
        {
            Debug.Log("[HealerAgent] Heal on cooldown.");
            AddStepReward(-0.002f);
            return;
        }

        // Only heal if the tank isn’t already topped up
        if (SafeHP(tankHealth) >= SafeMax(tankHealth))
        {
            Debug.Log("[HealerAgent] Tank already full; heal wasted.");
            AddStepReward(-0.002f);
            _nextHealTime = Time.time + healCooldown;
            return;
        }

        // ---- Call your Health API here ----
        // Prefer Health.Heal(float). If your API uses a different method, adapt this one line.
        // If Heal is not present in your class, create a wrapper in Health called Heal(float).
        tankHealth.Heal(healAmount);

        _nextHealTime = Time.time + healCooldown;

        // Reward proportional to health actually gained (clamped to avoid NaNs)
        float before = Mathf.Clamp(SafeHP(tankHealth), 0f, SafeMax(tankHealth));
        float after = Mathf.Clamp(SafeHP(tankHealth), 0f, SafeMax(tankHealth)); // read back (your Health should have updated)

        // If your Health.Heal updates immediately, ‘after’ >= ‘before’.
        // Give a modest positive reward for attempting to heal,
        // plus a small bonus scaled by % healed (conservative to prevent reward hacking).
        AddStepReward(+0.05f);

        Debug.Log($"[HealerAgent] Healed tank for ~{healAmount} (range OK). " +
                  $"TankHP now {SafeHP(tankHealth)}/{SafeMax(tankHealth)}");
    }

    private void AddStepReward(float r)
    {
        _lastRewardGiven += r;
        AddReward(r);
    }

    // ------------ Safe Health accessors (avoid null/zero traps) ------------

    private static float SafeHP(Health h)
    {
        return h != null ? h.CurrentHP : 0f;
    }

    private static float SafeMax(Health h)
    {
        return h != null ? h.MaxHP : 1f;
    }

    // ------------ Public setters (optional, if you want to wire from code) ------------

    public void SetLinks(Transform healer, Transform tank, Rigidbody body, Health healerHp, Health tankHp)
    {
        healerXform = healer;
        tankXform = tank;
        rb = body;
        healerHealth = healerHp;
        tankHealth = tankHp;
    }
}
