using UnityEngine;

/// <summary>
/// Joue un son de la banque par son nom, comme Haptique.Vibrer pour la vibration.
/// Exemple : Sons.Jouer("ArcTir", transform.position);
/// Les AudioSource sont réutilisées (pas de création d'objet pendant le jeu).
/// </summary>
public static class Sons
{
    const int TaillePool = 16;

    static BanqueSons banque;
    static AudioSource[] pool;
    static int suivant;

    // Remise à zéro quand on relance le mode Play sans recharger les scripts.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reinitialiser()
    {
        banque = null;
        pool = null;
        suivant = 0;
    }

    /// <summary>Son 3D placé à « position » (ou 2D si le son est réglé ainsi dans la banque).</summary>
    public static AudioSource Jouer(string nom, Vector3 position, float volume = 1f, float hauteur = 1f)
    {
        if (banque == null) banque = Resources.Load<BanqueSons>("BanqueSons");
        var son = banque != null ? banque.Trouver(nom) : null;
        if (son == null || son.clips == null || son.clips.Length == 0)
        {
            Debug.LogWarning($"Sons : « {nom} » introuvable dans BanqueSons.");
            return null;
        }

        var source = Prochaine();
        source.transform.position = position;
        source.clip = son.clips[Random.Range(0, son.clips.Length)];
        source.volume = son.volume * volume;
        source.pitch = hauteur * (1f + Random.Range(-son.variation, son.variation));
        source.spatialBlend = son.spatial ? 1f : 0f;
        source.minDistance = son.distanceMin;
        source.maxDistance = son.distanceMax;
        source.Play();
        return source;
    }

    /// <summary>Son 2D (interface, victoire) : même volume dans les deux oreilles.</summary>
    public static AudioSource Jouer2D(string nom, float volume = 1f)
    {
        var source = Jouer(nom, Vector3.zero, volume);
        if (source != null) source.spatialBlend = 0f;
        return source;
    }

    static AudioSource Prochaine()
    {
        if (pool == null || pool[0] == null)
        {
            var racine = new GameObject("Sons (pool)");
            Object.DontDestroyOnLoad(racine);
            pool = new AudioSource[TaillePool];
            for (int i = 0; i < TaillePool; i++)
            {
                var go = new GameObject("Son " + i);
                go.transform.SetParent(racine.transform);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.rolloffMode = AudioRolloffMode.Logarithmic;
                s.dopplerLevel = 0f;
                pool[i] = s;
            }
        }

        // Une source libre si possible, sinon la plus ancienne.
        for (int i = 0; i < TaillePool; i++)
        {
            var s = pool[(suivant + i) % TaillePool];
            if (!s.isPlaying)
            {
                suivant = (suivant + i + 1) % TaillePool;
                return s;
            }
        }
        var vieille = pool[suivant];
        suivant = (suivant + 1) % TaillePool;
        vieille.Stop();
        return vieille;
    }
}
