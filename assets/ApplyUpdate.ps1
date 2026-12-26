$ErrorActionPreference = 'Stop'
$target = $env:SPRZATACZKA_UPDATE_TARGET
$stage = $env:SPRZATACZKA_UPDATE_STAGE
$version = [Version]$env:SPRZATACZKA_UPDATE_VERSION
$expectedHash = $env:SPRZATACZKA_UPDATE_HASH
$size = [long]$env:SPRZATACZKA_UPDATE_SIZE
$parentId = [int]$env:SPRZATACZKA_UPDATE_PARENT
$parentStarted = [long]$env:SPRZATACZKA_UPDATE_STARTED
$message = $env:SPRZATACZKA_UPDATE_MESSAGE
$mutexName = 'Local\Sprzataczka.Update.' + $env:SPRZATACZKA_UPDATE_MUTEX
Get-ChildItem Env:SPRZATACZKA_UPDATE_* | ForEach-Object { Remove-Item -LiteralPath ('Env:' + $_.Name) }

$folder = [IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($target))
if ([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($stage)) -ine $folder -or
    [IO.Path]::GetFileName($stage) -notmatch '^\.sprzataczka-update-[0-9a-f]{32}\.exe$' -or
    [IO.Path]::GetFullPath($target) -ieq [IO.Path]::GetFullPath($stage) -or
    $expectedHash -notmatch '^[0-9a-f]{64}$') {
    exit 1
}

function Open-RegularFile([string]$path) {
    for ($ancestor = $path; $null -ne $ancestor; $ancestor = [IO.Path]::GetDirectoryName($ancestor)) {
        if (([IO.File]::GetAttributes($ancestor) -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
            throw 'The update path contains a reparse point.'
        }
    }
    return [IO.File]::Open($path, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::Read)
}

function Read-Hash([IO.Stream]$stream) {
    $hash = [Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($hash.ComputeHash($stream)).Replace('-', '') }
    finally { $hash.Dispose() }
}

function Start-Sprzataczka([string]$arguments) {
    $start = New-Object Diagnostics.ProcessStartInfo
    $start.FileName = $target
    $start.Arguments = $arguments
    $start.WorkingDirectory = $folder
    $start.UseShellExecute = $false
    return [Diagnostics.Process]::Start($start)
}

function Remove-UpdateFile([string]$file) {
    for ($attempt = 0; $attempt -lt 20; $attempt++) {
        try { [IO.File]::Delete($file); return }
        catch [IO.IOException] { Start-Sleep -Milliseconds 150 }
        catch [UnauthorizedAccessException] { Start-Sleep -Milliseconds 150 }
    }
}

$backup = $stage + '.previous'
$mutex = $null
$ready = $null
$child = $null
$locked = $false
$parentExited = $false
$replaced = $false
$keepBackup = $false
$originalHash = $null
$guard = $null
try {
    $parentProcess = Get-Process -Id $parentId -ErrorAction SilentlyContinue
    if ($null -ne $parentProcess) {
        try {
            if ($parentProcess.StartTime.ToUniversalTime().Ticks -eq $parentStarted -and
                !$parentProcess.WaitForExit(90000)) { throw 'Sprzataczka did not close.' }
        }
        catch [InvalidOperationException] {
            if (!$parentProcess.HasExited) { throw }
        }
        finally { $parentProcess.Dispose() }
    }
    $parentExited = $true

    $mutex = [Threading.Mutex]::new($false, $mutexName)
    try { $locked = $mutex.WaitOne(45000) }
    catch [Threading.AbandonedMutexException] { $locked = $true }
    if (!$locked) { throw 'An update is already running.' }

    $guard = Open-RegularFile $target
    $previous = [Diagnostics.FileVersionInfo]::GetVersionInfo($target)
    $installed = [Version]::new($previous.FileMajorPart, $previous.FileMinorPart, $previous.FileBuildPart, $previous.FilePrivatePart)
    if ($previous.ProductName -ne 'Sprzataczka') { throw 'The destination is not Sprzataczka.' }
    $originalHash = Read-Hash $guard
    if ($installed -ge $version) {
        $child = Start-Sprzataczka ''
        return
    }
    $guard.Dispose()
    $guard = Open-RegularFile $stage
    if ($guard.Length -ne $size -or (Read-Hash $guard) -ine $expectedHash) {
        throw 'The staged update failed verification.'
    }
    $guard.Dispose()
    $guard = $null

    $token = [Guid]::NewGuid().ToString('N')
    $ready = [Threading.EventWaitHandle]::new($false, [Threading.EventResetMode]::ManualReset, ('Local\Sprzataczka.Update.Ready.' + $token))
    [IO.File]::Replace($stage, $target, $backup)
    $replaced = $true
    # Verify the file again after replacement and keep it open until the new process starts.
    $guard = Open-RegularFile $target
    if ($guard.Length -ne $size -or (Read-Hash $guard) -ine $expectedHash) {
        throw 'The replacement file failed verification.'
    }
    $child = Start-Sprzataczka ('--sprzataczka-update-ready ' + $token)
    $deadline = [Diagnostics.Stopwatch]::StartNew()
    while (!$ready.WaitOne(200)) {
        if ($child.HasExited -or $deadline.Elapsed.TotalSeconds -ge 30) { throw 'The updated Sprzataczka did not start.' }
    }
}
catch {
    try {
        if ($null -ne $guard) { $guard.Dispose(); $guard = $null }
        if ($replaced) {
            $keepBackup = $true
            if ($null -ne $child -and !$child.HasExited) {
                $child.Kill()
                if (!$child.WaitForExit(10000)) { throw 'The updated process could not be stopped.' }
            }
            $guard = Open-RegularFile $backup
            if ((Read-Hash $guard) -ine $originalHash) { throw 'The backup failed verification.' }
            $guard.Dispose()
            $guard = $null
            [IO.File]::Replace($backup, $target, $stage)
            $keepBackup = $false
        }
        if (!$parentExited -or !$originalHash) { throw }
        $guard = Open-RegularFile $target
        if ((Read-Hash $guard) -ine $originalHash) { throw 'The previous version failed verification.' }
        $restarted = Start-Sprzataczka '--sprzataczka-update-failed'
        $restarted.Dispose()
    }
    catch {
        Add-Type -AssemblyName System.Windows.Forms
        if ($keepBackup) { $message += "`r`n`r`n" + $backup }
        [void][Windows.Forms.MessageBox]::Show($message, 'Sprzataczka', 'OK', 'Error')
    }
    exit 1
}
finally {
    if ($null -ne $guard) { $guard.Dispose() }
    if ($null -ne $child) { $child.Dispose() }
    if ($null -ne $ready) { $ready.Dispose() }
    try {
        Remove-UpdateFile $stage
        if (!$keepBackup) { Remove-UpdateFile $backup }
    }
    finally {
        if ($locked) { $mutex.ReleaseMutex() }
        if ($null -ne $mutex) { $mutex.Dispose() }
    }
}
