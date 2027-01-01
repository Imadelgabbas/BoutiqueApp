# Terraform >= 1.7. Le fournisseur simulé ne contacte pas Azure.
mock_provider "azurerm" {
  mock_data "azurerm_storage_account" {
    defaults = {
      id = "/subscriptions/11111111-1111-4111-8111-111111111111/resourceGroups/rg-boutiqueapp-tfstate/providers/Microsoft.Storage/storageAccounts/stboutiquee4ef607e651c"
    }
  }
  mock_resource "azurerm_subnet" {
    defaults = {
      id = "/subscriptions/11111111-1111-4111-8111-111111111111/resourceGroups/rg-boutiqueapp-emsi/providers/Microsoft.Network/virtualNetworks/vnet/subnets/k3s"
    }
  }
  mock_resource "azurerm_network_security_group" {
    defaults = {
      id = "/subscriptions/11111111-1111-4111-8111-111111111111/resourceGroups/rg-boutiqueapp-emsi/providers/Microsoft.Network/networkSecurityGroups/nsg"
    }
  }
  mock_resource "azurerm_user_assigned_identity" {
    defaults = {
      id           = "/subscriptions/11111111-1111-4111-8111-111111111111/resourceGroups/rg-boutiqueapp-emsi/providers/Microsoft.ManagedIdentity/userAssignedIdentities/oidc"
      principal_id = "11111111-1111-4111-8111-111111111111"
    }
  }
  mock_resource "azurerm_public_ip" {
    defaults = {
      id = "/subscriptions/11111111-1111-4111-8111-111111111111/resourceGroups/rg-boutiqueapp-emsi/providers/Microsoft.Network/publicIPAddresses/pip"
    }
  }
  mock_resource "azurerm_network_interface" {
    defaults = {
      id = "/subscriptions/11111111-1111-4111-8111-111111111111/resourceGroups/rg-boutiqueapp-emsi/providers/Microsoft.Network/networkInterfaces/nic"
    }
  }
  mock_resource "azurerm_storage_container" {
    defaults = {
      id                  = "/subscriptions/11111111-1111-4111-8111-111111111111/resourceGroups/rg-boutiqueapp-emsi/providers/Microsoft.Storage/storageAccounts/stboutiquee4ef607e651c/blobServices/default/containers/test"
      resource_manager_id = "/subscriptions/11111111-1111-4111-8111-111111111111/resourceGroups/rg-boutiqueapp-emsi/providers/Microsoft.Storage/storageAccounts/stboutiquee4ef607e651c/blobServices/default/containers/test"
    }
  }
}
variables {
  admin_cidr = "192.0.2.42/32"
}
run "recreation" {
  command = apply
  assert {
    condition     = length(module.node) == 2 && output.k3s_nodes.server != output.k3s_nodes.agent
    error_message = "Les deux nœuds K3s sont obligatoires."
  }
  assert {
    condition     = length(azurerm_role_assignment.relay) == 13 && alltrue([for c in azurerm_storage_container.relay : c.container_access_type == "private"]) && endswith(azurerm_federated_identity_credential.branch["recette"].subject, ":ref:refs/heads/master") && endswith(azurerm_federated_identity_credential.production.subject, ":environment:production")
    error_message = "Vérifier les droits de livraison et les conteneurs privés."
  }
}
run "refuser_acces_public" {
  command = plan
  variables {
    admin_cidr = "0.0.0.0/0"
  }
  expect_failures = [var.admin_cidr]
}
