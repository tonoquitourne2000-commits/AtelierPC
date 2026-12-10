# Fonctionnalités d'AtelierPC (version 2)

Chaque action affiche un **niveau de risque** :
*Sans risque* (lecture seule), *Modifie le système*, *Sensible* (confirmation obligatoire).
Une seule action système s'exécute à la fois ; la progression et le journal s'affichent en direct.

## Général

- **Fenêtre principale** : barre latérale, bandeau de tâche en cours (étape, pourcentage, temps écoulé),
  bandeau de résultat (réussi / avertissements / échec, avec « Ouvrir le dossier » pour les rapports),
  journal en direct repliable.
- **Techniciens** : choix au premier lancement, nom inscrit dans chaque ligne de journal, changement en bas de la barre latérale.
- **Thème sombre / clair** (Paramètres), barre de titre Windows assortie.
- **Mode simulation** : rien n'est modifié, tout est journalisé ; les diagnostics (lecture seule) s'exécutent réellement.
- **Journaux** sur la clé : `Journaux\AAAA-MM-JJ_NOMDUPC.log`, une ligne par évènement
  (heure, technicien, niveau, action, message). Aucune clé Office ou BitLocker n'y est jamais écrite.
- **Clé protégée en écriture** : journaux, rapports et états basculent automatiquement dans `%TEMP%\AtelierPC` (signalé à l'accueil).
- **Une seule instance** à la fois ; fermeture protégée si une action est en cours ou si le mode labo est actif.
- **Redémarrage** proposé quand une action l'exige (dans 30 s, annulable par `shutdown /a`).

## Accueil

- Fiche du poste : Windows (édition, version, activation, dernière mise à jour), fabricant / modèle / n° de série,
  processeur et mémoire, disque système (santé, espace libre), BitLocker, Defender, réseau et accès Internet.
- Avertissements : droits administrateur absents, simulation active, winget absent, mises à jour anciennes,
  AtelierPC lancé sous un autre compte que la session ouverte, clé protégée en écriture.
- **Préparation standard** en un clic.
- **Note du PC** (dernière note calculée, lien vers la page Note du PC).
- Rappels supplémentaires : outil SMART absent de la clé, version cible de Windows encore configurée.
- Dernières actions effectuées sur ce poste (lues dans les journaux de la clé).

## Préparation

| Action | Détail |
|---|---|
| Installer des logiciels | Catalogue à cocher (Firefox **en français**, VLC, 7-Zip par défaut, modifiable), winget silencieux, **installateurs demandés en français** (`--locale fr-FR`, repli automatique sur l'installateur standard qui suit la langue de Windows), codes winget interprétés (« déjà installé », « redémarrage requis »…) |
| Windows Update | API native de Windows Update : logiciels **et pilotes**, progression par mise à jour, mises à jour interactives ignorées et signalées |
| Mettre à jour les logiciels | `winget upgrade --all` ; un échec partiel est un avertissement, pas une erreur |
| Mettre à jour Microsoft Defender | `MpCmdRun -SignatureUpdate` ; Defender absent = simple avertissement |
| Office : installer et activer | **Microsoft 365 Personnel / Famille par défaut, sans clé** (le client s'active avec son compte Microsoft dans Word). Autres éditions au choix : Microsoft 365 Business, Office Famille 2024, Office Famille et Petite Entreprise 2024, Office LTSC 2024 (Pro Plus, Standard). La clé n'est demandée que pour les licences en volume (ou pour « activer seulement ») ; elle passe par l'entrée standard (jamais en ligne de commande, jamais écrite) |
| Compatibilité et version de Windows | Version installée, TPM 2.0, démarrage sécurisé, UEFI, mémoire, disque, espace libre, et **évaluation faite par Windows lui-même** (processeur non pris en charge…) ; indique le chemin de mise à niveau (package d'activation, mise à jour de fonctionnalités complète, Windows 10 → 11) |
| Mettre à niveau Windows | Fixe la version cible (stratégie Windows Update « TargetReleaseVersion », réglable dans Paramètres, 26H2 par défaut), lance Windows Update puis ouvre la page Windows Update. Refusé si le PC n'est pas compatible : **aucune exigence matérielle n'est contournée**. Bouton **Retirer la cible** qui restaure les réglages d'origine |
| Outils de mise à niveau Microsoft | Ouvre la page officielle de téléchargement de Windows 11 (Assistant d'installation, outil de création de média, ISO) |
| Installer winget | Ouvre la page « Programme d'installation d'application » du Microsoft Store |
| Préparation standard | Logiciels par défaut + Windows Update + winget + Defender, arrêt possible entre deux étapes |

## Maintenance

| Action | Détail |
|---|---|
| Réparer Windows | DISM ScanHealth, RestoreHealth, puis SFC, avec progression réelle |
| Nettoyer Windows | Fichiers temporaires (utilisateur et Windows, fichiers ouverts ignorés, liens jamais suivis), corbeille, cache DNS, composants Windows ; espace libéré affiché |
| Nettoyage de disque | Ouvre l'outil Windows |
| Réinitialiser Windows Update | Arrête les services, renomme SoftwareDistribution et catroot2 (horodatés), ne redémarre que les services qui tournaient |
| Redémarrer le spouleur | Les documents en attente sont conservés |
| Vider la file d'impression | Ne supprime rien si le spouleur n'a pas pu être arrêté |
| Performances sur secteur | Plan Performances élevées, veille et arrêt des disques désactivés sur secteur ; état d'origine sauvegardé, bouton **Rétablir** |
| Optimiser le lecteur système | `defrag /O` : TRIM sur un SSD, défragmentation sur un disque dur **seulement si sa santé SMART est bonne** ; refusé en mode labo |
| Démarrage rapide | Désactiver / réactiver (`HiberbootEnabled`), état affiché |
| Hibernation | Désactiver (supprime hiberfil.sys) / réactiver, état affiché |
| Programmes au démarrage | Liste (registre utilisateur et machine, 32 et 64 bits, dossiers Démarrage) ; **activer / désactiver comme le Gestionnaire des tâches** (clé StartupApproved), sans rien supprimer |

## Diagnostic (lecture seule)

| Action | Détail |
|---|---|
| **Diagnostic complet et note du PC** | Façon UserDiag : Windows (version, activation, mises à jour, redémarrage en attente, programmes au démarrage, fichiers temporaires), stabilité sur 30 jours (écrans bleus, arrêts brutaux, erreurs matérielles WHEA, erreurs disque, plantages d'applications, périphériques en erreur avec la signification du code), sécurité (antivirus y compris tiers, définitions, pare-feu, UAC, démarrage sécurisé, TPM, BitLocker), matériel (processeur, barrettes et emplacements mémoire, cartes graphiques et pilotes, températures), stockage (SMART, espace libre par lecteur), batterie (usure, cycles), réseau. Résultats classés OK / Info / Attention / Problème avec un conseil, **note sur 100**, rapport HTML imprimable `Rapports\<date>_<PC>\Diagnostic_complet_<heure>.html` |
| Clé Windows du BIOS | Clé OEM inscrite par le fabricant, affichée à l'écran uniquement |
| Rapport complet | 12 fichiers dans `Rapports\<date>_<PC>\Diagnostic_<heure>\` : système, processeur/mémoire, disques, fiabilité des disques, périphériques en erreur, pilotes, services, réseau, USB/alimentation, erreurs des 7 jours, logiciels installés, et un **résumé des points à vérifier** |
| Santé des disques | État, usure, température, erreurs de lecture / écriture ; aucun CHKDSK |
| Réseau et Internet | Passerelle **détectée** (plus de 192.168.1.1 en dur), IP 169.254 signalée, Internet par IP, DNS, HTTPS |
| Batterie et énergie | Rapports Windows batterie, énergie (60 s) et veille |
| Erreurs système récentes | Regroupées par origine, 7 derniers jours |
| État BitLocker | `manage-bde -status` |
| Clés de récupération BitLocker | Affichées **à l'écran uniquement**, bouton Copier, presse-papiers vidé à la fermeture |

## Récupération de données

- **Mode labo** : montage automatique désactivé, SAN OfflineAll, TRIM désactivé (NTFS / ReFS), veille et arrêt des disques sur secteur désactivés.
  L'**état d'origine est sauvegardé sur la clé avant toute modification** (`Etat\<PC>_labo.json`).
- **Revenir à l'état d'origine** : restaure exactement les valeurs sauvegardées, même après un redémarrage.
  Si la restauration échoue en partie, l'état sauvegardé est conservé pour réessayer.
- Bandeau orange **sur toutes les pages** tant que le mode labo est actif, rappel à la fermeture.
- Tableau « état d'origine / maintenant ».
- **Disques détectés** : mettre en ligne **en lecture seule**, mettre hors ligne, autoriser l'écriture.
  Le disque de Windows est toujours protégé (vérifié au moment même de l'action). Disque RAW signalé « ne pas initialiser ».
- **Santé SMART** (smartctl 7.5 livré sur la clé) : SATA, NVMe et la plupart des boîtiers USB. État **Bon / Prudence / Mauvais** selon les règles de CrystalDiskInfo (secteurs réalloués, en attente, irrécupérables, attributs sous le seuil, avertissement critique NVMe, réserve, usure), durée de vie restante, volume écrit, température, heures, attributs traduits en français. Rapport HTML sur la clé. Sans smartctl : repli sur l'état résumé de Windows.
- **Analyse de surface rapide** (échantillon réparti + début et fin du disque) et **complète** (toute la surface), en **lecture seule** :
  zones illisibles notées sans insister, zones lentes (> 200 ms) et très lentes (> 1 s), répartition des temps de lecture, débit ;
  arrêt possible à tout moment ; arrêt automatique après 64 zones illisibles ; rapport HTML avec les positions des zones illisibles.
- **Sauvetage de données** : copie Robocopy d'un dossier ou d'un lecteur vers un **autre** disque (refusé sur le même lecteur),
  1 seule nouvelle tentative par fichier illisible, journal des fichiers non copiés dans `Rapports\`. La source n'est jamais modifiée.
- Pastille SMART sur chaque disque détecté.
- Rappels : jamais de CHKDSK /F ou /R, ne pas initialiser ni formater, cloner un disque instable.

## Note du PC

- Note sur 100 : **Performances 30** (processeur, mémoire, disque système ; mesurées par les tests s'ils ont été lancés, sinon estimées),
  **Stockage 20** (santé SMART, espace libre, erreurs disque), **Windows 20** (activation, version, mises à jour, stabilité),
  **Sécurité 15** (antivirus, définitions, pare-feu, UAC, démarrage sécurisé, TPM), **Batterie et températures 15**.
  Une catégorie impossible à mesurer (PC fixe sans batterie…) est retirée et la note ramenée sur 100.
  Un disque en mauvais état plafonne la note à 45.
- Appréciation : Excellent (≥ 85), Bon (≥ 70), Moyen (≥ 50), À revoir ; détail par catégorie ; **recommandations pour le client**
  (SSD, mémoire, batterie, nettoyage, pilotes, Windows 11…). Conservée dans `Etat\<PC>_note.json`.

## Matériel et capteurs

- Températures, fréquences, charges, ventilateurs, puissances, tensions, mémoire et batterie en temps réel (LibreHardwareMonitor),
  avec minimum et maximum ; températures colorées au-delà de 80 et 90 °C.
- Températures du processeur : nécessitent le pilote **PawnIO**. S'il manque, un bandeau le signale et propose son installation
  **uniquement après confirmation** (installateur placé dans `Outils\PawnIO\`, sinon le site officiel s'ouvre).

## Tests et benchmarks

| Test | Détail |
|---|---|
| Processeur | Un cœur puis tous les cœurs (calculs flottants et entiers), en points (≈ 1 000 / 7 500 pour un PC de bureau récent de milieu de gamme) |
| Mémoire | Débit de copie (Go/s) et temps d'accès (ns) |
| Disque système | Fichier temporaire de 1 Go (supprimé) : lecture / écriture séquentielles, 4 Ko aléatoire en lecture et écriture, 4 Ko à 32 requêtes ; cache Windows contourné ; refusé si le disque est en mauvais état |
| Carte graphique | Puissance de calcul DirectX 11 (GFLOPS), sur la carte la plus puissante du PC |
| Test de charge de la carte graphique | 1, 5 ou 10 minutes à pleine charge, température surveillée, **arrêt automatique à 92 °C** ; détecte surchauffe et pilote instable |
| Tout lancer | Les quatre tests à la suite |

Les derniers résultats sont conservés sur la clé (`Etat\<PC>_tests.json`) et utilisés par la note.

## Personnalisation (tout est réversible, l'état actuel est affiché)

| Réglage | Annulation |
|---|---|
| Clic droit classique (Windows 11) | « Menu Windows 11 » ; la clé n'est supprimée que si elle ne contient pas d'autres réglages |
| Barre des tâches à gauche (Windows 11) | « Centrer » |
| Ancienne visionneuse de photos (JPG, PNG, GIF, BMP…) | « Retirer » (TIFF, associé par défaut par Windows, n'est jamais retiré) |
| Touche F8 au démarrage | « Démarrage standard » |
| Microsoft Edge discret (pas de préchargement, d'arrière-plan, d'assistant, de raccourci) | « Rétablir » ; Edge n'est jamais désinstallé |
| Redémarrer l'Explorateur | — |

Un avertissement s'affiche si AtelierPC tourne sous un autre compte que la session ouverte
(les réglages « compte en cours » s'appliqueraient au mauvais compte).

## Journaux et Paramètres

- Liste des journaux de la clé, lecture dans l'application, accès aux dossiers Journaux et Rapports.
- Paramètres : thème, mode simulation, techniciens, **catalogue de logiciels modifiable** (nom, identifiant winget, par défaut),
  **version de Windows visée** par la mise à niveau, éditions Office proposées, présence de l'ODT, emplacements.
- Un fichier `settings.json` d'AtelierPC 1.x est mis à jour automatiquement (ajout de Microsoft 365 et d'Office 2024 en tête de liste).

## Repris, remplacé ou retiré par rapport aux anciens outils

| Ancien outil | Devenu |
|---|---|
| Kit USB : clé Office sécurisée, Windows Update natif, simulation | Repris tel quel, simulation étendue à toutes les actions |
| Kit USB : installateurs hors-ligne | Retiré (choix : pas de mode hors-ligne) |
| Script V10 : 26 fonctions | Reprises, bugs corrigés (USB selective suspend, retour au mode normal approximatif, plans d'alimentation en double, `wmic`, passerelle en dur, faux « OK ») |
| Script V10 : journaux et clés BitLocker sur le Bureau du client | Journaux sur la clé, clés BitLocker à l'écran seulement |
| Script V10 : module EXM | **Retiré** : téléchargement sans vérification TLS, désactivation des protections Spectre/Meltdown, suppression des « Image File Execution Options », licence interdisant la revente |
| Script V10 : menu Démarrer classique | Retiré (sans effet sur Windows 11 actuel) |
| Script V10 : suppression d'Edge / de l'appli Photos | Retirées ; désactivation prudente d'Edge et visionneuse réactivable |
| `FH_Maintenance_Windows.exe` | Modèle d'actions repris ; résultat en direct au lieu d'en fin de commande ; codes de sortie correctement interprétés |
| `Menu_Clic_Droit_FH_Informatique_54.exe` | Logique reprise (préservation des réglages personnalisés, redémarrage de l'Explorateur) |
| Office LTSC 2021 | Retiré du catalogue par défaut (fin de support en octobre 2026) ; ajout possible dans `settings.json` |

## Repris de SSD Sentinel et System Pulse Pro

| Fonction | Reprise dans AtelierPC |
|---|---|
| Lecture SMART par smartctl, santé NVMe, durée de vie, volume écrit | Oui (Récupération, diagnostic, note) |
| Analyses de surface en lecture, rapport | Oui, en lecture seule stricte |
| Test de performances du disque (cache contourné), refus sur un disque en mauvais état | Oui |
| ReTrim SSD, défragmentation refusée sur un disque fragile | Oui (Optimiser le lecteur système) |
| Optimisations réversibles (hibernation…) | Oui : démarrage rapide, hibernation |
| Capteurs LibreHardwareMonitor (processeur, carte graphique, mémoire, batterie) | Oui (Matériel et capteurs) |
| Note de santé globale avec recommandations | Oui, étendue (Windows, sécurité, stabilité) |
| Programmes au démarrage | Oui |
| « Réparation de surface » (réécriture des secteurs) | **Non** : elle écrit sur le disque, contraire au principe « jamais d'écriture sur un disque client » |
| Déplacement de dossiers avec jonctions, défragmentation des disques clients | **Non** : risque pour les données du client |
| Récupération de fichiers supprimés | **Non** : un outil spécialisé (PhotoRec, R-Studio…) sur une image du disque reste préférable |
