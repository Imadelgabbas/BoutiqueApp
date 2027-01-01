resource "azurerm_network_security_group" "nodes" {
  name                = "nsg-boutique-k3s"
  resource_group_name = azurerm_resource_group.boutique.name
  location            = azurerm_resource_group.boutique.location
  tags                = azurerm_resource_group.boutique.tags

  security_rule {
    name                         = "admin-ssh-https"
    priority                     = 100
    direction                    = "Inbound"
    access                       = "Allow"
    protocol                     = "Tcp"
    source_address_prefix        = var.admin_cidr
    source_port_range            = "*"
    destination_address_prefixes = values(local.nodes)
    destination_port_ranges      = ["22", "443"]
  }

  security_rule {
    name                       = "agent-api-k3s"
    priority                   = 110
    direction                  = "Inbound"
    access                     = "Allow"
    protocol                   = "Tcp"
    source_address_prefix      = local.nodes.agent
    source_port_range          = "*"
    destination_address_prefix = local.nodes.server
    destination_port_range     = "6443"
  }

  # Flannel wireguard-native entre les deux noeuds et métriques kubelet.
  dynamic "security_rule" {
    for_each = {
      wireguard           = { priority = 120, protocol = "Udp", port = "51820" }
      kubelet             = { priority = 130, protocol = "Tcp", port = "10250" }
      "node-exporter-tls" = { priority = 135, protocol = "Tcp", port = "9100" }
    }
    content {
      name                         = security_rule.key
      description                  = security_rule.key == "node-exporter-tls" ? "TLS metrics between K3s nodes only" : null
      priority                     = security_rule.value.priority
      direction                    = "Inbound"
      access                       = "Allow"
      protocol                     = security_rule.value.protocol
      source_address_prefixes      = values(local.nodes)
      source_port_range            = "*"
      destination_address_prefixes = values(local.nodes)
      destination_port_range       = security_rule.value.port
    }
  }

  security_rule {
    name                       = "deny-other-inbound"
    priority                   = 4096
    direction                  = "Inbound"
    access                     = "Deny"
    protocol                   = "*"
    source_address_prefix      = "*"
    source_port_range          = "*"
    destination_address_prefix = "*"
    destination_port_range     = "*"
  }
}

resource "azurerm_subnet_network_security_group_association" "nodes" {
  subnet_id                 = azurerm_subnet.nodes.id
  network_security_group_id = azurerm_network_security_group.nodes.id
}
