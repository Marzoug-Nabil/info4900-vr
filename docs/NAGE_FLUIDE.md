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
| Nage | Le mouvement des mains donne une vitesse : l'eau semble solide. Flottaison « aimantée » à la surface | Corps avec masse et élan. On flotte en surface, on est presque neutre en profondeur. On avance à l'opposé du geste, le retour des bras ne coûte rien, marche avec un objet dans la main |
| Propulseur (démo) | — | Gadget au poignet gauche : bouton X gardé dans l'eau = jet à 2,7 m/s (4,05 m/s avec la bouteille d'oxygène) vers où pointe la main, bulles et son |
| Joysticks dans l'eau | Nager (gauche), tourner par crans (droit) | **Coupés** (demande d'Issa, 2026-11-29) : on nage seulement avec les mains et le propulseur. Réactivables avec `joystickJambes` et `joystickOrientation` sur NageFluide |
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

> **Version 2 (2026-11-27, soir).** Après une analyse du projet [UnderwaterWorldVR](https://github.com/GameDevChef/UnderwaterWorldVR), dont la nage paraît plus fluide, le modèle a été rendu plus généreux. Les essais avaient montré que la flottaison était trop forte (on atteignait rarement le fond) et que les gestes faisaient presque rien (en simulation, 3 brasses vives donnaient 0,7 m). La simulation de la version 1 était exacte, mais en VR, le joueur ne sent pas l'eau et ne voit pas l'angle de sa paume.

Le joueur est un corps de **75 kg**. On ajoute 30 % de masse pour l'eau qu'il entraîne en accélérant.

**1. Flottaison**
- En surface, le corps est 6 % plus léger que l'eau (poumons pleins) : les yeux restent environ 5 cm hors de l'eau.
- Plus on descend, plus le corps devient **neutre** : la flottaison diminue entre 1 m et 6 m de profondeur, jusqu'à 1 %. À 8 m, on ne remonte presque pas : environ 10 cm en 3 s, autant que l'effet des vagues sur la mesure.
- La flottaison est calculée sur une **position de tête lissée** (0,8 s) et une **surface lissée** (0,6 s). Baisser la tête ne fait plus remonter le corps, et la caméra ne monte et ne descend plus avec chaque vague.
- Près de l'équilibre, un amortisseur à force limitée stabilise le corps.

**2. Freinage de l'eau**
- Surtout **linéaire** (55 N par m/s), plus un petit terme quadratique (Cd × S = 0,025 m²). La glisse ralentit régulièrement, avec une constante de temps d'environ 1,8 s.
- Il est **le même dans toutes les directions**. En version 1, il dépendait du regard : tourner la tête en glissant freinait 7 fois plus fort d'un coup.
- En tombant dans l'eau, on garde 50 % de la vitesse verticale (le choc avec la surface). Un saut depuis le pont descend à environ 1,8 m, puis on remonte.

**3. Mains**
- On avance **à l'opposé du mouvement de la main**, comme en poussant l'eau. La direction suit l'intention : tirer vers soi fait avancer, pousser vers le bas fait monter.
- La force vaut `130 N × (vitesse de la main)^1,3`. Elle augmente avec la vitesse, sans exploser comme un carré. En dessous de 0,2 m/s, il ne se passe rien ; la poussée est complète dès 0,4 m/s.
- **Retour des bras** : une main qui revient dans le sens où l'on avance déjà ne garde que 15 % de sa poussée. On n'a plus besoin de faire le poing pour ne pas reculer.
- **Objet dans la main** (crochet, harpon, canne) : la main pousse à 85 %, sans tenir compte de l'angle. On nage normalement avec le crochet.
- **Main libre ouverte** : l'angle de la paume compte un peu (une main de profil garde 65 %).
- **Main libre fermée (grip)** : elle prend l'eau dans tous les sens, même en revenant. Ça sert à freiner.
- La vitesse des mains vient de la **manette** (OpenXR `deviceVelocity`), lisse et sans bruit. Sans casque (éditeur, tests), elle est calculée à partir des positions ; les sauts de suivi (plus de 7 m/s) sont ignorés avant le lissage.
- On mesure le geste par rapport à la **pièce**, et non par rapport à la tête : bouger la tête ne crée plus de fausse brasse. La marche dans la pièce (vitesse de la tête lissée sur 0,3 s) est retirée.
- Seule une main dans l'eau pousse, avec une transition sur 8 cm à la surface.

**4. Joystick gauche : battements de jambes** *(coupé par défaut depuis le 2026-11-29 : `joystickJambes`)*
- Force de 85 N vers le regard (avant/arrière) et sur les côtés. C'est une force, pas une vitesse : on garde l'élan quand on relâche.

**5. Poussée extérieure**
- `Propulser(vitesseCible, accélération, puissance)`, à rappeler à chaque image : sert au propulseur de poignet. Le freinage de l'eau est compensé selon la puissance.

**6. Ressenti**
- La manette **vibre** selon la force de la main.
- Une main qui traverse la surface fait des **remous** (système `RemousEau` d'Issa).

**Résultat (simulation et tests) :** 3 brasses vives donnent environ **4,7 m**, contre 2 m en version 1. Avec des gestes de 1 m/s, c'est environ 2 m, contre 0,4 m avant.

### Orientation du corps (joystick droit)

> Coupée par défaut depuis le 2026-11-29 (`joystickOrientation`, demande d'Issa). La description ci-dessous vaut si on la réactive.

- **Haut/bas :** tout le corps (le XR Origin) pivote autour des yeux, jusqu'à 85°, avec une montée en vitesse douce pour le confort.
  - En poussant vers le bas, on regarde le fond **sans baisser la tête**.
  - Couché à plat, le corps est profilé dans le sens de la nage : on glisse mieux. C'est la vraie raison de se coucher pour nager.
- **Gauche/droite :** demi-tours par crans de 45°, autour de la verticale.
- **Sortie de l'eau** (tête à plus de 0,9 m au-dessus de l'eau, ou échelle) : le corps se redresse automatiquement.

### Entrée et sortie de l'eau

- On **entre** dans l'eau quand elle arrive à la poitrine (tête à moins de 0,6 m au-dessus).
  - On garde l'**élan du saut** : la vitesse du CharacterController est reprise, avec 50 % de la vitesse verticale (choc avec la surface).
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
| `flottabiliteNette` | 0,06 | Flotte plus haut en surface |
| `flottabiliteProfonde` | 0,01 | Remonte plus vite en profondeur (0 = reste sur place) |
| `profondeurFondu` | 1 à 6 m | La flottaison de surface agit plus profond |
| `freinageLineaire` | 55 | Glisse moins longtemps |
| `traineeCorps` | 0,025 | Freine plus aux grandes vitesses |
| `gainMain` | 130 | Brasses plus puissantes |
| `exposantMain` | 1,3 | Les gestes vifs comptent plus que les gestes lents |
| `facteurRetour` | 0,15 | Le retour des bras fait plus reculer |
| `facteurObjetTenu` | 0,85 | Une main qui tient un objet pousse plus |
| `forceJambes` | 85 | Joystick plus rapide |
| `vitesseTangage` | 70 °/s | Le corps pivote plus vite |

> Une fois `NageFluide` placée dans une scène, ses valeurs y sont **enregistrées**. Changer les valeurs par défaut dans le code ne change pas une scène existante : il faut regénérer la démo ou modifier l'Inspector.

### Où elle est utilisée

- **Seulement dans `Noah_Test`**, ajoutée par *Outils → Noah → Créer la scène démo*.
- Dans la démo, `NageJoueur` et `BrasseJoueur` (Issa) sont **désactivés** sur `EauJour`, sans être supprimés.
- **`01_Bateau` n'est pas touchée** : elle garde la nage d'Issa.
- Pour l'adopter dans le vrai jeu (après validation dans le casque) : ajouter `NageFluide` au XR Origin, lui donner l'eau, et désactiver `NageJoueur` et `BrasseJoueur`.

---

## 2b. Le propulseur de poignet (`Assets/_Projet/Scripts/Objets/PropulseurPoignet.cs`)

Un petit gadget sur le dos du poignet gauche. **Dans l'eau seulement** : on garde le **bouton X** de la manette gauche (le bouton du bas, l'équivalent du A de la manette droite) et il propulse le joueur **dans la direction où pointe la manette gauche**, comme un petit jet. Touche F au clavier (tests sur PC).

- **Vitesse :** 2,7 m/s (30 % de moins que 3,85 m/s, 2026-11-29), puis 50 % de plus (4,05 m/s) une fois la bouteille d'oxygène d'Issa achetée (`bonusBouteille`). La marche est à 2,5 m/s. Atteinte en moins d'une seconde. En relâchant, on garde l'élan.
- **Direction :** celle de la manette gauche (comme le rayon). Pendant le jet, on le dirige en pointant ailleurs (vers le bas pour plonger) ; la direction est lissée sur 0,1 s pour ne pas trembler.
- **Arrêt :** dès qu'on relâche le bouton.
- Remplace l'ancien déclenchement « bras tendu vers l'avant et immobile » : plus de départs involontaires, et on peut viser dans toutes les directions.
- **Effets :**
  - petites bulles qui partent vers l'arrière, vers le bas et vers l'extérieur, loin des yeux ;
  - les bulles ne dépassent jamais 2 % de l'écran, s'effacent près de la caméra et suivent le joueur (il ne les traverse pas en avançant) ;
  - lumière cyan qui s'allume ;
  - son simple **généré par le code** (souffle, ronronnement, petites bulles ; aucun fichier, donc rien à ajouter dans `CREDITS.md`) ;
  - légère vibration de la manette gauche.
- **Structure :** la logique reste sur l'objet placé dans le XR Origin, toujours actif. Seul le `Visuel` (modèle, bulles, son) est déplacé sur l'os `L_Wrist` au lancement, pour que le jet fonctionne même quand XRI cache la manette.
- Le prefab est **généré** (formes simples, matériaux URP, texture de bulle dessinée par le code) : modifier `CreerObjetsNoah.CreerPropulseur()`, pas le prefab.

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
| `_Projet/Scripts/Eau/NageFluide.cs` | Nage avec élan (section 2) |
| `_Projet/Scripts/Objets/PropulseurPoignet.cs` | Propulseur de poignet gauche (section 2b) ; prefab `Prefabs/Objets/PropulseurPoignet` créé par *Outils → Noah → Créer propulseur de poignet* |
| `_Projet/Scripts/Joueur/MenuPause.cs` | Bouton Menu (☰) de la manette gauche (ou Échap/M) : menu en pause avec les options, Reprendre, Recommencer |
| `_Projet/Scripts/Joueur/IOptionMenu.cs` | Interface : chaque option apparaît toute seule dans le menu pause |
| `_Projet/Scripts/Joueur/ChoixDeplacement.cs` | Option Marche / Téléportation. Dans l'eau : aucun déplacement ni rotation au joystick |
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
16. **Propulseur de poignet** dans le XR Origin (le prefab est regénéré à chaque fois).

> **Ne pas modifier `Noah_Test.unity` à la main** : changer `CreerSceneDemoNoah.cs` puis relancer le menu.

---

## 6. Commandes (dans le casque)

| Action | Sur le pont | Dans l'eau |
|---|---|---|
| Joystick gauche | Marcher (ou viser la téléportation) | — (coupé) |
| Joystick droit gauche/droite | Tourner par crans | — (coupé) |
| Bouger les mains | Prendre les objets | Nager : on avance à l'opposé du geste (aussi avec un objet dans la main) ; grip main libre = freiner |
| Bouton X (manette gauche), gardé | — | Propulseur (jet) vers où pointe la main gauche |
| Grip sur l'échelle (aura bleue) | — | Remonter sur le pont |
| Bouton Menu (☰) | Menu pause | Menu pause |

Clavier (tests sur PC) : Échap/M pour le menu, R pour recommencer (WASD et flèches seulement si les joysticks sont réactivés).

---

## 7. Tests

**Démo** (*Outils → Noah → Tester la scène démo*), résultats du 2026-11-27 (version 2), 0 échec :
- Dans l'eau, NageFluide prend les joysticks. Le corps ignore les poissons.
- Saut depuis 2,5 m : la tête plonge à 1,8 m, puis remonte.
- Immobile : les yeux restent entre 2 et 8 cm au-dessus de l'eau, dérive de 0 cm en 3 s.
- Geste lent (20 cm/s) : 0 cm.
- 3 brasses : 4,7 m, puis 0,9 m de glisse en 1,5 s sur l'élan. Les brasses ne déclenchent pas le propulseur.
- 3 brasses avec le **crochet** tenu dans la main droite : 4,5 m.
- Propulseur : 5,5 m/s (2,2 fois la marche), bulles et son, fixé sur `L_Wrist` ; bras replié : le jet coupe, on glisse à 2,1 m/s après 1 s. *(Ancienne version ; depuis : bouton X et 3,85 m/s, à retester.)*
- À 8 m de profondeur : quasi neutre (variation de -14 cm en 3 s, dans la marge des vagues).
- Joystick droit vers le bas : corps et regard inclinés de 67°.
- Fond solide à 18,6 m sous la surface.
- Échelle : remonte debout sur le pont, en mode Marche.
- Poissons, menu, vagues, ciel, caisse-casier et canne passent toujours.

**Vérificateur de scène** (*Outils → Noah → Vérifier la scène…*) :
- 0 échec sur `01_Bateau` et sur la démo.
- Deux tests restent **instables**, selon le poisson tiré au hasard : « le flotteur reste dans l'eau » et « le fil casse pendant le combat ». Ils échouent parfois, puis passent quand on les relance.

**À essayer dans le casque :**
- la force des brasses (`gainMain`) et la longueur de la glisse (`freinageLineaire`) ;
- la descente vers le fond et la flottaison au repos ;
- le propulseur : départs involontaires ? Sinon, activer `exigerPoing` ;
- la taille et la place des bulles, le volume du son ;
- nager avec le crochet en main (sans attraper de poisson par accident pendant une brasse) ;
- le confort de la rotation du corps.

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

| [GameDevChef/UnderwaterWorldVR](https://github.com/GameDevChef/UnderwaterWorldVR) | Deux grips tenus = embrayage ; accélération = -(vitesse des deux manettes) × 3 ; freinage linéaire ; gravité de 0,02 g ; pas de surface | Très généreux (environ 9 fois plus de distance que notre version 1 pour le même geste), mais physique à 50 Hz sans interpolation (saccades), collider aux pieds, aucune flottaison |

Ce que `NageFluide` (version 2) reprend de UnderwaterWorldVR :
- la vitesse des manettes fournie par le casque ;
- un freinage surtout linéaire et le même dans toutes les directions ;
- une poussée forte et prévisible, et un retour des bras qui ne coûte rien (sans obliger à tenir les grips, pour pouvoir nager avec un objet dans la main) ;
- aucun mouvement vertical de la caméra non commandé (tête et surface lissées).

Ce qu'il garde de la version 1 :
- une vraie surface, une flottaison en surface et un plongeon avec l'élan ;
- une masse et de l'élan ;
- une physique calculée à chaque image ;
- les collisions de la tête et du torse ;
- l'orientation du corps au joystick, les vibrations et les remous.
