param(
    [string] $MufloneConfigPath
)

$ErrorActionPreference = 'Stop'
$appHostFile = Join-Path $PSScriptRoot 'apphost.cs'

function Read-RequiredSecret([string] $Prompt) {
    $secureValue = Read-Host $Prompt -AsSecureString
    $value = [System.Net.NetworkCredential]::new('', $secureValue).Password
    if ([string]::IsNullOrWhiteSpace($value)) {
        throw "$Prompt is required."
    }
    return $value
}

function Read-Setting([string] $Prompt, [string] $Default) {
    $value = Read-Host "$Prompt [$Default]"
    if ([string]::IsNullOrWhiteSpace($value)) { return $Default }
    return $value
}

if ($MufloneConfigPath) {
    $config = Get-Content -LiteralPath $MufloneConfigPath -Raw | ConvertFrom-Json
    $muflone = if ($null -ne $config.Muflone) { $config.Muflone } else { $config }
    $sqlConnection = $muflone.SqlStore.ConnectionString
    $snapshotSize = $muflone.SqlStore.SnapshotSize
    $hubConnection = $muflone.EventHub.EventHubConnectionString
    $hubName = $muflone.EventHub.EventHubName
    $consumerGroup = $muflone.EventHub.EventHubConsumerGroup
    $blobConnection = $muflone.EventHub.BlobStorageConnectionString
    $blobContainer = $muflone.EventHub.BlobStorageContainerName
    $hasServiceBus = $null -ne $muflone.ServiceBus
    if ($hasServiceBus) {
        $serviceBusConnection = $muflone.ServiceBus.ConnectionString
    }
}
else {
    $sqlConnection = Read-RequiredSecret 'SQL runtime connection string'
    $snapshotSize = Read-Setting 'Snapshot size' '1000'
    $hubConnection = Read-RequiredSecret 'Event Hubs connection string'
    $hubName = Read-Setting 'Event Hub name' 'santacloudhub'
    $consumerGroup = Read-Setting 'Event Hub consumer group' 'eventstore'
    $blobConnection = Read-RequiredSecret 'Blob Storage connection string'
    $blobContainer = Read-Setting 'Blob Storage container' 'eventdispatcher'
    $serviceBusConnection = Read-RequiredSecret 'Azure Service Bus connection string'
    $hasServiceBus = $true
}

foreach ($entry in @(
    @{ Name = 'SQL connection string'; Value = $sqlConnection },
    @{ Name = 'Event Hubs connection string'; Value = $hubConnection },
    @{ Name = 'Event Hub name'; Value = $hubName },
    @{ Name = 'Event Hub consumer group'; Value = $consumerGroup },
    @{ Name = 'Blob Storage connection string'; Value = $blobConnection },
    @{ Name = 'Blob Storage container'; Value = $blobContainer }
)) {
    if ([string]::IsNullOrWhiteSpace([string] $entry.Value)) {
        throw "$($entry.Name) is required."
    }
}

$parsedSnapshotSize = 0
if (-not [int]::TryParse([string] $snapshotSize, [ref] $parsedSnapshotSize) -or $parsedSnapshotSize -le 0) {
    throw 'Snapshot size must be a positive integer.'
}

if ($hasServiceBus -and [string]::IsNullOrWhiteSpace([string] $serviceBusConnection)) {
    throw 'Azure Service Bus connection string is required when ServiceBus is specified.'
}

$settings = @{
    'ConnectionStrings:SqlServer' = [string] $sqlConnection
    'ConnectionStrings:ChildrenDomainEventHub' = [string] $hubConnection
    'ConnectionStrings:ChildrenDomainCheckpointBlob' = [string] $blobConnection
    'Parameters:mufloneSnapshotSize' = [string] $parsedSnapshotSize
    'Parameters:mufloneEventHubName' = [string] $hubName
    'Parameters:mufloneEventHubConsumerGroup' = [string] $consumerGroup
    'Parameters:mufloneBlobContainerName' = [string] $blobContainer
}

if ($hasServiceBus) {
    $settings['ConnectionStrings:ChildrenMufloneServiceBus'] = [string] $serviceBusConnection
    $settings['Muflone:ServiceBus:Enabled'] = 'true'
}

$settings | ConvertTo-Json -Compress | dotnet user-secrets set --file $appHostFile | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw 'Could not save AppHost user secrets.'
}

Write-Host 'Muflone settings saved in AppHost user secrets. User secrets are not encrypted.'
if ($hasServiceBus) {
    Write-Host 'Muflone Azure Service Bus transport enabled.'
}
else {
    Write-Host 'ServiceBus was not specified; existing transport settings were left unchanged.'
}
Write-Host 'Configure CES manually for the configured Event Hub. SantaClaus migrations credentials are separate.'
