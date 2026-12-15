# Tests

## 1. Tests automatiques de la logique — effectués (170 tests en version 3)

Commande : `dotnet run --project tests/AtelierPC.Core.Tests -c Release`
Résultat du 14/12/2026 (version 3) : **170 réussis, 0 échec** sous Linux ; relancés sous Windows à chaque compilation (GitHub Actions).

| Domaine | Tests | Ce qui est vérifié |
|---|---:|---|
| Analyse des sorties Windows | 24 | Registre, TRIM (Windows 11 et anciens Windows), powercfg (GUID, valeurs secteur/batterie) et sc, tous en **sorties françaises réelles** ; bcdedit ; protocole des scripts ; pourcentages DISM/SFC (virgule française comprise) ; nettoyage des sorties (retours chariot, couleurs, blocs, animations, doublons, tailles de téléchargement) ; codes winget, DISM, SFC, 3010 |
| Journal et sécurité | 9 | Masquage des clés produit, d'un secret enregistré même **sans tirets**, des mots de passe BitLocker ; texte normal intact ; aller-retour d'une ligne de journal ; séparateurs et retours à la ligne neutralisés ; historique par poste |
| Configuration | 9 | Valeurs par défaut valides ; identifiants winget invalides, en double ou **avec injection** (`& calc`) écartés ; valeurs ODT corrigées ; fichier JSON abîmé → valeurs par défaut ; clé protégée en écriture → repli ; fichier `settings.json` livré valide |
| Modèles d'information | 4 | Fiche du poste, compte différent de la session, disques (objet seul ou tableau), clés BitLocker |
| Fichiers | 6 | Nettoyage : contenu supprimé, racine et exclusions conservées, simulation sans suppression, **liens jamais suivis** ; scripts embarqués présents avec BOM UTF-8 ; chaque script utilisé dans le code est bien embarqué |
| Lancement réel de processus | 5 | Découpage sur `\r`, code de sortie, secret sur l'entrée standard et absent de la ligne de commande, délai dépassé, annulation, exécutable manquant (tests sous Linux, ignorés sous Windows) |
| Catalogue | 4 | 32 actions, identifiants uniques, toute action sensible a une confirmation, actions réversibles avec annulation et état, **aucun téléchargement tiers ni `-EncodedCommand`** dans les sources |
| Exécuteur | 5 | Simulation sans commande modifiante, journal DÉBUT/FIN, exception → échec propre, une seule action à la fois, annulation |
| Préparation | 10 | winget absent, codes winget, arguments winget ; Office : clé invalide refusée avant tout, **clé uniquement sur l'entrée standard et jamais dans le journal**, ODT manquant, XML sans clé et protégé contre l'injection ; Windows Update ; préparation standard complète ; Defender absent |
| Maintenance | 6 | Reset Windows Update (dossiers renommés, seuls les services actifs relancés) ; file d'impression vidée, et **non vidée si le spouleur ne s'arrête pas** ; DISM + SFC (UTF-16, redémarrage, progression sans pollution du journal) ; profil performances sauvegardé puis restauré ; nettoyage |
| Récupération | 6 | Mode labo : état d'origine sauvegardé, **non écrasé par une deuxième activation**, restauré exactement puis supprimé ; contenu des scripts diskpart ; restauration partielle → état conservé ; sans sauvegarde → valeurs par défaut en avertissement ; **disque système refusé** ; disque disparu ; SAN OfflineInternal |
| Personnalisation | 4 | Clé CLSID personnalisée conservée ; détection de clé vide ; TIFF jamais retiré ; lecture des états |
| Simulation | 2 | Diagnostic en simulation non marqué « simulé » (il a réellement eu lieu) ; mode labo en simulation : aucune commande, aucun état sauvegardé |
| Ressources de l'interface | 3 | Aucune clé de ressource en double entre dictionnaires, thèmes sombre et clair complets, aucune couleur qui pointe vers un style (cause du plantage du 04/12) |
| Diagnostic | 3 | Clés BitLocker renvoyées mais **jamais journalisées** ; rapport exécuté même en simulation ; rapport énergie avec anomalies = avertissement |
| **V2 – SMART** | 9 | Sortie JSON de smartctl (SATA, NVMe, SSD SATA, sans données) ; disques non ouvrables ignorés ; règles Bon / Prudence / Mauvais ; durée de vie et volume écrit ; association aux disques Windows (n° de série avec espaces, nom /dev/sdX, modèle + capacité) ; rapport HTML et résumé ; **smartctl toujours en lecture seule, sans aucune option d'écriture** ; repli sans smartctl |
| **V2 – Analyse de surface** | 5 | Plan d'échantillonnage (début, fin, régulier, aligné) ; zones illisibles comptées sans arrêt ; annulation ; arrêt après 64 erreurs ; action complète avec rapport |
| **V2 – Sauvetage** | 2 | Refus sur le même lecteur et si la source n'existe pas ; options Robocopy sans aucune suppression (/MIR, /PURGE, /MOV interdits) ; codes de sortie |
| **V2 – Tests de performances** | 5 | Processeur, mémoire, disque (fichier supprimé), annulation, conservation des résultats, refus sur disque système en mauvais état, simulation |
| **V2 – Note et diagnostic complet** | 8 | PC sain = Excellent ; catégorie sans mesure retirée ; disque en mauvais état → note plafonnée ; recommandations d'un vieux PC ; tests pris en compte ; points de contrôle ; diagnostic complet avec rapport et note enregistrée ; clé du BIOS affichée mais **jamais journalisée** |
| **V2 – Mise à niveau Windows** | 5 | Versions (23H2, 26H2…) et chemins ; blocages (TPM, UEFI, processeur selon Windows) ; **PC incompatible refusé sans toucher au Registre** ; stratégie cible écrite puis Windows Update ; aucune clé de contournement ; retrait de la cible ; PC déjà à jour |
| **V2 – Programmes au démarrage, optimisation, Office** | 9 | Emplacements inconnus refusés ; arguments exacts ; optimisation refusée en mode labo et sur disque dur usé ; Microsoft 365 installé **sans clé** ; édition en volume toujours avec clé ; migration d'un `settings.json` 1.x ; catalogue complet |
| Français | 3 | Installateurs demandés en français et repli si aucun ; Firefox français par défaut et migration des anciens réglages ; noms des capteurs traduits |
| Ressources de l'interface (V2) | 2 | Toute ressource utilisée dans un XAML existe ; tous les XAML sont des XML valides |
| **V3 – Réglages de confort** | 5 | Icône Ce PC appliquée et état lu ; **valeur d'origine du client restaurée** (et non celle de Windows), sauvegarde non écrasée par une seconde application ; valeur absente à l'origine supprimée au retour ; « Tout restaurer » ; chaque réglage a un retour et un état |
| **V3 – Catalogue** | 5 | Catalogue intégré valide avec les logiciels demandés (Firefox, Chrome, VLC, 7-Zip, WinRAR, Steam, Discord, OBS, VS Code, LibreOffice…), Thunderbird en français ; fusion avec « Mes logiciels » sans doublon ; **identifiant commençant par « - » refusé** ; fichier abîmé → catalogue intégré ; `catalogue.json` livré identique au catalogue intégré |
| **V3 – Rapports** | 6 | Aucun test → « Non testé » partout (rien d'inventé) ; le débit mémoire n'est pas présenté comme une recherche d'erreurs ; erreurs mémoire → problème et anomalie ; SMART « Prudence » repris ; HTML échappé ; **en-tête issu des Paramètres, plus aucune coordonnée en dur** |
| **V3 – Stabilité et disque** | 5 | Quantité de mémoire (réserve de 2 Gio et 10 % pour Windows, valeurs invalides refusées) ; capteurs « distance à TjMax » écartés et charge réduite près du seuil ; cartes intégrées Intel/AMD ; lecteur de test validé ; suivi SMART (réallocations, incorrigibles, chronologie incohérente) |

## 2. Vérifications statiques — effectuées

| Vérification | Résultat |
|---|---|
| XAML : syntaxe XML de tous les fichiers | OK |
| Toutes les ressources référencées (styles, couleurs, icônes) existent | OK (0 manquante) |
| Tous les noms de propriétés utilisés dans les liaisons XAML existent dans les modèles de vue | OK |
| Code C# de l'interface compilé contre une reproduction des types WPF + code généré depuis le XAML | OK, 1 erreur trouvée et corrigée (`using System.IO` manquant) |
| Compilation réelle de l'exécutable WPF (GitHub, Windows) | OK, **0 avertissement** ; AtelierPC.exe autonome de 59,7 Mo |
| Syntaxe des 15 scripts sous Windows PowerShell 5.1 + PSScriptAnalyzer (erreurs) | OK (GitHub, à chaque compilation) |
| Version 2 : compilation de l'exécutable avec LibreHardwareMonitor et Vortice (DirectX) | OK ; AtelierPC.exe de 62,4 Mo ; `smartctl.exe` présent dans le zip (vérifié par la compilation) |
| Version 2 : liaisons XAML des nouvelles pages vers les modèles de vue | OK (0 propriété inconnue) |
| Version 3 : compilation de l'exécutable avec PDFsharp, ZXing.Net et System.Management | Voir l'onglet Actions |
| Version 3 : **génération réelle des rapports HTML et PDF** (complet, 4 composants, synthèse d'intervention) par l'exécutable compilé, sous Windows, avec des données d'essai | Contrôlée à chaque compilation : 12 fichiers, PDF valides et paginés |

## 3. Tests à dérouler sur une machine virtuelle Windows — à faire

Ces tests demandent un vrai Windows. Faites-les d'abord en **mode simulation** (Paramètres), puis en réel sur une VM jetable.
Cochez et notez toute anomalie (le journal du jour est dans `Journaux\`).

### Démarrage
- [ ] Double-clic sur AtelierPC.exe : une seule invite UAC, puis fenêtre « Qui intervient sur ce poste ? ».
- [ ] Saisir un nom : la fenêtre principale s'ouvre, la fiche du poste se remplit en moins de 30 secondes.
- [ ] Les 6 cartes de l'accueil affichent des valeurs cohérentes (comparer avec Paramètres › Système).
- [ ] Relancer AtelierPC pendant qu'il est ouvert : message « déjà ouvert ».
- [ ] Thème clair puis sombre (Paramètres) : tout change instantanément, y compris la barre de titre.
- [ ] Windows 10 **et** Windows 11.

### Simulation
- [ ] Mode simulation actif : bandeau bleu visible ; chaque action affiche « [Simulation] » et `[SIMULATION]` dans le journal.
- [ ] Rien n'est modifié (ex. barre des tâches toujours centrée après « Aligner à gauche »).

### Préparation (VM fraîchement installée)
- [ ] Installer Firefox + VLC + 7-Zip : progression par logiciel, résultat « installé ».
- [ ] Relancer : « déjà installé » (vert, pas d'erreur).
- [ ] Windows Update : progression « Téléchargement 1/n », « Installation 1/n » ; redémarrage proposé si nécessaire.
- [ ] Mettre à jour les logiciels, Defender.
- [ ] Office : sans setup.exe → avertissement dans la fenêtre ; avec setup.exe et une clé valide → installation puis « Office est activé ».
- [ ] **Ouvrir le journal : la clé Office n'apparaît nulle part** (ni avec ni sans tirets).
- [ ] Préparation standard : enchaîne les 4 étapes ; « Arrêter après l'étape en cours » fonctionne.

### Maintenance
- [ ] Réparer Windows : 3 étapes, la barre avance pendant DISM et SFC.
- [ ] Nettoyer Windows : espace libéré affiché ; AtelierPC continue de fonctionner ensuite (scripts non supprimés).
- [ ] Réinitialiser Windows Update : dossiers `SoftwareDistribution.AtelierPC_…` créés.
- [ ] Spouleur : redémarrage ; vider la file avec un travail d'impression bloqué (imprimante hors ligne).
- [ ] Performances sur secteur : état « Actif », puis « Rétablir » → plan d'origine.

### Diagnostic
- [ ] Rapport complet : dossier ouvert par « Ouvrir le dossier », 12 fichiers lisibles avec les accents corrects.
- [ ] Santé des disques, réseau (câble débranché → échec clair), batterie (portable), erreurs récentes.
- [ ] Clés BitLocker (VM avec BitLocker) : affichées à l'écran ; **absentes du journal** ; Copier puis fermer → presse-papiers vidé.

### Récupération (VM avec un 2e disque virtuel)
- [ ] Activer le mode labo : bandeau orange sur toutes les pages, pastille sur « Récupération ».
- [ ] Le tableau montre « état d'origine » / « maintenant » (Montage automatique Désactivé, **Politique SAN OfflineAll**, TRIM Désactivé, Veille Jamais).
- [ ] Ajouter un disque à chaud : il apparaît **hors ligne** ; « Lecture seule en ligne » → lisible, écriture refusée.
- [ ] Le disque système n'a aucun bouton.
- [ ] Fermer AtelierPC en mode labo : rappel affiché. Redémarrer la VM, relancer : le mode labo est toujours signalé.
- [ ] Revenir à l'état d'origine : toutes les valeurs reviennent ; le bandeau disparaît ; `Etat\<PC>_labo.json` supprimé.

### Personnalisation (Windows 11)
- [ ] Chaque réglage : état affiché, application, redémarrage de l'Explorateur, annulation.
- [ ] Clic droit classique visible après redémarrage de l'Explorateur.
- [ ] Visionneuse de photos : la fenêtre « Applications par défaut » s'ouvre et la visionneuse y est proposée.
- [ ] F8 : `bcdedit` montre `bootmenupolicy Legacy`, puis Standard.

### Clé protégée en écriture
- [ ] Clé verrouillée (ou dossier en lecture seule) : avertissement à l'accueil, journaux dans `%TEMP%\AtelierPC`.

### Version 2 (à dérouler sur un vrai PC, de préférence avec un disque dur et un SSD)
- [ ] Au lancement sur une clé 1.x : `config\settings.json` mis à jour (Microsoft 365 en premier), aucun avertissement.
- [ ] Office : Microsoft 365 Personnel sélectionné par défaut, **aucun champ de clé** ; édition LTSC → champ de clé affiché et obligatoire.
- [ ] Préparation › Compatibilité et version de Windows : fenêtre de résultats cohérente (TPM, démarrage sécurisé, UEFI…).
- [ ] Préparation › Mettre à niveau Windows sur une VM Windows 11 23H2 : la cible apparaît (état « Cible : Windows 11 26H2 »),
      Windows Update propose la mise à niveau ; puis « Retirer la cible » rétablit l'état d'origine.
- [ ] Diagnostic complet : résultats classés, note calculée, rapport HTML lisible et imprimable.
- [ ] Note du PC : jauge, détail, recommandations ; avant/après les tests de performances.
- [ ] Matériel et capteurs : valeurs qui bougent chaque seconde ; sans PawnIO, bandeau et proposition d'installation (confirmation demandée).
- [ ] Tests : processeur, mémoire, disque, carte graphique ; test de charge 1 min (température suivie, arrêt possible).
- [ ] Récupération › Lire les données SMART : SATA, NVMe, disque en boîtier USB ; pastille SMART sur chaque disque.
- [ ] Analyse de surface rapide puis complète sur un petit disque ; arrêt en cours ; rapport. Vérifier qu'aucune écriture n'a lieu
      (disque en lecture seule via le mode labo : l'analyse doit fonctionner quand même).
- [ ] Sauvetage : copie d'un dossier vers un autre disque ; refus vers le même lecteur ; journal Robocopy dans Rapports.
- [ ] Maintenance : programmes au démarrage (désactiver / réactiver, vérifier dans le Gestionnaire des tâches), démarrage rapide,
      hibernation, optimisation du lecteur système (refusée en mode labo).

### Version 3 (à dérouler sur un vrai PC Windows 10 et Windows 11)

- Préparation : cocher 3 logiciels du catalogue (dont un déjà installé), vérifier le résumé, « Installer la sélection » :
  un état par logiciel, « déjà installé » reconnu, puis « Réessayer les échecs » après une coupure réseau volontaire.
- Profils : enregistrer, charger, définir par défaut, exporter / importer ; relancer AtelierPC (profil par défaut coché).
- Préparation personnalisée : réordonner, lancer avec « Icône Ce PC » + « Rapport complet ».
- Personnalisation : « Ce PC » (l'icône apparaît sans redémarrer), « Revenir à l'origine », puis « Tout restaurer » ;
  vérifier que les réglages du client modifiés avant AtelierPC reviennent à sa valeur, pas à celle de Windows.
- Tests : performance et stabilité de chaque composant, test combiné 1 min, bouton « Arrêter » ; RAM « 25 % » puis « Maximum » ;
  carte graphique intégrée et dédiée ; seuil abaissé à 60 °C pour vérifier l'arrêt thermique ; disque sur une clé USB.
- Rapports : complet et par composant, ouverture HTML et PDF, impression ; liste des rapports, suppression.
- Paramètres : modifier l'en-tête de l'atelier puis régénérer un rapport.
