using UnityEngine;
using UnityEngine.Events;
using MenakSopal.Audio;

public class PlayerHealth : MonoBehaviour
{
    [Header("Config")]
    [SerializeField] private PlayerStats stats;
    PlayerAnimation playerAnimation;
    public PlayerStats Stats => stats;
    
    private bool isDead = false;

    [Header("Events")]
    public UnityEvent OnDeath;
    public UnityEvent OnRevive;

    [Header("Audio Settings")]
    [SerializeField] private string hurtSFX = "hurt";
    [SerializeField] private string deathSFX = "player_death";
    [SerializeField] private string reviveSFX = "player_revive";
    [SerializeField] private float hurtSfxCooldown = 0.12f;

    private float lastHurtSfxTime = -99f;

    private void Awake(){
        playerAnimation = GetComponent<PlayerAnimation>();
    }

    private void Update(){
        if (Input.GetKeyDown(KeyCode.P))
        {
            takeDamage(1f);
        }
    }
    
    public void takeDamage(float damage)
    {
        // Don't take damage if already dead
        if (isDead) return;
        
        // Don't take damage if damage amount is invalid
        if (damage <= 0) return;
        
        playerAnimation.showHitAnimation();
        stats.health -= damage;
        
        // Clamp health to minimum of 0
        stats.health = Mathf.Max(0, stats.health);
        
        // Check if player just died (health reached 0 or below)
        if (stats.health <= 0 && !isDead)
        {
            playerDead();
        }
        else if (Time.timeScale > 0f && (Time.time - lastHurtSfxTime >= hurtSfxCooldown || Time.time < lastHurtSfxTime))
        {
            PlayHealthSFX(hurtSFX);
            lastHurtSfxTime = Time.time;
        }
    }

    private void playerDead()
    {
        isDead = true;
        playerAnimation.showDeadAnimation();
        PlayHealthSFX(deathSFX);
        
        // Notify other systems
        OnDeath?.Invoke();
        
        // Optional: Disable further interactions
        // GetComponent<Collider2D>().enabled = false;
    }
    
    public bool IsDead()
    {
        return isDead;
    }
    
    public void Revive()
    {
        isDead = false;
        stats.health = stats.maxHealth; // Assuming you have maxHealth in PlayerStats
        PlayHealthSFX(reviveSFX);
        OnRevive?.Invoke();
    }

    private void PlayHealthSFX(string soundName)
    {
        if (Time.timeScale <= 0f || AudioSystem.Instance == null || string.IsNullOrEmpty(soundName))
        {
            return;
        }

        AudioSystem.Instance.PlaySFX(soundName);
    }
}
