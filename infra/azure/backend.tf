terraform {
  backend "azurerm" {
    use_azuread_auth = true
    use_cli          = true
    container_name   = "tfstate"
    key              = "boutiqueapp/k3s.tfstate"
  }
}
