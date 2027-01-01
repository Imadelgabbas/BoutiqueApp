# Paiement à la livraison

## Utilisation

1. Le client passe commande : mode « SurPlace » automatique, paiement « NonPaye ».
2. L’administrateur approuve la commande (réservation du stock), affecte le livreur et peut la mettre en préparation.
3. Le livreur affecté démarre la livraison, puis confirme la réception par le client.
4. Une fois la livraison confirmée, le livreur clique sur « J’ai encaissé … DH ». La livraison seule ne change jamais le paiement.
5. Dans **Encaissements et fonds**, l’administrateur voit le collecteur et le montant. Il confirme « J’ai reçu les … DH » seulement après réception des fonds. S’il encaisse directement, il peut également enregistrer cet encaissement depuis cette page.
6. Après un échec de livraison, le stock reste réservé. Une nouvelle tentative est possible avec le même livreur. L’administrateur peut aussi confirmer le retour physique de tous les articles dans les détails de la commande : celle-ci est alors annulée et le stock restitué. Une annulation après réservation ne remet pas automatiquement le stock à disposition.

Les confirmations financières enregistrent l’auteur, la date UTC et un montant figé. Les répétitions sont refusées. Les frais de livraison ne peuvent plus changer après le départ ou l’encaissement.

## Données existantes

- Pas de migration ni de modification directe de la base lors de l’installation du code.
- Les documents de commandes reçoivent progressivement les nouveaux champs au cours des actions.
- Les anciens paiements restent accessibles en lecture. Une commande déjà payée n’est pas encaissée de nouveau automatiquement.
- Les anciens paiements sans détail de collecte sont indiqués « à rapprocher » et exclus des nouveaux totaux de fonds. Leur rapprochement est une opération distincte; il n’a pas été automatisé.
- Le suivi financier courant lit les commandes, source de vérité de l’encaissement et de la remise. Aucun second enregistrement dans l’ancienne collection Paiements n’est nécessaire pour une nouvelle commande.
- Les retours concernent une commande complète et des articles remis en vente. Retours partiels et remboursements ne sont pas inclus.

## Vérification

Exécuter depuis la racine du dépôt :

```powershell
dotnet run --project Tests/CashDelivery.Tests.csproj -c Release
```

Le programme de régression utilise des services en mémoire : permissions, suspension, séparation livraison/encaissement, confirmations concurrentes, remise des fonds, retour partiel interrompu/repris, anciens paiements et désactivation des routes carte. Il ne contacte pas la base de production.

La compilation vérifie aussi les vues Razor. Une recette dans le navigateur avec une base MongoDB de test reste nécessaire pour vérifier le rendu et les parcours HTTP complets, ainsi que les écritures concurrentes réelles du moteur MongoDB.

Cette livraison concerne le parcours de paiement à la livraison. Elle inclut également la revalidation des comptes actifs, l’encodage des noms dans la page admin et les mises à jour conditionnelles de stock. Elle ne constitue pas la résolution de toutes les observations de l’audit initial (notamment rotation Cloudinary, limitation OTP, reprise après panne brutale pendant l’approbation multi-produit, tests de charge et audit des dépendances).
