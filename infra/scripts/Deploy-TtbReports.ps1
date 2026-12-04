# Re-runs the CI reports Bicep deploy with the TTB_* values read from what is already deployed, so you don't rebuild them by hand.
# Run it in your own terminal after `az login`. Add -WhatIf to run what-if instead of create.
param([switch]$WhatIf)

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot '..\..')

$userIps = az webapp config access-restriction show -g rg-ttb-nonprod-eastus -n as-ttb-reports-nonprod-eastus -o json |
    ConvertFrom-Json |
    ForEach-Object { $_.ipSecurityRestrictions } |
    Where-Object { $_.name -like 'allowed-*' } |
    ForEach-Object { $_.ipAddress -replace '/32$', '' }
$currentIp = Invoke-RestMethod https://api.ipify.org
$env:TTB_ALLOWED_IPS = (@($userIps) + $currentIp | Select-Object -Unique) -join ','

$env:TTB_ADMIN_OBJECT_ID = az ad signed-in-user show --query id -o tsv

$mode = if ($WhatIf) { 'what-if' } else { 'create' }
az deployment sub $mode --name reports --location eastus --parameters (Join-Path $repoRoot 'infra\reports.bicepparam')
