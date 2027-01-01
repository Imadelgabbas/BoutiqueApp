terraform {
  required_version = ">= 1.6, < 2.0"
  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "~> 4.0"
    }
  }
}

provider "azurerm" {
  features {}
  storage_use_azuread             = true
  resource_provider_registrations = "none"
}

variable "admin_cidr" {
  description = "Adresse IPv4 publique de l'administrateur avec masque /32."
  type        = string
  validation {
    condition     = can(cidrnetmask(var.admin_cidr)) && endswith(var.admin_cidr, "/32")
    error_message = "Indiquer une seule adresse IPv4 avec /32."
  }
}

variable "ssh_public_key" {
  type        = string
  description = "Clé SSH publique OpenSSH de l'administrateur."
  validation {
    condition     = can(regex("^(ssh-rsa|ssh-ed25519) [A-Za-z0-9+/]+=*( [^\\r\\n]*)?$", trimspace(var.ssh_public_key)))
    error_message = "Fournir une clé publique OpenSSH RSA ou Ed25519."
  }
}

locals {
  nodes = {
    server = "10.30.1.10"
    agent  = "10.30.1.11"
  }
}

resource "azurerm_resource_group" "boutique" {
  name     = "rg-boutiqueapp-emsi"
  location = "francecentral"
  tags     = { project = "BoutiqueApp", usage = "emsi" }
}

resource "azurerm_virtual_network" "k3s" {
  name                = "vnet-boutique"
  resource_group_name = azurerm_resource_group.boutique.name
  location            = azurerm_resource_group.boutique.location
  address_space       = ["10.30.0.0/16"]
  tags                = azurerm_resource_group.boutique.tags
}

resource "azurerm_subnet" "nodes" {
  name                            = "snet-k3s"
  resource_group_name             = azurerm_resource_group.boutique.name
  virtual_network_name            = azurerm_virtual_network.k3s.name
  address_prefixes                = ["10.30.1.0/24"]
  default_outbound_access_enabled = false
}

module "node" {
  for_each       = local.nodes
  source         = "./modules/node"
  role           = each.key
  relay_identity = azurerm_user_assigned_identity.actions["server"].id
  private_ip     = each.value
  subnet_id      = azurerm_subnet.nodes.id
  group          = azurerm_resource_group.boutique
  ssh_public_key = trimspace(var.ssh_public_key)
  depends_on     = [azurerm_subnet_network_security_group_association.nodes]
}

output "k3s_nodes" {
  description = "Adresses pour l'inventaire Ansible. K3s utilisera les adresses privées."
  value       = { for role, node in module.node : role => node.host }
}

