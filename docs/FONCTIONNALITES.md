# Fonctionnalités d'AtelierPC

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
- Dernières actions effectuées sur ce poste (lues dans les journaux de la clé).

## Préparation

| Action | Détail |
|---|---|
| Installer des logiciels | Catalogue à cocher (Firefox, VLC, 7-Zip par défaut, modifiable), winget silencieux, codes winget interprétés (« déjà installé », « redémarrage requis »…) |
| Windows Update | API native de Windows Update : logiciels **et pilotes**, progression par mise à jour, mises à jour interactives ignorées et signalées |
| Mettre à jour les logiciels | `winget upgrade --all` ; un échec partiel est un avertissement, pas une erreur |
| Mettre à jour Microsoft Defender | `MpCmdRun -SignatureUpdate` ; Defender absent = simple avertissement |
| Office : installer et activer | Choix de l'édition, clé saisie masquée, « activer seulement ». Installation par l'ODT officiel, clé transmise à l'API de licence Windows par l'entrée standard (jamais en ligne de commande, jamais écrite) |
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

## Diagnostic (lecture seule)

| Action | Détail |
|---|---|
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
- Rappels : jamais de CHKDSK /F ou /R, ne pas initialiser ni formater, cloner un disque instable.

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
  éditions Office proposées, présence de l'ODT, emplacements.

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
