$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
[xml]$props = Get-Content (Join-Path $root 'Directory.Build.props')
$v = $props.Project.PropertyGroup.Version
$name = "KeySense-$v-win-x64-layout2"
$payload = Join-Path $root "dist/$name"
if (Test-Path $payload) { throw "Use a clean build directory. $name already exists." }
$app = Join-Path $payload "Application/$v"
New-Item -ItemType Directory -Path "$payload/Updates" | Out-Null
dotnet build "$root/src/KeySense.Launcher" -c Release -m:1
if ($LASTEXITCODE -ne 0) { throw 'Launcher build failed' }
Copy-Item "$root/src/KeySense.Launcher/bin/Release/net48/KeySense.exe" $payload
dotnet publish "$root/src/KeySense.App/KeySense.App.csproj" -c Release -r win-x64 --self-contained true -m:1 -o $app
if ($LASTEXITCODE -ne 0) { throw 'Application publish failed' }
$symbols = Join-Path $root "dist/$name-symbols"
New-Item -ItemType Directory -Path $symbols -Force | Out-Null
Get-ChildItem -LiteralPath $app -Filter '*.pdb' -File | ForEach-Object {
    Move-Item -LiteralPath $_.FullName -Destination $symbols -Force
}
$files = Get-ChildItem -LiteralPath $app -File -Recurse | Sort-Object FullName | ForEach-Object {
    $relative = $_.FullName.Substring($app.Length + 1).Replace('\','/')
    (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash + '  ' + $relative
}
$files | Set-Content "$app/files.sha256" -Encoding ascii
@{current=$v;previous=$null} | ConvertTo-Json -Compress | Set-Content "$payload/Updates/current.json" -Encoding ascii -NoNewline
$verify = Start-Process -FilePath "$payload/KeySense.exe" -ArgumentList "--verify $v" -WindowStyle Hidden -Wait -PassThru
if ($verify.ExitCode -ne 0) { throw 'Application manifest failed validation' }
$zip = "$payload.zip"
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($payload,$zip)
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $name.zip" | Set-Content "$zip.sha256" -Encoding ascii -NoNewline
Write-Output $payload
