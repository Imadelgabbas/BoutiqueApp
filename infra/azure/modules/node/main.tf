terraform {
  required_providers {
    azurerm = { source = "hashicorp/azurerm" }
  }
}

variable "role" { type = string }
variable "private_ip" { type = string }
variable "subnet_id" { type = string }
variable "ssh_public_key" { type = string }
variable "group" {
  type = object({ name = string, location = string, tags = map(string) })
}

locals {
  name = "boutique-k3s-${var.role}"
  zone = "3"
  tags = merge(var.group.tags, { role = var.role })
}

resource "azurerm_public_ip" "node" {
  name                = "pip-${local.name}"
  resource_group_name = var.group.name
  location            = var.group.location
  allocation_method   = "Static"
  sku                 = "Standard"
  zones               = [local.zone]
  tags                = local.tags
}

resource "azurerm_network_interface" "node" {
  name                = "nic-${local.name}"
  resource_group_name = var.group.name
  location            = var.group.location
  tags                = local.tags
  ip_configuration {
    name                          = "primary"
    subnet_id                     = var.subnet_id
    private_ip_address_allocation = "Static"
    private_ip_address            = var.private_ip
    public_ip_address_id          = azurerm_public_ip.node.id
  }
}

resource "azurerm_linux_virtual_machine" "node" {
  name                            = local.name
  resource_group_name             = var.group.name
  location                        = var.group.location
  zone                            = local.zone
  size                            = "Standard_B2as_v2"
  admin_username                  = "azureuser"
  disable_password_authentication = true
  network_interface_ids           = [azurerm_network_interface.node.id]
  tags                            = local.tags

  admin_ssh_key {
    username   = "azureuser"
    public_key = var.ssh_public_key
  }

  dynamic "identity" {
    for_each = var.role == "server" ? [1] : []
    content {
      type         = "UserAssigned"
      identity_ids = [var.relay_identity]
    }
  }

  os_disk {
    caching              = "ReadWrite"
    storage_account_type = "StandardSSD_LRS"
    disk_size_gb         = 64
  }

  source_image_reference {
    publisher = "Canonical"
    offer     = "ubuntu-24_04-lts"
    sku       = "server"
    version   = "latest"
  }
}

output "host" {
  value = {
    ansible_host = azurerm_public_ip.node.ip_address
    ansible_user = azurerm_linux_virtual_machine.node.admin_username
    private_ip   = azurerm_network_interface.node.private_ip_address
  }
}

variable "relay_identity" { type = string }
