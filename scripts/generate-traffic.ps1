# Sends normal requests and a few bad ones to the API, so the dashboard and the logs have data to show.
# Run:  powershell -ExecutionPolicy Bypass -File scripts/generate-traffic.ps1 -DurationSeconds 300
param(
    [string] $BaseUrl = "http://localhost:8080",
    [int] $DurationSeconds = 120
)

function Send-Request($Method, $Path, $Body) {
    $request = @{ Method = $Method; Uri = "$BaseUrl$Path"; ContentType = "application/json"; UseBasicParsing = $true }
    if ($Body) { $request.Body = $Body | ConvertTo-Json }

    try {
        return Invoke-RestMethod @request
    }
    catch {
        return $null   # 4xx and 5xx answers land here; they are expected
    }
}

$end = (Get-Date).AddSeconds($DurationSeconds)
$round = 0
Write-Host "Sending traffic to $BaseUrl for $DurationSeconds seconds (Ctrl+C to stop)"

while ((Get-Date) -lt $end) {
    $round++

    # Normal use: create a todo, list all todos, read the new one, delete every second one
    $todo = Send-Request POST "/api/todos" @{ title = "Task $round" }
    Send-Request GET "/api/todos" | Out-Null
    if ($todo) {
        Send-Request GET "/api/todos/$($todo.id)" | Out-Null
        if ($round % 2 -eq 0) { Send-Request DELETE "/api/todos/$($todo.id)" | Out-Null }
    }

    # A few client mistakes, so the logs also contain warnings
    if ($round % 5 -eq 0) { Send-Request GET "/api/todos/999999" | Out-Null }       # 404
    if ($round % 7 -eq 0) { Send-Request POST "/api/todos" @{ title = "" } | Out-Null }  # 400

    if ($round % 20 -eq 0) { Write-Host "$round rounds sent" }
    Start-Sleep -Milliseconds 200
}

Write-Host "Done: $round rounds"
