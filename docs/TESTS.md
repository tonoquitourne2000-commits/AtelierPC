# Tests

## 1. Tests automatiques de la logique — effectués

Commande : `dotnet run --project tests/AtelierPC.Core.Tests -c Release`
Résultat du 04/12/2026 : **100 réussis, 0 échec** sous Linux et sous Windows (GitHub Actions). Ils sont relancés à chaque compilation.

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

## 2. Vérifications statiques — effectuées

| Vérification | Résultat |
|---|---|
| XAML : syntaxe XML de tous les fichiers | OK |
| Toutes les ressources référencées (styles, couleurs, icônes) existent | OK (0 manquante) |
| Tous les noms de propriétés utilisés dans les liaisons XAML existent dans les modèles de vue | OK |
| Code C# de l'interface compilé contre une reproduction des types WPF + code généré depuis le XAML | OK, 1 erreur trouvée et corrigée (`using System.IO` manquant) |
| Compilation réelle de l'exécutable WPF (GitHub, Windows) | OK, **0 avertissement** ; AtelierPC.exe autonome de 59,7 Mo |
| Syntaxe des 11 scripts sous Windows PowerShell 5.1 + PSScriptAnalyzer (erreurs) | OK (GitHub, à chaque compilation) |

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
