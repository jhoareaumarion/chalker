# Garmin : reprendre les mêmes mesures que Polar, laisser ses scores de côté

Evidence behind [ADR 0062](../explanation/adr/0062-garmin-through-open-wearables.md) (#946, epic #952): what Open Wearables 0.11.0 keeps of Garmin's indicators, how valid each measure is, and what it can do for a session, for preparing the next one and for trends. A literature review of 2026-12-22, in French, on the scale of [Polar indicators](polar-indicators.md).

Garmin peut alimenter Chalker avec les mêmes valeurs utiles que Polar : horaires et durée de séance, fréquence cardiaque (FC), temps par zone, variabilité cardiaque nocturne (HRV), FC de nuit et durée de sommeil. Ses scores propres (Body Battery, Training Readiness, Training Status, Training Effect, temps de récupération) n'ont **aucune validation indépendante trouvée** contre la performance ou la récupération. Aucune étude trouvée ne valide un indicateur Garmin en CrossFit.

## Ce qui arrive par Open Wearables

Lu dans le code de la version 0.11.0, sans essai réel.

| Donnée | Garmin | Différence avec Polar |
|---|---|---|
| Sport, horaires, FC moyenne et max, distance | Modèle commun | Aucune |
| Temps par zone de FC | **Conservé** (`hr_zones`) | Polar : lecture directe seulement |
| Courbe de FC de la séance | Option désactivée, qui enregistre aussi le GPS | Polar : disponible |
| Intervalles RR | Non lus | Polar : avec ceinture. La source de la FC reste donc inconnue |
| Nuit : horaires, durée, RMSSD moyen | Modèle commun | Fenêtre de calcul différente |
| FC pendant la nuit | Série du résumé quotidien | À vérifier avec une montre |
| Stress, Body Battery, score de sommeil, VO2max | Conservés | Propres à Garmin |
| Training Readiness, Training Status, charge, HRV Status, temps de récupération | Non trouvés dans le code | — |

## Indicateurs de séance

Même échelle de preuve que le rapport Polar. « Résumé » : seul le résumé de l'étude, ou une communication de congrès, a été lu.

| Indicateur | Ce que disent les études | Preuve | Verdict Chalker |
|---|---|---|---|
| FC au poignet | Vivosmart 5, musculation : bonne en moyenne de séance (MAPE 2,4 %), mauvaise juste après une série (−11,8 bpm) ([2026](https://doi.org/10.3390/bioengineering13101099)). Instinct 2, soulevé de terre : MAPE 8,5 à 15,9 % ([2025](https://doi.org/10.3390/jfmk11040471)). Forerunner 55, burpees : +33 bpm, MAPE 25,5 % ([2026](https://doi.org/10.3390/s26010176)) | Modéré ; absent en CrossFit | Moyenne affichée avec sa source, FC max masquée au poignet |
| Ceinture | HRM-Pro contre ECG : FC moyenne fiable (ICC 0,96), mais 84,8 % des battements détectés ([étude](https://pmc.ncbi.nlm.nih.gov/articles/PMC11397956/)). Rien trouvé en musculation | Modéré (FC), faible (RR) | Source à préférer |
| Temps par zone | Venu 2S : temps intense sous-estimé de 15,9 % ([étude](https://doi.org/10.1111/sms.14756)) | Faible | « Dose cardio » en complément, surtout avec ceinture |
| Charge, ratio, Training Status | Fondés sur l'EPOC. Le [livre blanc de Firstbeat](https://www.wanarun.net/blog/wp-content/uploads/2013/07/EPOC_white_paper.pdf) admet un EPOC faible en force malgré l'épuisement. Le ratio est du type aigu:chronique, déjà réfuté pour prédire les blessures | Fabricant seul | Garder note × durée |
| Training Effect, temps de récupération | Aucune validation indépendante trouvée | Fabricant seul | Ignorer |
| VO2max | Forerunner 245 : MAPE 7,2 à 7,9 % ([étude](https://doi.org/10.1007/s00421-025-05923-x)). Exige une course GPS en extérieur ou un capteur de puissance à vélo | Modéré (coureurs) | Hors périmètre |
| Calories | Vivosmart 5, musculation : 300 kcal affichées pour 140 mesurées ([2026](https://doi.org/10.3390/bioengineering13101099)) | Élevé (qu'elles sont fausses) | Ne pas afficher |
| Comptage des répétitions | Erreur de 3 à 67,5 % selon l'exercice, aucun appareil valide (n = 20, [résumé](https://digitalcommons.wku.edu/ijesab/vol14/iss3/143)) | Faible | Ne pas importer |
| Minutes intensives | Erreurs en sens opposés selon le modèle, chez des personnes âgées ([1](https://doi.org/10.3389/fspor.2021.766317), [2](https://doi.org/10.2196/105610)) | Faible | Ignorer |

Aucune validation à l'effort n'a été trouvée pour le capteur Garmin de dernière génération. « Une montre récente règle le problème » n'est donc pas démontré.

## Indicateurs de récupération

| Indicateur | Ce que disent les études | Preuve | Verdict Chalker |
|---|---|---|---|
| HRV nocturne | Fenix 6 : MAPE 10,5 %, contre 16,3 % pour la Polar Grit X Pro. L'avantage disparaît une fois les valeurs ramenées à chaque personne ([Dial 2025](https://pmc.ncbi.nlm.nih.gov/articles/PMC12367097)) | Modéré (mesure), faible (usage) | **Prioritaire**, contre la ligne de base |
| FC nocturne | Venu 3/4 : erreur moyenne de 2,7 bpm, 29 patients hospitalisés ([prépublication, résumé](https://doi.org/10.21203/rs.3.rs-10301855/v1)) | Modéré | **Prioritaire** |
| FC de repos Garmin | Plus basse moyenne de 30 min sur 24 h : ce n'est pas une FC de nuit | Absent pour cette définition | Ne pas la mélanger à la FC nocturne |
| Durée de sommeil | Surestimée de 28 à 47 min dans cinq études chez l'adulte. Forerunner 245 : +43,8 min, contre −0,8 pour la Polar Vantage V ([Miller 2022](https://pmc.ncbi.nlm.nih.gov/articles/PMC9412437)) | Modéré à élevé | **Prioritaire**, contre les habitudes de la personne |
| Stades de sommeil | Accord faible, κ 0,20 à 0,25 ; 0,41 sur des modèles récents ([résumé](https://doi.org/10.21203/rs.3.rs-8419739/v1)) | Élevé (qu'ils sont médiocres) | Aucun conseil |
| Score de sommeil | Suit un questionnaire seulement pour les nuits moyennes ([résumé](https://doi.org/10.3389/fpsyt.2026.1767216)) | Faible | Préférer la durée |
| Stress, Body Battery | Lien presque nul avec le stress et la fatigue ressentis, 781 étudiants ([Siepe 2025](https://doi.org/10.1037/abn0001013)) | Faible à modéré | Ne pas afficher |
| Training Readiness, HRV Status | Formules non publiées, libellés jamais validés | Fabricant seul | Chalker calcule ses propres repères |
| Respiration, température cutanée | Respiration : 47 % des mesures à ±3/min près. Température : aucune étude trouvée | Faible, absent | Ignorer |
| SpO2 | Fenix 6 : concordance de 0,10 ([étude](https://pmc.ncbi.nlm.nih.gov/articles/PMC11723475/)) | Modéré à élevé (qu'elle est mauvaise) | Ignorer |

## Conséquences pour Chalker

1. **Les écrans de l'ADR 0061 suffisent.** Les séances Garmin y apparaissent sans courbe de FC, sauf si l'option est activée.
2. **Une ligne de base par marque.** Garmin calcule la HRV sur toute la nuit, Polar sur les quatre premières heures de sommeil. Mélanger les deux fausserait la tendance.
3. **Revoir le seuil fixe de 6 heures.** L'ADR 0061 signale une nuit courte sous 85 % de la médiane *ou* sous 6 heures. Comme Garmin surestime la durée, le seuil fixe laisserait passer de vraies nuits courtes. Le seuil relatif reste valable. Il ne faut pas soustraire un biais fixe : l'erreur individuelle peut dépasser 80 minutes.
4. **Vérifier la numérotation des zones.** Open Wearables les compte à partir de 0. Une erreur du même type a déjà touché Polar (#935).

L'ADR 0062 tranche ces points.

## Limites

- Recherche par mots-clés (web et Europe PMC), non systématique : « aucune étude trouvée » ne veut pas dire qu'il n'en existe pas.
- Les modèles validés de nuit sont surtout anciens. Aucune étude publiée trouvée pour les Fenix 7/8 et les Forerunner 265, 955 et 965.
- Une bonne part des études en musculation vient d'un même groupe de recherche.
