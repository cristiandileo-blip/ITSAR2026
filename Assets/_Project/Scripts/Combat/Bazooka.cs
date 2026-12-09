using UnityEngine;

// Arma a proiettile esplosivo: istanzia un razzo verso il bersaglio scelto dall'AutoTargeter.
// Funziona in modo identico sia sul Player che sulle Torri senza dipendenze esterne.
// Il cooldown è gestito automaticamente dalla classe base Weapon.
public class Bazooka : Weapon
{
    // Prefab del proiettile esplosivo da istanziare allo sparo
    [SerializeField] private BazookaProjectile projectilePrefab;

    // Punto esatto (bocca da fuoco) da cui parte il razzo; se nullo usa il Transform dell'arma
    [SerializeField] private Transform firePoint;

    // Velocità di volo del proiettile (metri al secondo)
    [SerializeField] private float projectileSpeed = 14f;

    // Chiamato automaticamente da Weapon quando il cooldown è terminato
    protected override void Fire()
    {
        // Recupero il bersaglio scelto dal targeter (unica dipendenza dell'arma)
        Health target = targeter != null ? targeter.CurrentTarget : null;

        // Se non c'è alcun bersaglio valido, esco senza fare nulla
        if (target == null) return;

        // Controllo di sicurezza nel caso il prefab non sia stato assegnato nell'Inspector
        if (projectilePrefab == null)
        {
            Debug.LogWarning($"[{gameObject.name}] Prefab del proiettile non assegnato su Bazooka.", this);
            return;
        }

        // Determino il punto di partenza: uso il firePoint se assegnato, altrimenti la posizione dell'arma
        Transform origin = firePoint != null ? firePoint : transform;
        Vector3 spawnPosition = origin.position;

        // Calcolo la direzione normalizzata verso la posizione attuale del bersaglio
        Vector3 direction = (target.transform.position - spawnPosition).normalized;

        // Calcolo la rotazione affinché il proiettile punti nella direzione di tiro
        Quaternion spawnRotation = direction != Vector3.zero
            ? Quaternion.LookRotation(direction)
            : origin.rotation;

        // Istanzio il proiettile nella scena
        BazookaProjectile projectile = Instantiate(projectilePrefab, spawnPosition, spawnRotation);

        // Inizializzo il proiettile passandogli direzione, velocità e il danno pieno dell'arma
        projectile.Initialize(direction, projectileSpeed, damage);
    }
}