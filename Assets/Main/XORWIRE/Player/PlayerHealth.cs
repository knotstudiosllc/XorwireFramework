using System;
using System.Threading;

using TMPro;

using Cysharp.Threading.Tasks;

using UnityEngine;


public class PlayerHealth : MonoBehaviour
{
    public const int MAXHEALTH = 100;

    [Header("Heartbeat")]
    [SerializeField] private float heartbeatLerpSpeed = 5f;
    [SerializeField] private float heartbeatMaxDelay = 0.3f;
    [SerializeField] private float heartbeatMinDelay = 0.1f;
    [SerializeField, Range(1, 100)] private int heartbeatStartHealth = 65;
    [SerializeField] private AudioSource source;
    [SerializeField] private AudioClip heartbeatIn, heartbeatOut;

    [Space]

    [Header("UI")]
    [SerializeField] private TextMeshProUGUI healthText;

    public bool IsDead => Health == 0;

    public bool ExternallyDriven { get; set; }

    private int health;
    public int Health
    {
        get => health;
        set
        {
            value = Mathf.Clamp(value, 0, MAXHEALTH);
            if (health == value) return;

            int old = health;
            health = value;

            healthChanged?.Invoke(value);
            healthChangedWithOld?.Invoke(old, value);
            HealthChangedInternal(old, value);

            if(value == 0) playerDeath?.Invoke();
        }
    }

    private CancellationToken heartbeatToken;
    private float heartbeatClipDelay;

    public HealthChanged healthChanged;
    public HealthChangedWithOld healthChangedWithOld;
    public delegate void HealthChanged(int newHealth);
    public delegate void HealthChangedWithOld(int oldHealth, int newHealth);

    public PlayerDeath playerDeath;
    public delegate void PlayerDeath();

    private void Awake()
    {
        if(ExternallyDriven) return;

        Health = MAXHEALTH;
        HeartbeatLoop().Forget();
    }

    private void Update()
    {
        if(ExternallyDriven) return;

        if (health > heartbeatStartHealth) return;

        float k = 1f - Mathf.Exp(-heartbeatLerpSpeed * Time.deltaTime);
        heartbeatClipDelay = Mathf.Lerp(heartbeatClipDelay, Mathf.Lerp(heartbeatMinDelay, heartbeatMaxDelay, (float)health / heartbeatStartHealth), k);
    }

    private void HealthChangedInternal(int oldHealth, int newHealth)
    {
        if(oldHealth != newHealth)
        {
            if (oldHealth > heartbeatStartHealth && newHealth <= heartbeatStartHealth)
            {
                heartbeatClipDelay = heartbeatMaxDelay;
            }
            healthText.SetText("Health: {0}", newHealth);
        }
    }

    private async UniTaskVoid HeartbeatLoop()
    {
        heartbeatToken = destroyCancellationToken;
        try
        {
            while (true)
            {
                if(ExternallyDriven) return;

                if(health > heartbeatStartHealth)
                {
                    await UniTask.NextFrame(heartbeatToken);
                    continue;
                }
    
                source.PlayOneShot(heartbeatIn);
                await UniTask.WaitForSeconds(heartbeatClipDelay, cancellationToken: heartbeatToken);
                source.PlayOneShot(heartbeatOut);

                await UniTask.WaitForSeconds(heartbeatClipDelay * 2, cancellationToken: heartbeatToken);
            }
        }
        catch(OperationCanceledException) { }
    }

    /// <summary>
    /// Applies damage to the player based on the amount given.
    /// </summary>
    /// <param name="amount">Non-negative amount of health that will be taken away.</param>
    public void TakeDamage(int amount)
    {
        if(ExternallyDriven) return;

        Health -= amount;
    }

    public void Revive()
    {
        if(ExternallyDriven) return;

        if(!IsDead) return; // lowk is NOT dead bro you can NOT revive :v:

        Health = MAXHEALTH;
    }

    public void ToggleVisibility(bool visible)
    {
        healthText.gameObject.SetActive(visible);
    }
}
