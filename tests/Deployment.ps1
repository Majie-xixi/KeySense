# Isolated Windows integration test. The child is a fake program with no access to the training store.
param([string]$Launcher = "$PSScriptRoot/../src/KeySense.Launcher/bin/Release/net48/KeySense.exe",
      [switch]$KeepFixture)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath("$PSScriptRoot/../.local/KeySense 演练 " + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path "$root/Data" | Out-Null
Copy-Item -LiteralPath $Launcher -Destination "$root/KeySense.exe"
Set-Content "$root/Data/test.txt" 'keep'
Set-Content "$root/KeySense.install.ini" '[Install]'

function New-TestVersion([string]$Version,[string]$At) {
    $dir = "$At/Application/$Version"
    New-Item -ItemType Directory -Path $dir | Out-Null
    @"
using System;
using System.IO;
using System.Threading;
using System.Reflection;
[assembly:AssemblyProduct("KeySense.App")]
[assembly:AssemblyFileVersion("$Version.0")]
class TestApp {
    static int Main(string[] args) {
        if (Array.IndexOf(args,"--prepare-data") >= 0) return File.Exists("fail-prepare") ? 4 : 0;
        string token = Environment.GetEnvironmentVariable("KEYSENSE_UPDATE_TOKEN");
        if (token != null) {
            if (File.Exists("fail-trial")) return 1;
            using (var hold = File.Exists("deny-commit")
                ? File.Open("Updates/current.json",FileMode.Open,FileAccess.Read,FileShare.Read)
                : null)
            using (var gate = File.Open("trial-lock",FileMode.Create,FileAccess.ReadWrite,FileShare.None)) {
            string name = @"Local\KeySense-Update-" + token;
            using(var ready = EventWaitHandle.OpenExisting(name+"-ready"))
            using(var commit = EventWaitHandle.OpenExisting(name+"-commit")) {
                ready.Set();
                if (!commit.WaitOne(10000)) return 2;
            }
            }
        } else if (File.Exists("deny-commit")) {
            try { using (File.Open("trial-lock",FileMode.Open,FileAccess.Read,FileShare.None)) {} }
            catch(IOException) { File.WriteAllText("collision","locked"); return 3; }
        }
        File.WriteAllText("started-$Version","ok");
        return 0;
    }
}
"@ | Set-Content "$root/Stub.cs" -Encoding ascii
    $output = [IO.Path]::GetFullPath("$dir/KeySense.App.exe")
    & "$env:SystemRoot/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /target:winexe "/out:$output" "$root\Stub.cs"
    if ($LASTEXITCODE) { throw 'Fixture compilation failed' }
    Set-Content "$dir/KeySense.App.dll" $Version -Encoding ascii
    Set-Content "$dir/Runtime.dll" 'shared' -Encoding ascii
    Get-ChildItem -LiteralPath $dir -File | ForEach-Object {
        (Get-FileHash -LiteralPath $_.FullName).Hash + '  ' + $_.Name
    } | Set-Content "$root/fixture.sha256" -Encoding ascii
    Copy-Item "$root/fixture.sha256" "$dir/files.sha256"
}

function Invoke-TestLauncher([string]$Command,[int]$Expected=0) {
    $proc = Start-Process -FilePath "$root/KeySense.exe" -ArgumentList $Command -WindowStyle Hidden -PassThru -Wait
    if ($proc.ExitCode -ne $Expected) { throw "$Command returned $($proc.ExitCode), expected $Expected" }
}

function Test-ActiveVersion([string]$Current,[string]$Previous) {
    $state = Get-Content "$root/Updates/current.json" -Raw | ConvertFrom-Json
    if ($state.current -ne $Current -or [string]$state.previous -ne $Previous) { throw "Wrong pointer: $state" }
    if ((Get-Content "$root/Data/test.txt") -ne 'keep') { throw 'Data changed' }
}

function Invoke-TestUpdate([string]$Version,[int]$Expected=0) {
    $id = [guid]::NewGuid().ToString('N')
    $stage = "$root/Updates/staging-$id/extracted"
    New-TestVersion $Version $stage
    Invoke-TestLauncher "--apply 2147483647 $Version $id" $Expected
}

New-TestVersion '0.11.0' $root
Copy-Item "$root/Application/0.11.0/KeySense.App.exe" $root
Copy-Item "$root/Application/0.11.0/Runtime.dll" $root
Set-Content "$root/unknown.dll" 'keep'
Set-Content "$root/my.bak" 'keep'
New-TestVersion '0.12.0' $root
function New-FrameworkFixture([string]$At, [string]$Build) {
    @"
using System.Reflection;
[assembly:AssemblyCompany("Example")]
[assembly:AssemblyProduct("Example Runtime")]
[assembly:AssemblyFileVersion("$Build")]
class Framework {}
"@ | Set-Content "$root/Dependency.cs" -Encoding ascii
    $dll = [IO.Path]::GetFullPath("$At/Framework.dll")
    & "$env:SystemRoot/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /target:library "/out:$dll" "$root\Dependency.cs"
    if ($LASTEXITCODE) { throw 'Dependency fixture compilation failed' }
}
New-FrameworkFixture $root '10.0.1.0'
$originalHash = (Get-FileHash "$root/Framework.dll").Hash
@'
{"targets":{".NETCoreApp,Version=v10.0/win-x64":{"KeySense.App/0.11.0":{},"runtimepack.Example/10.0.1":{"runtime":{"Framework.dll":{"fileVersion":"10.0.1.0"},"User.dll":{"fileVersion":"10.0.1.0"}}}}}}
'@ | Set-Content "$root/KeySense.App.deps.json" -Encoding ascii
Set-Content "$root/User.dll" 'unknown file'
Set-Content "$root/fail-prepare" 'test'
Invoke-TestLauncher '--install 0.12.0' 4
if ((Test-Path "$root/Updates/current.json") -or !(Test-Path "$root/KeySense.App.exe")) { throw 'Premature migration' }
$partial = "$root/Updates/staging-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Path $partial,"$root/Updates/staging-personal" | Out-Null
Set-Content "$partial/package.zip" 'partial'
New-TestVersion '0.12.3' "$partial/extracted"
Set-Content "$root/Updates/pending-notes" 'keep'
Set-Content "$root/Updates/staging-personal/sample.txt" 'keep'
Invoke-TestLauncher '--uninstall'
if ((Test-Path $partial) -or (Test-Path "$root/Application/0.12.0") -or
    (Test-Path "$root/Updates/pending-0.12.0") -or !(Test-Path "$root/Updates/pending-notes") -or
    !(Test-Path "$root/Updates/staging-personal/sample.txt")) { throw 'Incorrect pre-activation uninstall' }
New-TestVersion '0.12.0' $root
$candidate = "$root/Application/0.12.0"
New-FrameworkFixture $candidate '10.0.2.0'
Set-Content "$candidate/User.dll" 'new stub'
foreach ($file in 'Framework.dll','User.dll') {
    ((Get-FileHash "$candidate/$file").Hash + '  ' + $file) | Add-Content "$candidate/files.sha256" -Encoding ascii
}
Remove-Item -LiteralPath "$root/fail-prepare"
Invoke-TestLauncher '--install 0.12.0'
Test-ActiveVersion '0.12.0' ''
if ((Test-Path "$root/KeySense.App.exe") -or (Test-Path "$root/Runtime.dll")) { throw 'Legacy files remain' }
if (!(Test-Path "$root/unknown.dll") -or !(Test-Path "$root/my.bak")) { throw 'Unknown files removed' }
if ((Test-Path "$root/Framework.dll") -or (Get-FileHash "$root/Updates/Legacy/0.11.0/Framework.dll").Hash -ne $originalHash) { throw 'Cross-patch dependency backup failed' }
if ((Get-Content "$root/User.dll") -ne 'unknown file') { throw 'Unverified dependency removed' }
Invoke-TestLauncher '--can-install 0.11.0' 5
New-TestVersion '0.12.1' $root
Set-Content "$root/fail-prepare" 'test'
Invoke-TestLauncher '--install 0.12.1' 4
Remove-Item -LiteralPath "$root/fail-prepare"
Invoke-TestLauncher '--smoke'
Test-ActiveVersion '0.12.0' ''
if (Test-Path "$root/Application/0.12.1") { throw 'Failed Setup left an orphan' }
Set-Content "$root/Updates/current.json" 'damaged'
Invoke-TestLauncher '--can-install 0.12.0'
Invoke-TestLauncher '--install 0.12.0'
Test-ActiveVersion '0.12.0' ''
Set-Content "$root/fail-trial" 'test'
Invoke-TestUpdate '0.13.0' 1
Test-ActiveVersion '0.12.0' ''
if (!(Test-Path "$root/started-0.12.0")) { throw 'Rollback did not start' }
if (Test-Path "$root/Application/0.13.0") { throw 'Failed candidate retained' }
Remove-Item -LiteralPath "$root/fail-trial"
Set-Content "$root/deny-commit" 'test'
Invoke-TestUpdate '0.13.1' 1
Test-ActiveVersion '0.12.0' ''
if ((Test-Path "$root/collision") -or (Test-Path "$root/Application/0.13.1")) { throw 'Rollback raced a running trial' }
Remove-Item -LiteralPath "$root/deny-commit"
Invoke-TestUpdate '0.14.0'
Test-ActiveVersion '0.14.0' '0.12.0'
if (!(Test-Path "$root/started-0.14.0")) { throw 'Commit not received' }
New-TestVersion '0.14.1' $root
New-Item -ItemType File -Path "$root/Updates/pending-0.14.1" | Out-Null
Invoke-TestLauncher '--smoke'
if (Test-Path "$root/Application/0.14.1") { throw 'Interrupted trial retained' }
if (Get-ChildItem "$root/Updates" -Filter "staging-*" | Where-Object Name -ne 'staging-personal') { throw 'Staging residue' }
Set-Content "$root/Application/0.12.0/custom.txt" 'keep'
Invoke-TestUpdate '0.15.0'
Test-ActiveVersion '0.15.0' '0.14.0'
if ((Test-Path "$root/Application/0.12.0/Runtime.dll") -or !(Test-Path "$root/Application/0.12.0/custom.txt")) { throw 'Unsafe retirement' }
Set-Content "$root/Updates/current.json" 'broken'
Invoke-TestLauncher '--smoke'
Test-ActiveVersion '0.14.0' ''
Invoke-TestLauncher '--uninstall'
if (!(Test-Path "$root/Data/test.txt") -or (Test-Path "$root/Application/0.14.0/Runtime.dll")) { throw 'Uninstall failed' }
Write-Output 'Passed: setup, cross-patch backup, downgrade, trial and commit failures, activation, retirement, recovery and uninstall.'
if (!$KeepFixture) {
    $base = (Resolve-Path -LiteralPath "$PSScriptRoot/../.local").Path
    $fixture = Get-Item -LiteralPath $root
    if ($fixture.Parent.FullName -ne $base -or $fixture.Name -notmatch '^KeySense 演练 [0-9a-f]{32}$' -or
        $fixture.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) { throw 'Unexpected test directory' }
    Remove-Item -LiteralPath $fixture.FullName -Recurse -Force
}
