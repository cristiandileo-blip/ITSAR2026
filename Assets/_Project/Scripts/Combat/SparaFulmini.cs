using System.Collections;
using UnityEngine;


// Arma a fulmine istantaneo: colpisce subito il bersaglio scelto dall'AutoTargeter
// e propaga metà del danno ai nemici vicini. Il cooldown è gestito dalla classe base Weapon.
public class SparaFulmini : Weapon
{
    // Raggio (in metri) dell'area di danno attorno al bersaglio principale
    [SerializeField] private float aoeRadius = 2f;


    // Moltiplicatore del danno applicato ai nemici colpiti dall'area (0.5 = metà danno)
    [SerializeField] private float aoeDamageMultiplier = 0.5f;


    // Layer dei nemici da colpire con l'area: va impostato su "Enemy" nell'Inspector
    [SerializeField] private LayerMask enemyMask;


    // --- Effetto visivo ---

    // Materiale Unlit trasparente usato per saetta, anello e disco (vedi istruzioni di setup)
    [SerializeField] private Material effectMaterial;


    // Altezza del terreno dell'arena, dove viene disegnata l'area gialla
    [SerializeField] private float groundY = 0.05f;


    // Altezza da cui parte la saetta sopra il nemico
    [SerializeField] private float boltHeight = 12f;


    // Durata dell'effetto in secondi
    [SerializeField] private float effectDuration = 0.5f;


    // --- NUOVO: numero del danno sopra la testa del nemico ---

    // Altezza (in metri) sopra la posizione del nemico a cui compare il numero
    [SerializeField] private float damageTextHeight = 2f;


    // Dimensione del testo: valori più alti = numero più grande
    [SerializeField] private float damageTextSize = 0.12f;


    // Velocità con cui il numero sale verso l'alto (metri al secondo)
    [SerializeField] private float damageTextRiseSpeed = 1.5f;


    // Durata del numero prima di sparire (secondi)
    [SerializeField] private float damageTextLifetime = 0.8f;


    // Colore del numero del danno
    [SerializeField] private Color damageTextColor = Color.red;

    // Buffer statico riutilizzato a ogni colpo: evita allocazioni di memoria (GC) durante la partita
    private static readonly Collider[] hitBuffer = new Collider[32];

    // Numero di lati del cerchio: più alto = cerchio più liscio
    private const int CircleSegments = 48;

    // Numero di tratti della saetta: più alto = zig-zag più frastagliato
    private const int BoltSegments = 10;

    // Frazione iniziale della durata in cui la saetta resta visibile (poi resta solo l'area)
    private const float BoltVisibleFraction = 0.3f;

    // ID delle proprietà colore dei materiali URP (_BaseColor) e Built-in (_Color), calcolati una sola volta
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private static readonly Color BoltColor = new Color(0.8f, 0.95f, 1f, 1f); // saetta azzurro chiaro
    private static readonly Color AreaColor = new Color(0.2f, 0.5f, 1f, 1f);  // area blu

    // Permette di cambiare colore/alpha dei renderer senza creare nuovi materiali
    private MaterialPropertyBlock block;

    // NUOVO: font integrato di Unity usato per i numeri, recuperato una sola volta
    private Font damageFont;

    // NUOVO: camera principale, recuperata una sola volta (mai Camera.main ad ogni colpo)
    private Camera mainCamera;

    // Chiamato automaticamente da Weapon quando il cooldown è terminato
    protected override void Fire()
    {
        // Recupero il bersaglio scelto dal targeter (unica dipendenza dell'arma verso il Player)
        Health mainHealth = targeter.CurrentTarget;

        // Se il bersaglio è nullo o è stato distrutto, esco subito
        if (mainHealth == null) return;

        // Salvo la posizione PRIMA di infliggere danno: il bersaglio potrebbe morire e venire distrutto subito
        Vector3 center = mainHealth.transform.position;

        // Avvio l'effetto visivo: saetta sulla testa del nemico e area gialla grande quanto il raggio del danno
        StartCoroutine(PlayEffect(center));

        // NUOVO: mostro il numero del danno pieno sopra la testa del bersaglio principale
        // (va fatto prima di TakeDamage, perché il nemico potrebbe morire e sparire)
        ShowDamageNumber(center, damage);

        // Colpo istantaneo: nessun proiettile istanziato, danno pieno sul bersaglio principale
        mainHealth.TakeDamage(damage);

        // Cerco tutti i collider sul layer Enemy entro il raggio dal punto colpito
        int count = Physics.OverlapSphereNonAlloc(
            center, aoeRadius, hitBuffer, enemyMask, QueryTriggerInteraction.Collide);

        Debug.Log($"Nemici Colpiti {count}");

        // Scorro solo i collider effettivamente trovati
        for (int i = 0; i < count; i++)
        {
            // Se il collider non ha Health lo salto
            if (!hitBuffer[i].TryGetComponent(out Health otherHealth)) continue;

            // Evito di colpire due volte il bersaglio principale
            if (otherHealth == mainHealth) continue;

            // NUOVO: mostro il numero del danno ridotto sopra la testa del nemico colpito dall'area
            ShowDamageNumber(otherHealth.transform.position, damage * aoeDamageMultiplier);

            // Danno ridotto (50%) ai nemici vicini
            otherHealth.TakeDamage(damage * aoeDamageMultiplier);
        }
    }


    // Costruisce l'effetto (saetta + anello + disco), lo fa sfumare nel tempo e lo distrugge
    private IEnumerator PlayEffect(Vector3 target)
    {
        // Senza materiale non si vedrebbe nulla (apparirebbe rosa): meglio uscire
        if (effectMaterial == null) yield break;


        // Creo il blocco proprietà solo la prima volta
        if (block == null) block = new MaterialPropertyBlock();


        // Oggetto vuoto che contiene tutti gli elementi dell'effetto
        GameObject root = new GameObject("LightningStrikeEffect");


        // Centro dell'area: stessa X/Z del nemico, ma all'altezza del terreno
        Vector3 center = new Vector3(target.x, groundY, target.z);


        // --- Saetta ---
        LineRenderer bolt = CreateLine(root.transform, "Bolt", 0.25f);
        bolt.positionCount = BoltSegments + 1;
        Vector3 top = new Vector3(target.x, target.y + boltHeight, target.z);
        for (int i = 0; i <= BoltSegments; i++)
        {
            // Punto lungo la verticale, dall'alto (i = 0) al nemico (i = ultimo)
            Vector3 point = Vector3.Lerp(top, target, (float)i / BoltSegments);


            // Spostamento casuale laterale per lo zig-zag; primo e ultimo punto restano fermi
            if (i > 0 && i < BoltSegments)
            {
                Vector2 offset = Random.insideUnitCircle * 0.6f;
                point += new Vector3(offset.x, 0f, offset.y);
            }
            bolt.SetPosition(i, point);
        }


        // --- Anello (bordo dell'area) ---
        LineRenderer ring = CreateLine(root.transform, "Ring", 0.12f);
        ring.loop = true; // chiude il cerchio collegando l'ultimo punto al primo
        ring.positionCount = CircleSegments;
        for (int i = 0; i < CircleSegments; i++)
        {
            float angle = (i / (float)CircleSegments) * Mathf.PI * 2f;
            ring.SetPosition(i, center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * aoeRadius);
        }


        // --- Disco pieno ---
        Mesh areaMesh = BuildDiscMesh(center, aoeRadius);
        GameObject areaGo = new GameObject("Area");
        areaGo.transform.SetParent(root.transform, false);
        areaGo.AddComponent<MeshFilter>().sharedMesh = areaMesh;
        MeshRenderer areaRenderer = areaGo.AddComponent<MeshRenderer>();
        areaRenderer.sharedMaterial = effectMaterial;
        areaRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        areaRenderer.receiveShadows = false;


        // Sicurezza: se l'arma viene distrutta/disattivata la coroutine si ferma, quindi programmo comunque la pulizia
        float safeLife = effectDuration + 0.1f;
        Destroy(root, safeLife);
        Destroy(areaMesh, safeLife);


        // Durata minima per evitare divisioni per zero
        float duration = Mathf.Max(0.05f, effectDuration);
        float elapsed = 0f;


        // Ciclo di animazione: un passaggio per frame finché non scade la durata
        while (elapsed < duration)
        {
            // Progresso da 0 a 1 e trasparenza che cala col tempo
            float t = elapsed / duration;
            float fade = 1f - t;


            // La saetta è visibile solo nella parte iniziale: simula il lampo istantaneo
            bolt.enabled = t < BoltVisibleFraction;
            SetColor(bolt, BoltColor, 1f);


            // Anello: pienamente visibile all'inizio, poi sfuma
            SetColor(ring, AreaColor, fade);


            // Disco: più trasparente dell'anello per non coprire i nemici sotto
            SetColor(areaRenderer, AreaColor, fade * 0.35f);


            // Aspetto il frame successivo e avanzo il tempo
            yield return null;
            elapsed += Time.deltaTime;
        }


        // Fine effetto: distruggo oggetti e mesh creata a runtime
        Destroy(root);
        Destroy(areaMesh);
    }


    // Crea un figlio con un LineRenderer già configurato
    private LineRenderer CreateLine(Transform parent, string objectName, float width)
    {
        GameObject child = new GameObject(objectName);
        child.transform.SetParent(parent, false);
        LineRenderer line = child.AddComponent<LineRenderer>();
        line.useWorldSpace = true;          // le posizioni sono in coordinate di mondo
        line.sharedMaterial = effectMaterial;
        line.widthMultiplier = width;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        return line;
    }


    // Genera un disco piatto (a ventaglio di triangoli) in coordinate di mondo, visibile dall'alto
    private Mesh BuildDiscMesh(Vector3 center, float radius)
    {
        Vector3[] vertices = new Vector3[CircleSegments + 1];
        int[] triangles = new int[CircleSegments * 3];


        // Vertice 0 = centro; gli altri sono sul bordo
        vertices[0] = center;
        for (int i = 0; i < CircleSegments; i++)
        {
            float angle = (i / (float)CircleSegments) * Mathf.PI * 2f;
            vertices[i + 1] = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
        }


        // Ogni triangolo unisce centro, vertice successivo e vertice corrente (ordine orario visto dall'alto)
        for (int i = 0; i < CircleSegments; i++)
        {
            triangles[i * 3] = 0;
            triangles[i * 3 + 1] = (i + 1) % CircleSegments + 1;
            triangles[i * 3 + 2] = i + 1;
        }


        Mesh mesh = new Mesh { name = "LightningArea" };
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
    }


    // Applica un colore con alpha a un renderer tramite MaterialPropertyBlock
    private void SetColor(Renderer targetRenderer, Color color, float alpha)
    {
        color.a = alpha;
        block.SetColor(BaseColorId, color);
        block.SetColor(ColorId, color);
        targetRenderer.SetPropertyBlock(block);
    }


    // NUOVO: crea il numero del danno sopra la posizione indicata e avvia la sua animazione
    private void ShowDamageNumber(Vector3 enemyPosition, float amount)
    {
        // Recupero il font integrato una sola volta (in Unity 6 si chiama "LegacyRuntime.ttf")
        if (damageFont == null) damageFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");


        // Recupero la camera una sola volta, per far guardare il testo verso di essa
        if (mainCamera == null) mainCamera = Camera.main;


        // Piccolo spostamento casuale laterale, così più numeri vicini non si sovrappongono perfettamente
        Vector3 randomOffset = new Vector3(Random.Range(-0.3f, 0.3f), 0f, Random.Range(-0.3f, 0.3f));


        // Creo l'oggetto del testo sopra la testa del nemico
        GameObject textGo = new GameObject("DamageNumber");
        textGo.transform.position = enemyPosition + Vector3.up * damageTextHeight + randomOffset;


        // Il testo guarda nella stessa direzione della camera, così è sempre leggibile (billboard)
        if (mainCamera != null) textGo.transform.rotation = mainCamera.transform.rotation;


        // TextMesh: testo 3D che non richiede un Canvas
        TextMesh textMesh = textGo.AddComponent<TextMesh>();
        textMesh.font = damageFont;
        textMesh.text = Mathf.RoundToInt(amount).ToString(); // numero intero, senza decimali
        textMesh.color = damageTextColor;
        textMesh.anchor = TextAnchor.MiddleCenter;          // il numero è centrato sulla posizione
        textMesh.fontStyle = FontStyle.Bold;
        textMesh.fontSize = 64;                             // risoluzione del testo (nitidezza)
        textMesh.characterSize = damageTextSize;            // dimensione effettiva nel mondo


        // Il MeshRenderer del TextMesh deve usare il materiale del font, altrimenti il testo non si vede
        textGo.GetComponent<MeshRenderer>().sharedMaterial = damageFont.material;


        // Avvio l'animazione (sale e sfuma) e programmo comunque la distruzione per sicurezza
        StartCoroutine(AnimateDamageNumber(textGo.transform, textMesh));
        Destroy(textGo, damageTextLifetime + 0.1f);
    }


    // NUOVO: fa salire il numero e lo fa sfumare fino a farlo sparire
    private IEnumerator AnimateDamageNumber(Transform textTransform, TextMesh textMesh)
    {
        float elapsed = 0f;


        // Durata minima per evitare divisioni per zero
        float lifetime = Mathf.Max(0.05f, damageTextLifetime);


        while (elapsed < lifetime)
        {
            // Se il testo è già stato distrutto (es. cambio scena) esco
            if (textTransform == null) yield break;


            // Il numero sale lentamente verso l'alto
            textTransform.position += Vector3.up * damageTextRiseSpeed * Time.deltaTime;


            // Dopo metà vita comincia a sfumare fino a diventare trasparente
            float t = elapsed / lifetime;
            Color c = damageTextColor;
            c.a = t < 0.5f ? 1f : 1f - (t - 0.5f) * 2f;
            textMesh.color = c;


            // Aspetto il frame successivo e avanzo il tempo
            yield return null;
            elapsed += Time.deltaTime;
        }


        // Fine animazione: distruggo il numero
        if (textTransform != null) Destroy(textTransform.gameObject);
    }
}