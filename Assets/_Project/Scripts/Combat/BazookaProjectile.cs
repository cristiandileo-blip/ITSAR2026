using System.Collections;
using UnityEngine;

// Proiettile esplosivo lanciato dal Bazooka:
// colpisce un nemico infliggendo il 100% del danno, poi esplode in un raggio di 2 metri
// infliggendo il 50% del danno a tutti gli altri nemici vicini (senza raddoppiare il danno al primo).
[RequireComponent(typeof(Collider))]
[RequireComponent(typeof(Rigidbody))]
public class BazookaProjectile : MonoBehaviour
{
    // Raggio (in metri) dell'esplosione ad area attorno al punto d'impatto
    [SerializeField] private float explosionRadius = 2f;

    // Moltiplicatore del danno per i nemici coinvolti nell'area (0.5 = metà danno)
    [SerializeField] private float areaDamageMultiplier = 0.5f;

    // Layer dei nemici da rilevare all'impatto e nell'esplosione: impostare su "Enemy" nell'Inspector
    [SerializeField] private LayerMask enemyMask;

    // Tempo massimo di vita (in secondi) prima dell'autodistruzione se non colpisce nulla
    [SerializeField] private float maxLifetime = 5f;

    // Buffer statico riutilizzato a ogni esplosione per evitare allocazioni di memoria (GC)
    private static readonly Collider[] hitBuffer = new Collider[32];

    // Parametri di volo e danno impostati dal Bazooka al momento dello sparo
    private Vector3 moveDirection;
    private float speed;
    private float baseDamage;

    // Evita che il proiettile esploda più volte se tocca due collider nello stesso frame
    private bool hasExploded;

    // Imposta direzione, velocità e danno subito dopo l'istanziazione da parte del Bazooka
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

        // Verifico se l'oggetto colpito appartiene al layer Enemy
        bool isEnemy = (enemyMask.value & (1 << other.gameObject.layer)) != 0;
        Health directTarget = null;

        if (isEnemy)
        {
            if (other.TryGetComponent(out directTarget))
            {
                // Infliggo il danno pieno (100%) al bersaglio colpito direttamente
                directTarget.TakeDamage(baseDamage);
            }
        }

        hasExploded = true;

        // Eseguo l'esplosione ad area nel punto esatto dell'impatto, escludendo directTarget
        ExplodeArea(transform.position, directTarget);

        // Creo un effetto visivo temporaneo per mostrare il raggio dell'esplosione di 2 metri
        SpawnExplosionVisual(transform.position);

        // Distruggo il proiettile
        Destroy(gameObject);
    }

    // Rileva tutti i nemici entro explosionRadius e infligge metà danno, saltando il bersaglio diretto
    private void ExplodeArea(Vector3 impactPoint, Health excludedTarget)
    {
        int count = Physics.OverlapSphereNonAlloc(
            impactPoint, explosionRadius, hitBuffer, enemyMask, QueryTriggerInteraction.Collide);

        float areaDamage = baseDamage * areaDamageMultiplier;

        for (int i = 0; i < count; i++)
        {
            if (!hitBuffer[i].TryGetComponent(out Health otherHealth)) continue;
            if (otherHealth == excludedTarget) continue;

            otherHealth.TakeDamage(areaDamage);
        }
    }

    // Crea una sfera visiva temporanea grande quanto il raggio d'esplosione (explosionRadius)
    private void SpawnExplosionVisual(Vector3 impactPoint)
    {
        GameObject explosionSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        explosionSphere.name = "BazookaExplosionVisual";
        explosionSphere.transform.position = impactPoint;

        // Il diametro della sfera deve essere il doppio del raggio (es. raggio 2m -> diametro 4m)
        float diameter = explosionRadius * 2f;
        explosionSphere.transform.localScale = Vector3.one * diameter;

        // Rimuovo subito il collider della sfera visiva per non interferire con la fisica
        Destroy(explosionSphere.GetComponent<Collider>());

        // Coloro la sfera di arancione acceso
        Renderer rend = explosionSphere.GetComponent<Renderer>();
        if (rend != null)
        {
            rend.material.color = new Color(1f, 0.35f, 0f, 0.6f);
        }

        // Distruggo l'effetto visivo dopo 0.25 secondi
        Destroy(explosionSphere, 0.25f);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.4f, 0f, 0.35f);
        Gizmos.DrawSphere(transform.position, explosionRadius);
    }
}