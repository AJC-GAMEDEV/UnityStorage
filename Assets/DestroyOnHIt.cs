using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class DestroyOnHIt : MonoBehaviour
{
    [Header("Health & Damage")]
    public float maxHealth = 100f;
    public float currentHealth = -1f; // if left <=0 will be set to maxHealth in Start
    [Tooltip("Damage = collision.relativeVelocity.magnitude * damageMultiplier")]
    public float damageMultiplier = 10f;
    [Tooltip("Minimum collision velocity magnitude required to apply damage")]
    public float minDamageVelocity = 1f;

    [Header("Color States")]
    public Color fullHealthColor = Color.green;
    public Color midHealthColor = Color.yellow;
    public Color lowHealthColor = Color.red;
    [Range(0f,1f)] public float midThreshold = 0.66f; // > midThreshold = full color
    [Range(0f,1f)] public float lowThreshold = 0.33f; // <= lowThreshold = low color

    private SpriteRenderer spriteRenderer;

    void Start()
    {
        if (currentHealth <= 0f) currentHealth = maxHealth;

        spriteRenderer = GetComponent<SpriteRenderer>();
        UpdateHealthColor();
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision == null) return;

        if (collision.gameObject != null && collision.gameObject.tag == "Player")
        {
            float impact = collision.relativeVelocity.magnitude;
            if (impact < minDamageVelocity) return;

            float damage = impact * damageMultiplier;
            currentHealth -= damage;
            Debug.LogFormat("{0} took {1} damage (impact {2}) -> health {3}", gameObject.name, damage, impact, currentHealth);

            UpdateHealthColor();

            if (currentHealth <= 0f)
            {
                Destroy(gameObject);
            }
        }
    }

    void UpdateHealthColor()
    {
        if (spriteRenderer == null) return;

        float pct = Mathf.Clamp01(currentHealth / maxHealth);

        if (pct > midThreshold)
        {
            spriteRenderer.color = fullHealthColor;
        }
        else if (pct > lowThreshold)
        {
            spriteRenderer.color = midHealthColor;
        }
        else
        {
            spriteRenderer.color = lowHealthColor;
        }
    }
}
