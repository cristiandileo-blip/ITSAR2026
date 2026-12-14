using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
[RequireComponent(typeof(Rigidbody))]
public class BazookaProjectile : MonoBehaviour
{
    [SerializeField] private float explosionRadius = 2f;
    [SerializeField] private float areaDamageMultiplier = 0.5f;
    [SerializeField] private LayerMask enemyMask;
    [SerializeField] private float maxLifetime = 5f;

    // --- Numero del danno sopra la testa del nemico ---
    [SerializeField] private float damageTextHeight = 2.6f;
    [SerializeField] private float damageTextSize = 0.14f;
    [SerializeField] private float damageTextRiseSpeed = 1.5f;
    [SerializeField] private float damageTextLifetime = 0.8f;
    [SerializeField] private Color directDamageColor = Color.red;
    [SerializeField] private Color areaDamageColor = new Color(1f, 0.6f, 0f);

    private static readonly Collider[] hitBuffer = new Collider[32];
    // Tiene traccia dei nemici già colpiti nella singola esplosione, evitando doppi danni se hanno più collider
    private static readonly HashSet<Health> damagedTargets = new HashSet<Health>();

    private static Font damageFont;
    private static Camera mainCamera;

    private Vector3 moveDirection;
    private float speed;
    private float baseDamage;
    private bool hasExploded;

    public void Initialize(Vector3 direction, float projectileSpeed, float damage)
    {
        moveDirection = direction.normalized;
        speed = projectileSpeed;
        baseDamage = damage;

        Destroy(gameObject, maxLifetime);
    }

    private void Update()
    {
        if (hasExploded) return;

        transform.position += moveDirection * speed * Time.deltaTime;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (hasExploded) return;

        if (other.CompareTag("Player") || other.GetComponent<BazookaProjectile>() != null)
            return;

        Health directTarget = other.GetComponentInParent<Health>();
        bool isEnemyLayer = (enemyMask.value & (1 << other.gameObject.layer)) != 0;
        bool isObstacle = other.gameObject.layer == LayerMask.NameToLayer("Obstacle");

        if (directTarget == null && !isObstacle)
            return;

        if (directTarget != null && !isEnemyLayer && ((enemyMask.value & (1 << directTarget.gameObject.layer)) == 0))
            return;

        Collider col = GetComponent<Collider>();
        if (col != null) col.enabled = false;
        hasExploded = true;

        if (directTarget != null)
        {
            ShowDamageNumber(directTarget.transform.position, baseDamage, directDamageColor);
            directTarget.TakeDamage(baseDamage);
        }

        ExplodeArea(transform.position, directTarget);
        SpawnExplosionVisual(transform.position);

        foreach (Renderer r in GetComponentsInChildren<Renderer>())
            r.enabled = false;

        Destroy(gameObject, damageTextLifetime + 0.1f);
    }

    private void ExplodeArea(Vector3 impactPoint, Health excludedTarget)
    {
        // Pulisco il registro e inserisco subito il bersaglio diretto così non verrà mai colpito due volte
        damagedTargets.Clear();
        if (excludedTarget != null)
        {
            damagedTargets.Add(excludedTarget);
        }

        int count = Physics.OverlapSphereNonAlloc(
            impactPoint, explosionRadius, hitBuffer, enemyMask, QueryTriggerInteraction.Collide);

        float areaDamage = baseDamage * areaDamageMultiplier;

        for (int i = 0; i < count; i++)
        {
            Health otherHealth = hitBuffer[i].GetComponentInParent<Health>();
            if (otherHealth == null) continue;

            // Add() restituisce false se questo Health è già stato elaborato (es. secondo collider dello stesso nemico)
            if (!damagedTargets.Add(otherHealth)) continue;

            ShowDamageNumber(otherHealth.transform.position, areaDamage, areaDamageColor);
            otherHealth.TakeDamage(areaDamage);
        }
    }

    private void SpawnExplosionVisual(Vector3 impactPoint)
    {
        GameObject explosionSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        explosionSphere.name = "BazookaExplosionVisual";
        explosionSphere.transform.position = impactPoint;
        explosionSphere.transform.localScale = Vector3.one * (explosionRadius * 2f);

        Destroy(explosionSphere.GetComponent<Collider>());

        Renderer rend = explosionSphere.GetComponent<Renderer>();
        if (rend != null)
            rend.material.color = new Color(1f, 0.35f, 0f, 0.6f);

        Destroy(explosionSphere, 0.25f);
    }

    private void ShowDamageNumber(Vector3 enemyPosition, float amount, Color textColor)
    {
        if (damageFont == null)
            damageFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        if (mainCamera == null)
            mainCamera = Camera.main;

        Vector3 randomOffset = new Vector3(Random.Range(-0.25f, 0.25f), 0f, Random.Range(-0.25f, 0.25f));

        GameObject textGo = new GameObject("DamageNumber");
        textGo.transform.position = enemyPosition + Vector3.up * damageTextHeight + randomOffset;

        if (mainCamera != null)
            textGo.transform.rotation = mainCamera.transform.rotation;

        TextMesh textMesh = textGo.AddComponent<TextMesh>();
        textMesh.font = damageFont;
        textMesh.text = Mathf.RoundToInt(amount).ToString();
        textMesh.color = textColor;
        textMesh.anchor = TextAnchor.MiddleCenter;
        textMesh.fontStyle = FontStyle.Bold;
        textMesh.fontSize = 64;
        textMesh.characterSize = damageTextSize;

        textGo.GetComponent<MeshRenderer>().sharedMaterial = damageFont.material;

        StartCoroutine(AnimateDamageNumber(textGo.transform, textMesh, textColor));
        Destroy(textGo, damageTextLifetime + 0.1f);
    }

    private IEnumerator AnimateDamageNumber(Transform textTransform, TextMesh textMesh, Color baseColor)
    {
        float elapsed = 0f;
        float lifetime = Mathf.Max(0.05f, damageTextLifetime);

        while (elapsed < lifetime)
        {
            if (textTransform == null) yield break;

            textTransform.position += Vector3.up * damageTextRiseSpeed * Time.deltaTime;

            float t = elapsed / lifetime;
            Color c = baseColor;
            c.a = t < 0.5f ? 1f : 1f - (t - 0.5f) * 2f;
            textMesh.color = c;

            yield return null;
            elapsed += Time.deltaTime;
        }

        if (textTransform != null) Destroy(textTransform.gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.4f, 0f, 0.35f);
        Gizmos.DrawSphere(transform.position, explosionRadius);
    }
}