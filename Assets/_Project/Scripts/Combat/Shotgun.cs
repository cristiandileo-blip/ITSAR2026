using UnityEngine;

// Arma a rosa di proiettili: a ogni colpo spara pelletCount proiettili verso il bersaglio
// scelto dall'AutoTargeter, ciascuno con una deviazione angolare casuale.
// Il cooldown è gestito dalla classe base Weapon: qui implemento solo Fire().
public class Shotgun : Weapon
{
    // Prefab del proiettile (deve avere il componente Projectile, che applica TakeDamage ai nemici)
    [SerializeField] private Projectile projectilePrefab;

    // Numero di proiettili sparati per ogni colpo
    [SerializeField] private int pelletCount = 5;

    // Velocità di ogni proiettile (metri al secondo)
    [SerializeField] private float projectileSpeed = 14f;

    // Semi-ampiezza del cono di dispersione: l'angolo è scelto tra -spread e +spread
    private const float SpreadAngle = 25f;

    // Chiamato automaticamente da Weapon quando il cooldown è terminato
    protected override void Fire()
    {
        // Senza prefab non posso sparare nulla
        if (projectilePrefab == null) return;

        // Bersaglio scelto dal targeter (unica dipendenza dell'arma verso il Player)
        Health target = targeter.CurrentTarget;

        // Nessun bersaglio (nullo o distrutto): esco senza fare nulla
        if (target == null) return;

        // Direzione centrale: dall'arma verso il bersaglio
        Vector3 centerDirection = target.transform.position - transform.position;

        // Appiattisco sul piano di gioco: i pallini non devono salire o scendere
        centerDirection.y = 0f;

        // Bersaglio sopra l'arma (direzione nulla): non c'è una direzione valida, esco
        if (centerDirection.sqrMagnitude < 0.0001f) return;
        centerDirection.Normalize();

        // Un proiettile per ogni pallino della rosa
        for (int i = 0; i < pelletCount; i++)
        {
            // Angolo casuale tra -25 e +25 gradi
            float angle = Random.Range(-SpreadAngle, SpreadAngle);

            // Ruoto la direzione centrale attorno all'asse verticale (piano di gioco)
            Vector3 pelletDirection = Quaternion.AngleAxis(angle, Vector3.up) * centerDirection;

            // Istanzio il proiettile già orientato lungo la sua direzione
            Projectile pellet = Instantiate(
                projectilePrefab,
                transform.position,
                Quaternion.LookRotation(pelletDirection));

            // Lo lancio con velocità e danno dell'arma (damage arriva dalla classe base Weapon)
            pellet.Launch(pelletDirection * projectileSpeed, damage);
        }
    }
}