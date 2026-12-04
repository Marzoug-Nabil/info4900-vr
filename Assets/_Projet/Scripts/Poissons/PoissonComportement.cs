using UnityEngine;

// Comportement d'un poisson :
//  - promenade entre des points au hasard, ou nage en banc (si l'espèce est 'enBanc') ;
//  - fuite devant le joueur (option) ;
//  - sauts hors de l'eau avec éclaboussures (si l'espèce 'peutSauter') ;
//  - animation de nage (ondulation ou Animator).
[RequireComponent(typeof(Poisson))]
public class PoissonComportement : MonoBehaviour
{
    [Header("Promenade")]
    [Tooltip("Distance à laquelle le poisson choisit un nouveau point")]
    [SerializeField] float distanceCibleAtteinte = 0.5f;
    [Tooltip("Nouveau point toutes les X secondes (min, max), même s'il n'est pas atteint")]
    [SerializeField] Vector2 nouvelleCibleToutesLes = new Vector2(3f, 8f);
    [Tooltip("Accélération (m/s par seconde)")]
    [SerializeField] float acceleration = 2f;
    [Tooltip("Pente maximale de nage (0 = à plat, 1 = vertical)")]
    [Range(0f, 1f)] [SerializeField] float penteMax = 0.4f;

    [Header("Nage naturelle")]
    [Tooltip("Distance (m) entre deux points de promenade (min, max) : il flâne au lieu de traverser toute la zone")]
    [SerializeField] Vector2 pasPromenade = new Vector2(2f, 7f);
    [Tooltip("Le poisson accélère et ralentit tout seul (0 = vitesse constante)")]
    [Range(0f, 1f)] [SerializeField] float variationVitesse = 0.35f;
    [Tooltip("Nombre moyen de pauses par minute (il reste presque sur place un moment)")]
    [SerializeField] float pausesParMinute = 1.5f;
    [Tooltip("Petits écarts de direction en nageant (degrés)")]
    [SerializeField] float zigzag = 15f;
    [Tooltip("Inclinaison du corps dans les virages (degrés)")]
    [SerializeField] float inclinaisonVirage = 20f;
    [Tooltip("Nombre moyen de fois par minute où un poisson quitte son banc un moment")]
    [SerializeField] float escapadesParMinute = 0.5f;

    [Header("Banc (règles des « boids »)")]
    [Tooltip("Envie d'aller vers la destination du banc")]
    [SerializeField] float poidsCible = 0.6f;
    [Tooltip("Envie de ne pas toucher les voisins")]
    [SerializeField] float poidsSeparation = 1.5f;
    [Tooltip("Envie de nager dans la même direction que les voisins")]
    [SerializeField] float poidsAlignement = 1f;
    [Tooltip("Envie de rester proche du centre du groupe")]
    [SerializeField] float poidsCohesion = 0.8f;

    [Header("Saut")]
    [SerializeField] float gravite = 9.81f;
    [Tooltip("Vitesse de remontée vers la surface avant le saut (x vitesse normale)")]
    [SerializeField] float multiplicateurMontee = 2f;

    [Header("Animation de nage")]
    [Tooltip("Enfant qui contient le modèle 3D (c'est lui qui ondule)")]
    [SerializeField] Transform modele;
    [Tooltip("Mettre 0 si le modèle a déjà une animation de nage")]
    [SerializeField] float angleOndulation = 12f;
    [Tooltip("Ondulations par seconde à 1 m/s")]
    [SerializeField] float frequenceOndulation = 2f;
    [Tooltip("Optionnel : Animator du modèle (sa vitesse suit la vitesse de nage)")]
    [SerializeField] Animator animateur;

    [Header("Menaces")]
    [Tooltip("Ce que le poisson fuit. Vide = la caméra principale (tête du joueur).")]
    [SerializeField] Transform[] menaces;

    enum Mode { Nage, MonteeSaut, EnVol }

    Poisson poisson;
    ZoneNage zone;
    Mode mode;
    Vector3 cible;
    Vector3 vitesseVol;
    bool sousLeau = true;
    float vitesseDeBase;
    float vitesseActuelle;
    float minuteurCible;
    float minuteurSaut;
    float phase;
    Quaternion rotationModele;
    Transform cameraJoueur;
    int groupe;            // numéro du groupe (banc) donné par le générateur
    bool enGroupe;         // faux = apparu seul
    float graine;          // pour que chaque poisson nage un peu différemment
    float finPause, finEscapade, roulis, lacetPrecedent;
    float tempsCumule;     // temps écoulé depuis le dernier calcul
    Vector3 directionLissee; // direction voulue, lissée : pas de tremblements dans les bancs

    public bool EnFuite { get; private set; }
    public bool EnSaut => mode != Mode.Nage;

    void Awake()
    {
        poisson = GetComponent<Poisson>();
        if (modele != null) rotationModele = modele.localRotation;
    }

    // Appelé par Poisson.Initialiser à l'apparition.
    public void Initialiser(ZoneNage zoneNage)
    {
        zone = zoneNage;
        EspecePoisson e = poisson.Espece;
        vitesseDeBase = e != null ? Random.Range(e.vitesseMin, e.vitesseMax) : 1f;
        vitesseActuelle = vitesseDeBase;
        phase = Random.value * Mathf.PI * 2f;
        if (Camera.main != null) cameraJoueur = Camera.main.transform;
        mode = Mode.Nage;
        sousLeau = true;
        groupe = -GetInstanceID(); // seul, tant que le générateur ne dit pas le contraire
        enGroupe = false;
        graine = Random.Range(0f, 100f);
        finPause = finEscapade = 0f;
        roulis = 0f;
        lacetPrecedent = transform.eulerAngles.y;
        directionLissee = transform.forward;

        // Animation de nage : chaque poisson commence à un moment différent (pas tous la queue en même temps).
        if (animateur == null) animateur = GetComponentInChildren<Animator>();
        if (animateur != null && animateur.isActiveAndEnabled && animateur.runtimeAnimatorController != null)
        {
            int etat = animateur.GetCurrentAnimatorStateInfo(0).shortNameHash;
            if (etat != 0) animateur.Play(etat, 0, Random.value);
        }

        NouvelleCible();
        ProgrammerSaut();
    }

    // Appelé par le générateur : à quel groupe appartient ce poisson.
    public void DefinirGroupe(int numero, bool avecDautres)
    {
        groupe = numero;
        enGroupe = avecDautres;
    }

    void Update()
    {
        if (zone == null || poisson.Espece == null) return;
        tempsCumule += Time.deltaTime;
        if (mode == Mode.Nage && !poisson.CalculeCetteImage) return; // loin ou hors de vue
        float dt = tempsCumule;
        tempsCumule = 0f;

        if (mode == Mode.EnVol) { MettreAJourVol(dt); Animer(dt, 3f); return; }
        if (mode == Mode.MonteeSaut) { MettreAJourMontee(dt); Animer(dt, 1.5f); return; }

        minuteurSaut -= dt;
        if (minuteurSaut <= 0f && !EnFuite) { mode = Mode.MonteeSaut; return; }

        Nager(dt);
        Animer(dt, 1f);
    }

    // ---------- Nage normale / en banc / fuite ----------

    void Nager(float dt)
    {
        EspecePoisson e = poisson.Espece;
        Vector3 pos = transform.position;

        Vector3 direction;
        float vitesseVoulue = vitesseDeBase;
        Transform menace = e.peutFuir ? MenaceProche(e.rayonFuite) : null;
        EnFuite = menace != null;

        if (EnFuite)
        {
            Vector3 loin = pos - menace.position;
            loin.y *= 0.3f; // fuit surtout à l'horizontale
            direction = loin.sqrMagnitude > 0.0001f ? loin.normalized : transform.forward;
            vitesseVoulue = vitesseDeBase * e.multiplicateurFuite;
            minuteurCible = 0f;
            directionLissee = direction;
        }
        else
        {
            float t = Time.time;
            bool banc = e.enBanc && enGroupe && t >= finEscapade && poisson.Generateur != null;

            // De temps en temps, un poisson quitte son banc pour se promener seul, puis revient.
            if (banc && Random.value < escapadesParMinute / 60f * dt)
            {
                finEscapade = t + Random.Range(6f, 15f);
                banc = false;
                NouvelleCible();
            }

            if (banc)
            {
                cible = poisson.Generateur.CibleBanc(e, groupe, pos);
                direction = DirectionBanc(e, pos);
            }
            else
            {
                minuteurCible -= dt;
                if (minuteurCible <= 0f || (cible - pos).sqrMagnitude < distanceCibleAtteinte * distanceCibleAtteinte)
                    NouvelleCible();
                direction = (cible - pos).normalized;

                // Petites pauses (seulement seul : sinon le banc se casse).
                if (t >= finPause && Random.value < pausesParMinute / 60f * dt) finPause = t + Random.Range(1.5f, 4f);
                if (t < finPause) vitesseVoulue = vitesseDeBase * 0.15f;
            }

            // Vitesse qui varie doucement (ni robot, ni tous pareils).
            float bruit = Mathf.PerlinNoise(t * 0.25f, graine) * 2f - 1f;
            if (t >= finPause) vitesseVoulue = vitesseDeBase * (1f + variationVitesse * bruit);

            // Petits écarts de direction, lents, comme un vrai poisson qui hésite (moins en banc : le banc suffit).
            float ecart = (Mathf.PerlinNoise(graine, t * 0.15f) * 2f - 1f) * zigzag * (banc ? 0.3f : 1f);
            direction = Quaternion.AngleAxis(ecart, Vector3.up) * direction;

            // On lisse la direction voulue : les règles du banc changent un peu à chaque image,
            // sans ça le poisson hésite à gauche / à droite plusieurs fois par seconde.
            if (directionLissee.sqrMagnitude < 0.0001f) directionLissee = transform.forward;
            directionLissee = Vector3.Slerp(directionLissee, direction, 1f - Mathf.Exp(-2.5f * dt));
            direction = directionLissee;
        }

        // Tourner doucement (pente limitée), sans l'inclinaison du virage précédent.
        transform.rotation = Quaternion.LookRotation(transform.forward, Vector3.up);
        direction.y = Mathf.Clamp(direction.y, -penteMax, penteMax);
        float angleRestant = Vector3.Angle(transform.forward, direction);
        float douceur = Mathf.Clamp(angleRestant / 45f, 0.35f, 1f); // ralentit la rotation en fin de virage
        Tourner(direction, e.vitesseRotation * douceur * (EnFuite ? 2f : 1f), dt);

        // S'incliner dans les virages (comme un vrai poisson).
        float lacet = transform.eulerAngles.y;
        float vitesseLacet = dt > 0f ? Mathf.DeltaAngle(lacetPrecedent, lacet) / dt : 0f;
        lacetPrecedent = lacet;
        float roulisVoulu = Mathf.Clamp(-vitesseLacet * 0.3f, -inclinaisonVirage, inclinaisonVirage);
        roulis = Mathf.Lerp(roulis, roulisVoulu, 1f - Mathf.Exp(-4f * dt));
        transform.rotation *= Quaternion.Euler(0f, 0f, roulis);

        // Avancer en restant dans la zone et sous l'eau
        vitesseActuelle = Mathf.MoveTowards(vitesseActuelle, vitesseVoulue, acceleration * dt);
        Vector3 suivant = pos + transform.forward * (vitesseActuelle * dt);
        transform.position = zone.Limiter(suivant, zone.Bande(e, suivant).x);
    }

    // Règles du banc : aller vers la cible, s'écarter des voisins trop proches,
    // suivre leur direction, rester près du centre du groupe.
    Vector3 DirectionBanc(EspecePoisson e, Vector3 pos)
    {
        Vector3 separation = Vector3.zero, alignement = Vector3.zero, centre = Vector3.zero;
        int voisins = 0;
        float rayon2 = e.rayonVoisins * e.rayonVoisins;
        float separation2 = e.distanceSeparation * e.distanceSeparation;

        foreach (Poisson autre in poisson.Generateur.PoissonsActifs)
        {
            if (autre == null || autre == poisson || autre.Espece != e || autre.EtatActuel != Poisson.Etat.Nage) continue;

            Vector3 ecart = pos - autre.transform.position;
            float d2 = ecart.sqrMagnitude;
            if (d2 > rayon2) continue;
            if (d2 < separation2 && d2 > 0.0001f) separation += ecart / d2;

            // Seulement les poissons du MÊME groupe : deux bancs de la même espèce restent séparés.
            PoissonComportement c = autre.Comportement;
            if (c == null || c.groupe != groupe) continue;

            voisins++;
            alignement += autre.transform.forward;
            centre += autre.transform.position;
        }

        Vector3 direction = (cible - pos).normalized * poidsCible;
        if (voisins > 0)
        {
            alignement /= voisins;
            centre /= voisins;
            direction += alignement.normalized * poidsAlignement
                       + (centre - pos).normalized * poidsCohesion;
        }
        direction += Vector3.ClampMagnitude(separation, 1.5f) * poidsSeparation;
        return direction.sqrMagnitude > 0.0001f ? direction.normalized : transform.forward;
    }

    // ---------- Saut ----------

    void ProgrammerSaut()
    {
        EspecePoisson e = poisson.Espece;
        if (e == null || !e.peutSauter || e.sautsParMinute <= 0f) { minuteurSaut = float.MaxValue; return; }
        float moyenne = 60f / e.sautsParMinute;
        minuteurSaut = Random.Range(0.5f, 1.5f) * moyenne;
    }

    // Le poisson remonte vers la surface en prenant de la vitesse.
    void MettreAJourMontee(float dt)
    {
        EspecePoisson e = poisson.Espece;
        float surface = zone.SurfaceY;
        Vector3 pos = transform.position;

        Vector3 versSurface = pos + DevantAPlat() * 1.5f;
        versSurface.y = surface - 0.2f;
        Tourner((versSurface - pos).normalized, e.vitesseRotation * 2f, dt);

        vitesseActuelle = Mathf.MoveTowards(vitesseActuelle, vitesseDeBase * multiplicateurMontee, acceleration * 2f * dt);
        Vector3 suivant = zone.LimiterXZ(pos + transform.forward * (vitesseActuelle * dt));
        suivant.y = Mathf.Min(suivant.y, surface - 0.05f);
        transform.position = suivant;

        if (surface - suivant.y < 0.45f) Lancer(surface - suivant.y);
    }

    void Lancer(float profondeurDepart)
    {
        EspecePoisson e = poisson.Espece;
        float hauteur = Random.Range(e.hauteurSaut.x, e.hauteurSaut.y);
        float vitesseVerticale = Mathf.Sqrt(2f * gravite * (hauteur + profondeurDepart));
        vitesseVol = DevantAPlat() * e.vitesseHorizontaleSaut + Vector3.up * vitesseVerticale;
        sousLeau = true;
        mode = Mode.EnVol;
    }

    // Vol en parabole : la gravité ramène le poisson dans l'eau.
    void MettreAJourVol(float dt)
    {
        vitesseVol += Vector3.down * (gravite * dt);
        Vector3 p = zone.LimiterXZ(transform.position + vitesseVol * dt);
        transform.position = p;
        if (vitesseVol.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.LookRotation(vitesseVol.normalized, Vector3.up);

        float surface = zone.SurfaceY;
        bool dessous = p.y < surface;

        if (sousLeau && !dessous)
        {
            sousLeau = false;
            Eclabousser(p, surface);
            poisson.SignalerSaut();
        }
        else if (!sousLeau && dessous)
        {
            sousLeau = true;
            Eclabousser(p, surface);
        }

        // Fin du saut : de retour sous l'eau et en train de descendre
        if (sousLeau && vitesseVol.y < 0f && p.y < surface - zone.Bande(poisson.Espece).x)
        {
            mode = Mode.Nage;
            vitesseActuelle = vitesseDeBase;
            NouvelleCible();
            ProgrammerSaut();
        }
    }

    void Eclabousser(Vector3 position, float surface)
    {
        if (poisson.Generateur != null)
            poisson.Generateur.Eclabousser(new Vector3(position.x, surface, position.z));
    }

    // ---------- Outils ----------

    void Tourner(Vector3 direction, float degresParSeconde, float dt)
    {
        if (direction.sqrMagnitude < 0.0001f) return;
        Quaternion regard = Quaternion.LookRotation(direction.normalized, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, regard, degresParSeconde * dt);
    }

    Vector3 DevantAPlat()
    {
        Vector3 devant = transform.forward;
        devant.y = 0f;
        return devant.sqrMagnitude > 0.0001f ? devant.normalized : Vector3.forward;
    }

    // Prochain point de promenade : le plus souvent pas loin, parfois n'importe où dans la zone.
    void NouvelleCible()
    {
        EspecePoisson e = poisson.Espece;
        if (Random.value < 0.2f) cible = zone.PointAleatoire(e);
        else
        {
            Vector3 pos = transform.position;
            Vector2 bande = zone.Bande(e, pos);
            Vector2 cote = Random.insideUnitCircle.normalized * Random.Range(pasPromenade.x, pasPromenade.y);
            // Reste à peu près à sa profondeur, en montant ou descendant un peu.
            float y = Mathf.Clamp(pos.y + Random.Range(-1.5f, 1.5f), zone.SurfaceY - bande.y, zone.SurfaceY - bande.x);
            cible = zone.Limiter(new Vector3(pos.x + cote.x, y, pos.z + cote.y), bande.x);
        }
        minuteurCible = Random.Range(nouvelleCibleToutesLes.x, nouvelleCibleToutesLes.y);
    }

    Transform MenaceProche(float rayon)
    {
        Transform meilleure = null;
        float meilleureDist = rayon * rayon;
        Vector3 pos = transform.position;

        if (menaces != null && menaces.Length > 0)
        {
            foreach (Transform m in menaces)
            {
                if (m == null) continue;
                float d = (m.position - pos).sqrMagnitude;
                if (d < meilleureDist) { meilleureDist = d; meilleure = m; }
            }
        }
        else if (cameraJoueur != null && (cameraJoueur.position - pos).sqrMagnitude < meilleureDist)
        {
            meilleure = cameraJoueur;
        }
        return meilleure;
    }

    void Animer(float dt, float boost)
    {
        float facteur = Mathf.Max(vitesseActuelle, 0.3f) * boost;

        if (modele != null && angleOndulation > 0f)
        {
            phase += dt * frequenceOndulation * facteur * Mathf.PI * 2f;
            float angle = Mathf.Sin(phase) * angleOndulation;
            modele.localRotation = rotationModele * Quaternion.Euler(0f, angle, 0f);
        }

        if (animateur != null)
            animateur.speed = Mathf.Clamp(facteur / Mathf.Max(vitesseDeBase, 0.01f), 0.5f, 4f);
    }

    void OnDisable()
    {
        EnFuite = false;
        roulis = 0f;
        mode = Mode.Nage;
        if (modele != null) modele.localRotation = rotationModele;
        if (animateur != null) animateur.speed = 1f;
    }

    void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying) return;
        Gizmos.color = EnFuite ? Color.red : (EnSaut ? Color.cyan : Color.yellow);
        Gizmos.DrawLine(transform.position, cible);
        Gizmos.DrawWireSphere(cible, 0.15f);
    }
}
