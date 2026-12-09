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
        // Salvo la direzione normalizzata per mantenere costante la velocità di movimento
        moveDirection = direction.normalized;
        speed = projectileSpeed;
        baseDamage = damage;

        // Programmo la distruzione di sicurezza dopo maxLifetime secondi
        Destroy(gameObject, maxLifetime);
    }

    private void Update()
    {
        // Se il proiettile ha già impattato, non lo muovo più
        if (hasExploded) return;

        // Avanzo in linea retta lungo la direzione calcolata allo sparo
        transform.position += moveDirection * speed * Time.deltaTime;
    }

    private void OnTriggerEnter(Collider other)
    {
        // Ignoro ulteriori collisioni se l'esplosione è già avvenuta
        if (hasExploded) return;

        // Verifico se l'oggetto colpito appartiene al layer Enemy tramite maschera bit a bit
        bool isEnemy = (enemyMask.value & (1 << other.gameObject.layer)) != 0;

        // Nella matrice fisica di Crystal Survivors, il layer Projectile tocca solo Enemy e Obstacle.
        // Se non è un Enemy (es. è un Obstacle), non infliggo danno diretto ma faccio comunque esplodere il razzo.
        Health directTarget = null;

        if (isEnemy)
        {
            // Recupero il componente Health del nemico impattato direttamente
            if (other.TryGetComponent(out directTarget))
            {
                // Infliggo il danno pieno (100%) al bersaglio colpito direttamente
                directTarget.TakeDamage(baseDamage);
            }
        }

        // Segno il proiettile come esploso per bloccare altri trigger nello stesso frame
        hasExploded = true;

        // Eseguo l'esplosione ad area nel punto esatto dell'impatto, escludendo directTarget
        ExplodeArea(transform.position, directTarget);

        // Distruggo il proiettile dopo aver applicato tutti i danni
        Destroy(gameObject);
    }

    // Rileva tutti i nemici entro explosionRadius e infligge metà danno, saltando il bersaglio diretto
    private void ExplodeArea(Vector3 impactPoint, Health excludedTarget)
    {
        // Cerco tutti i collider sul layer Enemy entro il raggio (senza allocare memoria)
        int count = Physics.OverlapSphereNonAlloc(
            impactPoint, explosionRadius, hitBuffer, enemyMask, QueryTriggerInteraction.Collide);

        // Calcolo il danno ad area (50% del danno pieno)
        float areaDamage = baseDamage * areaDamageMultiplier;

        // Scorro solo i collider effettivamente rilevati nel buffer
        for (int i = 0; i < count; i++)
        {
            // Se il collider non ha il componente Health, passo al successivo
            if (!hitBuffer[i].TryGetComponent(out Health otherHealth)) continue;

            // Escludo il nemico già colpito direttamente per non raddoppiargli il danno
            if (otherHealth == excludedTarget) continue;

            // Infliggo metà danno al nemico coinvolto nell'esplosione
            otherHealth.TakeDamage(areaDamage);
        }
    }

    // Disegna nell'editor di Unity una sfera arancione per visualizzare il raggio d'esplosione di 2m
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.4f, 0f, 0.35f);
        Gizmos.DrawSphere(transform.position, explosionRadius);
    }
}