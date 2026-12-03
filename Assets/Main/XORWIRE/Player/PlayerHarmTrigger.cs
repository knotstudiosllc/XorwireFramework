using UnityEngine;

using Xorwire.Properties;

public class PlayerHarmTrigger : MonoBehaviour
{
    [SerializeField] private int damageInflicted = 50;
    [SerializeField] private float damageCooldown = 0.25f;
    [SerializeField] private TagReference tagRef;

    private float? lastDamage;

    private bool CooldownActive => lastDamage.HasValue &&  Time.time - lastDamage.Value < damageCooldown;

    public void OnTriggerStay(Collider other)
    {
        if (other.CompareTag(tagRef) && other.TryGetComponent(out PlayerHealth health))
        {
            if(health.ExternallyDriven || CooldownActive) return;

            lastDamage = Time.time;

            health.TakeDamage(damageInflicted);
        }
    }
}
