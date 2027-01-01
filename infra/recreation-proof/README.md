# Recréation isolée : preuve de sécurité, non validée de bout en bout

Les scripts reproduisent le test isolé du commit master 27473c9 et réutilisent Terraform/Ansible. Aucun état, clé, identifiant ou donnée du laboratoire principal n'est copié. L'abonnement attendu doit être renseigné et vérifié explicitement. La variante isolée ne reproduit pas les identités du relais CI ni le backend de production ; ne jamais présenter le plan seul comme une recréation complète.

Commande de plan sans création de ressources (PowerShell 7.3, Git, Azure CLI, Terraform, Docker) :

```powershell
pwsh -File infra/recreation-proof/prepare-recreation-proof.ps1 -Repository "<dossier Git>" -Workspace "<nouveau dossier hors dépôt>/recreation-proof-20270101" -ExpectedSubscription "<identifiant de souscription vérifié>" -Region polandcentral -Zone auto -Cycles 2 -PlanOnly
```

Sans le flag PlanOnly, la commande vise deux cycles isolés création → installation → vérification → suppression. Trois essais réels, arrêtés par Azure Policy, capacité de placement puis provisionnement réseau, n'ont jamais alloué les VM. Tous les groupes temporaires ont été nettoyés, zéro ressource résiduelle. Le plan seul est reproductible ; le test intégral reste à démontrer. Ne relancer aucune allocation sans accord sur les crédits et disponibilité de la région. Ce test visait le commit de référence antérieur aux migrations de supervision supplémentaires ; la version actuelle doit aussi rejouer les nouvelles migrations avant toute affirmation de conformité complète.
