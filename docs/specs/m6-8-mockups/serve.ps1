# M6.8 mockup preview server (localhost only). Usage: powershell -File docs/specs/m6-8-mockups/serve.ps1
param([int]$Port = 8768)
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$types = @{ '.html' = 'text/html; charset=utf-8'; '.js' = 'text/javascript; charset=utf-8'; '.png' = 'image/png'; '.ttf' = 'font/ttf' }
$listener = New-Object System.Net.HttpListener
$listener.Prefixes.Add("http://localhost:$Port/")
$listener.Start()
Write-Host "http://localhost:$Port/docs/specs/m6-8-mockups/index.html"
while ($listener.IsListening) {
    $context = $listener.GetContext()
    $relative = [Uri]::UnescapeDataString($context.Request.Url.AbsolutePath.TrimStart('/'))
    $path = [IO.Path]::GetFullPath((Join-Path $root $relative))
    $type = $types[[IO.Path]::GetExtension($path).ToLowerInvariant()]
    # Serve only the mockups and the art they use.
    $allowed = $path.StartsWith((Join-Path $root 'docs\specs\m6-8-mockups\')) -or $path.StartsWith((Join-Path $root 'Assets\Art\'))
    if ($allowed -and $type -and (Test-Path -LiteralPath $path -PathType Leaf)) {
        $bytes = [IO.File]::ReadAllBytes($path)
        $context.Response.ContentType = $type
        $context.Response.OutputStream.Write($bytes, 0, $bytes.Length)
    } else {
        $context.Response.StatusCode = 404
    }
    $context.Response.Close()
}
