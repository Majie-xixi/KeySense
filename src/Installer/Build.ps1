$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
[xml]$props = Get-Content (Join-Path $root 'Directory.Build.props')
$v = $props.Project.PropertyGroup.Version
$package = Join-Path $root '.local/inno.zip'
$compiler = Join-Path $root '.local/inno'
$hash = 'F780898E402FF80612CC8D9FCB8C6E02932BD1CB4C900FFDAA31F9341CFB49F4'
$payload = Join-Path $root "dist/KeySense-$v-win-x64-layout2"
if (!(Test-Path "$payload/KeySense.exe") -or !(Test-Path "$payload/Application/$v/files.sha256") -or (Test-Path "$payload/Data")) {
    throw 'Publish to a clean versioned dist folder first.'
}
$verify = Start-Process -FilePath "$payload/KeySense.exe" -ArgumentList "--verify $v" -WindowStyle Hidden -Wait -PassThru
if ($verify.ExitCode -ne 0) { throw 'Invalid application payload' }
if (!(Test-Path $package)) {
    New-Item -ItemType Directory -Path (Split-Path $package) -Force | Out-Null
    Invoke-WebRequest 'https://api.nuget.org/v3-flatcontainer/tools.innosetup/6.7.3/tools.innosetup.6.7.3.nupkg' -OutFile $package
}
if ((Get-FileHash $package -Algorithm SHA256).Hash -ne $hash) { throw 'Unexpected Inno Setup package' }
Expand-Archive -LiteralPath $package -DestinationPath $compiler -Force
& "$compiler/tools/ISCC.exe" /Q "/DReleaseVersion=$v" "$PSScriptRoot/KeySense.iss"
if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed' }
$name = "KeySense-$v-Setup-win-x64.exe"
$exe = Join-Path $root "dist/$name"
$sum = (Get-FileHash $exe -Algorithm SHA256).Hash.ToLowerInvariant()
"$sum  $name" | Set-Content "$exe.sha256" -Encoding ascii -NoNewline
Write-Output $exe
