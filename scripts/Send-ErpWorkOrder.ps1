[CmdletBinding()]
param(
    [uri]$BaseUrl = 'http://localhost:5164/',
    [string]$ExternalOrderNumber = 'SAT-1001',
    [string]$LineCode = 'PRES-01',
    [string]$ProductCode = 'P-01',
    [string]$ShiftCode = 'VARDIYA-01',
    [int]$TargetQuantity = 500
)

$ErrorActionPreference = 'Stop'
if (!$BaseUrl.IsAbsoluteUri -or ($BaseUrl.Scheme -ne 'https' -and !($BaseUrl.IsLoopback -and $BaseUrl.Scheme -eq 'http'))) {
    throw 'Yerel HTTP veya HTTPS adresi kullan.'
}
$key = $env:Erp__InboundKey
if ([string]::IsNullOrWhiteSpace($key)) {
    $key = Read-Host 'ERP API anahtarını gir' -MaskInput
}
$endpoint = [uri]::new($BaseUrl, '/api/erp/work-orders')
$payload = @{
    externalOrderNumber = $ExternalOrderNumber
    lineCode = $LineCode
    productCode = $ProductCode
    shiftCode = $ShiftCode
    targetQuantity = $TargetQuantity
} | ConvertTo-Json -Compress

Invoke-RestMethod -Uri $endpoint -Method Post -ContentType 'application/json' -Body $payload -Headers @{'X-Erp-Key' = $key} -TimeoutSec 15 -MaximumRedirection 0
