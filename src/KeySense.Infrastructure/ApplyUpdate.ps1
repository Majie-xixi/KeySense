# The launcher supplies absolute paths, the old PID and Stop error handling.
$log = Join-Path (Split-Path -Parent $self) 'update.log'
$changes = [System.Collections.Generic.List[object]]::new()
$run = [Guid]::NewGuid().ToString('N')
function Write-UpdateLog([string]$message) {
    try { Add-Content -LiteralPath $log -Value "$(Get-Date -Format s) $message" -Encoding UTF8 } catch {}
}
try {
    Wait-Process -Id $targetPid -Timeout 30 -ErrorAction SilentlyContinue
    if (Get-Process -Id $targetPid -ErrorAction SilentlyContinue) { throw 'Application still running' }
    $prefix = $src.TrimEnd('\') + '\'
    foreach ($file in (Get-ChildItem -LiteralPath $src -File -Recurse -Force | Sort-Object FullName)) {
        $relative = $file.FullName.Substring($prefix.Length)
        $target = Join-Path $dst $relative
        $null = [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
        $backup = $null
        if ([IO.File]::Exists($target)) { $backup = "$target.$run.bak" }
        $temp = "$target.$run.tmp"
        try {
            [IO.File]::Copy($file.FullName, $temp)
            if ($backup) { [IO.File]::Replace($temp, $target, $backup) }
            else { [IO.File]::Move($temp, $target) }
            $changes.Add(@{Target=$target; Backup=$backup})
        } finally { Remove-Item -LiteralPath $temp -Force -ErrorAction SilentlyContinue }
    }
    Start-Process -FilePath (Join-Path $dst 'KeySense.App.exe') -WorkingDirectory $dst
} catch {
    Write-UpdateLog "Apply failed $run - $_"
    $restored = $true
    $changes.Reverse()
    foreach ($item in $changes) {
        try {
            if ($item.Backup) { [IO.File]::Copy($item.Backup, $item.Target, $true) }
            else { [IO.File]::Delete($item.Target) }
        } catch {
            $restored = $false
            Write-UpdateLog "Restore failed - $_"
        }
    }
    Write-UpdateLog "Rollback complete: $restored. Staging retained: $cleanup"
    if ($restored -and $changes.Count -gt 0) {
        Start-Process -FilePath (Join-Path $dst 'KeySense.App.exe') -WorkingDirectory $dst
    }
    exit 1
}
Write-UpdateLog "Installed $run"
foreach ($item in $changes) {
    if ($item.Backup) { Remove-Item -LiteralPath $item.Backup -Force -ErrorAction SilentlyContinue }
}
Remove-Item -LiteralPath $cleanup -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item -LiteralPath $self -Force -ErrorAction SilentlyContinue
