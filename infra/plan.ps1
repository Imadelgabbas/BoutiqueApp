function Test-BoutiquePlan($Plan) {
    # Limiter le plan au périmètre du labo, même en cas de changement de module.
    $expected = @(
        'azurerm_network_security_group.nodes','azurerm_resource_group.boutique',
        'azurerm_subnet.nodes','azurerm_subnet_network_security_group_association.nodes',
        'azurerm_virtual_network.k3s','azurerm_federated_identity_credential.production'
        foreach ($role in 'agent','server') {
            foreach ($kind in 'linux_virtual_machine','network_interface','public_ip') {
                'module.node["{0}"].azurerm_{1}.node' -f $role,$kind
            }
        }
        foreach ($id in 'probe','recette') { 'azurerm_federated_identity_credential.branch["{0}"]' -f $id }
        foreach ($id in 'probe','recette','production','agent','server') { 'azurerm_user_assigned_identity.actions["{0}"]' -f $id }
        foreach ($id in 'probe','recette','production','agent-ack','response') { 'azurerm_storage_container.relay["{0}"]' -f $id }
        foreach ($id in 'agent_read','agent_write','probe_read','probe_write','prod_read','prod_write','recette_ack','recette_read','recette_write','server_prod','vm_probe','vm_recette','vm_write') {
            'azurerm_role_assignment.relay["{0}"]' -f $id
        }
    )
    $changes = @($Plan.resource_changes | Where-Object mode -eq managed)
    if (!$changes.Count -or (Compare-Object $expected @($changes | ForEach-Object { $_.address }) -CaseSensitive)) { throw 'Périmètre Terraform inattendu.' }
    foreach ($item in $changes) {
        if (($item.change.actions -join ',') -notin 'create','no-op') { throw "Mutation refusée : $($item.address)" }
        $after = $item.change.after
        if ($item.type -eq 'azurerm_linux_virtual_machine' -and (
            $after.size -ne 'Standard_B2as_v2' -or $after.disable_password_authentication -ne $true -or
            $after.name -ne ('boutique-k3s-' + $item.address.Split('"')[1]))) { throw 'VM inattendue.' }
        if ($item.type -eq 'azurerm_storage_container' -and $after.container_access_type -ne 'private') { throw 'Stockage public refusé.' }
    }
    return ($changes | Where-Object address -eq 'module.node["server"].azurerm_linux_virtual_machine.node').change.actions[0] -eq 'create'
}
