<#
.SYNOPSIS
    Sends a mix of valid and invalid requests to the To-Do API so the Grafana
    dashboard and the Prometheus alerts have something to show.

.DESCRIPTION
    Every round creates a todo (201), lists the todos (200) and reads the new one (200).
    Some rounds also send an empty title (400), ask for a missing id (404) or delete the
    oldest todo (204). Any 500s or slow responses come from the chaos settings in .env.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts/generate-traffic.ps1
.EXAMPLE
    ./scripts/generate-traffic.ps1 -DurationSeconds 300 -DelayMs 100
#>
[CmdletBinding()]
param(
    [string] $BaseUrl = 'http://localhost:8080',
    [ValidateRange(1, 86400)] [int] $DurationSeconds = 120,
    [ValidateRange(0, 60000)] [int] $DelayMs = 200
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.Net.Http
$client = [System.Net.Http.HttpClient]::new()
$client.BaseAddress = [Uri] $BaseUrl
$client.Timeout = [TimeSpan]::FromSeconds(10)

$statusCounts = @{}

function Send-TodoRequest {
    param(
        [Parameter(Mandatory)] [string] $Method,
        [Parameter(Mandatory)] [string] $Path,
        [string] $Json
    )

    $request = [System.Net.Http.HttpRequestMessage]::new([System.Net.Http.HttpMethod]::new($Method), $Path)
    if ($Json) {
        $request.Content = [System.Net.Http.StringContent]::new($Json, [System.Text.Encoding]::UTF8, 'application/json')
    }

    try {
        $response = $client.SendAsync($request).GetAwaiter().GetResult()
        $statusCode = [int] $response.StatusCode
        $body = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
    }
    catch {
        $statusCode = 0   # no response: connection refused or timed out
        $body = $null
    }

    $script:statusCounts[$statusCode] = 1 + [int] $script:statusCounts[$statusCode]
    [pscustomobject]@{ StatusCode = $statusCode; Body = $body }
}

if ((Send-TodoRequest -Method GET -Path '/health').StatusCode -ne 200) {
    $client.Dispose()
    throw "The API at $BaseUrl is not healthy. Start it with: docker compose up -d"
}
$statusCounts.Clear()   # the health check above is not part of the traffic

$createdIds = [System.Collections.Generic.Queue[int]]::new()
$lastId = $null
$round = 0
$deadline = [DateTime]::UtcNow.AddSeconds($DurationSeconds)
Write-Host "Sending traffic to $BaseUrl for $DurationSeconds s (Ctrl+C to stop)..."

try {
    while ([DateTime]::UtcNow -lt $deadline) {
        $round++

        $created = Send-TodoRequest -Method POST -Path '/api/todos' -Json (@{ title = "Task $round" } | ConvertTo-Json -Compress)
        if ($created.StatusCode -eq 201) {
            $lastId = [int] ($created.Body | ConvertFrom-Json).id
            $createdIds.Enqueue($lastId)
        }

        Send-TodoRequest -Method GET -Path '/api/todos' | Out-Null
        if ($null -ne $lastId) {
            Send-TodoRequest -Method GET -Path "/api/todos/$lastId" | Out-Null
        }

        if ($round % 4 -eq 0) {
            Send-TodoRequest -Method POST -Path '/api/todos' -Json '{"title":"   "}' | Out-Null   # 400
        }
        if ($round % 5 -eq 0) {
            Send-TodoRequest -Method GET -Path '/api/todos/999999' | Out-Null                    # 404
        }
        if ($round % 2 -eq 0 -and $createdIds.Count -gt 0) {
            Send-TodoRequest -Method DELETE -Path "/api/todos/$($createdIds.Dequeue())" | Out-Null
        }
        if ($round % 25 -eq 0) {
            Write-Host "  $round rounds sent"
        }

        Start-Sleep -Milliseconds $DelayMs
    }
}
finally {
    $client.Dispose()
    Write-Host "Finished after $round rounds. Responses by status code:"
    foreach ($entry in $statusCounts.GetEnumerator() | Sort-Object Name) {
        $label = if ($entry.Name -eq 0) { 'none' } else { $entry.Name }
        Write-Host ('  {0,-5} {1}' -f $label, $entry.Value)
    }
}
