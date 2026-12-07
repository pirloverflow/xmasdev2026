param(
    [string] $FoundryConfigPath
)

$ErrorActionPreference = 'Stop'
$appHostFile = Join-Path $PSScriptRoot 'apphost.cs'

if ($FoundryConfigPath) {
    try {
        $config = Get-Content -LiteralPath $FoundryConfigPath -Raw | ConvertFrom-Json -ErrorAction Stop
    }
    catch {
        throw 'Could not read the Foundry configuration JSON.'
    }
    $endpoint = $config.Endpoint
    $deployment = $config.Deployment
    $apiKey = $config.ApiKey
}
else {
    $endpoint = Read-Host 'Azure OpenAI resource endpoint'
    $deployment = Read-Host 'Model deployment name'
    $secureApiKey = Read-Host 'API key' -AsSecureString
    $apiKey = [System.Net.NetworkCredential]::new('', $secureApiKey).Password
}

foreach ($entry in @(
    @{ Name = 'Endpoint'; Value = $endpoint },
    @{ Name = 'Deployment'; Value = $deployment },
    @{ Name = 'API key'; Value = $apiKey }
)) {
    if ($entry.Value -isnot [string] -or [string]::IsNullOrWhiteSpace($entry.Value)) {
        throw "$($entry.Name) must be a non-empty string."
    }
}

$endpoint = $endpoint.Trim()
$deployment = $deployment.Trim()
$endpointUri = $null
if (-not [Uri]::TryCreate($endpoint, [UriKind]::Absolute, [ref] $endpointUri) -or
    $endpointUri.Scheme -ne 'https' -or
    $endpointUri.AbsolutePath -ne '/' -or
    $endpointUri.Query -or $endpointUri.Fragment -or $endpointUri.UserInfo) {
    throw 'Endpoint must be an HTTPS resource endpoint without a path, query, fragment or credentials.'
}

$settings = @{
    'Children:Analysis:Endpoint' = $endpoint
    'Children:Analysis:Deployment' = $deployment
    'Children:Analysis:ApiKey' = $apiKey
}

$settings | ConvertTo-Json -Compress | dotnet user-secrets set --file $appHostFile | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw 'Could not save AppHost user secrets.'
}

Write-Host 'Foundry settings saved in AppHost user secrets. User secrets are not encrypted.'
