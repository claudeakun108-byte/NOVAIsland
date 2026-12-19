<#
.SYNOPSIS
  A STAND-IN for the LRCLIB API used only by the smoke test. It is NOT LRCLIB and proves nothing about LRCLIB itself;
  it lets the real HTTP code path of the app be exercised without the internet.
  Behaviour: "Fixture Song Two": the first lookup waits 6 s and then answers 500 (loading, then error);
  later lookups answer with synced lyrics. "Fixture Song Three": waits 6 s, then 404 (searching, then not found). Every other song: 404. Every request is appended to -Log.
#>
param([int]$Port = 8765, [string]$Log = 'lyrics-mock.log')
$listener = [System.Net.HttpListener]::new()
$listener.Prefixes.Add("http://127.0.0.1:$Port/")
$listener.Start()
$attempts = 0
while ($listener.IsListening) {
    $context = $listener.GetContext()
    $request = $context.Request
    $response = $context.Response
    Add-Content $Log ("{0} {1}" -f $request.HttpMethod, $request.Url.PathAndQuery)
    $status = 404; $body = '{"statusCode":404,"name":"NotFoundError","message":"Failed to find specified track"}'
    $query = [System.Web.HttpUtility]::ParseQueryString($request.Url.Query)
    if ($request.Url.AbsolutePath -eq '/api/search') { $status = 200; $body = '[]' }
    elseif ($request.Url.AbsolutePath -eq '/api/get' -and $query['track_name'] -eq 'Fixture Song Two') {
        $attempts++
        if ($attempts -eq 1) { Start-Sleep -Seconds 6; $status = 500; $body = '{"message":"mock failure"}' }
        else {
            $lines = 0..40 | ForEach-Object { '[{0:00}:{1:00}.00]Baris lirik online {2}' -f [math]::Floor($_ * 2 / 60), (($_ * 2) % 60), $_ }
            $status = 200
            $body = @{ trackName = 'Fixture Song Two'; artistName = 'Fixture Artist'; duration = 200; instrumental = $false; plainLyrics = ''; syncedLyrics = ($lines -join "`n") } | ConvertTo-Json
        }
    }
    elseif ($request.Url.AbsolutePath -eq '/api/get' -and $query['track_name'] -eq 'Fixture Song Three') { Start-Sleep -Seconds 6 }
    $bytes = [System.Text.Encoding]::UTF8.GetBytes($body)
    $response.StatusCode = $status
    $response.ContentType = 'application/json'
    $response.OutputStream.Write($bytes, 0, $bytes.Length)
    $response.Close()
}
