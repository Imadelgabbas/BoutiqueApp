data "azurerm_client_config" "current" {}
data "azurerm_storage_account" "relay" {
  name                = "stboutiquee4ef607e651c"
  resource_group_name = "rg-boutiqueapp-tfstate"
}
locals {
  subjects = { probe = "devops/ci-cd", recette = "master" }
  access = {
    prod_write    = ["production", "production", "Contributor"]
    prod_read     = ["production", "response", "Reader"]
    server_prod   = ["server", "production", "Reader"]
    agent_read    = ["agent", "recette", "Reader"]
    agent_write   = ["agent", "agent-ack", "Contributor"]
    recette_ack   = ["recette", "agent-ack", "Reader"]
    probe_write   = ["probe", "probe", "Contributor"]
    probe_read    = ["probe", "response", "Reader"]
    recette_write = ["recette", "recette", "Contributor"]
    recette_read  = ["recette", "response", "Reader"]
    vm_probe      = ["server", "probe", "Reader"]
    vm_recette    = ["server", "recette", "Reader"]
    vm_write      = ["server", "response", "Contributor"]
  }
}
resource "azurerm_storage_container" "relay" {
  for_each              = toset(["probe", "recette", "response", "agent-ack", "production"])
  name                  = "boutique-${each.key}"
  storage_account_id    = data.azurerm_storage_account.relay.id
  container_access_type = "private"
}
resource "azurerm_user_assigned_identity" "actions" {
  for_each            = toset(["probe", "recette", "server", "agent", "production"])
  name                = "boutique-actions-${each.key}"
  location            = azurerm_resource_group.boutique.location
  resource_group_name = azurerm_resource_group.boutique.name
}
resource "azurerm_federated_identity_credential" "branch" {
  for_each  = local.subjects
  name      = "github-${each.key}"
  parent_id = azurerm_user_assigned_identity.actions[each.key].id
  issuer    = "https://token.actions.githubusercontent.com"
  audience  = ["api://AzureADTokenExchange"]
  subject   = "repo:Imadelgabbas/BoutiqueApp:ref:refs/heads/${each.value}"
}
resource "azurerm_role_assignment" "relay" {
  for_each                         = local.access
  scope                            = azurerm_storage_container.relay[each.value[1]].resource_manager_id
  role_definition_name             = "Storage Blob Data ${each.value[2]}"
  principal_id                     = azurerm_user_assigned_identity.actions[each.value[0]].principal_id
  skip_service_principal_aad_check = true
  principal_type                   = "ServicePrincipal"
}
output "relay" {
  value = { tenant = data.azurerm_client_config.current.tenant_id, clients = { for k, v in azurerm_user_assigned_identity.actions : k => v.client_id } }
}

resource "azurerm_federated_identity_credential" "production" {
  name      = "github-production"
  parent_id = azurerm_user_assigned_identity.actions["production"].id
  issuer    = "https://token.actions.githubusercontent.com"
  audience  = ["api://AzureADTokenExchange"]
  subject   = "repo:Imadelgabbas/BoutiqueApp:environment:production"
}