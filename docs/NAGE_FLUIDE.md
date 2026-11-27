# Branche `nage-fluide` : ce qui change par rapport à `main`

Branche créée le 2026-11-27 par Noah (avec l'aide de Claude, voir `docs/AI_USAGE.md`).

Contenu de la branche :
- un **nouveau système de nage** basé sur la physique des fluides (`NageFluide`) ;
- tout le travail d'intégration de la **scène démo de Noah** (`Noah_Test`), qui sert à essayer ce système dans le casque.

> **Rien n'est encore validé dans le casque.** Tous les tests automatiques passent, mais les réglages de nage sont à ajuster après des essais réels.

---

## 1. Résumé rapide

| Sujet | Avant (`main`) | Maintenant (`nage-fluide`) |
|---|---|---|
| Nage | Le mouvement des mains donne une vitesse : l'eau semble solide. Flottaison « aimantée » à la surface | Corps avec masse et élan. Flottaison d'Archimède. Mains qui agissent comme des pagaies |
| Joystick droit dans l'eau | Tourne par crans | Haut/bas : tout le corps pivote (on regarde le fond sans baisser la tête). Gauche/droite : crans |
| Corps et poissons | Le corps (CharacterController) heurte les poissons | Le corps traverse les poissons ; seules les mains les touchent |
| Gros poissons | Tous mordent à l'hameçon | Plus de 20 kg ou hitbox de plus de 1,5 m : ils ignorent l'hameçon |
| Échelle | Marche seulement avec la téléportation, sans aura | Aura bleue, grip pour remonter, en mode Marche aussi ; le corps se redresse |
| Fond marin (démo) | Visuel seulement, 6 m de profondeur | Solide (collider), 18 m de profondeur sous le bateau |
| Poissons (démo) | 4 espèces, 1 copie chacune, petite zone | 49 espèces, 77 poissons dont 4 bancs, zone 3 fois plus grande |

---

## 2. La nage fluide (`Assets/_Projet/Scripts/Eau/NageFluide.cs`)

### Pourquoi une refonte

Huit systèmes de nage VR open source ont été étudiés (liste à la section 8). Presque tous **transforment le mouvement des mains en vitesse**. On a donc l'impression de pousser contre un objet solide, et le joueur s'arrête dès que les mains s'arrêtent.

`NageFluide` fait l'inverse : les mains créent des **forces**. Le corps a une **masse** et garde sa **vitesse**, et c'est l'eau qui le freine.

### Le modèle physique

Le joueur est un corps de **75 kg**. On ajoute 30 % de masse pour l'eau qu'il entraîne en accélérant. Ce corps subit les forces suivantes à chaque image.

**1. Flottaison d'Archimède**
- La poussée dépend de la part du corps sous l'eau, mesurée sur une colonne de 1,7 m sous les yeux.
- Le corps est 6 % plus léger que l'eau, comme avec les poumons pleins. Sous l'eau, il remonte donc lentement.
- À l'équilibre, les yeux sont environ 8 cm au-dessus de l'eau. Le corps oscille doucement et suit la houle avec un peu de retard, comme un vrai corps.
- Près de l'équilibre, un amortisseur à force limitée stabilise le corps (« on flotte, assez immobile »). Comme sa force est plafonnée, il ne freine pas un plongeon.

**2. Freinage de l'eau sur le corps**
- Il suit le carré de la vitesse, comme dans un vrai fluide, et dépend de la forme présentée dans le sens du mouvement :

  | Sens du mouvement | Cd × surface | Effet |
  |---|---|---|
  | Tête la première (vers le regard, ou le long du corps couché) | 0,04 m² | Longue glisse |
  | Vertical (plongeon pieds ou tête en premier) | 0,10 m² | Plonge d'environ 2,5 m en sautant du pont |
  | De côté, à plat | 0,45 m² | Freine fort |

- Un petit freinage linéaire (15 N par m/s) finit par arrêter le joueur.
- Le freinage est calculé de façon implicite : il reste stable à toutes les fréquences d'images.

**3. Mains = pagaies**
- Chaque paume est une **plaque plane** de 0,05 m² (main et avant-bras).
- La force dépend de la vitesse de la main **au carré** et de l'**angle de la paume**. Le coefficient vient de la plaque plane de Rayleigh : `Cn = 2π sinα / (4 + π sinα)`.
- Conséquences :
  - un geste **lent ne fait presque rien** (20 cm/s → 5 cm de déplacement) ;
  - une paume **face au mouvement** pousse fort, une main **de profil** glisse ;
  - une paume **inclinée porte comme une aile** : la godille (mouvement en 8) permet de se maintenir ;
  - une main immobile **freine** un nageur qui glisse ;
  - un **poing fermé** (grip) a 35 % de la surface : on ramène les bras sans reculer.
- Seule une main dans l'eau pousse, avec une transition sur 8 cm à la surface.
- Ce qui compte, c'est le mouvement des mains par rapport au corps. Marcher dans la pièce ou tourner au joystick ne déclenche pas de brasse.
- Une vitesse de main de plus de 7 m/s est ignorée (perte de suivi de la manette).

**4. Joystick gauche : battements de jambes**
- Force de 85 N vers le regard (avant/arrière) et sur les côtés.
- C'est une force, pas une vitesse : on garde l'élan quand on relâche.

**5. Ressenti**
- La manette **vibre** selon la résistance de l'eau sur la main.
- Une main qui traverse la surface fait des **remous** (système `RemousEau` d'Issa).

### Orientation du corps (joystick droit)

- **Haut/bas :** tout le corps (le XR Origin) pivote autour des yeux, jusqu'à 85°, avec une montée en vitesse douce pour le confort.
  - En poussant vers le bas, on regarde le fond **sans baisser la tête**.
  - Couché à plat, le corps est profilé dans le sens de la nage : on glisse mieux. C'est la vraie raison de se coucher pour nager.
- **Gauche/droite :** demi-tours par crans de 45°, autour de la verticale.
- **Sortie de l'eau** (tête à plus de 0,9 m au-dessus de l'eau, ou échelle) : le corps se redresse automatiquement.

### Entrée et sortie de l'eau

- On **entre** dans l'eau quand elle arrive à la poitrine (tête à moins de 0,6 m au-dessus).
  - On garde l'**élan du saut** : la vitesse du CharacterController est reprise.
  - Le CharacterController et la gravité XR sont coupés.
- On **sort** quand la tête est à plus de 0,9 m au-dessus de l'eau (écart volontaire pour éviter d'alterner). Le CharacterController et la gravité reprennent.
- Une téléportation, ou le réveil après l'apnée (`ApneeJoueur`), remet la vitesse à zéro.

### Collisions

- Le corps est une capsule (tête et torse, rayon 0,22 m) qui suit l'inclinaison du corps.
- Il glisse le long des obstacles (coque, fond) et se dégage s'il en chevauche un, par exemple quand la coque bouge avec la houle.
- Il **ignore** les poissons, les objets à ramasser et le joueur lui-même.
- Sur le pont aussi, le CharacterController ignore les collisions avec les poissons (`Physics.IgnoreCollision`).

### Réglages (Inspector, sur le XR Origin)

Tous les nombres ci-dessus sont des champs publics de `NageFluide`, en français, avec une infobulle. Les plus utiles pour les essais dans le casque :

| Champ | Valeur | Effet si on augmente |
|---|---|---|
| `flottabiliteNette` | 0,06 | Flotte plus haut, remonte plus vite |
| `amortissementSurface` | 0,7 | Moins de rebonds en surface |
| `traineeAxiale` | 0,04 | Glisse moins loin |
| `traineeVerticale` | 0,10 | Plonge moins profond en sautant |
| `freinageLent` | 15 | S'arrête plus vite |
| `surfaceMain` / `coefficientMain` | 0,05 / 1,3 | Brasses plus puissantes |
| `surfacePoing` | 0,35 | Le poing pousse plus |
| `forceJambes` | 85 | Joystick plus rapide |
| `vitesseTangage` | 70 °/s | Le corps pivote plus vite |

> Une fois `NageFluide` placée dans une scène, ses valeurs y sont **enregistrées**. Changer les valeurs par défaut dans le code ne change pas une scène existante : il faut regénérer la démo ou modifier l'Inspector.

### Où elle est utilisée

- **Seulement dans `Noah_Test`**, ajoutée par *Outils → Noah → Créer la scène démo*.
- Dans la démo, `NageJoueur` et `BrasseJoueur` (Issa) sont **désactivés** sur `EauJour`, sans être supprimés.
- **`01_Bateau` n'est pas touchée** : elle garde la nage d'Issa.
- Pour l'adopter dans le vrai jeu (après validation dans le casque) : ajouter `NageFluide` au XR Origin, lui donner l'eau, et désactiver `NageJoueur` et `BrasseJoueur`.

---

## 3. Changements dans les scripts des autres membres

Ce sont des changements courts, à relire par chaque responsable.

| Fichier | Responsable | Changement |
|---|---|---|
| `Scripts/Eau/NageJoueur.cs` | Issa | Version d'Issa (la tête suit les vagues) + élan vertical : en sautant, on s'enfonce avec la vitesse de chute, freiné par l'eau (`freinEau`), puis on remonte. `Pousser()` reçoit l'élan vertical des brasses. Flottabilité 0,4 → 0,8. **Pas utilisé dans la démo** (remplacé par NageFluide), mais actif dans `01_Bateau` |
| `Scripts/Eau/BrasseJoueur.cs` | Issa | Le geste pousse à l'opposé du mouvement de la main, en 3D. La paume compte (main de profil = 15 %). Seule une main dans l'eau pousse. La partie verticale va dans `NageJoueur.Pousser()` |
| `Prefabs/Eau/EauJour.prefab` | Issa | Valeurs écrites dans le prefab : `puissanceGeste: 4`, `efficaciteRetour: 0.15`, `margeMainHorsEau: 0.1`, `flottabilite: 0.8`, `freinEau: 8`, `vitesseVerticaleMax: 8` (sinon Unity garde d'anciennes valeurs en cache) |
| `Scripts/Poissons/PoissonMordeur.cs` | Nabil | Les gros poissons ne cherchent plus l'appât : plus de `PoidsMaxHamecon` (20 kg) ou hitbox solide de plus de `LongueurMaxHamecon` (1,5 m), mesurée à la première recherche. Propriétés `TropGrosPourHamecon` et `LongueurHitbox()` |
| `Scripts/Poissons/GenerateurPoissons.cs` | Nabil | Nouvelle fonction `FaireApparaitre(espece, position)` (sert aux bancs) + propriétés `Zone` et `MaxPoissons`. Le comportement existant ne change pas |
| `Scripts/Poissons/Appat.cs`, `LiaisonCannePoissons.cs` | Nabil | La surface de l'eau suit les vagues (`GetWaterLevel`) quand l'eau d'Issa est là : le flotteur suit la houle |
| `Scripts/Bateau/RetourParEchelle.cs` | Aaron | En mode Marche (téléportation coupée), le joueur est placé directement sur le pont. Avant, l'échelle ne marchait pas dans ce mode. Le corps se redresse d'abord s'il nageait incliné |
| `Scripts/Joueur/Surbrillance.cs` | Noah | Champ `cibles` : l'aura peut aller sur d'autres modèles que ceux de l'objet (la prise de l'échelle est à côté des barreaux) |
| `Scripts/Joueur/MainVirtuelle.cs` | Noah | Propriétés `Grip` (poing fermé, pour la nage) et `Interacteur` (pour faire vibrer la main) |
| `Scripts/Objets/CanneAPeche.cs` | Noah | Plus besoin de mouliner avant le premier lancer. Un lancer retombé hors de l'eau ne bloque plus la canne |
| `Scripts/Joueur/ReinitialiserScene.cs` | Noah | `Recharger()` publique. Ignoré quand le menu pause existe |

---

## 4. Nouveaux scripts

| Fichier | Rôle |
|---|---|
| `_Projet/Scripts/Eau/NageFluide.cs` | Nage par la physique des fluides (section 2) |
| `_Projet/Scripts/Joueur/MenuPause.cs` | Bouton Menu (☰) de la manette gauche (ou Échap/M) : menu en pause avec les options, Reprendre, Recommencer |
| `_Projet/Scripts/Joueur/IOptionMenu.cs` | Interface : chaque option apparaît toute seule dans le menu pause |
| `_Projet/Scripts/Joueur/ChoixDeplacement.cs` | Option Marche / Téléportation. Dans l'eau, laisse les joysticks à NageFluide (ou au joystick de nage d'Issa) |
| `_Dev/Noah/PresetVagues.cs` | Option Vagues : Issa (par défaut) / Aaron |
| `_Dev/Noah/PresetCiel.cs` | Option Ciel : Ayoube (par défaut) / Aaron |
| `_Dev/Noah/CaisseCasier.cs` | La caisse du bateau sert de casier : les poissons déposés restent visibles et comptent dans le carnet |
| `_Dev/Noah/BancsDePoissons.cs` | 4 bancs de 8 petits poissons (espèces « en banc » de Nabil). Un poisson pêché est remplacé ailleurs et rejoint son banc |
| `_Dev/Noah/Editor/TesterDemoNoah.cs` | *Outils → Noah → Tester la scène démo* : tests en mode Play |
| `_Dev/Noah/Editor/VerifierIntegrationBateau.cs` | *Outils → Noah → Vérifier l'intégration de 01_Bateau* : inventaire des systèmes |

Supprimés : `_Dev/Noah/EauHorizonTrouee.asset` (n'est plus utilisé).

---

## 5. La scène démo (`Assets/_Dev/Noah/Noah_Test.unity`)

Elle est **générée** par *Outils → Noah → Créer la scène démo* (`CreerSceneDemoNoah.cs`) : c'est une copie de `01_Bateau` avec les étapes suivantes.

1. Eau : profondeur et image opaque activées sur la caméra.
2. Canne branchée aux poissons.
3. Mains opaques (couleur peau).
4. Rig : hauteur réelle, marche au joystick par défaut.
5. Restes de test enlevés (`AppatTest`, `Plane`).
6. Eau d'Issa par défaut (les réglages d'Aaron qui la remplaçaient sont annulés).
7. Les 49 espèces de Nabil.
8. Zone de pêche **3 fois plus grande** en superficie (51 × 79 m), **77 poissons**, dont **4 bancs** de 8.
9. Bateau qui flotte (`FlottementDemo`) ; il ne transporte que le joueur debout dessus.
10. Eau **3 fois plus creuse** : le fond descend de 6 à 18 m sous le bateau, qui reste en surface.
11. Fond marin **solide** (MeshCollider) + sol invisible sous toute l'eau.
12. Échelle : aura bleue + remontée au grip.
13. Caisse-casier.
14. Menu pause et options (déplacement, vagues, ciel).
15. **Nage fluide** sur le XR Origin, nage d'Issa désactivée.

> **Ne pas modifier `Noah_Test.unity` à la main** : changer `CreerSceneDemoNoah.cs` puis relancer le menu.

---

## 6. Commandes (dans le casque)

| Action | Sur le pont | Dans l'eau |
|---|---|---|
| Joystick gauche | Marcher (ou viser la téléportation) | Battements de jambes vers le regard |
| Joystick droit haut/bas | — | Incliner tout le corps |
| Joystick droit gauche/droite | Tourner par crans | Tourner par crans |
| Bouger les mains | Prendre les objets | Nager : paume = pagaie, poing fermé = pousse peu |
| Grip sur l'échelle (aura bleue) | — | Remonter sur le pont |
| Bouton Menu (☰) | Menu pause | Menu pause |

Clavier (tests sur PC) : WASD pour nager, flèches pour orienter le corps, Échap/M pour le menu, R pour recommencer.

---

## 7. Tests

**Démo** (*Outils → Noah → Tester la scène démo*), résultats du 2026-11-27, 0 échec :
- Dans l'eau, NageFluide prend les joysticks. Le corps ignore les poissons.
- Saut depuis 2,5 m : la tête plonge à 2,5 m, puis remonte.
- Immobile : les yeux restent entre 6 et 13 cm au-dessus de l'eau, dérive de 0 cm en 3 s.
- Geste lent (20 cm/s) : 5 cm seulement.
- 3 brasses : 2 m, puis 0,63 m de glisse en 1,5 s sur l'élan.
- Joystick droit vers le bas : corps et regard inclinés de 67°.
- Fond solide à 17,8 m sous la surface.
- Échelle : remonte debout sur le pont, en mode Marche.
- Poissons :
  - 4 bancs de 8, 77 poissons pour environ 28 espèces ;
  - un poisson de banc pêché est remplacé ;
  - les gros poissons (baleine, dauphin, requin…) ignorent l'appât.
- Menu, vagues, ciel, caisse-casier et canne passent toujours.

**Vérificateur de scène** (*Outils → Noah → Vérifier la scène…*) :
- 0 échec sur `01_Bateau` et sur la démo.
- Deux tests restent **instables**, selon le poisson tiré au hasard : « le flotteur reste dans l'eau » et « le fil casse pendant le combat ». Ils échouent parfois, puis passent quand on les relance.

**À essayer dans le casque :**
- l'impression d'élan et de glisse ;
- la flottaison au repos ;
- le confort de la rotation du corps ;
- la force des brasses ;
- la godille pour rester sur place.

---

## 8. Recherche : systèmes de nage étudiés

| Dépôt | Méthode | Limite |
|---|---|---|
| [mpseidel18/SwimmingLocomotionVR](https://github.com/mpseidel18/SwimmingLocomotionVR) | Grip tenu, le déplacement des mains devient une vitesse, freinage par lerp | Effet « eau solide » |
| [sachisayal/vr-swimming-simulator](https://github.com/sachisayal/vr-swimming-simulator) | Tirer vers soi donne une poussée, flottaison simple, ondulation sinus | Vitesse verticale forcée vers 0 |
| [UoA-eResearch/unity_vr_swim](https://github.com/UoA-eResearch/unity_vr_swim) | Vitesse des mains → force vers le regard (Rigidbody) | Ignore la direction du geste |
| [feli23/VR_swimming_IVRAR](https://github.com/feli23/VR_swimming_IVRAR) | Gâchettes + écart des mains → impulsion | Geste reconnu, pas de physique |
| [KennCKMak/Chartreuse-VR](https://github.com/KennCKMak/Chartreuse-VR) | Clavier, vitesse × 0,95 par image | Dépend du nombre d'images par seconde |
| [AjmAmn/Underwater-VR](https://github.com/AjmAmn/Underwater-VR) | Clic → vitesse vers le regard | Rudimentaire |
| [Another-Axiom/GorillaLocomotion](https://github.com/Another-Axiom/GorillaLocomotion) | Moyenne glissante de la vitesse des mains, élan au relâchement | Pour l'escalade, pas pour l'eau ; idée de l'élan gardée |
| [ElectricNightOwl/ArmSwinger](https://github.com/ElectricNightOwl/ArmSwinger) | Balancer les bras pour avancer | Pour marcher, pas pour nager |

Ce que `NageFluide` fait de différent :
- de vraies forces : Archimède, freinage quadratique selon la forme, plaque de Rayleigh pour les mains ;
- la godille par portance ;
- le poing pour la récupération ;
- la vibration selon la résistance ;
- l'orientation du corps entier au joystick, avec un freinage qui en dépend.
