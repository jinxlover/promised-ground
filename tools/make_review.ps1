<#
.SYNOPSIS
  Makes the stage 1 review materials: three labelled comparison sheets (wide vs ss1, medium vs ss3, extreme vs the
  extreme reference frame) and a 10 s clip per view, in E:\WinterLine-data\review\<date>\.

.DESCRIPTION
  Everything renders offscreen (no window). Each step has a time limit and stops only the process it started.
  Reference images are read from E:\WinterLine-data\reference and are never copied into the project.

  powershell -ExecutionPolicy Bypass -File tools\make_review.ps1 [-Validate] [-ClipSeconds 10] [-ClipFps 24]

  -Validate  runs every render with the Vulkan validation layer that ships with Unreal 5.8 (VK_LAYER_PATH only) and
             fails if any render reports a validation error.
#>
param(
    [switch] $Validate,
    [double] $ClipSeconds = 10,
    [int] $ClipFps = 24,
    [int] $ClipWidth = 1280,
    [int] $ClipHeight = 720,
    # From the first smoke columns rising, through the hero blast (-0.6), to the last smoke fading.
    [double] $ClipStart = -2.5,
    [string] $OutRoot = 'E:\WinterLine-data\review',
    [string] $References = 'E:\WinterLine-data\reference',
    [int] $CaptureTimeoutSec = 300,
    [int] $ClipTimeoutSec = 1500
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'src\WinterLine\WinterLine.csproj'
$exe = Join-Path $root 'src\WinterLine\bin\Release\net10.0\WinterLine.exe'
$layer = 'C:\Program Files\Epic Games\UE_5.8\Engine\Binaries\ThirdParty\Vulkan\Win64'
$date = Get-Date -Format 'yyyy-MM-dd'
$out = Join-Path $OutRoot $date
New-Item -ItemType Directory -Force $out | Out-Null

foreach ($tool in 'ffmpeg', 'python', 'dotnet') {
    if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) { throw "$tool is not on PATH." }
}

function ConvertTo-Argument([string] $a) {
    # Windows command-line quoting (CommandLineToArgvW rules): quote when needed, escape quotes and the backslashes
    # that come before a quote or the closing quote.
    if ($a -ne '' -and $a -notmatch '[\s"]') { return $a }
    $out = '"'
    $slashes = 0
    foreach ($ch in $a.ToCharArray()) {
        if ($ch -eq '\') { $slashes++; continue }
        if ($ch -eq '"') { $out += ('\' * ($slashes * 2 + 1)) + '"' }
        else { $out += ('\' * $slashes) + $ch }
        $slashes = 0
    }
    return $out + ('\' * ($slashes * 2)) + '"'
}

function Invoke-Limited([string] $file, [string[]] $arguments, [int] $timeoutSec, [string] $log) {
    # Runs one process with a time limit; stops only that process. Returns its exit code; output goes to $log.
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $file
    # One quoted string (ProcessStartInfo.ArgumentList does not exist in Windows PowerShell 5.1).
    $psi.Arguments = ($arguments | ForEach-Object { ConvertTo-Argument $_ }) -join ' '
    $psi.UseShellExecute = $false
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.CreateNoWindow = $true
    $psi.Environment['DOTNET_CLI_TELEMETRY_OPTOUT'] = '1'
    # Validation is opt-in in the game (WINTERLINE_VALIDATE); the layer is found through VK_LAYER_PATH only.
    if ($Validate) { $psi.Environment['VK_LAYER_PATH'] = $layer; $psi.Environment['WINTERLINE_VALIDATE'] = '1' }
    $p = [System.Diagnostics.Process]::Start($psi)
    $stdout = $p.StandardOutput.ReadToEndAsync()
    $stderr = $p.StandardError.ReadToEndAsync()
    if (-not $p.WaitForExit($timeoutSec * 1000)) {
        try { $p.Kill() } catch {}
        $p.WaitForExit()
        Set-Content -Path $log -Value "$($stdout.Result)`n--- stderr ---`n$($stderr.Result)`n--- stopped after $timeoutSec s"
        throw "$([IO.Path]::GetFileName($file)) took longer than $timeoutSec s and was stopped (log: $log)."
    }
    Set-Content -Path $log -Value "$($stdout.Result)`n--- stderr ---`n$($stderr.Result)`n--- exit $($p.ExitCode)"
    return $p.ExitCode
}

Write-Host "Building (Release)..."
if ((Invoke-Limited 'dotnet' @('build', $project, '-c', 'Release', '--nologo', '-v', 'q') 600 (Join-Path $out 'build.txt')) -ne 0) {
    throw "The build failed; see $(Join-Path $out 'build.txt')."
}

$views = @(
    @{ Name = 'wide'; Ref = 'ss1_winter_trench.jpg'; Note = '' },
    @{ Name = 'medium'; Ref = 'ss3_snow_road.jpg'; Note = ' | reference is a different scene (a road), compare look not layout' },
    @{ Name = 'extreme'; Ref = 'extreme_frame_a.png'; Note = ' | reference is a different scene (a street), compare look not layout' }
)
$summary = @()
foreach ($v in $views) {
    $name = $v.Name
    $png = Join-Path $out "ours_$name.png"
    $log = Join-Path $out "ours_$name.txt"
    Write-Host "Capturing $name..."
    $code = Invoke-Limited $exe @('--capture', $png, '--view', $name) $CaptureTimeoutSec $log
    $text = Get-Content $log -Raw
    if ($code -ne 0) { throw "The $name capture failed (exit $code); see $log." }
    if ($Validate -and $text -notmatch 'synchronization validation on, including shader accesses') { throw "Validation was not on for $name; see $log." }
    $fps = if ($text -match 'GPU frame time ([0-9.]+) ms = ([0-9]+) fps') { "$($Matches[2]) fps ($($Matches[1]) ms GPU)" } else { 'fps unknown' }
    $label = "$name | normal | 1920x1080 | t=0 | $fps, still camera, GPU shared$($v.Note)"
    $sheet = Join-Path $out "sheet_$name.png"
    $ref = Join-Path $References $v.Ref
    if ((Invoke-Limited 'python' @((Join-Path $root 'tools\sheets.py'), '--ref', $ref, '--ours', $png, '--label', $label, '--out', $sheet) 120 (Join-Path $out "sheet_$name.txt")) -ne 0) {
        throw "Making the $name sheet failed; see $(Join-Path $out "sheet_$name.txt")."
    }
    $summary += "$name : $sheet  [$label]"

    # The clip: every frame is a full deterministic capture at its own time (the explosions play, the camera holds).
    $frames = Join-Path $out "frames_$name"
    if (Test-Path $frames) { Remove-Item -Recurse -Force $frames }
    New-Item -ItemType Directory $frames | Out-Null
    Write-Host "Rendering the $name clip ($ClipSeconds s at $ClipFps fps, ${ClipWidth}x$ClipHeight)..."
    $clipLog = Join-Path $out "clip_$name.txt"
    $code = Invoke-Limited $exe @('--capture', (Join-Path $frames 'f.png'), '--view', $name, '--width', "$ClipWidth", '--height', "$ClipHeight",
        '--time', ([string]::Format([Globalization.CultureInfo]::InvariantCulture, '{0}', $ClipStart)), '--clip', "$ClipSeconds", '--fps', "$ClipFps") $ClipTimeoutSec $clipLog
    if ($code -ne 0) { throw "The $name clip failed (exit $code); see $clipLog." }
    $mp4 = Join-Path $out "clip_$name.mp4"
    $font = 'C\:/Windows/Fonts/arial.ttf'
    $text = "$name | normal | ${ClipWidth}x$ClipHeight | t = $ClipStart .. $($ClipStart + $ClipSeconds) s | each frame a full capture"
    $draw = "drawtext=fontfile='$font':fontcolor=white:fontsize=22:box=1:boxcolor=black@0.55:boxborderw=6:x=10:y=10:text='$($text.Replace(':', '\:'))'"
    if ((Invoke-Limited 'ffmpeg' @('-hide_banner', '-loglevel', 'error', '-y', '-framerate', "$ClipFps", '-i', (Join-Path $frames 'f_%04d.png'),
            '-vf', $draw, '-c:v', 'libx264', '-pix_fmt', 'yuv420p', '-crf', '17', '-movflags', '+faststart', $mp4) 600 (Join-Path $out "encode_$name.txt")) -ne 0) {
        throw "Encoding the $name clip failed; see $(Join-Path $out "encode_$name.txt")."
    }
    # A contact sheet of the clip (every 1.25 s) to look at without playing it; then the PNG frames are removed.
    $step = [Math]::Max(1, [int]($ClipFps * 1.25))
    Invoke-Limited 'ffmpeg' @('-hide_banner', '-loglevel', 'error', '-y', '-i', $mp4, '-vf', "select='not(mod(n\,$step))',scale=480:-2,tile=4x2", '-frames:v', '1',
        (Join-Path $out "clip_${name}_contact.png")) 120 (Join-Path $out "contact_$name.txt") | Out-Null
    Remove-Item -Recurse -Force $frames
    $summary += "$name : $mp4"
}

Write-Host ""
Write-Host "Review materials in $out"
$summary | ForEach-Object { Write-Host "  $_" }
